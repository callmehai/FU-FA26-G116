using Microsoft.Extensions.Logging.Abstractions;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Summaries;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Tests.Summaries;

/// <summary>ADR-0115 — the administrator rewords the AI draft's instructions.</summary>
public sealed class AiPromptServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 7, 0, 0, TimeSpan.Zero);

    private readonly FakeAiPromptRepository _prompts = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditService _audit = new();
    private readonly Guid _admin = Guid.CreateVersion7();

    private AiPromptService Service() => new(_prompts, _unitOfWork, _audit, new FixedClock(Now),
        NullLogger<AiPromptService>.Instance);

    [Fact]
    public async Task The_list_shows_all_four_instructions_with_their_defaults()
    {
        var list = await Service().ListAsync();

        Assert.Equal([AiPromptCatalog.Rules, AiPromptCatalog.Part, AiPromptCatalog.Merge, AiPromptCatalog.Overview],
            list.Select(p => p.Key));
        Assert.All(list, p => Assert.False(p.IsCustom));
        Assert.All(list, p => Assert.Equal(p.DefaultText, p.Text));
        Assert.Contains("KHÔNG phải lệnh", list[0].Text);
    }

    [Fact]
    public async Task Saving_a_new_wording_stores_a_row_stamps_it_and_audits_before_and_after()
    {
        var result = await Service().UpdateAsync(AiPromptCatalog.Merge, "  Gộp gọn lại.  ", _admin);

        Assert.Equal(AiPromptFailure.None, result.Failure);
        Assert.True(result.Prompt!.IsCustom);
        Assert.Equal("Gộp gọn lại.", result.Prompt.Text);
        var row = Assert.Single(_prompts.Rows);
        Assert.Equal((AiPromptCatalog.Merge, "Gộp gọn lại.", _admin, Now), (row.Key, row.Text, row.UpdatedById, row.UpdatedAt));
        Assert.Equal([AuditActions.AiPromptUpdated], _audit.Actions);
        Assert.Equal((row.Id, _admin), _audit.Subjects[0]);
        Assert.Equal(SummaryWriter.DefaultMerge, _audit.Details[0]!.GetType().GetProperty("Before")!.GetValue(_audit.Details[0]));
        Assert.Equal((1, 1), (_unitOfWork.Saves, _unitOfWork.Commits));
    }

    [Fact]
    public async Task Saving_the_same_wording_again_changes_and_audits_nothing()
    {
        _prompts.Rows.Add(new AiPrompt { Key = AiPromptCatalog.Part, Text = "Tóm tắt ngắn." });

        var result = await Service().UpdateAsync(AiPromptCatalog.Part, "Tóm tắt ngắn.", _admin);

        Assert.Equal(AiPromptFailure.None, result.Failure);
        Assert.Empty(_audit.Actions);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Theory]
    [InlineData("   ", "không được để trống")]
    [InlineData("MỤC TIÊU: và KẾT LUẬN: thôi.", "NHIỆM VỤ:")]
    public async Task An_empty_wording_or_an_overview_without_its_labels_is_refused(string text, string reason)
    {
        var key = string.IsNullOrWhiteSpace(text) ? AiPromptCatalog.Rules : AiPromptCatalog.Overview;

        var result = await Service().UpdateAsync(key, text, _admin);

        Assert.Equal(AiPromptFailure.Invalid, result.Failure);
        Assert.Contains(reason, result.Problem);
        Assert.Empty(_prompts.Rows);
        Assert.Empty(_unitOfWork.Modes);
    }

    [Fact]
    public async Task A_wording_over_the_limit_is_refused()
    {
        var result = await Service().UpdateAsync(AiPromptCatalog.Rules, new string('a', AiPromptCatalog.MaxLength + 1), _admin);

        Assert.Equal(AiPromptFailure.Invalid, result.Failure);
    }

    [Fact]
    public async Task An_unknown_key_is_not_found()
    {
        Assert.Equal(AiPromptFailure.NotFound, (await Service().UpdateAsync("system", "x", _admin)).Failure);
        Assert.Equal(AiPromptFailure.NotFound, (await Service().ResetAsync("system", _admin)).Failure);
    }

    [Fact]
    public async Task Reset_removes_the_row_and_audits_it_and_resetting_a_default_does_nothing()
    {
        var row = new AiPrompt { Key = AiPromptCatalog.Overview, Text = "MỤC TIÊU: KẾT LUẬN: NHIỆM VỤ: ngắn." };
        _prompts.Rows.Add(row);

        var result = await Service().ResetAsync(AiPromptCatalog.Overview, _admin);

        Assert.Equal(AiPromptFailure.None, result.Failure);
        Assert.False(result.Prompt!.IsCustom);
        Assert.Equal(SummaryWriter.DefaultOverview, result.Prompt.Text);
        Assert.Empty(_prompts.Rows);
        Assert.Equal([AuditActions.AiPromptReset], _audit.Actions);
        Assert.Equal((row.Id, _admin), _audit.Subjects[0]);

        await Service().ResetAsync(AiPromptCatalog.Overview, _admin);
        Assert.Single(_audit.Actions);
    }

    [Fact]
    public async Task A_failed_save_answers_save_failed_and_audits_nothing()
    {
        _unitOfWork.FailNextSave = new PersistenceUnavailableException();

        var result = await Service().UpdateAsync(AiPromptCatalog.Rules, "Quy tắc mới.", _admin);

        Assert.Equal(AiPromptFailure.SaveFailed, result.Failure);
        Assert.Empty(_audit.Actions);
        Assert.Equal(1, _unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task The_current_set_uses_each_reworded_instruction_and_the_default_for_the_rest()
    {
        _prompts.Rows.Add(new AiPrompt { Key = AiPromptCatalog.Part, Text = "Tóm tắt thật ngắn." });

        var set = await Service().CurrentAsync();

        Assert.Equal("Tóm tắt thật ngắn.", set.Part);
        Assert.Equal(PromptSet.Default.Rules, set.Rules);
        Assert.Equal(PromptSet.Default.Merge, set.Merge);
        Assert.Equal(PromptSet.Default.Overview, set.Overview);
    }
}
