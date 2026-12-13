<p align="center">
  <a href="https://shiplean.app">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="design/logo/shiplean-logo-on-dark.svg">
      <img alt="ShipLean" src="design/logo/shiplean-logo-on-light.svg" height="72">
    </picture>
  </a>
</p>

<p align="center">
  <a href="https://shiplean.app">Website</a> ·
  <a href="https://docs.shiplean.app">Docs</a> ·
  <a href="https://docs.shiplean.app/start/quickstart/">Run your own server</a>
</p>

<p align="center">
  <a href="https://github.com/ShipLean/ShipLean/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/ShipLean/ShipLean/actions/workflows/ci.yml/badge.svg"></a>
  <a href="https://github.com/ShipLean/ShipLean/actions/workflows/docker-publish.yml"><img alt="Docker image" src="https://github.com/ShipLean/ShipLean/actions/workflows/docker-publish.yml/badge.svg"></a>
  <a href="https://github.com/ShipLean/ShipLean/pkgs/container/shiplean"><img alt="ghcr.io/shiplean/shiplean" src="https://img.shields.io/badge/ghcr.io-shiplean%2Fshiplean-2563c9"></a>
</p>

## What is this?

ShipLean is a planning tool for software teams where people and AI agents work from the same backlog, on a server you run yourself.

<a href="https://youtu.be/fJT1YscI-hA"><img src="design/video/explainer.jpg" alt="Play the ShipLean video on YouTube, 3 minutes 30 seconds" width="100%"></a>

It has the backlogs, boards and sprints you'd expect. Agents such as Claude Code and Cursor connect over MCP, so they can read a work item, pick it up, report on it and log what they learned, with their name on every change. You approve each agent in the browser.

With ShipLean you can:

- rank a backlog, run a Kanban board, plan sprints, or mix them
- see which sprint each item is likely to land in, from the team's recent velocity
- split a Feature into tasks that several agents can build at the same time
- keep mock-ups, meeting notes and decisions on the work item they belong to
- turn retrospective points into action items, and see whether they helped
- bring a project over from Jira

[docs/features.md](docs/features.md) has the full list and the work item model. ShipLean is free and open source under the [MIT licence](LICENSE).

These are the reference designs. Every screen, in light and dark, is in the [design README](design/README.md#shiplean-design-system).

| Stories backlog | Stories board |
|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="design/screens/backlog.dark.png"><img alt="Stories backlog" src="design/screens/backlog.light.png"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="design/screens/board.dark.png"><img alt="Stories board" src="design/screens/board.light.png"></picture> |

| Sprint planning | Sprint taskboard |
|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="design/screens/planning.dark.png"><img alt="Planning" src="design/screens/planning.light.png"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="design/screens/taskboard.dark.png"><img alt="Taskboard" src="design/screens/taskboard.light.png"></picture> |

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

To try the Docker image you'd deploy, build it and start it with its own Postgres:

```bash
SHIPLEAN_ADMIN_EMAIL=you@example.com SHIPLEAN_ADMIN_PASSWORD='choose-one' \
  docker compose -f src/docker-compose.yml up --build
```

It runs at http://localhost:8080, and you sign in as that admin.

## Work on it

Create a branch, make your change and open a pull request to `main`. Run the tests for the part you changed first, from the repository root:

```bash
dotnet build src/ShipLean.slnx -c Release                                     # warnings are errors
dotnet test src/ShipLean.UnitTest                                             # pure helpers and architecture guard rails
dotnet test src/ShipLean.WebApi.Tests                                         # API tests: the real app over a fresh Postgres
dotnet test src/ShipLean.AcceptanceTests                                      # Playwright against the real app and built SPA
cd src/ShipLean.Client && pnpm run format:check && pnpm run lint && pnpm run typecheck && pnpm test
cd src/ShipLean.Client && pnpm run test-ct                                    # Playwright component tests
```

API and acceptance tests start a `postgres:18` Testcontainers container unless `SHIPLEAN_TEST_DB` points at a server. Each test class clones a template database and runs its own Kestrel host, so classes run in parallel and never share state. The model is written up in [`docs/testing.md`](docs/testing.md).

[AGENTS.md](AGENTS.md) has the project layout and the house rules, for people as well as coding agents. [docs/architecture.md](docs/architecture.md) says how the app is put together, the [docs index](docs/README.md) lists the rest, and [design](design/README.md) holds the design system and every reference screen.
