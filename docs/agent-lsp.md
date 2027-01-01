# C# language server for coding agents

Roslyn tells an agent about the errors in a `.cs` file without a build: compiler errors and analyzer errors (banned API,
SonarAnalyzer, Agoda.Analyzers), the ones that would fail `dotnet build`. Claude Code gets them from a plugin, Cursor
from a hook. Neither replaces the build: run `dotnet build src/ShipLean.slnx -c Release` before handing work back.

## Claude Code

### Set up once per machine

```bash
claude plugin marketplace add lahma/claude-roslyn-lsp
claude plugin install roslyn-adapter@claude-roslyn-lsp
claude plugin disable --scope user roslyn-adapter@claude-roslyn-lsp   # this repo's .claude/settings.json turns it on here
dnx claude-roslyn-lsp@1.4.0 --yes doctor --fix                         # downloads it now; otherwise the first session can fail to connect
```

It needs the .NET 10 SDK on `PATH`. Restart Claude Code afterwards. The `csharp-lsp` plugin is off in this repo
because its server, `csharp-ls`, does not report analyzer rules.

### Start the session inside the repo

The server opens the solution of the folder Claude Code was started in, and keeps it for the whole session. `cd` and
`--add-dir` do not move it. With several worktrees, start one session in each: a session's server refuses files in
another worktree.

### Getting the errors

- **You edited with Edit or Write in the main session:** errors come back by themselves. The first ones take about 30
  seconds, while the solution loads.
- **You are a subagent, or you wrote the file with a shell command:** nothing comes back by itself. Call
  `getDiagnostics` with the file's `path`, `scope: "file"` and `includeAnalyzers: true`. The tool may be deferred: find
  it with ToolSearch, `roslyn getDiagnostics`.
- **`status: "loading"`:** wait 15 seconds and call again.
- **A file you have just created:** an empty answer may only mean the server has not noticed the file yet. Wait 10 seconds
  and call again. If it is still empty, build that project once.

### Your session was started somewhere else

You cannot point the running server at this repo. Check each file you edit with the script instead, which works from any
folder and any worktree:

```bash
bash <repo>/scripts/agent-lsp.sh --check    # if it says something is missing, run it without --check
printf '{"cwd":"%s","tool_input":{"file_path":"%s"}}' <repo> <repo>/src/<file>.cs |
  python3 <repo>/scripts/agent-lsp-diag.py
```

Use absolute paths. The first run only starts the server and prints nothing, so run it again after about 30 seconds.
No output can mean "no new errors" or "still loading"; the last line of
`~/.cache/shiplean-agent-lsp/diag.log` says which.

If you can choose how the session starts, start it inside the repo.

### If it does not work

- **`dnx` fails with "Failed to read NuGet.Config due to unauthorized access":** your `~/.nuget` belongs to another
  user. Set `DOTNET_CLI_HOME` to a folder you own, under `env` in `~/.claude/settings.json`.
- **Anything else:** run `dnx claude-roslyn-lsp@1.4.0 --yes doctor` inside the repo. It names the solution it would open.
- **Leave `CLAUDE_ROSLYN_LSP_SHARE=off` set.** With sharing on, the language server lost the solution when the plugin's
  other server restarted, and then reported every file as clean.

## Cursor

After a Cursor agent writes a `.cs` file, a hook asks Roslyn for the errors in that file and hands them to the agent.
Set it up once per machine, with the .NET 10 SDK installed:

```bash
bash scripts/agent-lsp.sh
```

That puts `claude-roslyn-lsp` 1.3.0 (from nuget.org only) in `~/.dotnet/tools` and downloads the Roslyn server. It never
uses `sudo` and writes nothing inside the clone. It works on macOS, Linux and WSL, not native Windows.

### What happens

`.cursor/hooks.json` runs `scripts/agent-lsp-diag.py` after each file write (`postToolUse`, matcher `Write`). It reports
the errors in the edited `.cs` file. Until the tool is installed, it tells the agent so once per session.

The report has at most 20 lines. It appears only when there is a new error, meaning one this session had not yet seen in
that file. Older errors in the same file are then listed too, tagged `[pre-existing]`.

The diagnostics hook starts a Roslyn host that stays up for later edits. It exits after 60 minutes without use, and
after 8 hours in any case.

### When it says nothing

Silence does not prove the file is clean. Run `dotnet build src/ShipLean.slnx -c Release` before handing work back.

- **Roslyn is still loading.** The first edits can come back empty. In one test from a cold start on
  `ShipLean.WebApi.Tests`, the first two edits got nothing and the third and later ones were answered in 1 to 2 seconds.
- **The break is in another file.** Only the edited file is checked.
- **The file was written through the shell** (`sed`, a redirect), which does not fire a `Write` hook.
- **The tool is not installed** (the hook says so only once per session), or a new file in a slow project was not yet
  part of the project.

### Check and troubleshoot

```bash
bash scripts/agent-lsp.sh --check                                  # what is missing; exits non-zero if anything is
python3 scripts/agent-lsp-diag.py --self-test src/ShipLean.Core    # PASS: a compiler and an analyzer error were seen
```

Run these in your own terminal. A sandboxed agent shell may not be able to reach Roslyn.

`~/.cache/shiplean-agent-lsp/diag.log` (override the folder with `AGENT_LSP_CACHE_DIR`) has one JSON line per hook run,
with error counts, or `skipped` and why (`host-starting`, `host-loading`, `timeout`, `no-solution`, `no-roslyn`,
`bad-payload`, `error-…`). No paths, ids or source text.
