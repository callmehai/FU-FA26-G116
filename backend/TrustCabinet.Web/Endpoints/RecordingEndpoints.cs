using System.Globalization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Web.Endpoints;

/// <summary>SCRUM-29 — store, list, play and erase the recordings of a sitting; ADR-0041 — the room mic's takes.</summary>
public static class RecordingEndpoints
{
    private const string Msg290Uploaded = "MSG290";
    private const string Msg291Invalid = "MSG291";
    private const string Msg292UnsupportedAudio = "MSG292";
    private const string Msg293TooLarge = "MSG293";
    private const string Msg294UploadLocked = "MSG294";
    private const string Msg295NotSecretary = "MSG295";
    private const string Msg296Erased = "MSG296";
    private const string Msg297ReadFailed = "MSG297";
    private const string Msg298SaveFailed = "MSG298";
    private const string Msg355ExportForbidden = "MSG355";
    private const string Msg356SecretMeeting = "MSG356";
    private const string Msg358OnlineNoRoom = "MSG358";
    private const string Msg478HybridLiveOnly = "MSG478";
    private const string Msg359NotRunning = "MSG359";
    private const string Msg360TakeOpen = "MSG360";
    private const string Msg361BadPart = "MSG361";
    private const string Msg362TakeClosed = "MSG362";
    private const string Msg363TakeSaved = "MSG363";
    private const string Msg364ErasePending = "MSG364";
    private const string Msg365TakeEmpty = "MSG365";
    private const string Msg366TakeDeleted = "MSG366";
    private const string Msg367LastTake = "MSG367";
    private const string Msg482Mp3Unavailable = "MSG482";
    private const string Mp3UnavailableMessage = "Chưa chuyển được bản ghi sang MP3. Vui lòng thử lại sau.";
    private const int MaxFieldBytes = 4 * 1024;

