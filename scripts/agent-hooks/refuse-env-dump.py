#!/usr/bin/env python3
"""Claude Code PreToolUse hook for Bash: refuse commands that print the whole environment.

Agents get tokens as environment variables. A diagnostic `export -n` or `env` puts every one of them in the tool output
and the session log, and a token that got there has to be rotated (SHIP-2940). This hook refuses the command and says how
to read one named variable instead.

Input: the hook JSON on stdin ({"tool_name": "Bash", "tool_input": {"command": ...}, ...}).
Output: exit 0 to allow; exit 2 with the reason on stderr to refuse (Claude sees the reason).

Refused, when they name no variable and run no command: env, printenv, export, export -p, export -n, set, declare,
declare -x and declare -p (typeset too). They are found after ; | && and newlines, behind wrappers such as sudo and
timeout, in $(...), backticks and <(...), in eval, and in the string given to bash -c.

This guards against accidents, not against someone working around it. Not covered: scripts and heredocs fed to a shell,
other languages (os.environ, process.env), /proc/<pid>/environ, xargs and find -exec, and environments elsewhere (ssh,
docker exec). Any error inside the hook allows the command.
"""

import json
import os
import re
import sys

KEYWORDS = {"if", "then", "else", "elif", "do", "while", "until", "{", "!"}
SHELLS = {"bash", "sh", "dash", "zsh"}
# Commands that run another command: the options that take a separate value, and how many operands come first.
WRAPPERS = {
    "builtin": ("", 0), "command": ("", 0), "exec": ("a", 0), "flock": ("Ew", 1), "ionice": ("cn", 0),
    "nice": ("n", 0), "nohup": ("", 0), "setsid": ("", 0), "stdbuf": ("eio", 0), "sudo": ("CDghpRrTtUu", 0),
    "time": ("fo", 0), "timeout": ("ks", 1),
}


