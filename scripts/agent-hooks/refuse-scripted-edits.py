#!/usr/bin/env python3
"""Claude Code PreToolUse hook for Bash: refuse commands that write to files git tracks.

Agents that edit source with sed -i, a Python one-liner or a shell redirect have wiped and truncated files
(SHIP-2448). The Edit tool reads before it writes and shows the result, so this hook sends them there.

Input: the hook JSON on stdin ({"tool_name": "Bash", "tool_input": {"command": ...}, "cwd": ...}).
Output: exit 0 to allow; exit 2 with the reason on stderr to refuse (Claude sees the reason).

Detection is deliberately conservative: a write is refused only when its target is a literal path to a file that
`git ls-files` lists. Anything it cannot resolve (variables, xargs, find -exec) is allowed, and so are git commands,
/tmp, untracked and ignored paths. Any error inside the hook also allows the command.
"""

import glob
import json
import os
import re
import subprocess
import sys

SEPARATORS = {";", "&&", "||", "|", "|&", "&", "\n"}
REDIRECTS = {">", ">>", ">|", "&>", "&>>"}
WRAPPERS = {"sudo", "env", "command", "exec", "nice", "timeout", "flock", "time", "nohup", "stdbuf"}

# Python, Node and Ruby writes with a literal path, as they appear in a -c/-e string, a heredoc or a script body.
# The optional backslash before each quote covers code inside a double-quoted shell string.
_Q = r"""\\?(['"])"""
CODE_WRITE_PATTERNS = [
    # open('x', 'w'), open("x", mode="a"), io.open(...); r+ and x count as writes too.
    re.compile(r"\bopen\(\s*" + _Q + r"(?P<path>[^'\"\\]+)\\?\1\s*,\s*(?:mode\s*=\s*)?\\?['\"](?P<mode>[^'\"\\]*)"),
    # Path('x').write_text(...) / write_bytes / open('w')
    re.compile(r"\bPath\(\s*" + _Q + r"(?P<path>[^'\"\\]+)\\?\1\s*\)\s*\.\s*write_(?:text|bytes)\("),
    # fs.writeFileSync('x', ...), appendFileSync, writeFile
    re.compile(r"\b(?:writeFile|writeFileSync|appendFile|appendFileSync)\(\s*" + _Q + r"(?P<path>[^'\"\\]+)\\?\1"),
    # File.write('x', ...) in Ruby
    re.compile(r"\bFile\.write\(\s*" + _Q + r"(?P<path>[^'\"\\]+)\\?\1"),
]


def lex(command):
    """Split a shell command into segments of (kind, text) tokens: kind is 'word' or 'op'.

    Quotes are removed from words; heredoc bodies and comments are skipped. Not a full shell parser: anything it gets
    wrong should end in a word that is not a tracked file, which allows the command.
    """
    segments, tokens, word, has_word = [], [], [], False
    pending_heredocs = []
    i, n = 0, len(command)

    def end_word():
        nonlocal word, has_word
        if has_word:
            tokens.append(("word", "".join(word)))
        word, has_word = [], False

    def end_segment():
        nonlocal tokens
        end_word()
        if tokens:
            segments.append(tokens)
        tokens = []

    while i < n:
        c = command[i]
        if c == "\\" and i + 1 < n:
            if command[i + 1] != "\n":
                word.append(command[i + 1])
                has_word = True
            i += 2
            continue
        if c == "'":
            j = command.find("'", i + 1)
            j = n if j < 0 else j
            word.append(command[i + 1 : j])
            has_word = True
            i = j + 1
            continue
        if c == '"':
            j = i + 1
            buf = []
            while j < n and command[j] != '"':
                if command[j] == "\\" and j + 1 < n and command[j + 1] in '"\\$`':
                    buf.append(command[j + 1])
                    j += 2
                    continue
                buf.append(command[j])
                j += 1
            word.append("".join(buf))
            has_word = True
            i = j + 1
            continue
        if c == "#" and not has_word:
            j = command.find("\n", i)
            i = n if j < 0 else j
            continue
        if c == "\n":
            end_segment()
            i += 1
            # Skip heredoc bodies that start after this newline.
            for delim, strip_tabs in pending_heredocs:
                while i < n:
                    j = command.find("\n", i)
                    line = command[i : (n if j < 0 else j)]
                    i = n if j < 0 else j + 1
                    if (line.lstrip("\t") if strip_tabs else line) == delim:
                        break
            pending_heredocs = []
            continue
        if c in " \t":
            end_word()
            i += 1
            continue
        if c in ";|&":
            # &> and &>> are redirects; everything else here separates commands.
            if c == "&" and command.startswith("&>", i):
                end_word()
                op = "&>>" if command.startswith("&>>", i) else "&>"
                tokens.append(("op", op))
                i += len(op)
                continue
            end_word()
            op = command[i : i + 2] if command[i : i + 2] in ("&&", "||", "|&", ";;") else c
            i += len(op)
            end_segment()
            continue
        if c == ">":
            # A word made only of digits right before > is a file descriptor (2>, 1>>), not a filename.
            if has_word and "".join(word).isdigit():
                word, has_word = [], False
            end_word()
            if command.startswith(">&", i):
                k = i + 2
                if k < n and (command[k].isdigit() or command[k] == "-"):
                    # fd duplication such as 2>&1 or >&-: no file.
                    while k < n and (command[k].isdigit() or command[k] == "-"):
                        k += 1
                    i = k
                    continue
                tokens.append(("op", "&>"))
                i += 2
                continue
            op = command[i : i + 2] if command[i : i + 2] in (">>", ">|") else ">"
            tokens.append(("op", op))
            i += len(op)
            continue
        if c == "<":
            end_word()
            if command.startswith("<<<", i):
                tokens.append(("op", "<<<"))
                i += 3
                continue
            if command.startswith("<<", i):
                i += 2
                strip_tabs = i < n and command[i] == "-"
                if strip_tabs:
                    i += 1
                while i < n and command[i] in " \t":
                    i += 1
                m = re.match(r"""(['"]?)([^\s'";|&<>()]+)\1""", command[i:])
                if m:
                    pending_heredocs.append((m.group(2), strip_tabs))
                    i += m.end()
                continue
            tokens.append(("op", "<"))
            i += 2 if command.startswith("<&", i) else 1
            continue
        if c in "()":
            end_segment()
            i += 1
            continue
        word.append(c)
        has_word = True
        i += 1
    end_segment()
    return segments