    public static void MapRecordingEndpoints(this IEndpointRouteBuilder app)
    {
        var meeting = app.MapGroup("/api/meetings/{meetingId:guid}/recordings")
            .RequireActiveUser(Error(500, Msg297ReadFailed, "Không tải được danh sách bản ghi."));
        meeting.MapGet("", async (Guid meetingId, HttpContext context, IRecordingService service, CancellationToken ct)
            => Map(await service.ListAsync(meetingId, CapabilityGate.GatedUserId(context.User), ct)));
        meeting.MapPost("", UploadAsync);
        // ADR-0041 — the room mic: open a take, stream it in parts, switch it off.
        meeting.MapPost("/takes", async (Guid meetingId, TakeBody? body, HttpContext context, IRoomTakeService takes,
            CancellationToken ct) =>
        {
            var result = await takes.BeginAsync(meetingId, CapabilityGate.GatedUserId(context.User),
                new RoomTakeStart(body?.ConsentConfirmed ?? false, body?.ConsentPurpose), ct);
            return result.Failure == RecordingFailure.None
                ? Results.Created($"/api/recordings/{result.RecordingId}", result.Data)
                : Map(result, erasing: false);
        });

        var recording = app.MapGroup("/api/recordings/{recordingId:guid}")
            .RequireActiveUser(Error(500, Msg297ReadFailed, "Không tải được bản ghi."));
        recording.MapGet("/playback", async (Guid recordingId, HttpContext context, IRecordingService service, CancellationToken ct)
            => Map(await service.PlaybackAsync(recordingId, CapabilityGate.GatedUserId(context.User), ct)));
        recording.MapGet("/download", async (Guid recordingId, HttpContext context, IRecordingService service, CancellationToken ct)
            => Map(await service.DownloadAsync(recordingId, CapabilityGate.GatedUserId(context.User), ct)));
        recording.MapDelete("", async (Guid recordingId, HttpContext context, IRecordingService service, CancellationToken ct)
            => Map(await service.EraseAsync(recordingId, CapabilityGate.GatedUserId(context.User), ct), Msg296Erased));
        recording.MapPut("/parts/{part:int}", async (Guid recordingId, int part, bool? final, HttpContext context,
            IRoomTakeService takes, IOptions<RecordingOptions> options, CancellationToken ct) =>
        {
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = options.Value.RoomPartBytes + 1024;
            RecordingOutcome result;
            try
            {
                result = await takes.AppendAsync(recordingId, CapabilityGate.GatedUserId(context.User), part,
                    context.Request.Body, context.Request.ContentLength, final ?? false, ct);
            }
            catch (BadHttpRequestException bad) when (bad.StatusCode == StatusCodes.Status413PayloadTooLarge)
            {
                result = new(RecordingFailure.BadPart);
            }
            return result.Failure == RecordingFailure.None ? Results.NoContent() : Map(result, erasing: false);
        });
        recording.MapDelete("/takes/{take:int}", async (Guid recordingId, int take, HttpContext context, IRoomTakeService takes,
            CancellationToken ct) =>
        {
            var result = await takes.DeleteTakeAsync(recordingId, take, CapabilityGate.GatedUserId(context.User), ct);
            if (result.Failure != RecordingFailure.None) return Map(result);
            return Results.Ok(new { code = Msg366TakeDeleted, message = "Đã xoá lượt ghi.", result.RecordingId });
        });
        recording.MapPost("/complete", async (Guid recordingId, HttpContext context, IRoomTakeService takes, CancellationToken ct) =>
        {
            var result = await takes.CompleteAsync(recordingId, CapabilityGate.GatedUserId(context.User), ct);
            if (result.Failure != RecordingFailure.None) return Map(result, erasing: false);
            var saved = (RoomTakeSaved)result.Data!;
            return Results.Ok(new
            {
                code = saved.RecordingId is null ? Msg365TakeEmpty : Msg363TakeSaved,
                message = saved.RecordingId is null ? "Mic chưa thu được tiếng nào nên lượt này không được lưu." : "Đã lưu lượt ghi.",
                saved.RecordingId,
                saved.Appended,
            });
        });

        // An <audio> element cannot send a bearer token, so this one route is reached through a signed, expiring URL
        // handed out by /playback above — which is where the caller's right to listen was checked — or by /download,
        // signed apart, which saves the file instead — as MP3 (ADR-0069), converted while it is sent.
        // `copy=1` (ADR-0094) plays the light copy /playback found ready; it is not signed, being the same sound. A copy gone
        // since (the file replaced or erased) falls back to the file.
        app.MapGet("/api/recordings/{recordingId:guid}/audio", async (Guid recordingId, long? expires, string? signature,
            string? download, string? copy, IRecordingService service, IRecordingStorage storage, IPlaybackCopyStore copies,
            IRecordingPlaybackSigner signer, IAudioTranscoder transcoder, TimeProvider clock, HttpContext context,
            CancellationToken ct) =>
        {
            var save = download == "1";
            if (expires is not { } until || string.IsNullOrEmpty(signature)
                || !signer.Verify(recordingId, until, signature, clock.GetUtcNow(), save))
                return Results.NotFound();
            if (await service.FindPlayableAsync(recordingId, ct) is not { } file) return Results.NotFound();
            context.Response.Headers.CacheControl = "private, no-store";
            if (!save && copy == "1" && copies.OpenFresh(file.StoragePath) is { } light)
                return Results.Stream(light, "audio/mpeg", enableRangeProcessing: true);
            if (!save) return Results.Stream(storage.OpenRead(file.StoragePath), file.ContentType, enableRangeProcessing: true);
            var name = RecordingRules.Mp3FileName(file.FileName);
            if (RecordingRules.IsMp3(file.ContentType))
                return Results.Stream(storage.OpenRead(file.StoragePath), "audio/mpeg", name, enableRangeProcessing: true);
            try
            {
                // Its length is not known until ffmpeg is done: no Content-Length, no ranges.
                return Results.Stream(await transcoder.OpenMp3Async(storage.OpenRead(file.StoragePath), ct), "audio/mpeg", name);
            }
            catch (AudioTranscodeException)
            {
                return Error(503, Msg482Mp3Unavailable, Mp3UnavailableMessage);
            }
        });
    }

