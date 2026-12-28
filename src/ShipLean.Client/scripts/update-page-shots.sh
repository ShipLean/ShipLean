#!/usr/bin/env bash
# Regenerate (or verify) the page-screenshot baselines inside the CI image, the only place they are comparable.
#
#   scripts/update-page-shots.sh [spec…]            regenerate: --update-snapshots=all, then fix file ownership
#   scripts/update-page-shots.sh --verify [spec…]   compare only, three repeats each (the 3× stability proof)
#
#   --sheet                after the run, write one contact sheet per spec to test-results/page-shot-sheets/<spec>.png:
#                          every shot's light, dark and phone (the .phone.spec.tsx twin, which joins the run) baselines
#                          side by side, with missing twins listed (scripts/page-shot-sheet.mjs). Read that one PNG.
#                          A regenerate also writes <spec>.retakes.png there for each spec whose baselines now differ
#                          from HEAD: only the changed shots, each as old baseline, new shot and pixel diff. Look at
#                          every one before you report a retake done.
#   --mockup <png>         with --sheet: add a mock-up to the contact sheet, on the row of the shot it is named after
#                          (<shot>.light.png). A path from the repo root (design/screens/…) or any other file, such as
#                          a download. Repeatable.
#   --changed <base>       the specs, and the specs of the -snapshots/ baselines, changed in `git diff <base>...HEAD`
#                          (e.g. --sheet --changed origin/feat/123-thing), on top of any specs given.
#
# A spec is a path under src/ShipLean.Client (src/pages/screenshots/account.spec.tsx) or a bare slice name (account).
# No spec runs every page-screenshot spec. Safe to run from several worktrees at once: each run is its own throwaway
# container with its own node_modules; only the pnpm store (a content-addressed, lock-guarded cache) is shared, in the
# named volume shiplean-pnpm-store. Env: PAGE_SHOTS_WORKERS (default 2).
set -euo pipefail

IMAGE=mcr.microsoft.com/playwright:v1.62.0-resolute
STORE_VOLUME=shiplean-pnpm-store

client_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
repo_root=$(cd "$client_dir/../.." && pwd)
# The pnpm workspace is rooted at src/: its package.json pins pnpm.
pnpm_version=$(sed -n 's/.*"packageManager": "pnpm@\([^"]*\)".*/\1/p' "$repo_root/src/package.json")
[ -n "$pnpm_version" ] || { echo "no packageManager pnpm@… in src/package.json" >&2; exit 1; }

