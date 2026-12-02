#!/usr/bin/env bash
# Tests for build-edited-project.sh. The .cs case runs a real build of src/ShipLean.Core, so the solution must have
# been restored and built once in this worktree (`dotnet build src/ShipLean.slnx -c Release`).
# Usage: scripts/agent-hooks/build-edited-project_test.sh
set -uo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
hook="$here/build-edited-project.sh"
probe="$repo/src/ShipLean.Core/HookProbe$$.cs"
trap 'rm -f "$probe"' EXIT
failed=0

check() { # <test name> <condition exit code> <message>
  if [ "$2" -eq 0 ]; then echo "PASS $1"; else echo "FAIL $1: $3"; failed=1; fi
}

hook_json() { # <file path>
  python3 -c 'import json, sys; print(json.dumps({"tool_name": "Edit", "tool_input": {"file_path": sys.argv[1]}, "cwd": sys.argv[2]}))' "$1" "$repo"
}

hook_WhenFileIsMarkdown_ShouldExitWithoutBuilding() {
  local start out rc
  start=$SECONDS
  out="$(hook_json "$repo/AGENTS.md" | "$hook" 2>&1)"
  rc=$?
  [ "$rc" -eq 0 ] || { echo "exit $rc: $out"; return 1; }
  [ -z "$out" ] || { echo "printed output: $out"; return 1; }
  [ $((SECONDS - start)) -lt 3 ] || { echo "took $((SECONDS - start))s, so it built"; return 1; }
}

hook_WhenCsFileOutsideSrc_ShouldExitWithoutBuilding() {
  local out rc
  out="$(hook_json "$repo/scripts/Nothing.cs" | "$hook" 2>&1)"
  rc=$?
  [ "$rc" -eq 0 ] && [ -z "$out" ] || { echo "exit $rc: $out"; return 1; }
}

hook_WhenInputIsNotJson_ShouldExitZero() {
  printf 'not json' | "$hook" >/dev/null 2>&1 || { echo "exit $?"; return 1; }
}

hook_WhenEditAddsEmptyClass_ShouldExitTwoWithS2094() {
  [ -f "$repo/src/ShipLean.Core/obj/project.assets.json" ] \
    || { echo "src/ShipLean.Core is not restored: build the solution once first"; return 1; }
  printf 'namespace ShipLean.Core;\n\npublic sealed class HookProbe%s\n{\n}\n' "$$" >"$probe"
  local err rc
  err="$(hook_json "$probe" | "$hook" 2>&1 >/dev/null)"
  rc=$?
  [ "$rc" -eq 2 ] || { echo "exit $rc: $err"; return 1; }
  [[ "$err" == *S2094* ]] || { echo "no S2094 on stderr: $err"; return 1; }
}

for t in hook_WhenFileIsMarkdown_ShouldExitWithoutBuilding hook_WhenCsFileOutsideSrc_ShouldExitWithoutBuilding \
  hook_WhenInputIsNotJson_ShouldExitZero hook_WhenEditAddsEmptyClass_ShouldExitTwoWithS2094; do
  msg="$("$t")"
  check "$t" $? "$msg"
done

exit $failed
