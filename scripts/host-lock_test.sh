#!/usr/bin/env bash
# Tests for host-lock. Locks live in a temporary HOST_LOCK_DIR, so they never touch the real host locks.
# Usage: scripts/host-lock_test.sh
set -uo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
lock="$here/host-lock"
work="$(mktemp -d)"
export HOST_LOCK_DIR="$work"
leftovers=()
cleanup() {
  local pid
  for pid in "${leftovers[@]}"; do kill "$pid" 2>/dev/null; done
  rm -rf "$work"
}
trap cleanup EXIT
failed=0

check() { # <test name> <condition exit code> <message>
  if [ "$2" -eq 0 ]; then echo "PASS $1"; else echo "FAIL $1: $3"; failed=1; fi
}

# Starts a background sleeper (standing in for an idle compiler server) that outlives the command, and records its pid.
leave_child() { # <pid file>
  printf 'sleep 30 >/dev/null 2>&1 </dev/null & echo $! >%q' "$1"
}

hostLock_WhenCommandLeavesAChildRunning_ShouldReleaseTheLock() {
  "$lock" child 30 -- bash -c "$(leave_child "$work/child.pid")" || return 1
  local child
  child="$(cat "$work/child.pid")"
  leftovers+=("$child")
  kill -0 "$child" 2>/dev/null || { echo "the background child is not running, so the test proves nothing"; return 1; }
  flock -n "$work/host-lock-child.lock" true || { echo "the lock is still held by the child left running"; return 1; }
}

hostLock_WhenPlainFlockLeavesAChildRunning_ShouldShowTheChildHoldsTheLock() {
  # The control case: without -o the same child keeps the lock, which is the bug host-lock exists to prevent.
  flock "$work/plain.lock" bash -c "$(leave_child "$work/plain.pid")" || return 1
  leftovers+=("$(cat "$work/plain.pid")")
  if flock -n "$work/plain.lock" true; then echo "plain flock released the lock, so the first test proves nothing"; return 1; fi
}

hostLock_WhenNameIsDotnet_ShouldUseTheSharedTestLock() {
  # Hold the old lock file by hand, as an agent still running `flock /tmp/shiplean-test.lock` would.
  exec 8>"$work/shiplean-test.lock"
  flock -n 8 || return 1
  # host-lock waits for the lock without limit, so an outer timeout ends the wait.
  timeout 2 "$lock" dotnet 30 -- touch "$work/dotnet-ran"
  local status=$?
  exec 8>&-
  [ "$status" -eq 124 ] && [ ! -e "$work/dotnet-ran" ] ||
    { echo "expected host-lock dotnet to wait on shiplean-test.lock, got $status"; return 1; }
  "$lock" dotnet 30 -- touch "$work/dotnet-ran" && [ -e "$work/dotnet-ran" ]
}

hostLock_WhenCommandFails_ShouldExitWithItsStatus() {
  "$lock" status 30 -- bash -c 'exit 7'
  local status=$?
  [ "$status" -eq 7 ] || { echo "expected 7, got $status"; return 1; }
}

hostLock_WhenCommandOverrunsTheTimeout_ShouldExit124() {
  "$lock" slow 1 -- sleep 10
  local status=$?
  [ "$status" -eq 124 ] || { echo "expected 124, got $status"; return 1; }
}

hostLock_WhenUsageIsWrong_ShouldExit2WithoutRunning() {
  local status args
  for args in "x 30 true" "x 30 -- " "x abc -- true" "../x 30 -- true" "x 0 -- true"; do
    # shellcheck disable=SC2086
    "$lock" $args 2>/dev/null
    status=$?
    [ "$status" -eq 2 ] || { echo "'host-lock $args' exited $status, expected 2"; return 1; }
  done
}

for t in hostLock_WhenCommandLeavesAChildRunning_ShouldReleaseTheLock \
  hostLock_WhenPlainFlockLeavesAChildRunning_ShouldShowTheChildHoldsTheLock \
  hostLock_WhenNameIsDotnet_ShouldUseTheSharedTestLock hostLock_WhenCommandFails_ShouldExitWithItsStatus \
  hostLock_WhenCommandOverrunsTheTimeout_ShouldExit124 hostLock_WhenUsageIsWrong_ShouldExit2WithoutRunning; do
  "$t"
  check "$t" $? "see output above"
done
exit $failed
