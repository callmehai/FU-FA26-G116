using Microsoft.Net.Http.Headers;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Application.VoiceId;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.VoiceId;

namespace TrustCabinet.Web.Endpoints;

/// <summary>
/// SCRUM-35 — the caller's own Voice ID: consent, enrolment samples, withdrawal. No <c>/api/me/voice</c> route names
/// another person: nobody can consent for someone else.
///
/// The one way to record someone else's voice (ADR-0071, ADR-0075): a holder of <see cref="Capability.VoiceCollector"/>
/// records one person at any time, with no meeting, under that person's own Voice ID consent to notice 1.4 or later and
/// their agreement to that take (ADR-0073). The meeting Secretary's path of ADR-0060 was removed by ADR-0075.
/// </summary>
public static class VoiceIdEndpoints
{
    private const string Msg292UnsupportedAudio = "MSG292";
    private const string Msg305ConsentGranted = "MSG305";
    private const string Msg306ConsentWithdrawn = "MSG306";
    private const string Msg307SampleAdded = "MSG307";
    private const string Msg308NoConsent = "MSG308";
    private const string Msg309SampleRejected = "MSG309";
    private const string Msg310SampleLimit = "MSG310";
    private const string Msg311SampleDeleted = "MSG311";
    private const string Msg312EngineUnavailable = "MSG312";
    private const string Msg313Invalid = "MSG313";
    private const string Msg314ReadFailed = "MSG314";
    private const string Msg315SaveFailed = "MSG315";
    private const string Msg473ProxySampleAdded = "MSG473";
    private const string Msg474ProxySampleDeleted = "MSG474";
    private const string Msg475NoProxyConsent = "MSG475";
    private const string Msg476ProxySampleLimit = "MSG476";
    private const string Msg483NotConfirmed = "MSG483";
    private const string Msg489ConsentConfirmed = "MSG489";
    private const string Msg490ConsentRefused = "MSG490";
    private const string Msg491NothingToConfirm = "MSG491";

    /// <summary>
    /// The form field a proxy upload carries when the collector confirms the person agreed to this take (ADR-0073). Any
    /// value but <c>true</c> is no confirmation.
    /// </summary>
    internal const string PersonAgreedField = "personAgreed";

    internal sealed record ConsentBody(string? NoticeVersion);

