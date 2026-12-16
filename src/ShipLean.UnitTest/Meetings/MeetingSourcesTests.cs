using Microsoft.Extensions.Configuration;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Meetings;

namespace ShipLean.UnitTest.Meetings;

// The deep link to a ScribeWorks recording depends on the server address set for the instance (SHIPLEAN_SCRIBEWORKS_URL).
[TestFixture]
public class MeetingSourcesTests
{
    private const string RecordingId = "20923e06-930b-4d5a-a734-02f59c1672d0";

    [Test]
    public void ExternalUrl_WhenNoScribeWorksServerIsSet_ShouldBeNull()
    {
        MeetingSources.ExternalUrl(MeetingSource.ScribeWorks, RecordingId, scribeWorksUrl: null).ShouldBeNull();
    }

    [TestCase("https://scribeworks.example.com", "https://scribeworks.example.com/recordings/" + RecordingId)]
    [TestCase("https://scribeworks.example.com/", "https://scribeworks.example.com/recordings/" + RecordingId)]
    [TestCase("http://10.0.0.5:8080/sw", "http://10.0.0.5:8080/sw/recordings/" + RecordingId)]
    public void ExternalUrl_WhenAScribeWorksServerIsSet_ShouldOpenTheRecordingUnderIt(string server, string expected)
    {
        MeetingSources.ExternalUrl(MeetingSource.ScribeWorks, RecordingId, new Uri(server)).ShouldBe(expected);
    }

    [Test]
    public void ExternalUrl_WhenTheIdHasCharactersAPathCannotHold_ShouldEscapeThem()
    {
        MeetingSources.ExternalUrl(MeetingSource.ScribeWorks, "a/b?c", new Uri("https://scribeworks.example.com"))
            .ShouldBe("https://scribeworks.example.com/recordings/a%2Fb%3Fc");
    }

    [Test]
    public void ExternalUrl_WhenThePlaudMeetingHasAServerSetForScribeWorks_ShouldStillLinkToPlaud()
    {
        MeetingSources.ExternalUrl(MeetingSource.Plaud, "f_01a2c4", new Uri("https://scribeworks.example.com"))
            .ShouldBe("https://web.plaud.ai/file/01a2c4");
    }

    [Test]
    public void Read_WhenTheServerIsNotSet_ShouldBeNull()
    {
        ScribeWorksEnv.Read(Config([])).ShouldBeNull();
    }

    [TestCase("scribeworks.example.com")]
    [TestCase("ftp://scribeworks.example.com")]
    [TestCase("javascript:alert(1)")]
    public void Read_WhenTheServerIsNotAnHttpAddress_ShouldFailNamingTheSetting(string value)
    {
        var error = Should.Throw<InvalidOperationException>(() => ScribeWorksEnv.Read(Config(new() { [ScribeWorksEnv.UrlKey] = value })));

        error.Message.ShouldContain("SHIPLEAN_SCRIBEWORKS_URL");
    }

    private static IConfiguration Config(Dictionary<string, string?> values) => new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
