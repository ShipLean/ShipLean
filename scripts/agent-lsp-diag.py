#!/usr/bin/env python3
"""Build errors for a Cursor agent, right after it edits a C# file (docs/agent-lsp.md).

    python3 scripts/agent-lsp-diag.py --harness cursor              < postToolUse-payload.json
    python3 scripts/agent-lsp-diag.py --self-test src/ShipLean.Core

It asks a running `claude-roslyn-lsp` host (installed once with scripts/agent-lsp.sh; started by this script, detached,
when none is running) for the compiler and analyzer errors in the edited `.cs` files. Python 3 standard library only.

Cursor is the only harness handled: `--harness cursor` names it in the hook command and is otherwise ignored.

Contract in hook mode: always exit 0, print nothing unless there is a new error, finish within about 8 seconds,
never write inside the repo.
"""
import hashlib
import json
import os
import re
import selectors
import signal
import subprocess
import sys
import time

BUDGET_SECONDS = 7.5
STATUS_WAIT_SECONDS = 2.5
MAX_LINES = 20
SELF_TEST_SECONDS = 120
REWRITE_SECONDS = 15
# A file Roslyn has never seen is not in its workspace until the file watcher reports it and the project reloads, a few
# seconds after the write. Until then getDiagnostics answers "ok" with no diagnostics, which looks exactly like a clean
# file. So the first fire for a brand-new file keeps asking until it gets an answer or this many seconds have passed since
# the file was created; the budget above still applies.
NEW_FILE_SETTLE_SECONDS = 7.0
NEW_FILE_MIN_AGE_SECONDS = 0.5  # a query before the watcher has seen the file opens it for good and it never joins the project
NEW_FILE_POLL_SECONDS = 0.4
SELF_TEST_FILE = "__AgentLspSelfTest.cs"
STATE_DIR = "state"  # one record per session and file
STATE_MAX_AGE_SECONDS = 7 * 24 * 3600  # a per-session record not touched for this long is deleted
STATE_PRUNE_EVERY_SECONDS = 3600  # at most one directory scan per hour, however many fires
HOST_IDLE_SECONDS = 3600  # the held host exits after this long without a fire (env AGENT_LSP_HOST_IDLE_SECONDS)
HOST_MAX_SECONDS = 8 * 3600  # absolute cap: a held host never outlives this, busy or not
SKIP_DIRS = {"bin", "obj", ".git", "node_modules", ".vs", "artifacts", "TestResults"}
CLOSING_LINE = "Roslyn reports the errors above in the file you just edited. They fail the build: fix the new ones before moving on."


# --------------------------------------------------------------------------
# Locations
# --------------------------------------------------------------------------

def cache_dir():
    base = os.environ.get("AGENT_LSP_CACHE_DIR")
    if not base:
        base = os.path.join(os.path.expanduser("~"), ".cache", "shiplean-agent-lsp")
    os.makedirs(base, exist_ok=True)
    return base


def find_binary():
    names = ["claude-roslyn-lsp"]
    dirs = []
    tools = os.environ.get("AGENT_LSP_TOOLS_DIR")
    if tools:
        dirs.append(tools)
    dirs.append(os.path.join(os.path.expanduser("~"), ".dotnet", "tools"))
    dirs.extend(p for p in os.environ.get("PATH", "").split(os.pathsep) if p)
    for d in dirs:
        for n in names:
            p = os.path.join(d, n)
            if os.path.isfile(p) and os.access(p, os.X_OK):
                return p
    return None


def sessions_dirs():
    """Where claude-roslyn-lsp publishes the hosts it runs, one JSON file per solution."""
    home = os.environ.get("CLAUDE_ROSLYN_LSP_HOME")
    if home:
        return [os.path.join(home, "sessions")]
    user = os.path.expanduser("~")
    if sys.platform == "darwin":
        return [os.path.join(user, "Library", "Caches", "claude-roslyn-lsp", "sessions")]
    xdg = os.environ.get("XDG_CACHE_HOME") or os.path.join(user, ".cache")
    return [os.path.join(xdg, "claude-roslyn-lsp", "sessions")]


