#!/usr/bin/env bash
# Table-driven tests for refuse-env-dump.py: each case feeds a Bash tool-input JSON to the hook and checks it is allowed
# (exit 0, no output) or refused (exit 2, naming the alternative). The commands themselves are never run.
# Usage: scripts/agent-hooks/refuse-env-dump_test.sh
set -uo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
hook="$here/refuse-env-dump.py"
failed=0
cd / # The hook must work from any directory.

# Each row: expected outcome (allow|refuse), then the command exactly as an agent would send it.
cases=(
  # env
  refuse "env"
  refuse "/usr/bin/env"
  refuse "env -0"
  refuse "env -u HOME"
  refuse "env VAR=x"
  refuse "env | grep GITHUB"
  refuse "env 2>/dev/null | sort"
  refuse "env > /tmp/env.txt"
  refuse "env VAR=x printenv"
  allow "env VAR=x command"
  allow "env -u GH_TOKEN gh auth status"
  allow "env -C /tmp VAR=x make"
  allow "env -i"
  allow "env -i PATH=/usr/bin ls"
  allow "env -S 'node --test' x.js"
  allow "env --version"
  # printenv
  refuse "printenv"
  refuse "printenv -0"
  refuse "printenv | sort"
  allow "printenv HOME"
  allow "printenv HOME | tr a b"
  allow "printenv \"\$name\""
  allow "echo \$HOME"
  # export
  refuse "export"
  refuse "export -p"
  refuse "export -n"
  refuse "export -n 2>&1 | head -5"
  allow "export NAME=value"
  allow "export NAME"
  allow "export -n NAME"
  allow "export \$(xargs < .env.example)"
  allow "export -f my_function"
  # set
  refuse "set"
  refuse "set | grep SHIPLEAN"
  allow "set -e"
  allow "set -euo pipefail"
  allow "set +x"
  allow "set -o"
  allow "set -- a b"
  allow "set -a; source file; set +a"
  # declare and typeset
  refuse "declare"
  refuse "declare -x"
  refuse "declare -p"
  refuse "declare -px | head"
  refuse "typeset -x"
  allow "declare -x NAME=value"
  allow "declare -p NAME"
  allow "declare -A seen"
  allow "declare -A map=([env]=1 [set]=2)"
  allow "declare -f"
  allow "declare -F"
  allow "typeset -x NAME=value"
  # Anywhere a command can start.
  refuse "source file && env"
  refuse "cd /tmp; printenv"
  refuse "ls
export -p"
  refuse "ls # comment
env"
  refuse "if true; then env; fi"
  refuse "for i in 1 2; do printenv; done"
  refuse "{ env; }"
  refuse "(env)"
  refuse "! env"
  refuse "f() { env; }; f"
  refuse "case \$x in a) env ;; esac"
  refuse "case \$x in a) ls ;; esac; env"
  refuse "echo \$((1 << 2))
env"
  refuse "ls >/dev/null 2>&1 & env"
  refuse "ls &> /tmp/x; env"
  refuse "cat <<'EOF'
text
EOF
env"
  # Behind wrappers.
  refuse "sudo env"
  refuse "sudo -u joel env"
  refuse "sudo -E printenv"
  refuse "nice -n 10 env"
  refuse "timeout 5 env"
  refuse "timeout -k 5 30s printenv"
  refuse "LANG=C nohup env"
  refuse "flock /tmp/x.lock env"
  refuse "time env"
  allow "timeout 5 env VAR=x command"
  allow "sudo printenv HOME"
  allow "command -v env"
  allow "command -v env printenv"
  # Inside substitutions, eval and bash -c.
  refuse "x=\$(env)"
  refuse "echo \"\$(printenv | wc -l)\""
  refuse "echo \`env\`"
  refuse "git commit -m \"refuse \`env\` dumps\""
  refuse "diff <(env) <(ls)"
  refuse "x=(\$(env))"
  refuse "cat <<EOF
\$(env)
EOF"
  refuse "bash -c 'env'"
  refuse "bash -lc \"env | grep X\""
  refuse "sh -c 'cd /tmp && export -p'"
  refuse "bash -euo pipefail -c 'ls; set'"
  refuse "sudo bash -c printenv"
  refuse "eval env"
  allow "bash -c 'echo env'"
  allow "bash -c 'env VAR=x command'"
  allow "bash -lc 'set -e; ls'"
  allow "bash env"
  allow "bash -x script.sh set"
  # The same words as arguments, file names, patterns and text.
  allow "grep env file"
  allow "grep -rn 'env | grep' docs"
  allow "cat env"
  allow "ls set export printenv"
  allow "./env/bin/python x.py"
  allow "ls > env"
  allow "ls >env 2>set"
  allow "which env"
  allow "man env"
  allow "gh secret set NAME"
  allow "docker compose --env-file .env up"
  allow "python3 -m venv env && . env/bin/activate"
  allow "ls # ; env"
  allow "echo done; # env
ls"
  allow "git commit -m \"set env\""
  allow "git commit -m 'first line
env
set
export'"
  allow "git commit -m \"first line
env
don't; set
\\\`env\\\`\""
  allow "git commit -m \"\$(cat <<'EOF'
Don't print the \"environment\"

env
\`printenv\`
\$(export -p)
EOF
)\""
  allow "gh pr create --title x --body \"\$(cat <<'EOF'
It's (a) list:
set
EOF
)\" && ls"
  allow "cat > /tmp/x.sh <<'EOF'
env
\$(env)
EOF"
  allow "cat <<EOF
env
set; export
EOF"
  allow "cat <<-EOF
	env
	EOF"
  allow "echo \$'it\\'s'; echo 'a;env'"
  allow "words=(env set export)"
  allow "words=(
  env
  set
)"
  allow "case \$1 in env) ls ;; set|export) pwd ;; esac"
  allow "case \"\$1\" in
  env|printenv)
    ls ;;
  # a (comment)
  set)
    pwd ;;
esac"
  allow "for word in env set export; do echo \"\$word\"; done"
  allow "[[ \$x =~ ^(env|set)\$ ]] && ls"
  allow "[[ \$x =~ (env|set) ]] && ls"
  allow "echo \"\${x:-env}\" \${y%%)*} env"
  allow "env() { ls; }"
  allow "echo a \\
  env"
  allow "echo 'unterminated env"
  allow "compgen -e"
  allow ""
)

run_hook() { # <command> -> sets rc and out. The hook gets a marker variable, which must never come back out.
  local json
  json="$(python3 -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[1]},"cwd":"/"}))' "$1")"
  out="$(printf '%s' "$json" | MARKER_TOKEN=marker-secret "$hook" 2>&1)"
  rc=$?
}

i=0
while [ "$i" -lt "${#cases[@]}" ]; do
  expect="${cases[$i]}" cmd="${cases[$((i + 1))]}"
  i=$((i + 2))
  run_hook "$cmd"
  name="$expect: ${cmd//$'\n'/\\n}"
  if [ "$expect" = allow ] && [ "$rc" -eq 0 ] && [ -z "$out" ]; then
    echo "PASS $name"
  elif [ "$expect" = refuse ] && [ "$rc" -eq 2 ] && [[ "$out" == *"printenv NAME"* && "$out" != *marker-secret* ]]; then
    echo "PASS $name"
  else
    echo "FAIL $name: exit $rc: $out"; failed=1
  fi
done

# A non-Bash tool and broken input are allowed, never refused.
printf '{"tool_name":"Edit","tool_input":{"command":"env"}}' | "$hook" && echo "PASS allow: non-Bash tool" \
  || { echo "FAIL non-Bash tool refused"; failed=1; }
printf 'not json' | "$hook" 2>/dev/null && echo "PASS allow: malformed input" \
  || { echo "FAIL malformed input refused"; failed=1; }
printf '{"tool_name":"Bash","tool_input":{"command":["env"]}}' | "$hook" 2>/dev/null \
  && echo "PASS allow: error inside the hook" || { echo "FAIL hook error refused"; failed=1; }

exit $failed
