# The screens and the clips (steps 5 and 8)

## The list of screens: `screens.md`

Write it before the narration. One row for each new or changed screen, and one row for a Feature that changed none:

| Feature | Changed a screen | Screen | Frame | Data it needs | Clip |
|---|---|---|---|---|---|
| KEY-1 Live polls | yes | New: results on the big screen | window | a live poll, 30 answers coming in | `clip-1a.webm` |
| KEY-1 Live polls | yes | New: the answer page guests open | phone | the same poll | `clip-1b.webm` |
| KEY-2 Webhooks | no | | | | |
| KEY-3 Offline mode | yes | Changed: the start page | phone | a saved deck | none: ran the start script twice, "port 5130 is in use" |

- **Look for screens in the code** of the Feature's pull requests, as well as in its stories. A Feature with a screen and an API changed a screen.
- **The frame is the one the screen is used in,** so one Feature can have both.
- **Clip** names a recording of that screen working, with its data in it. "none" needs what you tried and the error. "Hard to set up" is not a reason. With no local copy at all, the reason is why there is none.
- **Use the project's own tools first.** If the repository or the steps for the local copy have a script that makes sample data or plays guests, run it before you write your own.
- Keep the list up to date while you record. You compare it with the finished video before the upload.

## Recording

Record each clip in `screens.md` with Playwright (`recordVideo`, 1280x720, or phone size for a phone screen, `phone-frames.md`) against the local instance from step 5, scripted from the Feature's page and its stories (and their criteria, if any). Sign in before you start recording:

- An init script draws a visible cursor. Slow every action down. Zoom only at key moments.
- Each segment acts, then waits out its narration (from `durations.json`), and writes its start time to `marks.json`, in seconds since the recording page was created. That number is the `-ss` of its clip segment in step 11.
- **Wait until the app answers before you act** (a known search returns results). Never act on a blank page.
- Use `data-testid` locators. Opening an item can lay its page over the one underneath, so scope each locator to the part you mean.
- **Let people see each screen.** Hold every screen still for about 10 seconds while it is talked about, longer than the narration if need be. If a page scrolls, scroll slowly down and back up. Never flick through screens.
- Changed screens: record the before on the before copy (step 5), at the same size and on the same device as the after. Only if no copy can show it, describe it in one sentence, without saying why there is no clip. Record a capability's or bug's before and after as consecutive segments.

```js
// Pass this string to context.addInitScript (any language) before any page loads. It runs itself: a bare function would only be defined.
(() => {
  const dot = document.createElement('div');
  dot.style.cssText = 'position:fixed;z-index:2147483647;width:18px;height:18px;margin:-9px 0 0 -9px;border-radius:50%;background:#e8451e;border:2px solid #fff;pointer-events:none;transition:transform .1s';
  const attach = () => document.documentElement.appendChild(dot);
  document.documentElement ? attach() : addEventListener('DOMContentLoaded', attach);
  const at = p => { dot.style.left = p.clientX + 'px'; dot.style.top = p.clientY + 'px'; };
  const press = scale => () => { dot.style.transform = scale; };
  addEventListener('mousemove', at, true);
  addEventListener('mousedown', press('scale(.6)'), true);
  addEventListener('mouseup', press(''), true);
  addEventListener('touchstart', e => { at(e.touches[0]); press('scale(.6)')(); }, true);
  addEventListener('touchend', press(''), true);
})();
```

Move the mouse in steps (`page.mouse.move(x, y, { steps: 20 })`).