class Parser:
    """Collects the simple commands in a shell command line, each as its list of words with the quotes removed.

    Not a full shell parser. It follows quotes, comments, heredocs, case patterns and array literals so that `env` or `set`
    in plain text is not taken for a command. A substitution becomes `$()` in its word, and the commands in it are collected.
    """

    def __init__(self, text):
        self.text = text
        self.i = 0
        self.commands = []
        self.heredocs = []

    def parse(self, end=None, keep=True):
        """Collect commands up to the closing `end`. With keep=False, words here are data: only substitutions count."""
        text, n = self.text, len(self.text)
        words, word, redirect = [], None, False

        def end_word():
            nonlocal words, word, redirect
            if word is not None and not redirect:
                words.append(word)
            if word is not None:
                redirect = False
            word = None
            start = command_start(words)
            if len(start) == 3 and start[0] == "case" and start[2] == "in":
                words = []
                self.skip_case_pattern()

        def end_command():
            nonlocal words, redirect
            end_word()
            if words and keep:
                self.commands.append(words)
            words, redirect = [], False

        while self.i < n:
            c = text[self.i]
            if c == end:
                self.i += 1
                break
            if c in " \t":
                self.i += 1
                end_word()
            elif c == "\n":
                self.i += 1
                end_command()
                self.read_heredocs()
            elif c == "#" and word is None:
                newline = text.find("\n", self.i)
                self.i = n if newline < 0 else newline
            elif c == "&" and text.startswith("&>", self.i):
                self.i += 1
                end_word()
            elif c in ";|&":
                self.i += 1
                end_command()
                if c == ";" and text[self.i : self.i + 1] in (";", "&"):
                    self.i += 2 if text.startswith(";&", self.i) else 1
                    self.skip_case_pattern()
            elif c in "<>" and text[self.i + 1 : self.i + 2] == "(":
                self.i += 2
                self.parse(")")
                word = (word or "") + "$()"
            elif c in "<>":
                if word is not None and word.isdigit():
                    word = None  # A file descriptor, as in 2>.
                end_word()
                if text.startswith("<<", self.i) and not text.startswith("<<<", self.i):
                    self.start_heredoc()
                else:
                    self.i = re.compile(r"<<<|[<>][<>&|]?").match(text, self.i).end()
                    redirect = True
            elif c == "(":
                if word is None and text.startswith("((", self.i):
                    self.skip_arithmetic()
                elif word is not None or command_start(words):
                    # x=(...), f() or a group inside [[ ]]: the words in it are not commands.
                    self.i += 1
                    self.parse(")", keep=False)
                    word = (word or "") + "()"
                else:
                    self.i += 1
                    end_command()
                    self.parse(")", keep)
            elif c == ")":
                self.i += 1
                end_command()
            elif c == "'":
                word = (word or "") + self.single_quoted()
            elif c == '"':
                self.i += 1
                word = (word or "") + self.expanded('"')
            elif text.startswith("$'", self.i):
                m = re.compile(r"\$'((?:[^'\\]|\\.)*)'?", re.S).match(text, self.i)
                self.i = m.end()
                word = (word or "") + m.group(1)
            elif c in "$`":
                word = (word or "") + self.expansion()
            elif c == "\\":
                if text[self.i + 1 : self.i + 2] != "\n":
                    word = (word or "") + text[self.i + 1 : self.i + 2]
                self.i += 2
            else:
                word = (word or "") + c
                self.i += 1
        end_command()

    def single_quoted(self):
        start = self.i + 1
        close = self.text.find("'", start)
        close = len(self.text) if close < 0 else close
        self.i = close + 1
        return self.text[start:close]

    def expanded(self, end):
        """Text up to `end` in which only backslashes and expansions are special: "...", ${...} or a heredoc body."""
        out = []
        while self.i < len(self.text):
            c = self.text[self.i]
            if c == end:
                self.i += 1
                break
            if c == "\\":
                following = self.text[self.i + 1 : self.i + 2]
                out.append(following if following in tuple('"\\$`') else c + following)
                self.i += 2
            elif c in "$`":
                out.append(self.expansion())
            else:
                out.append(c)
                self.i += 1
        return "".join(out)

    def expansion(self):
        """Step over the $ or backtick at the current position, collecting the commands a substitution runs."""
        text = self.text
        if text.startswith("$((", self.i):
            self.i += 1
            self.skip_arithmetic()
            return "$()"
        if text.startswith("$(", self.i):
            self.i += 2
            self.parse(")")
            return "$()"
        if text.startswith("${", self.i):
            self.i += 2
            return "${" + self.expanded("}") + "}"
        if text[self.i] == "`":
            m = re.compile(r"`((?:[^`\\]|\\.)*)`?", re.S).match(text, self.i)
            self.i = m.end()
            self.commands += commands_in(re.sub(r"\\([`\\$])", r"\1", m.group(1)))
            return "$()"
        self.i += 1
        return "$"

    def skip_arithmetic(self):
        depth = 0
        while self.i < len(self.text):
            depth += {"(": 1, ")": -1}.get(self.text[self.i], 0)
            self.i += 1
            if depth == 0:
                break

    def skip_case_pattern(self):
        self.i = re.compile(r"(?:\s|#[^\n]*\n)*").match(self.text, self.i).end()
        if not self.text.startswith("esac", self.i):
            close = self.text.find(")", self.i)
            self.i = len(self.text) if close < 0 else close + 1

    def start_heredoc(self):
        m = re.compile(r"""<<(-?)[ \t]*(['"\\]?)([^\s'";|&<>()]*)['"]?""").match(self.text, self.i)
        self.i = m.end()
        self.heredocs.append((m.group(3), bool(m.group(1)), bool(m.group(2))))

    def read_heredocs(self):
        for delimiter, strip_tabs, quoted in self.heredocs:
            start = close = self.i
            while self.i < len(self.text):
                close = self.i
                newline = self.text.find("\n", self.i)
                line = self.text[self.i : newline if newline >= 0 else len(self.text)]
                self.i = newline + 1 if newline >= 0 else len(self.text)
                if (line.lstrip("\t") if strip_tabs else line) == delimiter:
                    break
                close = self.i
            if not quoted:  # The shell runs substitutions in the body of <<EOF, but not of <<'EOF'.
                body = Parser(self.text[start:close])
                body.expanded(None)
                self.commands += body.commands
        self.heredocs = []


