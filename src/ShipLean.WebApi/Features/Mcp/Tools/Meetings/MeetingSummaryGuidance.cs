namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// How an agent should write a meeting summary, shared by add_meeting and update_meeting.
internal static class MeetingSummaryGuidance
{
    public const string Text = "It records what the meeting concluded, not the conversation: the transcript keeps the conversation. "
        + "There is no length limit; the number of topics and outcomes sets the length, not how long people talked. "
        + "In this order: a title line with the date; one to three sentences on what the meeting settled, so a reader who stops there knows the outcome; attendees; "
        + "Decisions, one line each written as a fact (\"Launch moves to 14 May\"), not as discussion; "
        + "Action items grouped by owner, each \"Owner: verb + what\", with a date only if one was given; "
        + "Open questions, including any action nobody took; "
        + "Notes, one bullet per topic starting with the topic in bold, saying where it landed and the reason only when it will matter later. Leave out empty sections. "
        + "To condense: record conclusions, not who said what in which order; say each point once, so nothing in Decisions or Action items is repeated in Notes; "
        + "drop the back-and-forth, examples and anecdotes unless the story is the point; keep names, numbers, system names and dates as said; "
        + "cut filler such as \"it was noted that\"; group the subtopics of a long meeting under a few themes. "
        + "Stay neutral: write feedback as the behaviour, its effect and what was asked, and leave out personal remarks about anyone.";
}
