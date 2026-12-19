# Design review (SHIP-2551)

People answer the choices in an HTML design and comment on its parts, inside ShipLean. When an agent is connected, they can send those to it, and the next version comes back with a reply to each comment.

These are mock-ups and nothing is built yet. [`ship-2551-design-review.html`](ship-2551-design-review.html) shows every screen with its decisions on one page. `screens/design-review.html` is a working prototype: open it from a checkout, pick an option, click a part, comment, reply and send. Only the agent's side is faked.

## Screens

| File | What it shows |
|---|---|
| `screens/design-review.html`, `screens/design-review.css` | One design open for review. `?state=` picks the state |
| `screens/design-assets/setup-choices.html` | The sample design, in one file, with a stand-in for the script ShipLean will add to the frame. `?v=4` is the next version |
| `screens/design.html` with `&review` | Design › Mock-ups, the Feature, the attach dialog and Settings with design review on |
| `screens/prompts.html?prompt=design.md` | The design guide in Ways of working. Its text is [`ship-2551-design-guide.md`](ship-2551-design-guide.md) |

| `design-review.html` | State |
|---|---|
| `?state=rest` | Nothing picked. The Answers tab lists each decision and question the design names |
| `?state=choice` | An option is picked and waits for Confirm answer |
| `?state=pick` | Writing a comment on a card beside the part |
| `?state=threads` | A thread open on its card and selected in the Comments tab |
| `?state=send` | What the next batch holds |
| `?state=working` | The agent is making v4. Comment 4 arrived too late for this batch |
| `?state=refused` | The relay won't act for the person who pressed Send |
| `?state=ready` | v4 arrived while someone was writing, so it waits |
| `?state=v4` | v4 is on screen: two comments resolved by the agent, one question back, one outdated comment |
| `?state=none` | No agent connected: no Agent tab and no Send |

`&sheet=answers`, `&sheet=comments` and `&sheet=agent` open a sheet on a phone.

| Screen | Light | Dark |
|---|---|---|
| Nothing picked yet | ![Nothing picked yet, light](screens/design-review.light.png) | ![Nothing picked yet, dark](screens/design-review.dark.png) |
| An answer to confirm | ![An answer to confirm, light](screens/design-review-choice.light.png) | ![An answer to confirm, dark](screens/design-review-choice.dark.png) |
| Writing a comment | ![Writing a comment, light](screens/design-review-pick.light.png) | ![Writing a comment, dark](screens/design-review-pick.dark.png) |
| A thread on its card | ![A thread on its card, light](screens/design-review-threads.light.png) | ![A thread on its card, dark](screens/design-review-threads.dark.png) |
| What goes in the batch | ![What goes in the batch, light](screens/design-review-send.light.png) | ![What goes in the batch, dark](screens/design-review-send.dark.png) |
| The agent is working | ![The agent is working, light](screens/design-review-working.light.png) | ![The agent is working, dark](screens/design-review-working.dark.png) |
| The agent refused the sender | ![The agent refused the sender, light](screens/design-review-refused.light.png) | ![The agent refused the sender, dark](screens/design-review-refused.dark.png) |
| v4 waits while you write | ![v4 waits while you write, light](screens/design-review-ready.light.png) | ![v4 waits while you write, dark](screens/design-review-ready.dark.png) |
| v4 with replies | ![v4 with replies, light](screens/design-review-v4.light.png) | ![v4 with replies, dark](screens/design-review-v4.dark.png) |
| No agent connected | ![No agent connected, light](screens/design-review-none.light.png) | ![No agent connected, dark](screens/design-review-none.dark.png) |
| Design › Mock-ups | ![Design › Mock-ups, light](screens/design-review-list.light.png) | ![Design › Mock-ups, dark](screens/design-review-list.dark.png) |
| On the Feature | ![On the Feature, light](screens/design-review-feature.light.png) | ![On the Feature, dark](screens/design-review-feature.dark.png) |
| Attach and mark | ![Attach and mark, light](screens/design-review-attach.light.png) | ![Attach and mark, dark](screens/design-review-attach.dark.png) |
| Settings | ![Settings, light](screens/design-review-settings.light.png) | ![Settings, dark](screens/design-review-settings.dark.png) |
| The design guide | ![The design guide, light](screens/design-review-guide.light.png) | ![The design guide, dark](screens/design-review-guide.dark.png) |

On a phone (390 × 844, `mobile/images/`), comments open in a sheet instead of on a card:

| Screen | Light | Dark |
|---|---|---|
| Reading | ![Reading, light](mobile/images/design-review.light.png) | ![Reading, dark](mobile/images/design-review.dark.png) |
| Confirming | ![Confirming, light](mobile/images/design-review-choice.light.png) | ![Confirming, dark](mobile/images/design-review-choice.dark.png) |
| Commenting | ![Commenting, light](mobile/images/design-review-pick.light.png) | ![Commenting, dark](mobile/images/design-review-pick.dark.png) |
| After v4 | ![After v4, light](mobile/images/design-review-comments.light.png) | ![After v4, dark](mobile/images/design-review-comments.dark.png) |
| Sending | ![Sending, light](mobile/images/design-review-send.light.png) | ![Sending, dark](mobile/images/design-review-send.dark.png) |

## Decisions

All settled on 19 Dec 2026. The screens show these answers.

| # | Decision | Answer |
|---|---|---|
| D1 | How is a design stored? | An HTML attachment on a Feature, marked as a design. The same name again makes a new version |
| D2 | How is the mark stored? | A second yes/no column, `design`, next to `screen_mockup` |
| D3 | What turns it on? | `design_review_enabled`, off by default. It needs Design to be on |
| D4 | Where do designs show? | In Design › Mock-ups, next to the screen mock-ups, and on the Feature |
| D5 | How much of Lavish is reused? | Its in-page annotation script. The panel and backend are ShipLean's own |
| D6 | How are comments stored? | Their own table: file and version, element, text range, quoted text, a short HTML snippet, replies, resolved |
| D7 | Which slices ship? | All four: the guide, answers, Send to agent, comments |
| D8 | Where does the guidance for agents live? | An editable `design` prompt, adapted from Lavish's playbooks and skill, served as `planning_guide` part `design` |
| D9 | What happens when someone picks an option? | It waits in the panel until they confirm it. An answer that names no decision or question goes in the next batch |
| D10 | How does the design's agent session fit with others? | One session per design, in its own `design` mode. No agent runs between batches. Start agent still works on the Feature |
| D11 | How does the agent return its work? | A one-use upload link, and a JSON block with a reply for each comment |
| D12 | Who can send to the agent? | Any member, as themselves. The relay's refusal is shown |
| D13 | How is the panel laid out? | Tabs: Answers, Comments, Agent. |
| D14 | Where do you write a comment? | On a card beside the part. The Comments tab lists every comment too, and clicking one scrolls the design to it. |
| D15 | When can you click a part to comment? | Always, as in Lavish. Choices, links with a role and other controls keep working. |
| D16 | What does a batch include? | Everything new since the last batch, from everyone. Older open comments are listed, unticked. With no agent connected, there is no Send at all |
| D17 | Who resolves a comment the agent has answered? | The agent, when it made the change. Anyone can open it again. |
| D18 | What happens when a new version arrives? | It swaps in and keeps your place. If you are writing, or have an answer to confirm, it waits |
| D19 | How is a design marked? | Its own mark beside Screen mock-up, on the file and in the attach dialog. A page can have both |
| D20 | How do choice forms work in the closed frame? | The review frame gets `allow-forms`, with `form-action 'none'` so a form can't post anywhere |

## What changes in the draft plan

`design-review-plan-2026-12-19.md` on SHIP-2551 was written before these screens. The lanes still hold. These contracts and lanes need changing before the work is broken down:

| Where | Change | From |
|---|---|---|
| Wave 0 · Setting and mark | D2 is a second yes/no column. A comment on the Feature suggests working out a file's type from a single kind column; that option was turned down, so decide it from the content type instead | D2 |
| Wave 0 · Frame messages | Add the picked part's position, sent again as the design scrolls or resizes, and scroll-to-part in both directions. Keep the card inside the frame's edges whatever position the page reports, because a page can send any numbers | D14 |
| Wave 0 · Script injection | The frame needs `allow-forms` in two places: the iframe in `MockupFrameView.tsx` and the policy in `AntiFramingStartupFilter.cs`, which also gets `form-action 'none'`. Today both allow scripts only, so the browser drops a form before the page hears about it and Lavish's choice forms do nothing. Other mock-ups keep today's policy | D20 |
| Wave 0 · Script injection | Keep Lavish's always-on clicking and its list of controls that still work. Remove its own comment box: a page's scripts could read or fill it. ShipLean draws the card above the frame | D14, D15 |
| Wave 0 · Choice markup | The value of an answer to a decision is `recommended` or `alternative:1`, `alternative:2`, the words `answer_decision` already takes. For a question it is the option's text. Anything else is shown as the person's own words | D9 |
| Wave 0 · Design comment | Resolved needs who (a person or the agent) and in which version. Each comment, reply and answer records the batch it was sent in, so "new since the last batch" can be worked out | D16, D17 |
| Wave 0 · Agent result | Each reply says whether the change was made. Made: resolve the comment. Not made, or a question back: leave it open | D17 |
| Wave 0 · Batch | Takes a list of ticked ids. The server keeps only the ones that are still open | D16 |
| Wave 0 · Review page | Ships with the three tabs and the empty card, so lanes B, C and E each own one tab | D13 |
| Lane A · Design guide | The text is written: `ship-2551-design-guide.md`. Lane A serves it. The blind comparison with Lavish can start now | D8 |
| Lane C · ShipLean | With no agent connected, the API returns no agent section, and the Agent tab, Send and the "Next batch" label are left out | D16 |
| Lane C · ShipLean | A new version raises the live event with its number. The page decides whether to swap or wait | D18 |
| Lane D · agent-relay | Today a refusal is a message in the session, and the session carries on. Design sessions need a refusal ShipLean can recognise, so the batch goes back to unsent and the panel can say why | D12 |
| Lane E · Comments | Two layouts: a card on a wide screen, a sheet at 900 px and below. Outdated comments have no place in the design, so they open in the tab | D14 |