    public static void MapVoiceIdEndpoints(this IEndpointRouteBuilder app)
    {
        var voice = app.MapGroup("/api/me/voice").RequireActiveUser(Error(500, Msg314ReadFailed, "Không tải được thông tin giọng nói."));
        voice.MapGet("", async (HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.GetAsync(CapabilityGate.GatedUserId(context.User), ct)));
        voice.MapPost("/consent", async (ConsentBody body, HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.GrantAsync(CapabilityGate.GatedUserId(context.User), body.NoticeVersion, ct),
                Msg305ConsentGranted, "Đã bật nhận diện giọng nói cho tài khoản của bạn."));
        voice.MapDelete("/consent", async (HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.WithdrawAsync(CapabilityGate.GatedUserId(context.User), ct),
                Msg306ConsentWithdrawn, "Đã tắt nhận diện giọng nói và xoá toàn bộ giọng mẫu."));
        // ADR-0107: the caller's answer to a consent a collector recorded for them. Only ever their own: no route names
        // another person, so nobody confirms or refuses for someone else.
        voice.MapGet("/confirmation", async (HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.GetConfirmationAsync(CapabilityGate.GatedUserId(context.User), ct)));
        voice.MapPost("/confirmation", async (ConsentBody body, HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.ConfirmAsync(CapabilityGate.GatedUserId(context.User), body.NoticeVersion, ct),
                Msg489ConsentConfirmed, "Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn."));
        voice.MapDelete("/confirmation", async (HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.RefuseAsync(CapabilityGate.GatedUserId(context.User), ct),
                Msg490ConsentRefused, "Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn."));
        voice.MapPost("/samples", AddSampleAsync);
        // The owner hears their own sample back; anyone else's, or one not kept, is a plain 404.
        voice.MapGet("/samples/{sampleId:guid}/audio", async (Guid sampleId, HttpContext context, IVoiceIdService service,
            CancellationToken ct) =>
        {
            var audio = await service.SampleAudioAsync(CapabilityGate.GatedUserId(context.User), sampleId, ct);
            if (audio is null) return Results.NotFound();
            context.Response.Headers.CacheControl = "no-store";
            return Results.File(audio.Bytes, audio.ContentType, enableRangeProcessing: true);
        });
        voice.MapDelete("/samples/{sampleId:guid}", async (Guid sampleId, HttpContext context, IVoiceIdService service, CancellationToken ct)
            => Map(await service.DeleteSampleAsync(CapabilityGate.GatedUserId(context.User), sampleId, ct),
                Msg311SampleDeleted, "Đã xoá giọng mẫu."));

        // ADR-0071: the capability itself is the gate (403 without it, a fixed path); a person who does not exist, is
        // deactivated, or a sample not taken for them by someone else, is a 404.
        var person = app.MapGroup("/api/users/{userId:guid}/voice-collection")
            .RequireCapability(Capability.VoiceCollector, Error(500, Msg314ReadFailed, "Không tải được thông tin giọng nói."));
        person.MapGet("", async (Guid userId, HttpContext context, IVoiceCollectionService service, CancellationToken ct)
            => Map(await service.GetPersonAsync(CapabilityGate.GatedUserId(context.User), userId, ct), collection: true));
        person.MapPost("/samples", CollectForPersonAsync);
        person.MapGet("/samples/{sampleId:guid}/audio", async (Guid userId, Guid sampleId, HttpContext context,
            IVoiceCollectionService service, CancellationToken ct) =>
        {
            var audio = await service.PersonAudioAsync(CapabilityGate.GatedUserId(context.User), userId, sampleId, ct);
            if (audio is null) return Results.NotFound();
            context.Response.Headers.CacheControl = "no-store";
            return Results.File(audio.Bytes, audio.ContentType, enableRangeProcessing: true);
        });
        person.MapDelete("/samples/{sampleId:guid}", async (Guid userId, Guid sampleId, HttpContext context,
            IVoiceCollectionService service, CancellationToken ct)
            => Map(await service.DeletePersonSampleAsync(CapabilityGate.GatedUserId(context.User), userId, sampleId, ct),
                Msg474ProxySampleDeleted, "Đã xoá giọng mẫu thu hộ.", collection: true));
    }

    private static async Task<IResult> CollectForPersonAsync(Guid userId, HttpContext context, IVoiceCollectionService service,
        CancellationToken ct)
    {
        var (audio, type, refused) = await ReadSampleAsync(context, ct);
        if (refused is not null) return refused;
        await using (audio)
            return Map(await service.AddForPersonAsync(CapabilityGate.GatedUserId(context.User), userId, audio!, type!,
                    PersonAgreed(context), ct),
                Msg473ProxySampleAdded, "Đã lưu giọng mẫu thu hộ.", created: true, collection: true);
    }

    /// <summary>The form was already read by <see cref="ReadSampleAsync"/>; only an explicit <c>true</c> counts.</summary>
    private static bool PersonAgreed(HttpContext context)
        => bool.TryParse(context.Request.Form[PersonAgreedField].ToString(), out var agreed) && agreed;

    /// <summary>One short recording in a multipart form, read into memory: a sample is at most a minute of speech.</summary>
    private static async Task<IResult> AddSampleAsync(HttpContext context, IVoiceIdService service, CancellationToken ct)
    {
        var (audio, type, refused) = await ReadSampleAsync(context, ct);
        if (refused is not null) return refused;
        await using (audio)
            return Map(await service.AddSampleAsync(CapabilityGate.GatedUserId(context.User), audio!, type!, ct),
                Msg307SampleAdded, "Đã lưu giọng mẫu.", created: true);
    }

