using Microsoft.Extensions.Logging;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// One instruction the AI draft gives the model that an administrator may reword (ADR-0115). <paramref name="Labels"/>
/// are words the code reads the answer by: a wording without one of them would break the draft, so it is refused.
/// </summary>
public sealed record AiPromptDefinition(string Key, string Title, string Description, string Default,
    IReadOnlyList<string> Labels);

/// <summary>The four instructions, in the order a draft uses them.</summary>
public static class AiPromptCatalog
{
    public const string Rules = "rules";
    public const string Part = "part";
    public const string Merge = "merge";
    public const string Overview = "overview";

    /// <summary>Longer than any wording needs; the rules ride on every call, in a model with an 8k context.</summary>
    public const int MaxLength = 8000;

    public static IReadOnlyList<AiPromptDefinition> All { get; } =
    [
        new(Rules, "Quy tắc chung",
            "Gửi kèm mọi lần gọi AI. Hệ thống tự thêm từ điển tên riêng và nhãn người nói chưa biết tên vào sau.",
            SummaryWriter.DefaultRules.Trim(), []),
        new(Part, "Tóm tắt từng nội dung",
            "Quy tắc khi viết mục II cho từng nội dung chương trình, sau câu nêu người trình bày. Hệ thống tự thêm quy tắc viết thành một đoạn văn và giới hạn số ký tự.",
            SummaryWriter.DefaultPart, []),
        new(Merge, "Gộp các đoạn",
            "Quy tắc khi một nội dung dài phải tóm tắt thành nhiều đoạn rồi gộp lại. Hệ thống tự thêm giới hạn số ký tự.",
            SummaryWriter.DefaultMerge, []),
        new(Overview, "Mục tiêu, kết luận, nhiệm vụ",
            "Quy tắc khi viết mục I và III. Phải giữ ba nhãn MỤC TIÊU:, KẾT LUẬN:, NHIỆM VỤ: vì hệ thống cắt câu trả lời theo chúng. Hệ thống tự thêm giới hạn số ký tự.",
            SummaryWriter.DefaultOverview, ["MỤC TIÊU:", "KẾT LUẬN:", "NHIỆM VỤ:"]),
    ];

    public static AiPromptDefinition? Find(string key) => All.FirstOrDefault(p => p.Key == key);

    /// <summary>The instructions a draft uses now: each administrator's wording, the default for the rest.</summary>
    public static PromptSet Compose(IEnumerable<AiPrompt> rows)
    {
        var written = rows.Where(r => Find(r.Key) is not null).ToDictionary(r => r.Key, r => r.Text);
        string Text(string key) => written.TryGetValue(key, out var text) ? text : Find(key)!.Default;
        return new(Text(Rules), Text(Part), Text(Merge), Text(Overview));
    }

    /// <summary>What is wrong with a wording, or null when it can be saved.</summary>
    public static string? Problem(AiPromptDefinition prompt, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "Quy tắc không được để trống.";
        if (text.Length > MaxLength) return $"Quy tắc dài quá {MaxLength} ký tự.";
        var missing = prompt.Labels.Where(l => !text.Contains(l, StringComparison.Ordinal)).ToList();
        return missing.Count == 0 ? null : $"Thiếu nhãn {string.Join(" ", missing)} — hệ thống cắt câu trả lời của AI theo các nhãn này.";
    }
}

/// <summary>The instructions one draft is written with.</summary>
public sealed record PromptSet(string Rules, string Part, string Merge, string Overview)
{
    public static PromptSet Default { get; } = AiPromptCatalog.Compose([]);
}

/// <summary>One instruction as the administration screen shows it.</summary>
public sealed record AiPromptView(string Key, string Title, string Description, string Text, string DefaultText,
    bool IsCustom, DateTimeOffset? UpdatedAt, string? UpdatedBy);

public enum AiPromptFailure { None, NotFound, Invalid, SaveFailed }

public sealed record AiPromptResult(AiPromptFailure Failure, AiPromptView? Prompt = null, string? Problem = null);

/// <summary>The only way the service reaches <c>ai_prompts</c>.</summary>
public interface IAiPromptRepository
{
    /// <summary>Every reworded instruction, with who last saved it.</summary>
    Task<IReadOnlyList<AiPrompt>> ListAsync(CancellationToken ct = default);

    /// <summary>The row of one instruction, tracked for an update; null while it uses the default.</summary>
    Task<AiPrompt?> FindAsync(string key, CancellationToken ct = default);

    void Add(AiPrompt prompt);

    void Remove(AiPrompt prompt);
}

public interface IAiPromptService
{
    Task<IReadOnlyList<AiPromptView>> ListAsync(CancellationToken ct = default);

    Task<AiPromptResult> UpdateAsync(string key, string? text, Guid actorId, CancellationToken ct = default);