## Bringing Lavish's guidance across

The way Lavish prompts an agent is the reason its pages are good, so the design guide is adapted from that text. It is written: [`ship-2551-design-guide.md`](ship-2551-design-guide.md) is the built-in `design` prompt, ready for lane A to serve. Lavish is MIT licensed, © 2026 Kun Chen. The notice is in `docs/third-party-notices.md`, and the guide ends with a credit. The source text, version 0.1.100, is attached to SHIP-2551 as `lavish-guidance-0.1.100.md`.

| Lavish text | In ShipLean |
|---|---|
| Skill (`skills/lavish/SKILL.md`): when to make a page | Keep the "use when". `planning_guide` part `work` points at part `design`, so there is no skill to install |
| `visual_guidance` (5 rules) | Keep all five |
| Design direction, in priority order | Keep the order. Step 2 becomes "call `design_system`". Tailwind and DaisyUI stay as the last resort |
| `plan`, `comparison`, `explanation`, `table` | Keep nearly word for word. "Lavish" becomes "the design", and open questions are recorded with `record_decisions` or `ask` first, so each has a number |
| `diagram` | Keep the inline SVG rules, stable ids and titles, and the light, dark and narrow check. Drop Mermaid and the whiteboard |
| `input` | Keep: one submit per question, nothing sent on a radio change, picked and sent look different, stable ids in a batch, and a receipt for every id. Replace the samples with a form whose `data-lavish-question` is a D or Q number. Drop "Send to Agent" wording, `sendQueuedPrompts` and the copy-answers button |
| `input`: turn annotation off on decision pages | Drop. Other people comment on those pages too (D15) |
| Review loop: `poll`, `reply`, `end`, `--reopen` | Replace with: mark the file as a design, stop, and wait to be resumed with a batch. Answer every comment, then upload the same name |
| `revision_marking` | Leave out of the first version |
| `code`, `slides`, export, share, layout warnings | Leave out |

The guide adds what Lavish has no reason to say: what doesn't work in ShipLean's closed frame, stable ids so comments find their place in the next version, and one outcome for every comment in a batch.

To serve it, lane A:

- moves the text to `src/ShipLean.WebApi/Features/Mcp/Planning/Guide/design.md`, adds the `design` part and its prompt key, and points the third-party notice at the new path
- leaves the part out when design review is off
- adds this row to the stages in `work.md`, after Research, also only when design review is on:

```markdown
| **Design** | Something easier to judge by looking than by reading is an HTML page on the Feature, marked as a design. People answer its choices and comment on it in ShipLean | `planning_guide` part `design`, `design_system`, `attach_file` with `design: true` |
```

The guide is accepted when the same two Features, made into pages once with it and once with Lavish, can't be told apart on quality in a blind comparison. That hasn't been done. No agent has made a page with the guide yet. It needs no code from this Feature, so it can start now.

## Not settled by these screens

| Gap | Suggested |
|---|---|
| Looking at an older version | Leave out. An outdated comment quotes the words it was about |
| Being told that someone replied to you | Leave out, except that @ mentions reach the Inbox as they do in Discussion |
| Show v4 now, with a comment half written | Keep the text. If its part is gone in v4, post it as outdated |
| The agent is disconnected after a design already has replies | Hide the Agent tab and keep the replies |
| Two people send at the same moment | The first one starts the batch. The second sees the agent working, and their items wait |

## Measuring it

Track these per week, each next to something it can be compared with (docs/analytics.md):

| Question | Measure | Compared with |
|---|---|---|
| Do people settle decisions on the design? | Decisions and questions answered from a design | Those answered on the item page, on the same Features |
| Do other people take part? | Designs with comments from someone other than the uploader | Designs opened by someone other than the uploader |
| Does the agent loop work? | Batches that came back as a new version | Batches sent |
| Does the agent resolve too soon? | Agent-resolved comments opened again | Agent-resolved comments |
