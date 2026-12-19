using ShipLean.Contracts.Asks;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Answers;

// The decisions and questions of a Feature as a design's asks (DesignAskDto). Each ask's options are the only text a stored label may come from (C1).
public static class DesignAskCatalogue
{
    public const string Recommended = "recommended";
    public const string AlternativePrefix = "alternative:";

    // The ask a ref names on the Feature, or null when the Feature has no such open or settled one (a withdrawn ask is not offered).
    public static DesignAskDto? Find(ItemAsksDto asks, string reference)
    {
        if (reference.Length < 2 || !int.TryParse(reference.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        return reference[0] switch
        {
            'D' => asks.Decisions.Where(d => d.Number == number && d.State != DecisionState.Withdrawn).Select(Of).FirstOrDefault(),
            'Q' => asks.Questions.Where(q => q.Number == number && q.State != QuestionState.Withdrawn).Select(Of).FirstOrDefault(),
            _ => null,
        };
    }

    // The ask among a design's asks that a ref names, tolerating case and leading zeros ("d04" is D4); null when the design names none such.
    public static DesignAskDto? FindRef(IReadOnlyList<DesignAskDto> asks, string reference)
    {
        var text = reference.Trim();
        if (text.Length < 2 || !int.TryParse(text.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        var kind = char.ToUpperInvariant(text[0]) switch { 'D' => DesignAskKind.Decision, 'Q' => DesignAskKind.Question, _ => (DesignAskKind?)null };
        return kind is null ? null : asks.FirstOrDefault(a => a.Kind == kind && a.Number == number);
    }

    private static DesignAskDto Of(DecisionDto decision)
    {
        var options = new List<DesignAskOptionDto> { new(Recommended, decision.Recommended) };
        options.AddRange(decision.Alternatives.Select((text, index) => new DesignAskOptionDto($"{AlternativePrefix}{index + 1}", text)));
        var settled = decision.State is DecisionState.Confirmed or DecisionState.Changed ? decision.CurrentAnswer : null;
        return new DesignAskDto(decision.Label, DesignAskKind.Decision, decision.Number, decision.Question, options, settled);
    }

    private static DesignAskDto Of(QuestionDto question)
    {
        var options = question.Options.Select(text => new DesignAskOptionDto(text, text)).ToList();
        var settled = question.State == QuestionState.Answered ? question.Answer?.Body : null;
        return new DesignAskDto(question.Label, DesignAskKind.Question, question.Number, question.Text, options, settled);
    }
}
