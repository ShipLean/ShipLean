using System.Net;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Findings.View;

// The numbers of GET /api/projects/{projectId}/findings (K6), from rows written straight into the tables.
[TestFixture]
public class FindingsViewNumbersTests : FindingsViewFixture
{
    private const string Prod = "notes.example.com";
    private const string Slides = "slides.example.org";
    private const string Decks = "decks.example.com";

    [Test]
    public async Task FindingsView_WhenBothPeriodsHaveUses_ShouldAnswerTheSampleOfTheContract()
    {
        await using var project = await ArrangeAsync("SlideWorks");
        var rows = project.Rows;
        // Older than a week, so that only decks.example.com is new.
        await rows.AddInstallationAsync(Prod, DaysAgo(100));
        await rows.AddInstallationAsync(Slides, DaysAgo(100));
        await rows.AddInstallationAsync(Decks, DaysAgo(6));
        var now = DaysAgo(1);
        var before = DaysAgo(40);

        // 84 active people: 1 to 47 made a deck, 45 to 84 edited notes, and the others are among those.
        await rows.AddAsync("check_layout", now, 391, "mcp", Prod, people: 19, agent: "Claude Code");
        await rows.AddAsync("check_layout", now, 21, "mcp", Prod, people: 19, agent: "Codex CLI");
        await rows.AddAsync("notes.edited", now, 210, "web", Prod, people: 40, firstPerson: 45);
        await rows.AddAsync("deck.created", now, 140, "web", Prod, people: 47);
        await rows.AddAsync("create_deck", now, 96, "mcp", Slides, people: 14, agent: "Codex CLI");
        await rows.AddAsync("deck.exported", now, 88, "web", Slides, people: 31);
        // One person for each call, so the 9 people of set_notes are the same 9 across its three agents.
        await rows.AddAsync("set_notes", now, 15, "mcp", Prod, people: 9, agent: "Codex CLI");
        await rows.AddAsync("set_notes", now, 40, "mcp", Prod, people: 9, agent: "Cursor");
        await rows.AddAsync("set_notes", now, 6, "mcp", Prod, people: 9, agent: "Unknown");
        await rows.AddAsync("poll.opened", now, 34, "web", Prod, people: 11);
        await rows.AddAsync("open_poll", now, 6, "mcp", Decks, people: 3, agent: "Unknown");

        // The 28 days before, by people and agents that the last 28 days don't count.
        foreach (var (name, source, uses) in new[]
        {
            ("check_layout", "mcp", 301), ("notes.edited", "web", 205), ("deck.created", "web", 112), ("create_deck", "mcp", 78),
            ("deck.exported", "web", 97), ("set_notes", "mcp", 60), ("poll.opened", "web", 14), ("open_poll", "mcp", 5),
        })
        {
            await rows.AddAsync(name, before, uses, source, Prod, people: 5, firstPerson: 900, agent: source == "mcp" ? "Cursor" : null);
        }

        var answer = JsonNode.Parse(await Client.GetStringAsync(Url(project)));

        var sample = JsonNode.Parse(await File.ReadAllTextAsync(
            Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", "view.json")));
        JsonNode.DeepEquals(answer, sample).ShouldBeTrue(answer?.ToJsonString());
    }

    [Test]
    public async Task FindingsView_WhenNothingHasArrived_ShouldBeEmpty()
    {
        await using var project = await ArrangeAsync("Notes App");

        var view = await ViewAsync(project);

        view.Empty.ShouldBeTrue();
        view.AppName.ShouldBe("Notes App");
        view.Installations.ShouldBeEmpty();
        view.InstallationsLabel.ShouldBe("no installations");
        view.Names.ShouldBeEmpty();
        view.NamesNote.ShouldBeNull();
        view.ActivePeopleLabel.ShouldBeNull();
        view.Agents.ShouldBeNull();
    }

    [Test]
    public async Task FindingsView_WhenEverythingIsOlderThan56Days_ShouldHaveNoNamesAndNotBeEmpty()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("create_note", DaysAgo(57), 3, "mcp", people: 2, agent: "Cursor");

        var view = await ViewAsync(project);

        view.Empty.ShouldBeFalse();
        view.Names.ShouldBeEmpty();
        view.Installations.ShouldBeEmpty();
        view.InstallationsLabel.ShouldBe("no installations");
        view.ActivePeopleLabel.ShouldBeNull();
        view.Agents.ShouldBeNull();
    }

    [Test]
    public async Task FindingsView_WhenAnInstallationIsChosen_ShouldCountOnlyThatOne()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddInstallationAsync("one.example.com", DaysAgo(100));
        await project.Rows.AddInstallationAsync("quiet.example.com", DaysAgo(100));
        await project.Rows.AddAsync("create_note", DaysAgo(1), 2, "mcp", "one.example.com", people: 2, agent: "Cursor");
        await project.Rows.AddAsync("create_note", DaysAgo(40), 4, "mcp", "one.example.com");
        await project.Rows.AddAsync("create_note", DaysAgo(1), 5, "mcp", "two.example.com:8443", people: 3, firstPerson: 10, agent: "Claude Code");
        await project.Rows.AddAsync("note.shared", DaysAgo(1), 7, installation: "two.example.com:8443");

        var all = await ViewAsync(project);
        var one = await ViewAsync(project, "one.example.com");
        var quiet = await ViewAsync(project, "quiet.example.com");

        all.Installations.Select(installation => installation.Name).ShouldBe(["two.example.com:8443", "one.example.com"]);
        all.Names.Select(name => (name.Name, name.UsesLabel)).ShouldBe([("create_note", "7"), ("note.shared", "7")]);
        all.Installation.ShouldBeNull();
        one.Installation.ShouldBe("one.example.com");
        one.InstallationsLabel.ShouldBe("one.example.com");
        one.ActivePeopleLabel.ShouldBe("2 active people");
        one.Installations.Select(installation => installation.Name).ShouldBe(["two.example.com:8443", "one.example.com"]);
        one.Names.Select(name => (name.Name, name.UsesLabel, name.UsesBeforeLabel)).ShouldBe([("create_note", "2", "4")]);
        one.Agents.ShouldNotBeNull().Rows.Select(agent => (agent.Name, agent.Label)).ShouldBe([("Cursor", "2 (100%)")]);
        quiet.Installations.Select(installation => installation.Name).ShouldBe(["two.example.com:8443", "one.example.com", "quiet.example.com"]);
        quiet.Names.ShouldBeEmpty();
        quiet.Agents.ShouldBeNull();
        quiet.Empty.ShouldBeFalse();
    }