    /// <summary>Back to the code's wording: the row goes, so later improvements to the default reach it.</summary>
    Task<AiPromptResult> ResetAsync(string key, Guid actorId, CancellationToken ct = default);

    /// <summary>The instructions a draft started now is written with.</summary>
    Task<PromptSet> CurrentAsync(CancellationToken ct = default);
}

/// <summary>
/// ADR-0115 — the administrator reads and rewords what the AI draft is told. Behind <c>AdminUsers</c>, like the other
/// administration screens; every change and reset is in the audit log with the text before and after, since it changes
/// every draft written afterwards.
/// </summary>
public sealed class AiPromptService(IAiPromptRepository prompts, IUnitOfWork unitOfWork, IAuditService audit,
    TimeProvider clock, ILogger<AiPromptService> logger) : IAiPromptService
{
    public Task<IReadOnlyList<AiPromptView>> ListAsync(CancellationToken ct = default)
        => unitOfWork.ExecuteAsync<IReadOnlyList<AiPromptView>>(async token =>
        {
            var rows = (await prompts.ListAsync(token)).ToDictionary(r => r.Key);
            return [.. AiPromptCatalog.All.Select(p => View(p, rows.GetValueOrDefault(p.Key)))];
        }, TransactionMode.None, ct);

    public Task<PromptSet> CurrentAsync(CancellationToken ct = default)
        => unitOfWork.ExecuteAsync(async token => AiPromptCatalog.Compose(await prompts.ListAsync(token)),
            TransactionMode.None, ct);

    public async Task<AiPromptResult> UpdateAsync(string key, string? text, Guid actorId, CancellationToken ct = default)
    {
        if (AiPromptCatalog.Find(key) is not { } prompt) return new(AiPromptFailure.NotFound);
        if (AiPromptCatalog.Problem(prompt, text) is { } problem) return new(AiPromptFailure.Invalid, Problem: problem);
        var wording = text!.Trim();
        return await WriteAsync(prompt, actorId, ct, async (row, token) =>
        {
            var before = row?.Text ?? prompt.Default;
            if (before == wording) return (row, null);
            if (row is null)
            {
                row = new AiPrompt { Key = prompt.Key };
                prompts.Add(row);
            }
            row.Text = wording;
            row.UpdatedById = actorId;
            row.UpdatedAt = clock.GetUtcNow();
            return (row, new Change(AuditActions.AiPromptUpdated, before, wording));
        });
    }

    public async Task<AiPromptResult> ResetAsync(string key, Guid actorId, CancellationToken ct = default)
    {
        if (AiPromptCatalog.Find(key) is not { } prompt) return new(AiPromptFailure.NotFound);
        return await WriteAsync(prompt, actorId, ct, (row, _) =>
        {
            if (row is null) return Task.FromResult<(AiPrompt?, Change?)>((null, null));
            prompts.Remove(row);
            // The removed row is still the one the audit entry is about.
            return Task.FromResult<(AiPrompt?, Change?)>((row, new Change(AuditActions.AiPromptReset, row.Text, prompt.Default)));
        });
    }

    private sealed record Change(string Action, string Before, string After);

    /// <summary>Reads the row, applies the change, saves and audits it in one transaction.</summary>
    private async Task<AiPromptResult> WriteAsync(AiPromptDefinition prompt, Guid actorId, CancellationToken ct,
        Func<AiPrompt?, CancellationToken, Task<(AiPrompt? Row, Change? Change)>> change)
    {
        try
        {
            return await unitOfWork.ExecuteAsync(async token =>
            {
                var (row, done) = await change(await prompts.FindAsync(prompt.Key, token), token);
                if (done is null) return new AiPromptResult(AiPromptFailure.None, await ViewAsync(prompt, token));
                await unitOfWork.SaveChangesAsync(token);
                await audit.RecordAsync(done.Action, AuditActions.AiPromptObjectType, row?.Id, actorId,
                    new { prompt.Key, prompt.Title, done.Before, done.After }, token);
                return new AiPromptResult(AiPromptFailure.None, await ViewAsync(prompt, token));
            }, TransactionMode.ReadCommitted, ct);
        }
        catch (PersistenceException failure)
        {
            logger.LogError(failure, "Saving the AI instruction {Key} failed.", prompt.Key);
            return new(AiPromptFailure.SaveFailed);
        }
    }

    private async Task<AiPromptView> ViewAsync(AiPromptDefinition prompt, CancellationToken ct)
        => View(prompt, (await prompts.ListAsync(ct)).FirstOrDefault(r => r.Key == prompt.Key));

    private static AiPromptView View(AiPromptDefinition prompt, AiPrompt? row)
        => new(prompt.Key, prompt.Title, prompt.Description, row?.Text ?? prompt.Default, prompt.Default, row is not null,
            row?.UpdatedAt, row?.UpdatedBy?.FullName);
}