def git_root(start):
    try:
        out = subprocess.run(
            ["git", "-C", start, "rev-parse", "--show-toplevel"],
            capture_output=True, text=True, timeout=3)
        if out.returncode == 0 and out.stdout.strip():
            return os.path.realpath(out.stdout.strip())
    except Exception:
        pass
    return None


def repo_short_name(root):
    try:
        out = subprocess.run(
            ["git", "-C", root, "config", "--get", "remote.origin.url"],
            capture_output=True, text=True, timeout=3)
        url = out.stdout.strip().rstrip("/")
        if url:
            name = re.split(r"[/:]", url)[-1]
            if name.endswith(".git"):
                name = name[:-4]
            if name:
                return name
    except Exception:
        pass
    return os.path.basename(root)


def find_solution(root):
    """The repo's one .sln or .slnx within three directories of the git root."""
    found = []
    root_depth = root.rstrip(os.sep).count(os.sep)
    for dirpath, dirnames, filenames in os.walk(root):
        depth = dirpath.rstrip(os.sep).count(os.sep) - root_depth
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        if depth >= 3:
            dirnames[:] = []
        for f in filenames:
            if f.endswith((".sln", ".slnx")):
                found.append(os.path.join(dirpath, f))
    return found[0] if len(found) == 1 else None


# --------------------------------------------------------------------------
# Edited files
# --------------------------------------------------------------------------

PATH_KEYS = ("file_path", "path", "filePath", "target_file", "targetFile", "filename")


def paths_from_payload(payload):
    tool_input = payload.get("tool_input")
    if isinstance(tool_input, str):
        try:
            tool_input = json.loads(tool_input)
        except Exception:
            tool_input = {}
    if not isinstance(tool_input, dict):
        tool_input = {}
    return [v for source in (tool_input, payload) for v in (source.get(k) for k in PATH_KEYS) if isinstance(v, str)]


def base_dirs(payload):
    dirs = []
    cwd = payload.get("cwd")
    if isinstance(cwd, str) and cwd:
        dirs.append(cwd)
    roots = payload.get("workspace_roots")
    if isinstance(roots, list):
        dirs.extend(r for r in roots if isinstance(r, str))
    dirs.append(os.getcwd())
    return [d for d in dirs if os.path.isdir(d)]


def edited_cs_files(payload, root):
    bases = base_dirs(payload)
    out = []
    for p in paths_from_payload(payload):
        if not p.lower().endswith(".cs"):
            continue
        candidates = [p] if os.path.isabs(p) else [os.path.join(b, p) for b in bases]
        for c in candidates:
            real = os.path.realpath(c)
            if os.path.isfile(real) and (real == root or real.startswith(root + os.sep)):
                if real not in out:
                    out.append(real)
                break
    return out


# --------------------------------------------------------------------------
# claude-roslyn-lsp host and MCP client
# --------------------------------------------------------------------------

def pid_alive(pid):
    try:
        os.kill(int(pid), 0)
        return True
    except PermissionError:
        return True
    except Exception:
        return False


def host_running(sln):
    want = os.path.realpath(sln)
    for d in sessions_dirs():
        try:
            names = os.listdir(d)
        except OSError:
            continue
        for n in names:
            if not n.endswith(".json"):
                continue
            try:
                with open(os.path.join(d, n)) as f:
                    s = json.load(f)
                if os.path.realpath(s.get("solution", "")) == want and pid_alive(s.get("pid")):
                    return True
            except Exception:
                continue
    return False


def server_env(sln):
    env = dict(os.environ)
    env["CLAUDE_ROSLYN_LSP_SOLUTION"] = sln
    # Claude Code sessions set this to "off" for their own plugin; a host started with it never shows up in sessions_dirs().
    env.pop("CLAUDE_ROSLYN_LSP_SHARE", None)
    return env


def host_key(sln):
    return hashlib.sha256(sln.encode()).hexdigest()[:16]


def idle_seconds():
    try:
        v = float(os.environ.get("AGENT_LSP_HOST_IDLE_SECONDS", ""))
        return v if v > 0 else HOST_IDLE_SECONDS
    except ValueError:
        return HOST_IDLE_SECONDS


