#!/usr/bin/env bash
# Regenerate the reference screenshots: screens/<name>.<theme>.png at 1440×900, 2× scale.
# Usage: design/screenshots.sh [screen-name ...]   (default: every screens/*.html, plus the variants below)
# Needs a headless Chrome/Chromium. Set CHROME to its path if it isn't on PATH.
# --disable-dev-shm-usage below: in Docker (64 MB /dev/shm) Chrome --screenshot never exits without it (SHIP-1893). In the Playwright image: CHROME=/ms-playwright/chromium-1234/chrome-linux64/chrome (path moves with the image).
set -euo pipefail
cd "$(dirname "$0")/screens"

chrome="${CHROME:-}"
if [[ -z "$chrome" ]]; then
  for c in google-chrome chromium chromium-browser chrome-headless-shell; do
    if command -v "$c" >/dev/null; then chrome="$c"; break; fi
  done
fi
[[ -n "$chrome" ]] || { echo "No Chrome found; set CHROME=/path/to/chrome" >&2; exit 1; }

# Variants: another state of one screen, shot under its own name.
declare -A variants=(
  [taskboard-people]="taskboard.html?view=people"
  [taskboard-settings]="taskboard.html?dialog=settings"
  [taskboard-settings-story]="taskboard.html?dialog=settings&ftype=story"
  [taskboard-styles]="taskboard.html?dialog=settings&pane=styles"
  [backlog-tree]="backlog.html?tree"
  [backlog-selected]="backlog.html?state=selected"
  [backlog-paste]="backlog.html?state=paste"
  [backlog-modal]="backlog.html?state=modal"
  [backlog-add]="backlog.html?state=add"
  [backlog-queue]="backlog.html?state=queue"
  [backlog-keys]="backlog.html?state=keys"
  [planning-selected]="planning.html?state=selected"
  [planning-drag]="planning.html?state=drag"
  [planning-over]="planning.html?pull=6"
  [planning-row-changed]="planning.html?state=conflict"
  [features-epics]="features.html?level=epics"
  [features-board-lanes]="features-board.html?lanes=epic&open=SHIP-101"
  [epics-board]="features-board.html?level=epics&open=SHIP-90"
  [features-board-done-confirm]="features-board.html?confirm=SHIP-102"
  [work-item-bug]="work-item.html?key=SHIP-153"
  [import-key]="import.html?step=3"
  [import-run]="import.html?step=5&run=errors"
  [board-settings-styles]="board-settings.html?pane=styles"
  [signin-error]="signin.html?state=error"
  [signin-change]="signin.html?state=change"
  [signin-no-projects]="signin.html?state=no-projects"
  [instance-general]="instance.html?tab=general"
  [instance-projects]="instance.html?tab=projects"
  [profile-photo]="profile.html?photo"
  [user-menu]="backlog.html?usermenu"
  [feature-blocked]="feature.html?band=blocked"
  [feature-parked]="feature.html?band=parked"
  [feature-state-menu]="feature.html?menu=state"
  [feature-status-edit]="feature.html?band=edit"
  [feature-edit]="feature.html?edit"
  [feature-drop]="feature.html?drop"
  [feature-link-og]="feature.html?addlink=og"
  [feature-link-github]="feature.html?addlink=github"
  [feature-link-private]="feature.html?addlink=private"
  [attachment-source]="attachment.html?view=source"
  [features-new]="features.html?dialog=new"
  [feature-board-parent]="feature-board.html?key=SHIP-103"
  [feature-board-people]="feature-board.html?key=SHIP-103&view=people"
  [sprint-retro-items]="sprint-retro.html?view=items"
  [sprint-retro-decide]="sprint-retro.html?decide=open"
  [retro-item-editing]="retro-item.html?key=SHIP-104&adding=SHIP-104:bad&why=R-312.4"
  [retro-item-new-action]="retro-item.html?dialog=action"
  [retro-insights-weeks]="retro-insights.html?range=w6"
  [retro-insights-status-tip]="retro-insights.html?tip=status"
  [feature-retros]="feature.html?retros"
  [work-item-action]="work-item.html?key=SHIP-188"
  [retros-search]="retros.html?q=screenshot"
  [retro-insights-actions]="retro-insights.html?view=actions"
  [retro-insights-impact]="retro-insights.html?view=impact"
  [sprint-demo-closable]="sprint-demo.html?state=closable"
  [sprint-demo-none]="sprint-demo.html?state=none"
  [sprint-demo-requested]="sprint-demo.html?state=requested"
  [sprint-demo-blocked]="sprint-demo.html?state=blocked"
  [sprint-demo-working]="sprint-demo.html?state=working"
  [sprint-demo-failed]="sprint-demo.html?state=failed"
  [sprint-demo-youtube-unlisted]="sprint-demo.html?state=youtube-unlisted"
  [sprint-demo-youtube-private]="sprint-demo.html?state=youtube-private"
  [sprint-demo-youtube-failed]="sprint-demo.html?state=youtube-failed"
  [settings-demos]="settings.html?tab=demos"
  [settings-demos-logo]="settings.html?tab=demos&brand=logo"
  [settings-demos-logo-refused]="settings.html?tab=demos&brand=refused"
  [settings-demos-tokens-refused]="settings.html?tab=demos&brand=tokens-refused"
  [settings-demos-yt-off]="settings.html?tab=demos&yt=off"
  [settings-demos-yt-connect]="settings.html?tab=demos&yt=connect"
  [settings-demos-yt-pending]="settings.html?tab=demos&yt=pending"
  [settings-demos-yt-refused]="settings.html?tab=demos&yt=refused"
  [settings-demos-yt-connected]="settings.html?tab=demos&yt=connected"
  [prompts-edit]="prompts.html?state=edit&prompt=lead.md"
  [prompts-tags]="prompts.html?state=tags&prompt=brief.md"
  [prompts-custom]="prompts.html?state=custom&prompt=brief.md"
  [prompts-merge]="prompts.html?state=merge&prompt=code_reviewer.md"
  [prompts-revert]="prompts.html?state=revert&prompt=brief.md"
  [prompts-history]="prompts.html?state=history&prompt=brief.md"
  [prompts-assembled]="prompts.html?state=assembled&prompt=brief.md"
  [prompts-member]="prompts.html?state=member&prompt=code_reviewer.md"
  [prompts-search]="prompts.html?state=search&q=task_key"
  [prompts-single]="prompts.html?prompt=work.md"
  [instance-integrations]="instance.html?tab=integrations"
  # Decisions and questions on the work item page (SHIP-922)
  [decisions-change]="decisions.html?state=change"
  [decisions-settled-change]="decisions.html?state=settled-change"
  [decisions-history]="decisions.html?state=history"
  [decisions-reply]="decisions.html?state=reply"
  [decisions-folded]="decisions.html?state=folded"
  [decisions-empty]="decisions.html?state=empty"
  [decisions-feature]="decisions.html?state=feature"
  # SHIP-907: Health on Features (S5) and Your profile › Signed-in devices
  [feature-health-menu]="feature.html?menu=health"
  [feature-health-none]="feature.html?health=none"
  [features-board-compact]="features-board.html?compact"
  [features-board-health-filter]="features-board.html?fhealth=risk"
  [profile-devices]="profile.html?at=sessions"
  [profile-devices-signout]="profile.html?at=sessions&devout=px"
  [profile-devices-none]="profile.html?at=sessions&devices=0"
  # SHIP-1460: Task changes (the diff and code comments on a Task or Bug; desktop only)
  [task-changes-task]="task-changes.html?view=task"
  [task-changes-bug]="task-changes.html?view=task&item=bug"
  [task-changes-empty]="task-changes.html?view=task&state=empty"
  [task-changes-compose]="task-changes.html?view=review&state=compose"
  [task-changes-commits]="task-changes.html?view=review&state=commits"
  [task-changes-split]="task-changes.html?view=review&state=split"
  [task-changes-request]="task-changes.html?view=review&state=request"
  [task-changes-approve]="task-changes.html?view=review&state=approve"
  [task-changes-outdated]="task-changes.html?view=review&state=outdated"
  [task-changes-noaccess]="task-changes.html?view=review&state=noaccess"
  # SHIP-1463: Agent runs (traces and logs of the agents that did a Task; desktop only)
  [agent-runs-task]="agent-runs.html?view=task"
  [agent-runs-empty]="agent-runs.html?view=task&state=empty"
  [agent-runs-down]="agent-runs.html?view=task&state=down"
  [agent-runs-zoom]="agent-runs.html?view=run&state=zoom"
  [agent-runs-errors]="agent-runs.html?view=run&state=errors"
  [agent-runs-permission]="agent-runs.html?view=run&state=permission"
  [agent-runs-edit]="agent-runs.html?view=run&state=edit"
  [agent-runs-hidden]="agent-runs.html?view=run&state=hidden"
  [agent-runs-openai]="agent-runs.html?view=run&run=openai"
  [agent-runs-cursor]="agent-runs.html?view=run&run=cursor"
  [agent-runs-truncated]="agent-runs.html?view=run&state=truncated"
  [agent-runs-expired]="agent-runs.html?view=run&state=expired"
  # SHIP-1465: Feature timeline
  [feature-timeline-summary]="feature.html?timeline"
  [feature-timeline-selected]="feature-timeline.html?select=SHIP-192"
  [feature-timeline-running]="feature-timeline.html?key=SHIP-101"
  [feature-timeline-people]="feature-timeline.html?key=SHIP-101&group=people"
  [feature-timeline-days]="feature-timeline.html?zoom=days&select=SHIP-198"
  [feature-timeline-json]="feature-timeline.html?view=json"
  # SHIP-1398: Inspection (lead time, escaping bugs, cost)
  [inspection-leadtime]="inspection.html?view=leadtime"
  [inspection-leadtime-feature]="inspection.html?view=leadtime&cut=feature"
  [inspection-period]="inspection.html?view=period&p=s23"
  [inspection-period-features]="inspection.html?view=period&p=s23&tab=features"
  [inspection-quality]="inspection.html?view=quality"
  [inspection-cost]="inspection.html?view=cost"
  [inspection-weeks]="inspection.html?view=leadtime&cadence=weeks"
  [inspection-no-backfill]="inspection.html?coverage=low"
  [inspection-wave1]="inspection.html?wave=1"
  [inspection-json]="inspection.html?view=json"
  # SHIP-2339: Meetings (meetings.html is the list, meeting.html one meeting)
  [meetings-unlinked]="meetings.html?unlinked"
  [meetings-nomatch]="meetings.html?nomatch"
  [meetings-empty]="meetings.html?empty"
  [meetings-off]="meetings.html?off"
  [meeting-open]="meeting.html?open"
  [meeting-new]="meeting.html?key=SHIP-183"
  [meeting-match]="meeting.html?resolve"
  [meeting-redact]="meeting.html?edit"
  [meeting-redact-confirm]="meeting.html?confirm"
  [meeting-redacted]="meeting.html?redacted"
  [feature-meetings]="feature.html?links&meetings"
  [settings-meetings]="settings.html?tab=general&meetings&off"
  # SHIP-2459: first-time help (project-note.js). The project note, the first-project welcome, the creator's checklist,
  # the ⓘ that reopens it, and the five section welcomes. ?me=lee is a member opening SHIP for the first time.
  [welcome-project]="backlog.html?pnote=card&me=lee"
  [welcome-first]="backlog.html?pnote=first&me=lee"
  [welcome-setup]="backlog.html?empty&pnote=setup"
  [welcome-info]="backlog.html?pnote=info&me=lee"
  [welcome-sprints]="sprint-backlog.html?swel=sprints&me=lee"
  [welcome-retros]="retros.html?swel=retros&me=lee"
  [welcome-inspection]="inspection.html?swel=inspection&me=lee"
  [welcome-ways]="prompts.html?swel=ways&me=lee"
  [welcome-settings]="settings.html?tab=general&swel=settings&me=ana"
)

names=("$@")
if [[ ${#names[@]} -eq 0 ]]; then
  for f in *.html; do names+=("${f%.html}"); done
  names+=("${!variants[@]}")
fi

for name in "${names[@]}"; do
  url="${variants[$name]:-$name.html}"
  [[ "$url" == *\?* ]] && sep="&" || sep="?"
  for theme in light dark; do
    out="$PWD/$name.$theme.png"
    "$chrome" --headless=new --no-sandbox --disable-dev-shm-usage --hide-scrollbars --force-device-scale-factor=2 \
      --window-size=1440,900 --virtual-time-budget=4000 \
      --screenshot="$out" "file://$PWD/$url${sep}shot&theme=$theme" >/dev/null 2>&1
    echo "wrote screens/$name.$theme.png"
  done
done
