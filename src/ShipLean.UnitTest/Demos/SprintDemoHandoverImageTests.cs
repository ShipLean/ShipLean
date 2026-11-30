using System.Text.RegularExpressions;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Demos;

// C3 and D4: the handover prompt offers the demo image first when Docker is there and keeps today's install as the fallback. The session
// channel (agent-relay) does not change. The parts are read from the source tree; the rendered tests run the real renderer.
[TestFixture]
public partial class SprintDemoHandoverImageTests
{
    private const string WithoutDocker = "**Without Docker";

    private static readonly string PromptDirectory = Path.Combine(RepoPaths.Root, "src", "ShipLean.Application", "Features", "Demos", "Prompt");

    private static readonly string Template = new BuiltInPrompts().Text(PromptKey.SprintDemo);

    private static string Part(string name, string channel = "handover") => File.ReadAllText(Path.Combine(PromptDirectory, $"sprint-demo-{name}-{channel}.md"));

    // The text of a part up to the install branch; a part with no install branch is all container branch.
    private static string ContainerBranch(string name)
    {
        var text = Part(name);
        var at = text.IndexOf(WithoutDocker, StringComparison.Ordinal);
        return at < 0 ? text : text[..at];
    }

    private static string Render(DemoPromptChannel channel)
    {
        var expires = DateTimeOffset.UnixEpoch;
        var data = new SprintDemoData(
            new SprintDemoSprint("Sprint 24", "Coupons v2", new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 2), true),
            new SprintDemoProject("KEY", "Shop", "https://example.com/shop", "main", "Run the app with make dev."),
            [], [], new SprintDemoRetroData([], [], [], []), [], false);
        var brand = new DemoBrand(true, "<svg id=\"default-logo\"/>", null, null, null, true, ":root { --color-bg: #e8eef7; }", null);
        return new SprintDemoPrompt().Render(data, new DemoUploadTarget("https://sl.example/api/uploads/demo?token=T", expires, 200L * 1024 * 1024, "BAU-7", "Sprint 24"), brand, channel, Template);
    }

    [Test]
    public void HandoverPrompt_ShouldNameTheImageByDigest()
    {
        DemoImage.Reference.ShouldMatch(@"^ghcr\.io/shiplean/shiplean-demo@sha256:[0-9a-f]{64}$");
        var text = Render(DemoPromptChannel.Handover);

        text.ShouldContain("docker pull " + DemoImage.Reference);
        text.ShouldNotContain("{{");
    }

    [Test]
    public void HandoverPrompt_WhenNoDocker_ShouldKeepTheInstallPath()
    {
        var text = Render(DemoPromptChannel.Handover);

        text.ShouldContain("Install what is missing under `~/.local/demo-tools`:");
        text.ShouldContain("venv/bin/playwright install chromium");
        text.ShouldContain("FF=$(venv/bin/python -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())')");
        text.ShouldContain("If the command fails or Docker isn't there, install the tools as below");
    }

    [Test]
    public void HandoverPrompt_ShouldRemoveTheContainerOnEveryExit()
    {
        var text = Render(DemoPromptChannel.Handover);

        text.ShouldContain("docker rm -f demo-BAU-7");
        text.ShouldContain("**Remove the container at the end, also when anything fails.**");
        text.ShouldContain("before you stop on an error");
    }

    [TestCase("tools")]
    [TestCase("models")]
    [TestCase("ffmpeg")]
    [TestCase("level")]
    public void HandoverPrompt_ContainerBranch_ShouldNotNameHostToolPaths(string part)
    {
        var branch = ContainerBranch(part);

        branch.ShouldNotContain("$FF");
        branch.ShouldNotContain("~/.local/demo-tools");
        branch.ShouldNotContain("venv/bin");
        branch.ShouldNotContain("expanduser");
    }

    [Test]
    public void HandoverPrompt_ContainerBranch_ShouldRunEveryToolThroughTheContainer()
    {
        var text = Part("level") + Part("start") + ContainerBranch("tools");

        text.ShouldContain("docker exec demo-{{demo_item}} ffmpeg");
        text.ShouldContain("docker exec <container name from step 6>");
        text.ShouldContain("/opt/demo-tools");
        text.ShouldContain("--shm-size=1g");
        text.ShouldContain("--user \"$(id -u):$(id -g)\"");
        text.ShouldContain("$GITDIR:$GITDIR");
    }

    [Test]
    public void HandoverPrompt_ShouldRemoveAStaleContainerBeforeDockerRun()
    {
        var text = Part("tools");
        var remove = text.IndexOf("docker rm -f demo-{{demo_item}} 2>/dev/null || true", StringComparison.Ordinal);
        var run = text.IndexOf("docker run -d", StringComparison.Ordinal);

        remove.ShouldBeGreaterThan(-1);
        run.ShouldBeGreaterThan(remove);
        text.ShouldContain("If the pull, `docker run` or `demo-image-check` fails");
        text.ShouldContain("export DEMO_TOOLS=\"$HOME/.local/demo-tools\"");
        text.ShouldContain("docker exec -w \"$PWD\"");
        text.ShouldContain("`docker exec demo-{{demo_item}} curl ...`");
    }

    [Test]
    public void HandoverPrompt_ShouldWaitForPostgresBetweenDockerRunAndTheCheck()
    {
        var text = Part("tools");
        var run = text.IndexOf("docker run -d", StringComparison.Ordinal);
        var wait = text.IndexOf("pg_isready -q -h 127.0.0.1 -U postgres", StringComparison.Ordinal);
        var check = text.IndexOf("demo-image-check\n", StringComparison.Ordinal);

        run.ShouldBeGreaterThan(-1);
        wait.ShouldBeGreaterThan(run);
        check.ShouldBeGreaterThan(wait);
        text.ShouldContain("--shm-size=1g --memory 8g");
    }

    [Test]
    public void SessionPrompt_ShouldNotMentionDocker()
    {
        var text = Render(DemoPromptChannel.Session);
        var parts = string.Concat(new[] { "tools", "models", "ffmpeg", "level", "start", "intro", "return" }.Select(p => Part(p, "session")));

        text.ShouldNotContain("docker", Case.Insensitive);
        text.ShouldNotContain("sprint-demo-cache");
        parts.ShouldNotContain("docker", Case.Insensitive);
        DemoImageReference().IsMatch(text).ShouldBeFalse();
    }

    [GeneratedRegex(@"ghcr\.io/shiplean/shiplean-demo")]
    private static partial Regex DemoImageReference();
}