def mark_used(sln):
    """Record a fire for this solution; the held host measures its idle time from this file."""
    try:
        with open(os.path.join(cache_dir(), "host-" + host_key(sln) + ".used"), "w") as f:
            f.write(str(int(time.time())))
    except OSError:
        pass


def parse_iso(value):
    """Epoch seconds of an ISO 8601 time, or 0. Python before 3.11 takes only 0, 3 or 6 fraction digits and no "Z", but
    .NET's JSON writer drops trailing zeros (about 1 time in 10 there are 4 or 5 digits) and can write 7, so normalize."""
    if not isinstance(value, str):
        return 0
    m = re.match(r"^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(?:\.(\d+))?(Z|[+-]\d\d:?\d\d)?$", value.strip())
    if not m:
        return 0
    base, frac, tz = m.groups()
    tz = "+00:00" if tz in (None, "Z") else (tz if ":" in tz else tz[:3] + ":" + tz[3:])
    from datetime import datetime
    try:
        return datetime.fromisoformat("%s.%s%s" % (base, ((frac or "") + "000000")[:6], tz)).timestamp()
    except ValueError:
        return 0


def host_session(pid):
    """The host's own record in claude-roslyn-lsp's sessions dir: (lastActivityAt epoch or 0, attachedClients)."""
    for d in sessions_dirs():
        try:
            names = os.listdir(d)
        except OSError:
            continue
        for n in names:
            if not n.endswith(".json"):
                continue
            try:
                with open(os.path.join(d, n)) as f:
                    s = json.load(f)
                if s.get("pid") == pid:
                    try:
                        attached = int(s.get("attachedClients") or 0)
                    except (TypeError, ValueError):
                        attached = 0
                    return parse_iso(s.get("lastActivityAt")), attached
            except Exception:
                continue
    return 0, 0


def holder_alive(pid):
    """True if pid is a live `agent-lsp-diag.py --hold` process. A pid file left from before a reboot can name an
    unrelated process; trusting it would keep the host from ever starting for this solution."""
    if not pid_alive(pid):
        return False
    try:
        cmd = subprocess.run(["ps", "-p", str(int(pid)), "-o", "command="], capture_output=True, text=True,
                             timeout=2, stdin=subprocess.DEVNULL).stdout
    except Exception:
        return True  # cannot tell: do not start a second holder
    return "agent-lsp-diag.py" in cmd and "--hold" in cmd


def start_host_detached(sln, binary):
    """Start one host that outlives this process. Silent; the next fire finds it."""
    lock = os.path.join(cache_dir(), "host-" + host_key(sln) + ".pid")
    try:
        with open(lock) as f:
            recorded = f.read().strip()
    except OSError:
        recorded = None
    if recorded is not None:
        if recorded and holder_alive(recorded):
            return
        try:
            with open(lock) as f:
                if f.read().strip() == recorded:  # still the stale record, not one another fire just wrote
                    os.remove(lock)
        except OSError:
            pass
    try:
        fd = os.open(lock, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o644)
    except OSError:
        return  # another fire is starting the holder (or the cache dir is not writable)
    try:
        p = subprocess.Popen(
            [sys.executable, os.path.abspath(__file__), "--hold", sln, binary],
            stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            env=server_env(sln), cwd=os.path.dirname(sln), start_new_session=True, close_fds=True)
        os.write(fd, str(p.pid).encode())
    except Exception:
        os.close(fd)
        try:
            os.remove(lock)
        except OSError:
            pass
        return
    os.close(fd)
    mark_used(sln)