    [TestCase("other.example.com")]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase("known.example.com\0")]
    public async Task FindingsView_WhenTheInstallationIsUnknown_ShouldRefuseOnInstallation(string installation)
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("create_note", DaysAgo(1), installation: "known.example.com");
        await using var other = await ArrangeAsync();
        await other.Rows.AddAsync("create_note", DaysAgo(1), installation: "other.example.com");

        using var response = await Api.GetAsync(Url(project, installation));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("installation");
    }

    [Test]
    public async Task FindingsView_WhenANameIsNew_ShouldSayNew()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("note.shared", DaysAgo(1), 3);

        var view = await ViewAsync(project);

        view.Names.Select(name => (name.UsesLabel, name.UsesBeforeLabel, name.ChangeLabel)).ShouldBe([("3", "0", "New")]);
    }

    [Test]
    public async Task FindingsView_WhenANameIsGone_ShouldSayMinus100Percent()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("note.shared", DaysAgo(30), 3, people: 2);

        var view = await ViewAsync(project);

        view.Names.Select(name => (name.UsesLabel, name.UsesBeforeLabel, name.ChangeLabel, name.PeopleLabel, name.PeopleLongLabel))
            .ShouldBe([("0", "3", "−100%", "–", null)]);
        view.Installations.Count.ShouldBe(1);
    }

    [Test]
    public async Task FindingsView_WhenNoEventHasAPerson_ShouldLeaveOutPeople()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("note.shared", DaysAgo(1), 3);
        await project.Rows.AddAsync("note.shared", DaysAgo(30), 3, people: 2);

        var view = await ViewAsync(project);

        view.ActivePeopleLabel.ShouldBeNull();
        view.Names.Select(name => (name.PeopleLabel, name.PeopleLongLabel)).ShouldBe([("–", null)]);
    }

    [Test]
    public async Task FindingsView_WhenThereAreMoreThan200Names_ShouldSayHowMany()
    {
        await using var project = await ArrangeAsync();
        for (var i = 0; i < 201; i++)
        {
            await project.Rows.AddAsync($"name.{i:000}", DaysAgo(1), i == 200 ? 2 : 1);
        }

        var view = await ViewAsync(project);

        view.NamesNote.ShouldBe("200 of 201 names");
        view.Names.Count.ShouldBe(200);
        view.Names[0].Name.ShouldBe("name.200");
        view.Names[1].Name.ShouldBe("name.000");
        view.Names[^1].Name.ShouldBe("name.198");
    }

    [Test]
    public async Task FindingsView_WhenThereAreMoreThan10Agents_ShouldListTheLargest10()
    {
        await using var project = await ArrangeAsync();
        for (var i = 1; i <= 11; i++)
        {
            await project.Rows.AddAsync("create_note", DaysAgo(1), i, "mcp", agent: $"Agent {i:00}");
        }

        var view = await ViewAsync(project);

        var agents = view.Agents.ShouldNotBeNull();
        agents.TotalLabel.ShouldBe("66 tool calls in the same 28 days");
        agents.Rows.Select(agent => agent.Name).ShouldBe(Enumerable.Range(2, 10).Reverse().Select(i => $"Agent {i:00}"));
    }

    [Test]
    public async Task FindingsView_WhenAnotherProjectHasFindings_ShouldNotCountThem()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("create_note", DaysAgo(1), 2, "mcp", people: 1, agent: "Cursor");
        await using var other = await ArrangeAsync();
        await other.Rows.AddAsync("create_note", DaysAgo(1), 5, "mcp", people: 4, firstPerson: 50, agent: "Claude Code");
        await other.Rows.AddAsync("create_note", DaysAgo(30), 5, "mcp");
        await other.Rows.AddAsync("note.shared", DaysAgo(1), installation: "elsewhere.example.com");

        var view = await ViewAsync(project);

        view.Installations.Select(installation => installation.Name).ShouldBe(["app.example.com"]);
        view.ActivePeopleLabel.ShouldBe("1 active person");
        view.Names.Select(name => (name.Name, name.UsesLabel, name.UsesBeforeLabel)).ShouldBe([("create_note", "2", "0")]);
        view.Agents.ShouldNotBeNull().TotalLabel.ShouldBe("2 tool calls in the same 28 days");
    }
}
