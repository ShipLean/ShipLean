using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Answers;
using ShipLean.Contracts;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview;

// POST api/work-items/{id}/design/answers. Access first, then the gate, then the answer. This is the only place an answer is recorded: the panel's Confirm calls
// it, and a page cannot. The stored label for a D or Q ask is the ask's own option text, never what the page sent; own words are stored as the value itself.
// A ref that is a decision or question on the Feature answers it through Asks' contracts first (a refusal there stores nothing); any other ref is only recorded.
[RegisterPerRequest]
public sealed class DesignAnswerCommands(
    IProjectAccess access,
    IDesignReviewGate gate,
    IItemAsks itemAsks,
    IDecisionAnswers decisions,
    IQuestionWrites questions,
    IDesignReviewEvents events,
    IUsageEvents usageEvents,
    IUsageScope usageScope,
    ICurrentUser currentUser,
    NpgsqlDataSource dataSource,
    TimeProvider clock,
    IViewerZone viewerZone)
{
    private const string PageSql = "SELECT name, design FROM attachment WHERE id = @attachmentId AND work_item_id = @workItemId";
    private const string AuthorSql = "SELECT name FROM app_user WHERE id = @id";

    private const string InsertSql =
        """
        INSERT INTO design_answer (id, work_item_id, design_name, attachment_id, question, value, label, recorded_as, author_id, created_at)
        VALUES (@id, @workItemId, @designName, @attachmentId, @question, @value, @label, @recordedAs, @authorId, @createdAt)
        """;

    public async Task<DesignAnswerDto> ConfirmAsync(Guid workItemId, DesignAnswerRequest request, CancellationToken cancellationToken)
    {
        var started = clock.GetTimestamp();
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var (question, value) = Validate(request);
        await RequireDesignPageAsync(workItemId, request, cancellationToken);

        var onFeature = question is null ? null : await itemAsks.GetAsync(workItemId, cancellationToken);
        var ask = question is null || onFeature is null ? null : DesignAskCatalogue.Find(onFeature, question);
        var (recordedAs, label) = ask is null || onFeature is null
            ? (DesignAnswerRecord.None, Cut(request.Label, value))
            : await AnswerAskAsync(workItemId, onFeature, ask, value, cancellationToken);

        var now = clock.GetUtcNow();
        var id = Guid.NewGuid();
        string author;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                InsertSql,
                new { id, workItemId, designName = request.DesignName, attachmentId = request.AttachmentId, question, value, label, recordedAs = recordedAs.ToString().ToLowerInvariant(), authorId = currentUser.Id, createdAt = now },
                cancellationToken: cancellationToken));
            author = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(AuthorSql, new { id = currentUser.Id }, cancellationToken: cancellationToken)) ?? string.Empty;
        }

        await events.ChangedAsync(projectId, workItemId, request.DesignName, DesignReviewChange.Answers, cancellationToken: cancellationToken);
        TrackConfirmed(projectId, recordedAs, started, now);
        return new DesignAnswerDto(id, question, value, label, recordedAs, author, DisplayDate.Relative(now, now, viewerZone.Zone), false);
    }

    private static (string? Question, string Value) Validate(DesignAnswerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DesignName))
        {
            throw ApiException.Validation("Say which design the answer is for.", "designName");
        }

        var value = request.Value?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            throw ApiException.Validation("An answer is blank: choose an option or write your own.", "value");
        }

        if (value.Length > DesignReviewLimits.ChoiceValue)
        {
            throw ApiException.Validation($"An answer can be at most {DesignReviewLimits.ChoiceValue:N0} characters.", "value");
        }

        var question = string.IsNullOrWhiteSpace(request.Question) ? null : request.Question.Trim();
        if (question is not null && question.Length > DesignReviewLimits.ChoiceQuestion)
        {
            throw ApiException.Validation($"A question name can be at most {DesignReviewLimits.ChoiceQuestion} characters.", "question");
        }

        return (question, value);
    }

    // The label of an answer that names no ask: the page's own label, cut to the limit, else the value. Nothing else reads it as an option.
    private static string Cut(string? label, string value)
    {
        var text = string.IsNullOrWhiteSpace(label) ? value : label.Trim();
        return text.Length > DesignReviewLimits.ChoiceLabel ? text[..DesignReviewLimits.ChoiceLabel] : text;
    }

    private async Task RequireDesignPageAsync(Guid workItemId, DesignAnswerRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var page = await connection.QuerySingleOrDefaultAsync<PageRow>(new CommandDefinition(PageSql, new { attachmentId = request.AttachmentId, workItemId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such design on this Feature.");
        if (page.Name != request.DesignName)
        {
            throw ApiException.Validation("That version is of another design.", "attachmentId");
        }

        if (!page.Design)
        {
            throw ApiException.NotADesign("That file is not marked as a design to review.");
        }
    }

    private async Task<(DesignAnswerRecord RecordedAs, string Label)> AnswerAskAsync(Guid workItemId, ItemAsksDto onFeature, DesignAskDto ask, string value, CancellationToken cancellationToken)
    {
        var option = ask.Options.FirstOrDefault(o => o.Value == value);
        if (ask.Kind == DesignAskKind.Question)
        {
            if (ask.Options.Count > 0 && option is null)
            {
                throw ApiException.Validation($"That is not one of the options of {ask.Ref}.", "value");
            }

            await questions.AnswerAsync(workItemId, ask.Number, value, cancellationToken);
            return (DesignAnswerRecord.Question, option?.Label ?? value);
        }

        if (option is null && value.StartsWith(DesignAskCatalogue.AlternativePrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw ApiException.Validation($"{ask.Ref} has no such alternative.", "value");
        }

        await decisions.AnswerAsync(workItemId, DecisionAnswerOf(onFeature, ask, value, option), cancellationToken);
        return (DesignAnswerRecord.Decision, option?.Label ?? value);
    }

    // A decision with `recommended` confirms when it is open and changes to recommended otherwise; `alternative:<n>` changes to that alternative; anything else is the person's own words (D9).
    private static DecisionAnswer DecisionAnswerOf(ItemAsksDto onFeature, DesignAskDto ask, string value, DesignAskOptionDto? option)
    {
        if (option is null)
        {
            return new DecisionAnswer(ask.Number, DecisionAnswerAction.Change, AnswerKind.Own, null, value, null);
        }

        if (option.Value.StartsWith(DesignAskCatalogue.AlternativePrefix, StringComparison.Ordinal))
        {
            var index = int.Parse(option.Value[DesignAskCatalogue.AlternativePrefix.Length..], System.Globalization.CultureInfo.InvariantCulture) - 1;
            return new DecisionAnswer(ask.Number, DecisionAnswerAction.Change, AnswerKind.Alternative, index, null, null);
        }

        var open = onFeature.Decisions.Any(d => d.Number == ask.Number && d.State == DecisionState.Open);
        return open
            ? new DecisionAnswer(ask.Number, DecisionAnswerAction.Confirm, null, null, null, null)
            : new DecisionAnswer(ask.Number, DecisionAnswerAction.Change, AnswerKind.Recommended, null, null, null);
    }

    private void TrackConfirmed(Guid projectId, DesignAnswerRecord recordedAs, long started, DateTimeOffset now)
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal) { [UsageProps.Recorded] = recordedAs.ToString().ToLowerInvariant() };
        if (usageScope.Viewport is { } viewport)
        {
            properties[UsageProps.Viewport] = viewport;
        }

        usageEvents.Track(new UsageEvent(
            UsageEventNames.DesignReviewAnswerConfirmed, UsageSurface.Web, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null,
            (long)clock.GetElapsedTime(started).TotalMilliseconds, "api:DesignAnswers.Confirm", now, properties));
    }

    private sealed record PageRow(string Name, bool Design);
}