def hold_host(sln, binary):
    """Internal: keep one `claude-roslyn-lsp mcp` alive (it exits when its stdin closes).

    Exits after idle_seconds() without use, or at HOST_MAX_SECONDS. "Used" is the latest of: a fire of this hook
    (host-<hash>.used), the host's own lastActivityAt, and any client still attached to it, which counts as use.
    """
    child = subprocess.Popen(
        [binary, "mcp"], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
        env=server_env(sln), cwd=os.path.dirname(sln))
    client = McpClient(child)
    try:
        client.handshake(time.time() + 30)
        client.call("getWorkspaceStatus", {}, time.time() + 30)
    except Exception:
        pass
    began = last_attached = time.time()
    idle = idle_seconds()
    used_file = os.path.join(cache_dir(), "host-" + host_key(sln) + ".used")
    sel = selectors.DefaultSelector()
    sel.register(child.stdout, selectors.EVENT_READ)
    while child.poll() is None:
        now = time.time()
        if now - began > HOST_MAX_SECONDS:
            break
        try:
            used = os.path.getmtime(used_file)
        except OSError:
            used = 0
        activity, attached = host_session(child.pid)
        if attached > 0:
            last_attached = now
        last = max(began, used, activity, last_attached)
        if now - last > idle:
            break
        if sel.select(timeout=min(5, idle)):
            if not os.read(child.stdout.fileno(), 65536):
                break
    try:
        child.stdin.close()
    except Exception:
        pass
    try:
        child.wait(timeout=10)
    except Exception:
        child.kill()
    try:
        os.remove(used_file)
    except OSError:
        pass
    lock = os.path.join(cache_dir(), "host-" + host_key(sln) + ".pid")
    try:
        with open(lock) as f:
            mine = f.read().strip() == str(os.getpid())
        if mine:
            os.remove(lock)
    except OSError:
        pass
    try:
        if os.getpgrp() == os.getpid():  # we lead the group start_host_detached made: take any Roslyn leftover with us
            os.killpg(os.getpid(), signal.SIGKILL)
    except Exception:
        pass


