using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Endpoints;

/// <summary>
/// ADR-0115 — the administrator reads and rewords the instructions the AI draft gives the model. Behind
/// <c>AdminUsers</c> like the other administration screens: <c>403</c> without it, since the path is a fixed, documented
/// endpoint. The four keys are fixed; any other answers <c>404</c>.
/// </summary>
public static class AiPromptEndpoints
{
    private const string Msg492Saved = "MSG492";
    private const string Msg493Invalid = "MSG493";
    private const string Msg494SaveFailed = "MSG494";
    private const string Msg495Reset = "MSG495";

    public sealed record UpdateAiPromptRequest(string? Text);

    public static void MapAiPromptEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai-prompts").WithTags("AI prompts").RequireAdminUsers();

        group.MapGet("", async (IAiPromptService service, CancellationToken ct) =>
            Results.Ok(new { items = await service.ListAsync(ct) }));

        group.MapPut("/{key}", async (string key, [FromBody] UpdateAiPromptRequest request, ClaimsPrincipal principal,
            IAiPromptService service, CancellationToken ct) =>
            Answer(await service.UpdateAsync(key, request.Text, AdminCallerRevalidation.RevalidatedUserId(principal), ct),
                Msg492Saved, "Đã lưu system prompt. Dự thảo tạo từ giờ dùng prompt mới."));

        group.MapDelete("/{key}", async (string key, ClaimsPrincipal principal, IAiPromptService service,
            CancellationToken ct) =>
            Answer(await service.ResetAsync(key, AdminCallerRevalidation.RevalidatedUserId(principal), ct),
                Msg495Reset, "Đã khôi phục prompt mặc định."));
    }

    private static IResult Answer(AiPromptResult result, string code, string message) => result.Failure switch
    {
        AiPromptFailure.None => Results.Ok(new { code, message, prompt = result.Prompt }),
        AiPromptFailure.NotFound => Results.NotFound(),
        AiPromptFailure.Invalid => Results.Json(new
        {
            code = Msg493Invalid,
            message = "System prompt không hợp lệ.",
            errors = new Dictionary<string, string> { ["text"] = result.Problem! },
        }, statusCode: StatusCodes.Status400BadRequest),
        _ => Results.Json(new { code = Msg494SaveFailed, message = "Không lưu được system prompt. Vui lòng thử lại." },
            statusCode: StatusCodes.Status500InternalServerError),
    };
}
