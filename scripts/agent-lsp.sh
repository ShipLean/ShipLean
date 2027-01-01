#!/usr/bin/env bash
# Installs what the C# diagnostics hook for Cursor needs (.cursor/hooks.json), on your machine, never in the clone.
# Run it once. See docs/agent-lsp.md.
#
#   bash scripts/agent-lsp.sh           install (exit non-zero on failure)
#   bash scripts/agent-lsp.sh --check   report what is missing; exit non-zero if anything is
#
# It installs claude-roslyn-lsp (pinned below, a global dotnet tool from nuget.org) and the Roslyn server it downloads.
# No sudo. Works with bash 3.2 (macOS default) and Linux/WSL.

VERSION=1.3.0
TOOL="$HOME/.dotnet/tools/claude-roslyn-lsp"
export DOTNET_NOLOGO=1

have() { command -v "$1" >/dev/null 2>&1; }

find_dotnet() {
  if have dotnet; then command -v dotnet; return 0; fi
  local c
  for c in "${DOTNET_ROOT:-/nonexistent}/dotnet" "$HOME/.dotnet/dotnet"; do
    [ -x "$c" ] && { echo "$c"; return 0; }
  done
  return 1
}

pinned() { [ -x "$TOOL" ] && case "$("$TOOL" --version 2>/dev/null)" in "$VERSION" | "$VERSION"+*) true ;; *) false ;; esac; }

check() {
  local missing=0 dn out
  if pinned; then
    echo "OK      claude-roslyn-lsp $VERSION ($TOOL)"
  else
    echo "MISSING claude-roslyn-lsp $VERSION (expected at $TOOL)"
    missing=1
  fi
  if dn=$(find_dotnet) && "$dn" --list-runtimes 2>/dev/null | grep -q '^Microsoft\.NETCore\.App 10\.'; then
    echo "OK      .NET 10 runtime"
  else
    echo "MISSING .NET 10 runtime (install the .NET 10 SDK)"
    missing=1
  fi
  if [ -x "$TOOL" ]; then
    # `doctor` starts Roslyn and talks to it over a Unix socket; a sandboxed agent shell can refuse that.
    if out=$("$TOOL" doctor 2>&1); then
      echo "OK      Roslyn server"
    else
      printf '%s\n' "$out" | tail -5
      echo "MISSING Roslyn server (claude-roslyn-lsp doctor fails; in a sandboxed agent shell, run this in your own terminal)"
      missing=1
    fi
  fi
  [ "$missing" -eq 0 ] && return 0
  echo "Something is missing. Run: bash scripts/agent-lsp.sh"
  return 1
}

install() {
  local dn tmp
  case "$(uname -s 2>/dev/null)" in
    MINGW* | MSYS* | CYGWIN*) echo "Native Windows is not supported; use WSL."; return 1 ;;
  esac
  dn=$(find_dotnet) || { echo "dotnet was not found. Install the .NET 10 SDK."; return 1; }
  if ! pinned; then
    # nuget.org only, never a NuGet.config from the machine or the repo: another feed could otherwise serve a package
    # with the same id and pinned version.
    tmp=$(mktemp -d) || return 1
    printf '<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>\n' >"$tmp/nuget.config"
    "$dn" tool update --tool-path "$HOME/.dotnet/tools" claude-roslyn-lsp --version "$VERSION" --allow-downgrade --configfile "$tmp/nuget.config"
    local rc=$?
    rm -rf "$tmp"
    [ "$rc" -eq 0 ] || return "$rc"
  fi
  # The first start right after the download has been seen to time out, so try once more.
  "$TOOL" install || { echo "Retrying once."; "$TOOL" install || return 1; }
  check
}

case "${1:-}" in
  "") install ;;
  --check) check ;;
  -h | --help) sed -n '2,10p' "$0" ;;
  *) echo "unknown option: $1" >&2; exit 2 ;;
esac
