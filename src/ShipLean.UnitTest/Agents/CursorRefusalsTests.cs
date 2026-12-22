using Shouldly;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.UnitTest.Agents;

// C2: how a Cursor refusal reads. The status decides Auth and Duplicate; a body that names a limit decides Capacity; the rest is Transient or Other.
[TestFixture]
public class CursorRefusalsTests
{
    [TestCase(401, """{"error":{"code":"unauthorized","message":"Invalid API key"}}""", CursorRefusalKind.Auth)]
    [TestCase(403, """{"error":{"code":"forbidden","message":"This key may not create agents"}}""", CursorRefusalKind.Auth)]
    [TestCase(409, """{"error":{"code":"conflict","message":"An agent with this id already exists"}}""", CursorRefusalKind.Duplicate)]
    [TestCase(429, """{"error":{"message":"Concurrent agent limit reached for this team"}}""", CursorRefusalKind.Capacity)]
    [TestCase(400, """{"error":{"message":"No worker is available in pool build-farm"}}""", CursorRefusalKind.Capacity)]
    [TestCase(402, """{"error":{"message":"Monthly usage quota exceeded"}}""", CursorRefusalKind.Capacity)]
    [TestCase(503, """{"error":{"message":"Cloud capacity is exhausted, try later"}}""", CursorRefusalKind.Capacity)]
    [TestCase(500, "Too many concurrent runs", CursorRefusalKind.Other)]
    [TestCase(503, """{"error":{"message":"No workers available in pool build-farm"}}""", CursorRefusalKind.Capacity)]
    [TestCase(502, "<html><body>Bad Gateway: concurrent connection limit reached</body></html>", CursorRefusalKind.Transient)]
    [TestCase(504, "Gateway timeout: worker quota limit", CursorRefusalKind.Transient)]
    [TestCase(502, "<html><body>Bad Gateway</body></html>", CursorRefusalKind.Transient)]
    [TestCase(503, """{"error":{"message":"Service temporarily unavailable"}}""", CursorRefusalKind.Transient)]
    [TestCase(null, "", CursorRefusalKind.Transient)]
    [TestCase(400, """{"error":{"message":"repository url is not valid"}}""", CursorRefusalKind.Other)]
    [TestCase(404, """{"error":{"message":"Agent not found"}}""", CursorRefusalKind.Other)]
    [TestCase(500, """{"error":{"message":"Internal error"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"error":{"message":"Invalid delimiter in field"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"error":{"message":"unlimited is not a valid plan"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"error":{"message":"Bad request, see https://docs.example.com/limits"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"limits":"x","error":{"message":"repository url is not valid"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"error":{"message":"Prompt exceeds the size limit"}}""", CursorRefusalKind.Other)]
    [TestCase(400, """{"error":{"message":"Prompt exceeds the length limit"}}""", CursorRefusalKind.Other)]
    [TestCase(413, """{"error":{"message":"Payload too large, concurrent uploads limit"}}""", CursorRefusalKind.Other)]
    [TestCase(429, "Slow down", CursorRefusalKind.Capacity)]
    [TestCase(429, "", CursorRefusalKind.Capacity)]
    public void Classify_WhenAnAnswerOrNone_ShouldGiveItsKind(int? status, string body, CursorRefusalKind expected)
    {
        new CursorRefusals().Classify(status, body).ShouldBe(expected);
    }

    // A 5xx other than 503 is never Capacity, even when the body names a worker.
    [Test]
    public void Classify_WhenA500NamesAWorker_ShouldBeOther()
    {
        new CursorRefusals().Classify(500, """{"error":{"message":"worker crashed"}}""").ShouldBe(CursorRefusalKind.Other);
    }
}
