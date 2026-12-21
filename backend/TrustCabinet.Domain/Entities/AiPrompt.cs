using TrustCabinet.Domain.Entities.Common;

namespace TrustCabinet.Domain.Entities;

/// <summary>
/// An administrator's wording of one instruction the AI draft gives the model (ADR-0115), in place of the one in the
/// code. Only changed instructions have a row: an instruction without one uses the code's default, so a default that
/// improves in a later release reaches every instruction nobody has reworded. Resetting to the default deletes the row.
/// </summary>
public class AiPrompt : Entity
{
    /// <summary>Which instruction this rewords: one of <c>AiPromptCatalog</c>'s keys.</summary>
    public string Key { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    /// <summary>The administrator who last saved it; null once that account is gone.</summary>
    public Guid? UpdatedById { get; set; }
    public User? UpdatedBy { get; set; }
}
