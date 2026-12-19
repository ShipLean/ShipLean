using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Answers;

// TODO: reads the decisions, questions and answers from the Feature; the answers lane replaces this.
// One of each C1 shape for any design, long enough to show how the panel wraps.
public sealed class FakeDesignAnswerReads : IDesignAnswerReads
{
    public Task<IReadOnlyList<DesignAskDto>> AsksAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignAskDto> asks =
        [
            new("D4", DesignAskKind.Decision, 4, "Which of the three setup layouts should the first run show, given that people arrive from an invitation with their team already chosen?",
                [new("recommended", "A single card with the team preselected and a Change link"), new("alternative:1", "A stepped wizard with one question per screen, ending in a summary")], null),
            new("D5", DesignAskKind.Decision, 5, "Should the setup remember the last choice per person?", [new("recommended", "Yes"), new("alternative:1", "No")], "Yes"),
            new("Q2", DesignAskKind.Question, 2, "What should the empty state say when a project has no designs yet?", [], null),
        ];
        return Task.FromResult(asks);
    }

    public Task<IReadOnlyList<DesignAnswerDto>> AnswersAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignAnswerDto> answers =
        [
            new(new Guid("5b0a0001-0000-4000-8000-000000000001"), "D5", "recommended", "Yes", DesignAnswerRecord.Decision, "Joel Dickson", "2h ago", true),
            new(new Guid("5b0a0001-0000-4000-8000-000000000002"), "Q2", "Nothing yet: add a design by marking an HTML page on a Feature as one, then come back here to review it with your team.", "Own words", DesignAnswerRecord.Question, "Alexandra Featherstonehaugh-Smythe", "just now", false),
        ];
        return Task.FromResult(answers);
    }
}
