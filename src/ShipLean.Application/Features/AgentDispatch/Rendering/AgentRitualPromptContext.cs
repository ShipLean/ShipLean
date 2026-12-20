using System.Globalization;
using System.Text;

namespace ShipLean.Application.Features.AgentDispatch.Rendering;

// A ritual session's promptContext: one element naming the project, the ritual and, for a scheduled run, the occurrence in UTC.
// Run now has no scheduled-for attribute. The prompt itself is the guidance, not part of this.
internal static class AgentRitualPromptContext
{
    public static string Render(AgentProjectInput project, AgentRitualInput ritual)
    {
        var xml = new StringBuilder();
        xml.Append("<ritual project=\"").Append(AgentXml.Escape(project.Key)).Append("\" name=\"").Append(AgentXml.Escape(ritual.Name)).Append('"');
        if (ritual.ScheduledFor is { } at)
        {
            xml.Append(" scheduled-for=\"").Append(at.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)).Append('"');
        }

        return xml.Append(" />").ToString();
    }
}