    /// <summary>
    /// Streams the file part straight to storage instead of buffering the form: a meeting recording is easily a few
    /// hundred megabytes. Permission is checked before the first byte is written.
    /// </summary>
    private static async Task<IResult> UploadAsync(Guid meetingId, HttpContext context, IRecordingService service,
        IRecordingStorage storage, IOptions<RecordingOptions> options, CancellationToken ct)
    {
        var maxBytes = options.Value.MaxUploadBytes;
        var actor = CapabilityGate.GatedUserId(context.User);
        var allowed = await service.CanUploadAsync(meetingId, actor, ct);
        if (allowed.Failure != RecordingFailure.None) return Map(allowed);
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = maxBytes + 1024 * 1024;
        if (!MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var type)
            || !type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(type.Boundary).Value is not { Length: > 0 } boundary)
            return Error(400, Msg291Invalid, "Yêu cầu phải gửi dạng multipart/form-data có tệp ghi âm.");

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        string? stored = null, fileName = null, contentType = null;
        long size = 0;
        try
        {
            var reader = new MultipartReader(boundary, context.Request.Body);
            while (await reader.ReadNextSectionAsync(ct) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                    || HeaderUtilities.RemoveQuotes(disposition.Name).Value is not { } name)
                    return Invalid(stored, storage, "Một phần của biểu mẫu không có tên.");
                if (disposition.IsFileDisposition())
                {
                    if (name != "file" || stored is not null) return Invalid(stored, storage, "Chỉ gửi đúng một tệp, trong trường file.");
                    contentType = MediaTypeHeaderValue.TryParse(section.ContentType, out var media) ? media.MediaType.Value : null;
                    if (contentType is null || !RecordingRules.Extensions.TryGetValue(contentType, out var extension))
                        return Error(415, Msg292UnsupportedAudio, "Định dạng âm thanh không được hỗ trợ. Dùng mp3, m4a, wav, webm hoặc ogg.");
                    // The declared type is only the file's extension: its first bytes must be that container. An empty
                    // file has none and is refused as empty further on.
                    var header = new byte[RecordingRules.SignatureBytes];
                    var headerLength = 0;
                    while (headerLength < header.Length
                        && await section.Body.ReadAsync(header.AsMemory(headerLength), ct) is var got and > 0)
                        headerLength += got;
                    if (headerLength > 0 && !RecordingRules.HasAudioSignature(contentType, header.AsSpan(0, headerLength)))
                        return Error(415, Msg292UnsupportedAudio,
                            "Nội dung tệp không đúng định dạng âm thanh. Dùng mp3, m4a, wav, webm hoặc ogg.");
                    fileName = Path.GetFileName(HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue
                        ? disposition.FileNameStar : disposition.FileName).Value ?? "").Trim();
                    await using var body = new PrefixedStream(header.AsMemory(0, headerLength), section.Body);
                    (stored, size) = await storage.SaveAsync(body, extension, maxBytes, ct);
                }
                else
                {
                    using var text = new StreamReader(section.Body);
                    var buffer = new char[MaxFieldBytes + 1];
                    var read = await text.ReadBlockAsync(buffer, ct);
                    if (read > MaxFieldBytes || !fields.TryAdd(name, new string(buffer, 0, read)))
                        return Invalid(stored, storage, "Trường biểu mẫu quá dài hoặc bị lặp.");
                }
            }
        }
        catch (Exception ex) when (ex is RecordingTooLargeException
            || (ex is BadHttpRequestException bad && bad.StatusCode == StatusCodes.Status413PayloadTooLarge))
        {
            if (stored is not null) storage.Delete(stored);
            return Error(413, Msg293TooLarge, $"Bản ghi vượt quá {options.Value.MaxUploadMegabytes} MB.");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException && !ct.IsCancellationRequested)
        {
            return Invalid(stored, storage, "Không đọc được biểu mẫu tải lên.");
        }
        catch when (stored is not null)
        {
            // The client went away (or anything else) after the file was written: its bytes are someone's voice.
            storage.Delete(stored);
            throw;
        }

        if (stored is null) return Error(400, Msg291Invalid, "Chưa chọn tệp ghi âm.");
        // The room mic streams its takes (ADR-0041); a form only ever carries a file recorded elsewhere.
        var source = fields.GetValueOrDefault("source") switch
        {
            null or "" or "Upload" => RecordingSource.Upload,
            _ => (RecordingSource?)null
        };
        long? duration = long.TryParse(fields.GetValueOrDefault("durationMs"), NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
            ? ms : null;
        if (source is null || (fields.ContainsKey("durationMs") && duration is null))
            return Invalid(stored, storage, "Nguồn bản ghi hoặc thời lượng không hợp lệ.");
        var upload = new RecordingUpload(fileName ?? "", contentType!, stored, size, source.Value,
            fields.GetValueOrDefault("consentConfirmed") == "true", fields.GetValueOrDefault("consentPurpose"), duration);
        // The service deletes the stored file itself whenever it refuses to keep it.
        var result = await service.AddAsync(meetingId, actor, upload, ct);
        return Map(result, Msg290Uploaded, meetingId);
    }

    /// <summary>The bytes already read to check the file's signature, then the rest of the part: read-only, forward only.</summary>
    private sealed class PrefixedStream(ReadOnlyMemory<byte> prefix, Stream rest) : Stream
    {
        private ReadOnlyMemory<byte> pending = prefix;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (pending.IsEmpty) return await rest.ReadAsync(buffer, cancellationToken);
            var count = Math.Min(buffer.Length, pending.Length);
            pending[..count].CopyTo(buffer);
            pending = pending[count..];
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count).GetAwaiter().GetResult();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static IResult Invalid(string? stored, IRecordingStorage storage, string message)
    {
        if (stored is not null) storage.Delete(stored);
        return Error(400, Msg291Invalid, message);
    }

    private static IResult Map(RecordingOutcome result, string? successCode = null, Guid? meetingId = null, bool erasing = true)
    {
        if (result.Failure == RecordingFailure.NotFound) return Results.NotFound();
        if (result.Failure == RecordingFailure.Inactive) return Results.Forbid();
        if (result.Failure != RecordingFailure.None)
        {
            var (status, code, message) = result.Failure switch
            {
                RecordingFailure.Forbidden => (403, Msg295NotSecretary, "Chỉ Thư ký cuộc họp được quản lý bản ghi."),
                RecordingFailure.ExportForbidden => (403, Msg355ExportForbidden, "Chỉ Chủ toạ hoặc Thư ký được tải bản ghi và bản gỡ băng về."),
                RecordingFailure.SecretMeeting => (403, Msg356SecretMeeting, "Bản ghi và bản gỡ băng của cuộc họp Mật không được tải về."),
                RecordingFailure.NoRoom => (409, Msg358OnlineNoRoom,
                    "Cuộc họp trực tuyến ghi theo micro từng người, không có bản ghi phòng."),
                RecordingFailure.HybridLiveOnly => (409, Msg478HybridLiveOnly,
                    "Họp kết hợp ghi trực tiếp bằng mic phòng để khớp giờ với lời người họp trực tuyến, không tải tệp ghi âm lên."),
                RecordingFailure.Locked => (409, Msg294UploadLocked, "Chỉ lưu bản ghi khi cuộc họp đang diễn ra hoặc đã kết thúc."),
                RecordingFailure.NotRunning => (409, Msg359NotRunning, "Chỉ bật mic phòng khi cuộc họp đang diễn ra."),
                RecordingFailure.TakeOpen when erasing => (409, Msg364ErasePending,
                    "Mic phòng đang ghi lượt này. Tắt mic để lưu rồi mới xoá được."),
                RecordingFailure.TakeOpen => (409, Msg360TakeOpen, "Mic phòng đang ghi ở một máy khác."),
                RecordingFailure.BadPart => (400, Msg361BadPart, "Phần âm thanh gửi lên không hợp lệ."),
                RecordingFailure.TakeClosed => (409, Msg362TakeClosed, "Lượt ghi này đã được lưu, không thêm tiếng vào được nữa."),
                RecordingFailure.TooLarge => (413, Msg293TooLarge, "Bản ghi vượt quá giới hạn dung lượng."),
                RecordingFailure.LastTake => (409, Msg367LastTake, "Bản ghi chỉ còn một lượt ghi. Xoá cả bản ghi nếu muốn bỏ lượt này."),
                RecordingFailure.Invalid => (400, Msg291Invalid, "Thông tin bản ghi không hợp lệ."),
                RecordingFailure.Mp3Unavailable => (503, Msg482Mp3Unavailable, Mp3UnavailableMessage),
                RecordingFailure.ReadFailed => (500, Msg297ReadFailed, "Không tải được danh sách bản ghi."),
                _ => (503, Msg298SaveFailed, "Không lưu được thay đổi bản ghi. Vui lòng thử lại.")
            };
            return Error(status, code, message, result.Errors);
        }
        if (successCode is null) return Results.Ok(result.Data);
        var body = new Dictionary<string, object?>
        {
            ["code"] = successCode,
            ["message"] = successCode == Msg290Uploaded ? "Đã lưu bản ghi." : "Đã xoá bản ghi.",
            ["recordingId"] = result.RecordingId,
        };
        return meetingId is { } id ? Results.Created($"/api/meetings/{id}/recordings", body) : Results.Ok(body);
    }

    private static IResult Error(int status, string code, string message, IReadOnlyDictionary<string, string[]>? errors = null)
        => Results.Json(new { code, message, errors }, statusCode: status);

    internal sealed record TakeBody(bool ConsentConfirmed, string? ConsentPurpose);
}