mode=update
sheet=false
changed=
specs=()
mockups=()
while [ $# -gt 0 ]; do
  arg=$1
  shift
  case "$arg" in
    --verify) mode=verify ;;
    --sheet) sheet=true ;;
    --changed|--mockup)
      [ $# -gt 0 ] || { echo "$arg needs a value" >&2; exit 2; }
      if [ "$arg" = --changed ]; then
        changed=$1
      elif [ -f "$repo_root/$1" ]; then
        mockups+=("$repo_root/$1")
      elif [ -f "$1" ]; then
        mockups+=("$1")
      else
        echo "no such mock-up: $1 (a path from the repo root, or any other file)" >&2
        exit 2
      fi
      shift
      ;;
    -*) echo "unknown option $arg" >&2; exit 2 ;;
    */*) specs+=("$arg") ;;
    *) name=${arg%.tsx}; name=${name%.spec}; specs+=("src/pages/screenshots/$name.spec.tsx") ;;
  esac
done
[ ${#mockups[@]} -eq 0 ] || $sheet || { echo "--mockup needs --sheet" >&2; exit 2; }

if [ -n "$changed" ]; then
  rel_client=${client_dir#"$repo_root"/}
  found=0
  while IFS= read -r file; do
    file=${file#"$rel_client"/}
    case "$file" in
      *.spec.tsx-snapshots/*.png) spec=${file%%-snapshots/*} ;;
      *.spec.tsx) spec=$file ;;
      *) continue ;;
    esac
    # A deleted spec has nothing left to run.
    [ -e "$client_dir/$spec" ] || continue
    found=1
    [[ " ${specs[*]} " == *" $spec "* ]] || specs+=("$spec")
  done < <(git -C "$repo_root" diff --name-only "$changed...HEAD" -- "$rel_client")
  if [ $found -eq 0 ] && [ ${#specs[@]} -eq 0 ]; then
    echo "no specs or baselines changed in $changed...HEAD" >&2
    exit 0
  fi
fi

# A path that matches nothing would be skipped silently by Playwright, and --verify would pass on the rest.
for spec in "${specs[@]}"; do
  [ -e "$client_dir/$spec" ] || { echo "no such spec: $spec" >&2; exit 2; }
done
[ ${#specs[@]} -gt 0 ] || specs=(src/pages/screenshots)

# A sheet shows a spec next to its phone twin (and the other way round), so the twin runs too and the sheet is current.
if $sheet; then
  for spec in "${specs[@]}"; do
    case "$spec" in
      *.phone.spec.tsx) twin=${spec%.phone.spec.tsx}.spec.tsx ;;
      *.spec.tsx) twin=${spec%.spec.tsx}.phone.spec.tsx ;;
      *) continue ;;
    esac
    [ -e "$client_dir/$twin" ] || continue
    [[ " ${specs[*]} " == *" $twin "* ]] || specs+=("$twin")
  done
fi

if [ "$mode" = verify ]; then
  pw_args="--repeat-each=3"
else
  pw_args="--update-snapshots=all"
fi

rel_client=${client_dir#"$repo_root"/}

# What the sheet needs from outside the mounted checkout, mounted read-only at /sheet-input: copies of the mock-ups, and
# the baselines as they are at HEAD. Those are read here because a worktree's git folder is not in the container, and
# kept out of test-results/ because Playwright empties it when a run starts.
sheet_input=$(mktemp -d)
trap 'rm -rf "$sheet_input"' EXIT
sheet_args=()
for i in "${!mockups[@]}"; do
  # A folder each, so two mock-ups may share a name.
  mkdir -p "$sheet_input/mockups/$i"
  cp -- "${mockups[$i]}" "$sheet_input/mockups/$i/"
  sheet_args+=(--mockup "/sheet-input/mockups/$i/$(basename -- "${mockups[$i]}")")
done
if $sheet && [ "$mode" = update ]; then
  mkdir "$sheet_input/before"
  old=()
  for spec in "${specs[@]}"; do
    [ -d "$client_dir/$spec" ] || spec=$spec-snapshots
    # A new spec has no baselines at HEAD.
    if git -C "$repo_root" cat-file -e "HEAD:$rel_client/$spec" 2>/dev/null; then old+=("$spec"); fi
  done
  if [ ${#old[@]} -gt 0 ]; then
    git -C "$repo_root" archive "HEAD:$rel_client" -- "${old[@]}" | tar -x -C "$sheet_input/before"
  fi
  sheet_args+=(--before /sheet-input/before)
fi

docker volume create "$STORE_VOLUME" >/dev/null

docker run --rm \
  -e CI=true \
  -e PNPM_VERSION="$pnpm_version" \
  -e PW_ARGS="$pw_args --workers=${PAGE_SHOTS_WORKERS:-2}" \
  -e SHEET="$sheet" \
  -e SPEC_COUNT="${#specs[@]}" \
  -e HOST_UID="$(id -u)" -e HOST_GID="$(id -g)" \
  -v "$repo_root":/w \
  -v /w/src/node_modules \
  -v /w/"$rel_client"/node_modules \
  -v /w/src/ShipLean.Core.Client/node_modules \
  -v "$STORE_VOLUME":/pnpm-store \
  -v "$sheet_input":/sheet-input:ro \
  -w /w/"$rel_client" \
  "$IMAGE" bash -c '
    status=0
    specs=("${@:1:$SPEC_COUNT}")
    sheet_args=("${@:$((SPEC_COUNT + 1))}")
    {
      npm install -g --silent "pnpm@$PNPM_VERSION" &&
      pnpm config set store-dir /pnpm-store --location=global &&
      pnpm install --frozen-lockfile --prefer-offline --filter shiplean-client...
    } || status=$?
    if [ $status -eq 0 ]; then
      pnpm exec playwright test -c playwright-ct.config.ts "${specs[@]}" $PW_ARGS || status=$?
      # A sheet after a failed run still shows what is there, and lists what is missing.
      if [ "$SHEET" = true ]; then
        node scripts/page-shot-sheet.mjs "${sheet_args[@]}" "${specs[@]}" || status=$?
      fi
    fi
    chown -R "$HOST_UID:$HOST_GID" playwright/.cache test-results playwright-report src 2>/dev/null || true
    exit $status
  ' bash "${specs[@]}" "${sheet_args[@]}"
