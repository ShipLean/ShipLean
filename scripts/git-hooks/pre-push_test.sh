#!/usr/bin/env bash
# Tests for the pre-push hook. Each test pushes to its own temporary bare remote; nothing touches this clone.
# Usage: scripts/git-hooks/pre-push_test.sh
set -uo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failed=0
export GIT_AUTHOR_NAME=test GIT_AUTHOR_EMAIL=test@example.com GIT_COMMITTER_NAME=test GIT_COMMITTER_EMAIL=test@example.com

# A bare remote with one commit on main, and two clones of it using the hook.
make_remote() { # <name>
  local dir="$work/$1"
  git init -q --bare -b main "$dir/remote.git"
  git init -q -b main "$dir/seed"
  git -C "$dir/seed" commit -q --allow-empty -m base
  git -C "$dir/seed" push -q "$dir/remote.git" main
  local c
  for c in a b; do
    git clone -q "$dir/remote.git" "$dir/$c"
    git -C "$dir/$c" config core.hooksPath "$here"
  done
}

remote_tip() { git -C "$work/$1/remote.git" rev-parse main; }

commit_file() { # <clone> <file> <content>
  printf '%s\n' "$3" >"$1/$2"
  git -C "$1" add "$2" && git -C "$1" commit -q -m "$2: $3"
}

check() { # <test name> <condition exit code> <message>
  if [ "$2" -eq 0 ]; then echo "PASS $1"; else echo "FAIL $1: $3"; failed=1; fi
}

push_WhenPullRebaseStoppedOnConflict_ShouldRefuseAndLeaveRemoteUnchanged() {
  make_remote rebase
  local a="$work/rebase/a" b="$work/rebase/b"
  commit_file "$a" file.txt from-a
  git -C "$a" push -q origin main 2>/dev/null || { echo "setup push from a failed"; return 1; }
  # The first commit replays cleanly and the second conflicts, so without the hook HEAD:main would send the first alone.
  commit_file "$b" other.txt from-b-1
  commit_file "$b" file.txt from-b-2
  if git -C "$b" pull -q --rebase origin main >/dev/null 2>&1; then echo "expected the rebase to stop on a conflict"; return 1; fi
  local before out
  before="$(remote_tip rebase)"
  if out="$(git -C "$b" push origin HEAD:main 2>&1)"; then echo "push succeeded during a rebase: $out"; return 1; fi
  case "$out" in *"rebase is stopped"*) ;; *) echo "refusal did not name the rebase: $out"; return 1 ;; esac
  [ "$(remote_tip rebase)" = "$before" ] || { echo "the remote changed"; return 1; }
}

push_WhenBehindRemoteBranch_ShouldRefuseWithRebaseCommand() {
  make_remote behind
  local a="$work/behind/a" b="$work/behind/b"
  commit_file "$a" a.txt one
  git -C "$a" push -q origin main 2>/dev/null || { echo "setup push from a failed"; return 1; }
  commit_file "$b" b.txt two
  local before out
  before="$(remote_tip behind)"
  if out="$(git -C "$b" push origin main 2>&1)"; then echo "push succeeded while behind: $out"; return 1; fi
  case "$out" in *"git pull --rebase origin main"*) ;; *) echo "refusal did not print the rebase command: $out"; return 1 ;; esac
  [ "$(remote_tip behind)" = "$before" ] || { echo "the remote changed"; return 1; }
}

push_WhenAheadOfRemoteBranch_ShouldSucceed() {
  make_remote ahead
  local a="$work/ahead/a"
  commit_file "$a" a.txt one
  git -C "$a" push -q origin main 2>&1 || { echo "push ahead of the remote was refused"; return 1; }
  [ "$(remote_tip ahead)" = "$(git -C "$a" rev-parse HEAD)" ]
}

push_WhenNewBranchOrDeletion_ShouldSucceed() {
  make_remote newbranch
  local a="$work/newbranch/a"
  git -C "$a" switch -q -c feature
  commit_file "$a" f.txt one
  git -C "$a" push -q origin feature 2>&1 || { echo "push of a new branch was refused"; return 1; }
  git -C "$a" push -q origin --delete feature 2>&1 || { echo "deleting a branch was refused"; return 1; }
}

for t in push_WhenPullRebaseStoppedOnConflict_ShouldRefuseAndLeaveRemoteUnchanged \
  push_WhenBehindRemoteBranch_ShouldRefuseWithRebaseCommand push_WhenAheadOfRemoteBranch_ShouldSucceed \
  push_WhenNewBranchOrDeletion_ShouldSucceed; do
  "$t"
  check "$t" $? "see output above"
done
exit $failed
