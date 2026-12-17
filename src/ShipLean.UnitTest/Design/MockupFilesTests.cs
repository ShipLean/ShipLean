using ShipLean.Contracts.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design;

[TestFixture]
public class MockupFilesTests
{
    [Test]
    public void MockupFiles_WhenGivenEachCase_ShouldMatch()
    {
        var cases = DesignCases.Read("mockup-file-cases.json").Select(c => (Name: (string)c!["name"]!, Type: (string)c["contentType"]!, Expected: (bool)c["canMark"]!)).ToList();

        cases.Count.ShouldBeGreaterThanOrEqualTo(9);
        cases.Select(c => (c.Name, Actual: MockupFiles.CanMark(c.Name, c.Type))).ShouldBe(cases.Select(c => (c.Name, c.Expected)));
    }
}
