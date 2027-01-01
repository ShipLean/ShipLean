using ShipLean.Application.Features.Findings.Intake;

namespace ShipLean.UnitTest.Findings.Intake;

public class FindingsInstallationTests
{
    [TestCase("notes.example.com", "notes.example.com")]
    [TestCase("Notes.Example.COM", "notes.example.com")]
    [TestCase("notes.example.com:80", "notes.example.com")]
    [TestCase("notes.example.com:443", "notes.example.com")]
    [TestCase("notes.example.com:8080", "notes.example.com:8080")]
    [TestCase("localhost:5173", "localhost:5173")]
    [TestCase("192.0.2.7:81", "192.0.2.7:81")]
    [TestCase("[2001:DB8::1]", "[2001:db8::1]")]
    [TestCase("[2001:db8:0:0:0:0:0:1]:8080", "[2001:db8::1]:8080")]
    [TestCase("[::1]:443", "[::1]")]
    [TestCase("2001:db8::1", "[2001:db8::1]")]
    public void FromHost_WhenItIsAHost_ShouldGiveItsOneForm(string text, string installation)
    {
        FindingsInstallation.FromHost(text).ShouldBe(installation);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" notes.example.com")]
    [TestCase("notes.example.com/path")]
    [TestCase("me@notes.example.com")]
    [TestCase("notes.example.com:")]
    [TestCase("notes.example.com:0")]
    [TestCase("notes.example.com:65536")]
    [TestCase("notes.example.com:+80")]
    [TestCase(":80")]
    [TestCase("[::1")]
    [TestCase("[::1]x")]
    [TestCase("[notes.example.com]")]
    [TestCase("[fe80::1%eth0]")]
    [TestCase("a:b:c")]
    public void FromHost_WhenItIsNotAHost_ShouldGiveNone(string? text)
    {
        FindingsInstallation.FromHost(text).ShouldBeNull();
    }

    [TestCase("https://Notes.Example.com", "notes.example.com")]
    [TestCase("http://localhost:3000", "localhost:3000")]
    [TestCase("https://[::1]:8443", "[::1]:8443")]
    public void FromOrigin_WhenItHasAHost_ShouldGiveIt(string origin, string installation)
    {
        FindingsInstallation.FromOrigin(origin).ShouldBe(installation);
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("notes.example.com")]
    [TestCase("://notes.example.com")]
    [TestCase("https://")]
    [TestCase("https://notes.example.com/")]
    [TestCase("https://a.example.com, https://b.example.com")]
    public void FromOrigin_WhenItHasNone_ShouldGiveNone(string? origin)
    {
        FindingsInstallation.FromOrigin(origin).ShouldBeNull();
    }
}
