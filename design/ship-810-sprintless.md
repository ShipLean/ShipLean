# Sprintless mode (SHIP-810)

A project setting that turns sprints off. Work is progressed on the task boards of Features. These are mock-ups and nothing is built. [`ship-810-sprintless.html`](ship-810-sprintless.html) shows every screen on one page, with the open decisions as choice forms.

The source is Joel's voice memo of 6 Nov 2026, attached to SHIP-810: "Create a mode where sprint doesn't exist as a project level setting. In this mode, the only way they would progress things is using task boards on features […] some teams want to operate this way, so we should make it a project level setting."

## Settled

- It is a project setting (the memo).
- With sprints off, Inspection's period is a week, Monday to Sunday, and a task falls in the week its lead time ended (Joel, 15 Nov, from SHIP-1398). The reference is `screens/inspection.html?view=leadtime&cadence=weeks`.

## Open decisions

| | Question | Recommendation | Alternative |
|---|---|---|---|
| D1 | Which boards stay? | Hide the Stories board; keep Epics and Features | Keep all three |
| D2 | Where does work with no Feature go? | A "No Feature" task board | Every item needs a Feature before it can start |
| D3 | How do you reach a task board? | A **Task boards** menu item listing unfinished Features | Only the button on the Feature |
| D4 | Sprint demos? | None while sprints are off | A demo per finished Feature |
| D5 | A forecast? | None | From points per week, as its own item |
| D6 | A sprint is running when sprints are turned off? | Allow it and change no data | Close the sprint first |

D2 matters most. The Feature board has no Unparented row (`design/README.md`, Feature board), so without the sprint Taskboard a story or bug with no Feature, and a task with no story, has no task board.

## Proposed behaviour

- **The setting:** Settings › General, **Sprints**, "Plan KEY in sprints". Project admins only. Ticked by default for new and existing projects. Turning it off hides data and deletes nothing.
- **Hidden when off:** the Sprints menu and every sprint tab, Planning mode, the pull line, "Move to sprint", sprint chips, the Sprint field and filter, the Sprints & forecast settings tab, capacity, velocity and the forecast.
- **Changed when off:** progress bars show done, in progress and not started. Retrospective Insights counts by week. New project can skip Sprint 1.
- **Agents:** the sprint tools refuse with `sprints_disabled` and stay listed, as `meetings_disabled` does for meetings.

Details and the screens are in the HTML page.

## Measuring it

Events would carry whether the project has sprints on. All per week, compared over the 4 weeks before and after a project turns sprints off, and against projects with sprints on over the same weeks:

| Question | Measure | Compared with |
|---|---|---|
| Do teams use it, and stay? | projects that turn sprints off | projects that turn them back on within 4 weeks |
| Does work still move? | task state changes per active member | the same project before, and sprint projects |
| Is Task boards the way in (D3)? | Feature board views opened from Task boards | views opened from the Feature's button |
| Does work hide without a Feature (D2)? | moves on the No Feature board | moves on Feature boards |

## Not checked or not drawn

- How saved filters, swimlanes and card styles that use Sprint should evaluate. Proposed: keep them and ignore the sprint clause.
- The native phone app's sprint screens.
- Jira import of sprints. Proposed: import as usual, hidden.
- The page has not been opened in a browser: none was available to the agent. Check light, dark and 390px before review.
- D1 to D6 are numbered here only. To answer them in Design review, record them on SHIP-810 with the same numbers and attach the page to it as a design.