def command_words(words):
    """The words from the command name on, past VAR=value assignments and wrappers such as nice -n 10 or timeout 300."""
    i = 0
    while i < len(words):
        w = words[i]
        if re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", w):
            i += 1
        elif os.path.basename(w) in WRAPPERS:
            i += 1
            # Skip the wrapper's options and numeric/path arguments (nice -n 10, timeout 300, flock /tmp/x.lock).
            while i < len(words) and (words[i].startswith("-") or re.match(r"^[\d.]+[smhd]?$", words[i])
                                      or words[i].endswith(".lock")):
                i += 1
        else:
            break
    return words[i:]


def in_place_flag(name, word):
    if name == "sed":
        return word == "--in-place" or word.startswith("--in-place=") or bool(re.match(r"^-[a-zA-Z]*i", word))
    if name == "perl":
        return bool(re.match(r"^-[a-zA-Z]*i", word))
    return False


def write_targets(command, cwd):
    """Yield (path, how) for every literal file the command would write, with paths relative to the cwd at that point."""
    segments = lex(command)
    for tokens in segments:
        words = [t for k, t in tokens if k == "word"]
        cmd = command_words(words)
        name = os.path.basename(cmd[0]) if cmd else ""

        if name == "cd" and len(cmd) == 2:
            new = expand(cmd[1], cwd)
            if new and os.path.isdir(new):
                cwd = new
            continue
        if name == "git":
            continue  # git commands, including `git show REV:path > path` restores, are left alone.

        for idx, (kind, text) in enumerate(tokens):
            if kind == "op" and text in REDIRECTS and idx + 1 < len(tokens) and tokens[idx + 1][0] == "word":
                yield tokens[idx + 1][1], cwd, f"a `{text}` redirect"

        if name == "tee":
            for w in cmd[1:]:
                if not w.startswith("-"):
                    yield w, cwd, "tee"

        for tool in ("sed", "perl"):
            if tool in (os.path.basename(w) for w in words):
                start = [os.path.basename(w) for w in words].index(tool)
                args = words[start + 1 :]
                if any(in_place_flag(tool, a) for a in args):
                    for a in args:
                        if not a.startswith("-"):
                            yield a, cwd, f"{tool} -i"

    for pattern in CODE_WRITE_PATTERNS:
        for m in pattern.finditer(command):
            mode = m.groupdict().get("mode")
            if mode is not None and not re.search(r"[wax+]", mode):
                continue
            yield m.group("path"), cwd, "a script that opens it for writing"


def expand(path, cwd):
    """An absolute path for a literal word, or None when it holds a variable or command substitution."""
    if path.startswith("~/") or path == "~":
        path = os.path.expanduser(path)
    path = path.replace("${HOME}", os.path.expanduser("~")).replace("$HOME", os.path.expanduser("~"))
    if "$" in path or "`" in path or not path:
        return None
    return os.path.normpath(os.path.join(cwd, path))


def is_tracked(path):
    if not os.path.isfile(path):
        return False
    result = subprocess.run(
        ["git", "-C", os.path.dirname(path), "ls-files", "--error-unmatch", "--", os.path.basename(path)],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=10)
    return result.returncode == 0


def tracked_writes(command, cwd):
    found = []
    for raw, at, how in write_targets(command, cwd):
        full = expand(raw, at)
        # /tmp needs no special case: nothing there is tracked unless someone keeps a repo there.
        if full is None or full.startswith("/dev/"):
            continue
        candidates = sorted(glob.glob(full)) if glob.has_magic(full) else [full]
        for path in candidates:
            if is_tracked(path) and all(path != p for p, _ in found):
                found.append((path, how))
    return found


def main():
    try:
        data = json.load(sys.stdin)
        if data.get("tool_name", "Bash") != "Bash":
            return 0
        command = (data.get("tool_input") or {}).get("command") or ""
        cwd = data.get("cwd") or os.getcwd()
        found = tracked_writes(command, cwd)
    except Exception as e:  # A broken hook must not stop work: allow, and say why on stderr for the transcript.
        print(f"refuse-scripted-edits: hook error, allowing: {e}", file=sys.stderr)
        return 0
    if not found:
        return 0
    lines = [f"Refused: this command writes to a file git tracks ({how}): {os.path.relpath(path, cwd)}"
             for path, how in found]
    lines.append("Use the Edit tool to change a tracked file (or Write to replace it whole after a Read): it reads "
                 "before it writes and shows the result. Scripted edits have truncated source files (SHIP-2448). "
                 "Writes to /tmp, untracked or ignored files, and git commands are allowed.")
    print("\n".join(lines), file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
