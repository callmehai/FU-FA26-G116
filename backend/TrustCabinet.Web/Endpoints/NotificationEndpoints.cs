using System.Security.Claims;
using TrustCabinet.Application.Notifications;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Web.Endpoints;

public static class NotificationEndpoints
{
    /// <summary>
    /// Message codes for the notification endpoints, from the project-wide catalogue
    /// (docs/03-api/00-danh-muc-ma-thong-bao.md).
    /// </summary>
    private const string Msg39InvalidQuery = "MSG39";
    private const string Msg40LoadFailed = "MSG40";

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var notifications = app.MapGroup("/api/notifications")
            .WithTags("Notifications")
            .RequireActiveUser(LoadFailed());

        notifications.MapGet("/", ListAsync);
        notifications.MapGet("/unread-count", CountAsync);
        notifications.MapPost("/{id:guid}/read", MarkReadAsync);
        notifications.MapPost("/read-all", MarkAllReadAsync);
        notifications.MapGet("/{id:guid}/target", TargetAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpRequest request,
        ClaimsPrincipal principal,
        INotificationService service,
        CancellationToken ct)
    {
        if (!NotificationListQueryParser.TryParse(
            request.Query, out var page, out var pageSize, out var errors))
        {
            return Results.Json(
                new NotificationErrorResponse(
                    Msg39InvalidQuery,
                    "Trang thông báo được yêu cầu không khả dụng.",
                    errors),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await service.ListAsync(
            CapabilityGate.GatedUserId(principal), page, pageSize, ct);
        return Results.Ok(NotificationListResponse.From(result));
    }

    private static async Task<IResult> CountAsync(
        ClaimsPrincipal principal, INotificationService service, CancellationToken ct)
        => Results.Ok(new
        {
            unreadCount = await service.GetUnreadCountAsync(CapabilityGate.GatedUserId(principal), ct),
        });

    private static async Task<IResult> MarkReadAsync(
        Guid id, ClaimsPrincipal principal, INotificationService service, CancellationToken ct)
    {
        var item = await service.MarkReadAsync(CapabilityGate.GatedUserId(principal), id, ct);
        return item is null ? Results.NotFound() : Results.Ok(NotificationResponse.From(item));
    }

    private static async Task<IResult> MarkAllReadAsync(
        ClaimsPrincipal principal, INotificationService service, CancellationToken ct)
        => Results.Ok(new
        {
            markedCount = await service.MarkAllReadAsync(CapabilityGate.GatedUserId(principal), ct),
            unreadCount = 0,
        });

    private static async Task<IResult> TargetAsync(
        Guid id, ClaimsPrincipal principal, INotificationService service, CancellationToken ct)
    {
        var target = await service.GetTargetAsync(CapabilityGate.GatedUserId(principal), id, ct);
        return target is null
            ? Results.NotFound()
            : Results.Ok(NotificationTargetResponse.From(target));
    }

    private static IResult LoadFailed()
        => Results.Json(
            new NotificationErrorResponse(
                Msg40LoadFailed,
                "Không thể tải thông báo. Vui lòng thử lại."),
            statusCode: StatusCodes.Status500InternalServerError);
}

public sealed record NotificationListResponse(
    IReadOnlyList<NotificationResponse> Items,
    int UnreadCount,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages)
{
    public static NotificationListResponse From(NotificationPage page)
        => new(
            page.Items.Select(NotificationResponse.From).ToArray(),
            page.UnreadCount,
            page.TotalCount,
            page.Page,
            page.PageSize,
            page.TotalCount / page.PageSize
                + (page.TotalCount % page.PageSize == 0 ? 0 : 1));
}

public sealed record NotificationResponse(
    Guid Id,
    string Type,
    string Title,
    string Body,
    Guid? MeetingId,
    string? TargetType,
    Guid? TargetId,
    string? ActionUrl,
    bool IsRead,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt)
{
    public static NotificationResponse From(Notification item)
        => new(item.Id, item.Type.ToString(), item.Title, item.Body,
            item.MeetingId, item.TargetType, item.TargetId,
            NotificationTargetResponse.BuildUrl(item.TargetType, item.TargetId),
            item.IsRead, item.ReadAt, item.CreatedAt);
}

public sealed record NotificationTargetResponse(string TargetType, Guid TargetId, string Url)
{
    public static NotificationTargetResponse From(NotificationTarget target)
        => new(target.TargetType, target.TargetId,
            BuildUrl(target.TargetType, target.TargetId)
                ?? throw new InvalidOperationException("Unsupported notification target."));

    public static string? BuildUrl(string? targetType, Guid? targetId)
        => (targetType, targetId) switch
        {
            ("Meeting", { } id) => $"/mgmt/meetings/{id:D}",
            // SCRUM-142: the Chia sẻ lịch page of FE-16, opened on that share.
            ("CalendarShare", { } id) => $"/calendar/sharing?share={id:D}",
            // ADR-0060: the owner's Voice ID page, on the samples Secretaries took for them.
            ("VoiceSample", { }) => "/mgmt/my-voice?tab=proxy",
            ("VoiceId", { }) => "/mgmt/my-voice",
            _ => null,
        };
}

public sealed record NotificationErrorResponse(
    string Code,
    string Message,
    IReadOnlyDictionary<string, string>? Errors = null);
