# The screens and the clips (steps 5 and 7)

## The list of screens: `screens.md`

Write it before you start a local copy. One row for each new or changed screen, and one row for a Feature that changed none:

| Feature | Changed a screen | Screen | Frame | Data it needs | File |
|---|---|---|---|---|---|
| KEY-1 Live polls | yes | New: a rating question on the big screen | window | a live poll, 30 answers coming in | `clips/KEY-1/clip-1a.webm` |
| KEY-1 Live polls | yes | New: the rating question guests answer | phone | the same poll | `clips/KEY-1/clip-1b.webm` |
| KEY-2 Webhooks | no | | | | |
| KEY-3 Offline mode | yes | Changed: the start page | phone | a saved deck | `clips/KEY-3/shot-3a.png`, a test baseline. Clip: ran the start script twice, "port 5130 is in use" |

- **Look for screens in the code** of the Feature's pull requests, as well as in its stories. A Feature with a screen and an API changed a screen. So did one whose screen you can't run here, such as a phone app: write "yes", and show it in a picture.
- **One row for each screen, never one for a group.** Six new question types are six rows, or twelve when guests and the room see different screens.
- **The frame is the one the screen is used in,** so one Feature can have both.
- **File** is the path of the clip or the picture that shows the screen, in a folder for its Feature. A picture also needs where it comes from, what you tried for a clip and the error. "Hard to set up" is not a reason, and neither is time. With no local copy at all, the reason is why there is none.
- **Use the project's own tools first.** If the repository or the steps for the local copy have a script that makes sample data or plays guests, run it before you write your own.
- Keep the list up to date while you record. You compare it with the finished video before the upload.

## A before copy

Only a Feature that changes a screen people already had gets one, from just before its merge. When the steps for the local copy say how to start one per Feature, pass its key, story keys and pull requests from the data, and check the printed merges are its own. One runs at a time: go Feature by Feature. With only one copy, use that. Always record every before on the before copy and every after on the current one, with the same sample data in both. Never record a before screen that already shows the change.

## Give every screen its data

A screen often needs data that nothing else does: a chart needs finished tasks, a player needs a video file, a live page needs people on it.

- **Look in the seed first.** It may hold the data in one project only, so search the seed files and open the page in each project before you decide that something is missing.
- **Then add what is missing.** A setting counts as data: turn the Feature on, and fill in the settings its page reads. When it needs a public repository, use the one checked out here.
- **Look at each page once its data is in,** in the project you will record. After a change of project or data, look again.

### Make the local copy look lived in

Before you record or screenshot, add sample data so the screens look like a busy team's:

- **Enough to fill the screen.** Lists, boards and backlogs hold enough items to scroll, such as 15 to 30 cards on a board, over several states, people, points and tags.
- **Realistic names, not tidy ones.** Most titles are a normal length, about one in five long (60 to 120 characters, the kind that wraps or gets cut off), and the odd one awkward, with a ticket number, a path or a quote in it. Give a few items long descriptions or many tags.
- **Push it at times, not all the time.** Make one or two screens properly busy and keep the rest ordinary, never crowding out the clip's subject.
- **Only on the local copy, and only as sample data.** Add it through the local copy's UI, or through its API with Playwright's `page.request` once signed in. Never touch production. Use made-up people names, never names from the data above.
- If the local copy refuses the writes, use its seed and say so in your closing comment.

## Recording

Record each clip before you write its narration, with Playwright (`recordVideo`, 1280x720, or phone size for a phone screen, `phone-frames.md`) against the local instance from step 5, scripted from the Feature's page and its stories (and their criteria, if any). Sign in before you start recording.

**A clip must outlive the script that films it.** The narration comes later, and another script cuts the clip to fit it. So keep two things for each clip: the video file, and its marks.

- **An init script draws a visible cursor, and one pixel that never stops changing.** Keep the pixel: the recorder can leave out the time before a page first changes, and then every mark is seconds off. Slow every action down. Zoom only at key moments.
- **Start only once the screen has drawn** and its first animation is over. Cut whatever comes before that from the clip.
- **Each part of a clip does one thing, then holds the screen still** for about 12 seconds. The script writes its start time to the `marks.json` of its folder, in seconds since the recording page was created. That number is the `-ss` of its clip segment in step 11. It writes the end time too, so that you know how long the part lasts. Nobody knows yet how long the narration is: a long hold can be cut, a short one only frozen.
- **The video file is written when the context closes.** Close it, then save the video under the path in `screens.md`. The file can run on after the last part, so trust the marks and not its length.
- **Wait until the app answers before you act** (a known search returns results). Never act on a blank page.
- Use `data-testid` locators. Opening an item can lay its page over the one underneath, so scope each locator to the part you mean.
- **Let people see each screen.** Hold every screen still for about 10 seconds so that there is time to talk about it, longer when there is much to say. If a page scrolls, scroll slowly down and back up. Never flick through screens.
- Changed screens: record the before on the before copy (step 5), at the same size and on the same device as the after. Only if no copy can show it, describe it in one sentence, without saying why there is no clip. Record a capability's or bug's before and after as consecutive segments.

