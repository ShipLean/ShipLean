# C# errors for Cursor agents

After a Cursor agent writes a `.cs` file, a hook asks Roslyn for the errors in that file and hands them to the agent:
compiler errors and analyzer errors (banned API, SonarAnalyzer, Agoda.Analyzers), the ones that would fail
`dotnet build`. Claude Code gets the same from the `roslyn-adapter` plugin instead (see [`AGENTS.md`](../AGENTS.md)).

Set it up once per machine, with the .NET 10 SDK installed:

```bash
bash scripts/agent-lsp.sh
```

That puts `claude-roslyn-lsp` 1.3.0 (from nuget.org only) in `~/.dotnet/tools` and downloads the Roslyn server. It never
uses `sudo` and writes nothing inside the clone. It works on macOS, Linux and WSL, not native Windows.

## What happens

`.cursor/hooks.json` runs `scripts/agent-lsp-diag.py` after each file write (`postToolUse`, matcher `Write`). It reports
the errors in the edited `.cs` file. Until the tool is installed, it tells the agent so once per session.

The report has at most 20 lines. It appears only when there is a new error, meaning one this session had not yet seen in
that file. Older errors in the same file are then listed too, tagged `[pre-existing]`.

The diagnostics hook starts a Roslyn host that stays up for later edits. It exits after 60 minutes without use, and
after 8 hours in any case.

## When it says nothing

Silence does not prove the file is clean. Run `dotnet build src/ShipLean.slnx -c Release` before handing work back.

- **Roslyn is still loading.** The first edits can come back empty. In one test from a cold start on
  `ShipLean.WebApi.Tests`, the first two edits got nothing and the third and later ones were answered in 1 to 2 seconds.
- **The break is in another file.** Only the edited file is checked.
- **The file was written through the shell** (`sed`, a redirect), which does not fire a `Write` hook.
- **The tool is not installed** (the hook says so only once per session), or a new file in a slow project was not yet
  part of the project.

## Check and troubleshoot

```bash
bash scripts/agent-lsp.sh --check                                  # what is missing; exits non-zero if anything is
python3 scripts/agent-lsp-diag.py --self-test src/ShipLean.Core    # PASS: a compiler and an analyzer error were seen
```

Run these in your own terminal. A sandboxed agent shell may not be able to reach Roslyn.

`~/.cache/shiplean-agent-lsp/diag.log` (override the folder with `AGENT_LSP_CACHE_DIR`) has one JSON line per hook run,
with error counts, or `skipped` and why (`host-starting`, `host-loading`, `timeout`, `no-solution`, `no-roslyn`,
`bad-payload`, `error-…`). No paths, ids or source text.
