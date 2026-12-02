namespace Bit.Fabric.Server.Api.Features.Evaluation.Models;

/// <summary>
/// What is kept of one AI evaluation of bit Fabric, or of one question asked about it (bitfabric-internal/specs/home-page.md,
/// "The AI evaluation"): the concerns it was about, in words that name nothing of the visitor or their business, where it
/// was asked, when, and in which language. Nothing of the answer is kept, nor the conversation or the question itself.
/// </summary>
public partial class EvaluationConcern
{
    public Guid Id { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    public EvaluationSource Source { get; set; }

    /// <summary>The concerns, a short anonymous line each, such as "who owns the code once the team stops paying".</summary>
    [Required, MaxLength(EvaluationRecorder.MaxConcernsLength)]
    public string? Concerns { get; set; }

    /// <summary>The language it was asked in, like <c>en</c> or <c>fa</c>.</summary>
    [MaxLength(16)]
    public string? Culture { get; set; }
}

/// <summary>Where an evaluation was held, or a question asked.</summary>
public enum EvaluationSource
{
    /// <summary>The chat panel, opened from the home page's fact-check band.</summary>
    Chat,

    /// <summary>A customer's own AI, through /public-mcp's EvaluateBitFabric.</summary>
    Evaluate,

    /// <summary>A customer's own AI, through /public-mcp's AskBitFabric.</summary>
    Ask
}

public partial class EvaluationConcernConfiguration : IEntityTypeConfiguration<EvaluationConcern>
{
    public void Configure(EntityTypeBuilder<EvaluationConcern> builder)
    {
        // Read newest first, by where they were asked.
        builder.HasIndex(concern => new { concern.Source, concern.CreatedOn });
    }
}