```python
import json, os, time
from playwright.sync_api import sync_playwright

def film(browser, url, file, ready, parts, phone=False, signed_in="signed-in.json"):
    folder = os.path.dirname(file)  # clips/KEY-1: everything for this Feature stays in it
    size = {"width": 390, "height": 844} if phone else {"width": 1280, "height": 720}
    touch = {"is_mobile": True, "has_touch": True, "device_scale_factor": 2} if phone else {}
    context = browser.new_context(storage_state=signed_in, viewport=size, record_video_dir=f"{folder}/raw", record_video_size=size, **touch)
    context.add_init_script(path=f"{folder}/cursor.js")
    page = context.new_page()
    began = time.monotonic()
    page.goto(url)
    page.get_by_test_id(ready).wait_for()
    page.wait_for_timeout(1000)  # the first animation
    marks = []
    for name, act in parts:
        start = time.monotonic() - began
        act(page)  # one action, and a wait for what it shows
        page.wait_for_timeout(12000)
        end = time.monotonic() - began - 0.3  # stop short of the next action
        marks.append({"clip": file, "part": name, "start": round(start, 2), "end": round(end, 2)})
    context.close()  # only now is the video complete
    page.video.save_as(file)
    path = f"{folder}/marks.json"  # keep the marks of the other clips, and replace this one's when you film it again
    kept = [m for m in json.load(open(path)) if m["clip"] != file] if os.path.exists(path) else []
    with open(path, "w") as out:
        json.dump(kept + marks, out, indent=1)

with sync_playwright() as p:
    browser = p.chromium.launch()
    film(browser, "http://localhost:5130/polls/1", "clips/KEY-1/clip-1a.webm", "poll-results",
         [("the empty chart", lambda page: None), ("answers come in", lambda page: page.get_by_test_id("start-poll").click())])
    browser.close()
```

Film the clips of one folder one after the other. `cursor.js`, in the same folder, is this script:

```js
// Give this to context.addInitScript (any language) before any page loads. It runs itself: a bare function would only be defined.
(() => {
  const phone = navigator.maxTouchPoints > 0;  // on a phone the dot is there only while a finger is down
  const dot = document.createElement('div');
  dot.style.cssText = 'position:fixed;z-index:2147483647;width:18px;height:18px;margin:-9px 0 0 -9px;border-radius:50%;background:#e8451e;border:2px solid #fff;pointer-events:none;transition:transform .1s';
  dot.style.opacity = phone ? 0 : 1;
  const pulse = document.createElement('div');
  pulse.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;background:#888;pointer-events:none';
  const attach = () => {
    document.documentElement.append(dot, pulse);
    pulse.animate([{ opacity: .01 }, { opacity: .03 }], { duration: 200, iterations: Infinity });
  };
  document.documentElement ? attach() : addEventListener('DOMContentLoaded', attach);
  const at = p => { dot.style.left = p.clientX + 'px'; dot.style.top = p.clientY + 'px'; };
  const press = scale => () => { dot.style.transform = scale; };
  let fade;
  const show = (opacity, time) => { dot.style.transition = `transform .1s, opacity ${time}`; dot.style.opacity = opacity; };
  const lift = () => { press('')(); fade = setTimeout(() => show(0, '.4s'), 300); };
  addEventListener('mousemove', at, true);
  addEventListener('mousedown', press('scale(.6)'), true);
  addEventListener('mouseup', press(''), true);
  addEventListener('touchstart', e => { clearTimeout(fade); at(e.touches[0]); show(1, '0s'); press('scale(.6)')(); }, true);
  addEventListener('touchmove', e => at(e.touches[0]), true);
  addEventListener('touchend', lift, true);
  addEventListener('touchcancel', lift, true);
})();
```

Move the mouse in steps (`page.mouse.move(x, y, { steps: 20 })`).

## Look at what you filmed

Take a frame from the start and the end of each part, and put them on one contact sheet for the Feature. Number the frames in the order of `screens.md`. `tile=4x3` holds 12 frames: use more rows for more, because the rest is dropped:

```bash
ffmpeg -hide_banner -v error -y -ss 2.5 -i clips/KEY-1/clip-1a.webm -vf "scale=480:480:force_original_aspect_ratio=decrease,pad=480:480:(ow-iw)/2:(oh-ih)/2" -frames:v 1 clips/KEY-1/frame-01.png
ffmpeg -hide_banner -v error -y -framerate 1 -i clips/KEY-1/frame-%02d.png -vf "tile=4x3:padding=8" -frames:v 1 clips/KEY-1/contact.png
```

Open it. Film again when a page is empty, cut off, still loading, or not the screen its row names.

## When a clip fails: a picture of the real screen

Only after you tried a clip. A screen that the steps for the local copy say can't run here counts as tried, and what they say is the reason. Take them in this order, with the numbers of step 7:

- **2. The running local copy.** Screenshot the page with its data in it: 390x844 with `deviceScaleFactor` 2 for a phone screen, 1280x800 for a window.
- **3. The repository's own screenshots.** `git ls-files '*-snapshots/*.png'` lists the baselines of Playwright tests, and `git ls-files '*.png'` every picture. If you may not run `git`, list them with `glob` in Python. Search for the names of the screens and components in the Feature's pull requests. Open each one you find and take the one that shows the change. A picture of one component is fine.
- **4. The mock-up** of the Feature that you can open, tagged "Mock-up" on the slide. When the Feature has none, make one from the screen's own code: an HTML page with the markup of its component, the app's own stylesheet, icons and wording, and the data of its row. Screenshot it at the size of its frame. Draw only what the code draws, and never a screen whose code you haven't read.

Each picture is large and alone on its slide, in the frame of its screen, for about 10 seconds. The fourth always works, because a screen that shipped has code. So no screen is left out of the video, or of the count. The closing comment names each screen that is shown in a mock-up, and what failed before it.