def commands_in(text):
    parser = Parser(text)
    parser.parse()
    return parser.commands


def command_start(words):
    """The words from the command name on, past keywords such as `if`, VAR=value assignments and a function's `name()`."""
    i = 0
    while i < len(words) and (words[i] in KEYWORDS or is_assignment(words[i]) or re.fullmatch(r"[\w-]+\(\)", words[i])):
        i += 1
    return words[i:]


def is_assignment(word):
    return bool(re.match(r"[A-Za-z_][A-Za-z0-9_]*\+?=", word))


def split_options(args, value_options=""):
    """(options, the rest) of an argument list, where each letter in value_options takes the next word as its value."""
    options, i = [], 0
    while i < len(args) and args[i].startswith("-"):
        option = args[i]
        i += 1
        if option == "--":
            break
        options.append(option)
        if len(option) == 2 and option[1] in value_options:
            i += 1
    return options, args[i:]


def dump_in(text):
    """The name of the first command in a shell command line that prints the whole environment, or None."""
    for words in commands_in(text):
        name = dump_name(words)
        if name:
            return name
    return None


def dump_name(words):
    words = command_start(words)
    if not words:
        return None
    name, args = os.path.basename(words[0]), words[1:]

    if name in WRAPPERS:
        value_options, operands = WRAPPERS[name]
        options, rest = split_options(args, value_options)
        if name == "command" and any(o in ("-v", "-V") for o in options):
            return None  # `command -v env` only looks the command up.
        return dump_name(rest[operands:])
    if name in SHELLS:
        return dump_in(shell_script(args))
    if name == "eval":
        return dump_in(" ".join(args))

    options, rest = split_options(args, "uC" if name == "env" else "")
    letters = {letter for o in options if not o.startswith("--") for letter in o[1:]}
    if name in ("env", "printenv") and {"--help", "--version"} & set(options):
        return None
    if name == "env":
        if "S" in letters:
            return None
        while rest and is_assignment(rest[0]):
            rest = rest[1:]
        if rest:
            return dump_name(rest)
        # env -i (or env -) starts from an empty environment, so there is nothing to leak.
        return None if "i" in letters or {"-", "--ignore-environment"} & set(options) else name
    if rest:
        return None
    if name == "printenv":
        return name
    if name == "set":
        return None if args else name
    if name == "export":
        return None if "f" in letters else name
    if name in ("declare", "typeset"):
        # Other options list something else, such as -f for functions and -a for arrays.
        return name if not letters - {"g", "p", "r", "x"} else None
    return None


def shell_script(args):
    """The command string of `bash -c '...'`, past options such as -l and -o pipefail; empty when there is none."""
    i, runs_string = 0, False
    while i < len(args) and args[i][:1] in ("-", "+"):
        option = args[i]
        if not option.startswith("--"):
            runs_string = runs_string or "c" in option
            if option[-1] in "oO":
                i += 1
        i += 1
    return args[i] if runs_string and i < len(args) else ""


def main():
    try:
        data = json.load(sys.stdin)
        if data.get("tool_name", "Bash") != "Bash":
            return 0
        name = dump_in((data.get("tool_input") or {}).get("command") or "")
    except Exception as e:  # A broken hook must not stop work: allow, and say why on stderr for the transcript.
        print(f"refuse-env-dump: hook error, allowing: {type(e).__name__}", file=sys.stderr)
        return 0
    if not name:
        return 0
    print(f"Refused: `{name}` here prints the whole environment, tokens included, into the tool output and the session "
          "log (SHIP-2940).\n"
          "Print one named variable that is not a secret instead: `printenv NAME` or `echo \"$NAME\"`. To see whether a "
          "secret is set without printing it: `[ -n \"$NAME\" ] && echo set`. To list variable names without values: "
          "`compgen -e`.", file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
