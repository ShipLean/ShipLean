#!/usr/bin/env bash
# Table-driven tests for refuse-scripted-edits.py: each case feeds a Bash tool-input JSON to the hook, run in a scratch
# git repo, and checks it is allowed (exit 0) or refused (exit 2, naming the file and the Edit tool).
# Usage: scripts/agent-hooks/refuse-scripted-edits_test.sh
set -uo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
hook="$here/refuse-scripted-edits.py"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failed=0

# A repo with tracked files, an untracked file and an ignored build folder.
repo="$work/repo"
mkdir -p "$repo/src/pages" "$repo/bin"
git -C "$repo" init -q
printf 'export const a = 1;\n' >"$repo/src/pages/PromptDetail.spec.tsx"
printf 'export const ids = {};\n' >"$repo/src/testIds.ts"
printf 'bin/\n' >"$repo/.gitignore"
git -C "$repo" add .
git -C "$repo" -c user.email=t@t -c user.name=t commit -qm init
printf 'scratch\n' >"$repo/notes.txt"
printf 'built\n' >"$repo/bin/out.dll"

# Each row: expected outcome (allow|refuse), then the command exactly as an agent would send it.
cases=(
  # Refused: in-place writers aimed at tracked files.
  refuse "python3 -c \"open('src/testIds.ts', 'w').write('')\""
  refuse "python3 -c 'import pathlib; pathlib.Path(\"src/testIds.ts\").write_text(\"x\")'"
  refuse "python3 - <<'EOF'
with open('src/pages/PromptDetail.spec.tsx', mode='a') as f:
    f.write('x')
EOF"
  refuse "node -e \"require('fs').writeFileSync('src/testIds.ts', '')\""
  refuse "sed -i 's/a = 1/a = 2/' src/pages/PromptDetail.spec.tsx"
  refuse "sed -Ei.bak 's/a/b/' src/testIds.ts"
  refuse "perl -pi -e 's/a/b/' src/testIds.ts"
  refuse "echo x > src/testIds.ts"
  refuse "echo x >> src/testIds.ts"
  refuse "cat src/testIds.ts | tee -a src/testIds.ts"
  refuse "cat > src/testIds.ts <<'EOF'
export const ids = {};
EOF"
  refuse "cd src && echo x > testIds.ts"
  refuse "sed -i 's/a/b/' src/*.ts"
  refuse "echo x > $repo/src/testIds.ts"
  # Allowed: reads, /tmp, untracked and ignored files, git commands, fd duplication, things it cannot resolve.
  allow "cat src/testIds.ts"
  allow "echo hi > /tmp/x"
  allow "git diff > /tmp/d.patch"
  allow "git show HEAD:src/testIds.ts > src/testIds.ts"
  allow "dotnet build 2>&1 | tail -20"
  allow "ls > /dev/null 2>&1"
  allow "echo x >> notes.txt"
  allow "echo x > bin/out.dll"
  allow "echo x > new-file.txt"
  allow "sed -n 's/a/b/p' src/testIds.ts"
  allow "python3 -c \"print(open('src/testIds.ts').read())\""
  allow "python3 -c \"open('src/testIds.ts', 'r').read()\""
  allow "python3 -c \"open('/tmp/out.txt', 'w').write('x')\""
  allow "python3 -c 'print(1 > 2)'"
  allow "echo 'a > src/testIds.ts'"
  allow "f=src/testIds.ts; echo x > \$f"
  allow "dotnet test | tee /tmp/test.log"
  allow "grep -rn foo src # > src/testIds.ts"
)

run_hook() { # <command> -> sets rc and err
  local json
  json="$(python3 -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[1]},"cwd":sys.argv[2]}))' "$1" "$repo")"
  err="$(printf '%s' "$json" | "$hook" 2>&1 >/dev/null)"
  rc=$?
}

i=0
while [ "$i" -lt "${#cases[@]}" ]; do
  expect="${cases[$i]}" cmd="${cases[$((i + 1))]}"
  i=$((i + 2))
  run_hook "$cmd"
  name="$expect: $(printf '%s' "$cmd" | head -1)"
  if [ "$expect" = allow ]; then
    if [ "$rc" -eq 0 ]; then echo "PASS $name"; else echo "FAIL $name: exit $rc: $err"; failed=1; fi
  else
    if [ "$rc" -eq 2 ] && [[ "$err" == *"src/"*"Edit tool"* || "$err" == *"testIds.ts"*"Edit tool"* ]]; then
      echo "PASS $name"
    else
      echo "FAIL $name: exit $rc: $err"; failed=1
    fi
  fi
done

# The refused command never ran, so the tracked file is unchanged (the hook only reads).
[ "$(cat "$repo/src/testIds.ts")" = "export const ids = {};" ] || { echo "FAIL tracked file changed"; failed=1; }

# A non-Bash tool and broken input are allowed, never refused.
printf '{"tool_name":"Edit","tool_input":{"file_path":"src/testIds.ts"}}' | "$hook" && echo "PASS allow: non-Bash tool" \
  || { echo "FAIL non-Bash tool refused"; failed=1; }
printf 'not json' | "$hook" 2>/dev/null && echo "PASS allow: malformed input" \
  || { echo "FAIL malformed input refused"; failed=1; }

exit $failed
