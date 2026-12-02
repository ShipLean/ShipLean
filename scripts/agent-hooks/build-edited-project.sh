#!/usr/bin/env bash
# Claude Code PostToolUse hook for Edit|Write|MultiEdit: build the C# project an edit touched and hand its errors
# straight back to the agent, so an analyzer rule reports itself on the edit that broke it (SHIP-2446) instead of at
# the next full solution build.
#
# Input: the hook JSON on stdin ({"tool_input": {"file_path": ...}, "cwd": ...}).
# Output: exit 0 when the file is not src/**/*.cs or the project builds; exit 2 with the error lines on stderr when it
# fails (Claude Code gives stderr of exit 2 to the model). When the project cannot be built on its own yet (never
# restored, or its references never built), it exits 0 and tells the agent through additionalContext to build once.
#
# The build is `dotnet build <csproj> -c Release --no-restore --no-dependencies --disable-build-servers`, run through
# scripts/host-lock like every other build on the shared host. BUILD_EDITED_LOCK_WAIT (default 170) caps the wait for
# the lock plus the build, under the hook's 180 s timeout; when it runs out the edit is let through unchecked.
set -uo pipefail

repo="$(cd "$(dirname "$0")/../.." && pwd)"
input="$(cat)"

file="$(printf '%s' "$input" | python3 -c '
import json, os, sys
try:
    data = json.load(sys.stdin)
except ValueError:
    sys.exit(0)
path = (data.get("tool_input") or {}).get("file_path") or ""
if path and not os.path.isabs(path):
    path = os.path.join(data.get("cwd") or ".", path)
print(os.path.normpath(path) if path else "")
' 2>/dev/null)"

case "$file" in
  "$repo"/src/*.cs) ;;
  *) exit 0 ;;
esac
[ -f "$file" ] || exit 0

# The nearest project file at or above the edited file, inside src/.
dir="$(dirname "$file")"
csproj=""
while [ "$dir" != "$repo" ] && [ "${dir#"$repo"/src}" != "$dir" ]; do
  csproj="$(find "$dir" -maxdepth 1 -name '*.csproj' -print -quit)"
  [ -n "$csproj" ] && break
  dir="$(dirname "$dir")"
done
[ -n "$csproj" ] || exit 0

tell_agent() { # <message>: non-blocking context for the model
  python3 -c 'import json, sys; print(json.dumps({"hookSpecificOutput": {"hookEventName": "PostToolUse", "additionalContext": sys.argv[1]}}))' "$1"
  exit 0
}

name="$(basename "$csproj" .csproj)"
need_first_build="build-edited-project hook: $name was not checked because it has not been built in this worktree yet. Run 'dotnet build src/ShipLean.slnx -c Release' once (through scripts/host-lock); after that every C# edit is built and its analyzer errors come back here."
[ -f "$(dirname "$csproj")/obj/project.assets.json" ] || tell_agent "$need_first_build"

# The host's build env (SDK on PATH, DOTNET_CLI_HOME away from the root-owned ~/.nuget) when there is one.
env_file="${SHIPLEAN_ENV_FILE:-$HOME/.local/shiplean-env.sh}"
# shellcheck disable=SC1090
[ -f "$env_file" ] && . "$env_file"
command -v dotnet >/dev/null 2>&1 || exit 0

wait="${BUILD_EDITED_LOCK_WAIT:-170}"
out="$(timeout "$wait" "$repo/scripts/host-lock" dotnet "$wait" -- \
  dotnet build "$csproj" -c Release --no-restore --no-dependencies --disable-build-servers -nologo -tl:off \
  -clp:NoSummary 2>&1)"
rc=$?
[ "$rc" -eq 0 ] && exit 0
[ "$rc" -eq 124 ] && tell_agent "build-edited-project hook: $name was not checked: the build lock or the build took over ${wait}s."

errors="$(printf '%s\n' "$out" | grep -E ': error [A-Z]+[0-9]+' | sed -E "s# \[[^]]*\.csproj[^]]*\]\$##; s#$repo/##" | sort -u)"
# A reference that was never built (CS0006) or a missing assets file is not the edit's fault.
if printf '%s\n' "$errors" | grep -qE 'error (CS0006|NETSDK1004)'; then tell_agent "$need_first_build"; fi
[ -n "$errors" ] || errors="$(printf '%s\n' "$out" | tail -20)"

{
  echo "dotnet build $name -c Release failed after this edit; fix these before going on:"
  printf '%s\n' "$errors" | head -40
} >&2
exit 2
