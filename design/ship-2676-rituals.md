# Rituals (SHIP-2676)

A ritual is a prompt that a project saves once and an agent runs on a schedule. Each start is a run, and the ritual lists its runs with what each one did.

These are mock-ups and nothing is built yet. [`ship-2676-rituals.html`](ship-2676-rituals.html) shows every screen on one page, with a working schedule picker. The decisions (D1 to D15 from the review, later ones from the plan) are on SHIP-2676.

## Screens

Each picture has a light and a dark version, at twice the size it is drawn.

| File | What it shows | Drawn at |
|---|---|---|
| `screens/rituals.*.png` | The Rituals page for an admin: one ritual working, one failed, one waiting for an answer, one off | 1280 px |
| `screens/rituals-empty.*.png` | No rituals yet, with three starters | 1000 px |
| `screens/rituals-blocked.*.png` | The project's agent connection was removed | 1000 px |
| `screens/ritual.*.png` | One ritual: its runs with one open, the prompt, and the rail | 1280 px |
| `screens/ritual-run-question.*.png` | A run that waits for an answer, with Send and Stop | 720 px |
| `screens/ritual-form.*.png` | New ritual and Edit, with the preview rail | 1280 px |
| `screens/ritual-settings.*.png` | Project settings › Rituals with no agent connection | 1280 px |
| `screens/rituals-phone.*.png` | The Rituals page on a phone | 390 px |
| `screens/ritual-phone.*.png` | One ritual on a phone | 390 px |

A member sees the same pages without New ritual, Edit, Run now, Send and Stop, and the switches are read-only. The table "Every state a run can have" and the other two states of the settings tab (ready, and on) are only in the HTML page.

## Times

An admin picks a time in their own zone. It is converted to UTC with the offset at the moment they save, and everything after that is UTC (D5, D15). Each person reads the times in their own zone.