    /// <summary>The sample's audio and media type, or why it is refused before anything reaches the speech worker.</summary>
    private static async Task<(Stream? Audio, string? Type, IResult? Refused)> ReadSampleAsync(HttpContext context, CancellationToken ct)
    {
        if (!context.Request.HasFormContentType)
            return (null, null, Error(400, Msg313Invalid, "Yêu cầu phải gửi dạng multipart/form-data có tệp giọng mẫu."));
        if (context.Request.ContentLength > VoiceIdRules.MaxSampleBytes + 64 * 1024)
            return (null, null, Rejected("too_long"));
        IFormFile? file;
        try
        {
            file = (await context.Request.ReadFormAsync(ct)).Files.GetFile("file");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException && !ct.IsCancellationRequested)
        {
            return (null, null, Error(400, Msg313Invalid, "Không đọc được biểu mẫu tải lên."));
        }
        if (file is null || file.Length == 0) return (null, null, Error(400, Msg313Invalid, "Chưa có tệp giọng mẫu."));
        if (file.Length > VoiceIdRules.MaxSampleBytes) return (null, null, Rejected("too_long"));
        var type = MediaTypeHeaderValue.TryParse(file.ContentType, out var media) ? media.MediaType.Value : null;
        if (type is null || !RecordingRules.Extensions.ContainsKey(type))
            return (null, null, Error(415, Msg292UnsupportedAudio, "Định dạng âm thanh không được hỗ trợ. Dùng mp3, m4a, wav, webm hoặc ogg."));
        return (file.OpenReadStream(), type, null);
    }

    private static IResult Rejected(string reason) => Results.Json(new
    {
        code = Msg309SampleRejected,
        message = VoiceIdRules.RejectionMessage(reason),
        reason,
        errors = new Dictionary<string, string[]> { ["file"] = [VoiceIdRules.RejectionMessage(reason)] },
    }, statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <param name="collection">A collector recording for someone else (ADR-0071): the person's consent and limit are theirs.</param>
    private static IResult Map(VoiceOutcome result, string? successCode = null, string? successMessage = null, bool created = false,
        bool collection = false)
    {
        if (result.Failure == VoiceFailure.NotFound) return Results.NotFound();
        if (result.Failure == VoiceFailure.Inactive) return Results.Forbid();
        if (result.Failure == VoiceFailure.Rejected) return Rejected(result.Reason ?? "rejected");
        if (result.Failure != VoiceFailure.None)
        {
            var (status, code, message) = result.Failure switch
            {
                VoiceFailure.NoConsent when collection => (409, Msg475NoProxyConsent,
                    "Người này đã từng dùng Voice ID nên cần tự đồng ý điều khoản mới ở trang Giọng nói của tôi."),
                VoiceFailure.LimitReached when collection => (409, Msg476ProxySampleLimit,
                    $"Đã đủ {VoiceIdRules.MaxProxySamples} giọng mẫu thu hộ cho người này. Xoá bớt rồi thu lại."),
                VoiceFailure.NotConfirmed => (400, Msg483NotConfirmed,
                    "Hãy hỏi ý người được thu và xác nhận họ đồng ý cho lần thu này trước khi lưu giọng mẫu."),
                VoiceFailure.NothingToConfirm => (409, Msg491NothingToConfirm,
                    "Không có đồng ý Voice ID nào đang chờ bạn xác nhận."),
                VoiceFailure.NoConsent => (409, Msg308NoConsent, "Cần đồng ý nhận diện giọng nói trước khi ghi giọng mẫu."),
                VoiceFailure.LimitReached => (409, Msg310SampleLimit, $"Đã đủ {VoiceIdRules.MaxSamples} giọng mẫu. Xoá bớt rồi ghi lại."),
                VoiceFailure.EngineUnavailable => (503, Msg312EngineUnavailable, "Máy chủ nhận dạng giọng nói chưa sẵn sàng. Vui lòng thử lại sau."),
                VoiceFailure.Invalid => (400, Msg313Invalid, "Thông tin gửi lên không hợp lệ."),
                VoiceFailure.ReadFailed => (500, Msg314ReadFailed, "Không tải được thông tin giọng nói."),
                _ => (503, Msg315SaveFailed, "Không lưu được thay đổi. Vui lòng thử lại."),
            };
            var errors = result.Failure == VoiceFailure.NotConfirmed
                ? new Dictionary<string, string[]> { [PersonAgreedField] = [message] }
                : result.Errors;
            return Results.Json(new { code, message, errors }, statusCode: status);
        }
        if (successCode is null) return Results.Ok(result.Data);
        var body = new { code = successCode, message = successMessage, data = result.Data };
        return created ? Results.Json(body, statusCode: StatusCodes.Status201Created) : Results.Ok(body);
    }

    private static IResult Error(int status, string code, string message) => Results.Json(new { code, message }, statusCode: status);
}
