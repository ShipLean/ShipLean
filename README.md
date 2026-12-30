<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="design/logo/shiplean-logo-on-dark.svg">
    <img src="design/logo/shiplean-logo-on-light.svg" alt="ShipLean" height="72">
  </picture>
</p>

<p align="center">
  <a href="https://shiplean.app">Website</a> ·
  <a href="https://docs.shiplean.app">Docs</a> ·
  <a href="https://docs.shiplean.app/start/quickstart/">Run your own server</a>
</p>

## What is this?

ShipLean is a planning tool for software teams where people and AI agents work from the same backlog, on a server you run yourself.

https://github.com/user-attachments/assets/41209c27-b20b-4f71-804e-56f557e57ca0

[Watch it on YouTube](https://youtu.be/fJT1YscI-hA)

It has the backlogs, boards and sprints you'd expect, and you can plan with a Kanban board, sprints or both. Agents such as Claude Code and Cursor connect over MCP, so they can read a work item, pick it up, report on it and log what they learned, with their name on every change. You approve each agent in the browser.

ShipLean can also:

- forecast which sprint each item will land in, from the team's recent velocity (in projects that estimate in points)
- split a Feature into tasks that several agents can build at the same time
- keep mock-ups, meeting notes and decisions on the work item they belong to
- turn retrospective points into action items, and show whether they helped
- bring a project over from Jira

ShipLean is open source under the [MIT licence](LICENSE), and anyone can run it on their own infrastructure. [docs/features.md](docs/features.md) has the full list of what it does, with pictures.

## Links

- [shiplean.app](https://shiplean.app) is the landing page.
- [docs.shiplean.app](https://docs.shiplean.app) is the user and admin guide.
- [Issues](https://github.com/ShipLean/ShipLean/issues) is the place for bugs and ideas.

To run your own server, follow the [quickstart](https://docs.shiplean.app/start/quickstart/). Every setting is listed in [docs/configuration.md](docs/configuration.md), and [docs/agents.md](docs/agents.md) covers connecting an agent.

## Run it locally

You need the .NET 10 SDK and Docker. This starts ShipLean with sample data, and a Postgres container for it:

```bash
dotnet run --project src/ShipLean.LocalHost
```

Open http://127.0.0.1:5113 and sign in as `joel@shiplean.local` with the password `joel-dev-password`.

To work on the web app, leave that running and start the dev server in another terminal. It needs Node.js 24 and pnpm, and reloads as you edit:

```bash
cd src
pnpm install
pnpm --dir ShipLean.Client run dev
```

Then open http://localhost:3000.

[docs/local-environment.md](docs/local-environment.md) covers keeping your changes between runs, debugging in an IDE and using your own Postgres. For the phone app, see [docs/mobile-release.md](docs/mobile-release.md).

## Work on it

Create a branch, make your change and open a pull request to `main`. Run the tests for the part you changed first:

```bash
dotnet test src/ShipLean.UnitTest                                              # server, no database needed
dotnet test src/ShipLean.WebApi.Tests --filter "FullyQualifiedName~Retros"     # server API, one area
pnpm --dir src/ShipLean.Client test                                            # web app; CI also runs lint, format:check and typecheck
pnpm --dir src/ShipLean.Mobile test                                            # phone app
```

[AGENTS.md](AGENTS.md) has the project layout and the coding rules, for people as well as coding agents. The [docs](docs/README.md) folder explains how each feature works, and [design](design/README.md) holds the design system and the older reference screens.

### Tests that need extra setup

The server API tests and the browser tests need a few things running:

| Tests | What to set up |
|---|---|
| Server API | Start Docker, and the tests start their own Postgres. To use one you already run, set `SHIPLEAN_TEST_DB` to its connection string |
| Live updates across several servers | Start Docker, or set `SHIPLEAN_TEST_REDIS` to the `host:port` of a Redis you run |
| The whole app in a browser | Build the web app first with `pnpm --dir src/ShipLean.Client run build`, then run one class from `src/ShipLean.AcceptanceTests` |

[docs/testing.md](docs/testing.md) explains how the tests are put together.

### Component tests and screenshots

`pnpm --dir src/ShipLean.Client run test-ct` runs the web app's Playwright component tests. Whole-page screenshots are only compared in CI, because your fonts differ from the ones in its container. If you change how a page looks, redraw its screenshots in that container:

```bash
src/ShipLean.Client/scripts/update-page-shots.sh backlogs   # one page; leave the name out for all of them
```