class McpClient:
    """Minimal MCP client over newline-delimited JSON-RPC on a child's stdio."""

    def __init__(self, child):
        self.child = child
        self.next_id = 1
        self.buf = b""
        self.sel = selectors.DefaultSelector()
        self.sel.register(child.stdout, selectors.EVENT_READ)

    def send(self, obj):
        self.child.stdin.write((json.dumps(obj) + "\n").encode())
        self.child.stdin.flush()

    def read_message(self, deadline):
        while b"\n" not in self.buf:
            left = deadline - time.time()
            if left <= 0:
                raise TimeoutError("no reply")
            if self.sel.select(timeout=left):
                chunk = os.read(self.child.stdout.fileno(), 65536)
                if not chunk:
                    raise EOFError("server closed")
                self.buf += chunk
        line, self.buf = self.buf.split(b"\n", 1)
        return json.loads(line)

    def request(self, method, params, deadline):
        rid = self.next_id
        self.next_id += 1
        self.send({"jsonrpc": "2.0", "id": rid, "method": method, "params": params})
        while True:
            msg = self.read_message(deadline)
            if msg.get("id") == rid and ("result" in msg or "error" in msg):
                if "error" in msg:
                    raise RuntimeError(str(msg["error"])[:200])
                return msg["result"]

    def handshake(self, deadline):
        self.request("initialize", {
            "protocolVersion": "2025-06-18", "capabilities": {},
            "clientInfo": {"name": "agent-lsp-diag", "version": "1"}}, deadline)
        self.send({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def call(self, tool, args, deadline):
        res = self.request("tools/call", {"name": tool, "arguments": args}, deadline)
        if res.get("isError"):
            raise RuntimeError("tool error")
        sc = res.get("structuredContent")
        if isinstance(sc, dict):
            return sc
        for part in res.get("content", []):
            if part.get("type") == "text":
                return json.loads(part["text"])
        raise RuntimeError("no result")


def fetch_errors(sln, binary, files, deadline, fresh=None):
    """Attach to the running host and return ("ok", {file: [errors]}), ("cold", None) or ("loading", None).

    fresh: {file: created_at} for brand-new files. Roslyn answers "no diagnostics" for such a file until its project
    has reloaded, so for them an empty answer is not believed until NEW_FILE_SETTLE_SECONDS after creation."""
    fresh = fresh or {}
    child = subprocess.Popen(
        [binary, "mcp"], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
        env=server_env(sln), cwd=os.path.dirname(sln))
    try:
        client = McpClient(child)
        client.handshake(deadline)
        try:
            # A host that is still loading its solution answers late: that is silence, not a wait.
            status = client.call("getWorkspaceStatus", {}, min(deadline, time.time() + STATUS_WAIT_SECONDS))
        except TimeoutError:
            return "loading", None
        if status.get("engine") == "owned":
            return "cold", None  # no host after all: this process became it and is about to exit
        if status.get("status") != "ok":
            return "loading", None
        sln_dir = os.path.dirname(sln)
        result = {}
        for f in files:
            rel = os.path.relpath(f, sln_dir).replace(os.sep, "/")
            created = fresh.get(f)
            give_up = min(deadline - 0.3, created + NEW_FILE_SETTLE_SECONDS) if created else 0
            if created:
                time.sleep(max(0.0, min(created + NEW_FILE_MIN_AGE_SECONDS, deadline - 0.3) - time.time()))
            while True:
                try:
                    d = client.call("getDiagnostics", {"scope": "file", "path": rel, "minSeverity": "error",
                                                       "includeAnalyzers": True}, deadline)
                except RuntimeError:
                    if not created or time.time() >= give_up:
                        raise
                    d = {"status": "ok", "diagnostics": []}  # "found no file": the new file is not in the workspace yet
                if d.get("status") != "ok":
                    return "loading", None
                errors = [x for x in (d.get("diagnostics") or []) if str(x.get("severity", "")).lower() == "error"]
                if errors or not created or time.time() >= give_up:
                    break
                time.sleep(NEW_FILE_POLL_SECONDS)
            result[f] = errors
        return "ok", result
    finally:
        try:
            child.kill()
        except Exception:
            pass
        try:
            child.wait(timeout=2)
        except Exception:
            pass


def fresh_files(root, files, session=""):
    """{file: created_at} for the files that are brand new: untracked or newly added in git, created within the last
    NEW_FILE_SETTLE_SECONDS, and not fired for before in this session (no state record for session and file).
    Everything else Roslyn already knows."""
    out = {}
    now = time.time()
    for f in files:
        try:
            st = os.stat(f)
            created = getattr(st, "st_birthtime", st.st_mtime)
            if now - created >= NEW_FILE_SETTLE_SECONDS or os.path.exists(state_path(f, session)):
                continue
            rel = os.path.relpath(f, root)
            git = subprocess.run(["git", "-C", root, "status", "--porcelain", "--untracked-files=all", "--", rel],
                                 capture_output=True, text=True, timeout=3)
            if git.returncode == 0 and git.stdout[:2] in ("??", "A ", "AM"):
                out[f] = created
        except Exception:
            continue
    return out


# --------------------------------------------------------------------------
# New versus pre-existing, log
# --------------------------------------------------------------------------

def session_id_of(payload):
    for key in ("session_id", "conversation_id"):
        v = payload.get(key)
        if isinstance(v, str) and v.strip():
            return v.strip()
    return ""


def fingerprint(diag):
    return "%s|%s" % (diag.get("id", ""), str(diag.get("message", ""))[:300])


def state_path(real, session=""):
    """The record of the errors this session saw at its previous fire for this file.

    Keyed by session and file: a new session starts with nothing remembered, so what it sees is new even
    if another session saw the same error in the file before it was restored behind the hook's back. No session id
    means the empty session, which is one shared record per file."""
    d = os.path.join(cache_dir(), STATE_DIR)
    os.makedirs(d, exist_ok=True)
    return os.path.join(d, hashlib.sha256((session + "\0" + real).encode()).hexdigest() + ".json")


def prune_state():
    """Delete per-session records (and stray temp files) not touched for STATE_MAX_AGE_SECONDS. Every fire rewrites
    its record, so its mtime is its last fire. Cheap: a marker file limits the scan to once per STATE_PRUNE_EVERY_SECONDS."""
    try:
        now = time.time()
        marker = os.path.join(cache_dir(), STATE_DIR + ".pruned")
        try:
            if now - os.path.getmtime(marker) < STATE_PRUNE_EVERY_SECONDS:
                return
        except OSError:
            pass
        with open(marker, "w"):
            pass
        d = os.path.join(cache_dir(), STATE_DIR)
        with os.scandir(d) as it:
            for entry in it:
                try:
                    if entry.is_file(follow_symlinks=False) and now - entry.stat().st_mtime > STATE_MAX_AGE_SECONDS:
                        os.remove(entry.path)
                except OSError:
                    continue
    except OSError:
        pass


def tag_errors(real, errors, session="", remember=True):
    """Returns (new, old) lists of errors, comparing with this session's previous fire for this file."""
    try:
        path = state_path(real, session)
    except OSError:
        path, remember = "", False
    try:
        with open(path) as f:
            before = dict(json.load(f))
    except Exception:
        before = {}
    seen = {}
    new, old = [], []
    for e in errors:
        fp = fingerprint(e)
        seen[fp] = seen.get(fp, 0) + 1
        (old if seen[fp] <= before.get(fp, 0) else new).append(e)
    if remember:
        try:
            tmp = path + ".tmp%d" % os.getpid()
            with open(tmp, "w") as f:
                json.dump(seen, f)
            os.replace(tmp, path)
        except OSError:
            pass  # bookkeeping only: the errors still reach the agent
    return new, old


def append_log(record):
    """One JSON line in diag.log. No paths, ids or source text."""
    try:  # bookkeeping only: a cache dir that cannot be written must not drop the errors meant for the agent
        line = json.dumps(dict({"utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}, **record)) + "\n"
        fd = os.open(os.path.join(cache_dir(), "diag.log"), os.O_WRONLY | os.O_APPEND | os.O_CREAT, 0o644)
        try:
            os.write(fd, line.encode())
        finally:
            os.close(fd)
    except Exception:
        pass


def log_fire(repo, new_errors, total_errors, self_test=False):
    append_log({"repo": repo, "new_errors": new_errors, "total_errors": total_errors, "self_test": self_test})


def log_skip(repo, reason, started):
    """A .cs edit (or a payload) that got no answer: why, so misses can be counted."""
    append_log({"repo": repo, "skipped": reason, "seconds": round(time.time() - started, 1)})


def render(root, per_file):
    """per_file: list of (real path, new errors, old errors). Returns text or None."""
    if not any(new for _, new, _ in per_file):
        return None
    rows = []
    for real, new, _ in per_file:
        for e in new:
            rows.append((real, e, "[new]"))
    for real, _, old in per_file:
        for e in old:
            rows.append((real, e, "[pre-existing]"))
    lines = []
    shown = 0
    for real, e, tag in rows:
        if shown >= MAX_LINES:
            break
        msg = str(e.get("message", "")).splitlines()[0][:200] if e.get("message") else ""
        rel = os.path.relpath(real, root).replace(os.sep, "/")
        lines.append("%s %s %s:%s:%s %s" % (tag, e.get("id", ""), rel, e.get("line", "?"), e.get("column", "?"), msg))
        shown += 1
    closing = CLOSING_LINE
    if len(rows) > shown:
        closing += " (%d more not shown.)" % (len(rows) - shown)
    lines.append(closing)
    return "\n".join(lines)


# --------------------------------------------------------------------------
# Modes
# --------------------------------------------------------------------------

def install_hint(session):
    """The install is by hand, so say it once per session instead of staying silent."""
    try:
        marker = state_path("install-hint", session)
        if os.path.exists(marker):
            return
        with open(marker, "w") as f:
            f.write("{}")
    except OSError:
        pass
    sys.stdout.write(json.dumps({"additional_context": "C# errors after edits are off: claude-roslyn-lsp is not installed. "
                                 "'bash scripts/agent-lsp.sh' installs it once (a global dotnet tool)."}))
    sys.stdout.flush()


def run_hook():
    start = time.time()
    if sys.platform == "win32":
        return  # native Windows is out of scope; docs/agent-lsp.md says so
    try:
        payload = json.loads(sys.stdin.read())
    except ValueError:
        payload = None
    if not isinstance(payload, dict):
        log_skip("", "bad-payload", start)
        return
    root = None
    for d in base_dirs(payload):
        root = git_root(d)
        if root:
            break
    if not root:
        return
    files = edited_cs_files(payload, root)
    if not files:
        return
    repo = repo_short_name(root)
    sln = find_solution(root)
    binary = find_binary()
    if not sln or not binary:
        log_skip(repo, "no-solution" if not sln else "no-roslyn", start)
        if not binary:
            install_hint(session_id_of(payload))
        return
    mark_used(sln)
    if not host_running(sln):
        start_host_detached(sln, binary)
        log_skip(repo, "host-starting", start)
        return
    session = session_id_of(payload)
    try:
        state, result = fetch_errors(sln, binary, files, start + BUDGET_SECONDS, fresh_files(root, files, session))
    except Exception as e:
        log_skip(repo, "timeout" if isinstance(e, TimeoutError) else "error-" + type(e).__name__, start)
        return
    if state == "cold":
        start_host_detached(sln, binary)
        log_skip(repo, "host-starting", start)
        return
    if state != "ok":
        log_skip(repo, "host-loading", start)
        return
    prune_state()
    per_file = [(f, *tag_errors(f, result[f], session)) for f in files]
    log_fire(repo, sum(len(n) for _, n, _ in per_file), sum(len(n) + len(o) for _, n, o in per_file))
    text = render(root, per_file)
    if text:
        sys.stdout.write(json.dumps({"additional_context": text}))
        sys.stdout.flush()


def run_self_test(project_dir):
    root = git_root(os.getcwd())
    if not root:
        return False
    sln = find_solution(root)
    binary = find_binary()
    project = os.path.realpath(project_dir)
    if not sln or not binary or not os.path.isdir(project) or not project.startswith(root + os.sep):
        return False
    target = os.path.join(project, SELF_TEST_FILE)
    ok = False
    mark_used(sln)
    try:
        if not host_running(sln):
            start_host_detached(sln, binary)
        source = ("namespace AgentLspSelfTest\n{\n    internal static class SelfTest\n    {\n"
                  "        internal static int Value() => agentLspSelfTestUndefinedName;\n"
                  "        internal static System.DateTime Clock() => System.DateTime.UtcNow;\n    }\n}\n")
        with open(target, "w") as f:
            f.write(source)
        written = time.time()
        end = written + SELF_TEST_SECONDS
        while time.time() < end and not ok:
            if time.time() - written > REWRITE_SECONDS:
                # A host that has only just finished loading can miss the first create: write it again.
                os.remove(target)
                time.sleep(0.5)
                with open(target, "w") as f:
                    f.write(source)
                written = time.time()
            try:
                state, result = fetch_errors(sln, binary, [target], min(end, time.time() + 20))
            except Exception:
                state, result = "loading", None
            if state == "ok":
                errs = result[target]
                if {"CS0103", "RS0030"} <= {e.get("id") for e in errs}:  # compiler and analyzer
                    ok = True
                    log_fire(repo_short_name(root), len(errs), len(errs), self_test=True)
                    break
            elif state == "cold" and not host_running(sln):
                start_host_detached(sln, binary)
            time.sleep(2)
    finally:
        try:
            os.remove(target)
        except OSError:
            pass
    return ok


def main(argv):
    if "--hold" in argv:
        i = argv.index("--hold")
        hold_host(argv[i + 1], argv[i + 2])
        return 0
    if "--self-test" in argv:
        i = argv.index("--self-test")
        try:
            ok = run_self_test(argv[i + 1])
        except Exception:
            ok = False
        print("PASS" if ok else "FAIL")
        return 0 if ok else 1
    started = time.time()
    try:
        run_hook()
    except BaseException as e:
        log_skip("", "error-" + type(e).__name__, started)
    return 0


if __name__ == "__main__":
    code = 0
    try:
        code = main(sys.argv[1:])
    except BaseException:
        code = 1 if "--self-test" in sys.argv else 0
    sys.stdout.flush()
    os._exit(code)
