# Phone screens go in a phone casing (step 7)

A **phone screen** is anything that belongs on a phone: a phone layout, a mobile app, or a page people open on their phone. It goes in a phone casing whether it is a recording, a screenshot or a mock-up, also when the rest of its Feature is shown in a window.

- **Record it at phone size:** a context of its own with `viewport` 390x844, `deviceScaleFactor` 2, `isMobile` and `hasTouch` on, and `recordVideo` at 390x844. Act with taps (`page.tap`), and scroll as a thumb would. Scroll smoothly to a button before you tap it, or the page jumps.
- **Show it in the phone casing** from `slides-and-branding.md`, at the right of a 1280x720 slide, with the capability's name and points at the left. Render two PNGs with Playwright: `phone-slide.png`, the slide with the points and an empty space for the phone; and `phone-bezel.png`, 1280x720 and transparent except the phone's body, with the screen cut out. Measure where the screen sits in pixels and write those numbers into the command. The recording has square corners, so the casing's outer radius is at most about 3.4 times its bezel, or they stick out: a radius of 46 px with a bezel of 14 px works.
- **From a mock-up, capture only the phone's screen:** screenshot the element that holds the screen, not the page around it, and put it in the casing. If the mock-up already draws a phone, put that phone on the slide as it is, with no second casing and no window around it.
- **A clip segment of a phone screen** puts the recording into the screen and the bezel over it (here the screen is 300x650 at 820,35):

```bash
ffmpeg -hide_banner -v error -y -loop 1 -framerate 30 -i phone-slide.png -ss START -t LENGTH -i rec-phone.webm -i s03-n.wav -i phone-bezel.png -i logo.png \
  -filter_complex "[1:v]scale=300:650,fps=30,tpad=stop_mode=clone:stop_duration=10[clip];[0:v][clip]overlay=820:35[a1];[a1][3:v]overlay=0:0[a2];[a2][4:v]overlay=W-w-24:H-h-24,format=yuv420p[v];[2:a]apad=pad_dur=0.6[a]" \
  -map "[v]" -map "[a]" -t 4.2 -r 30 -c:v libx264 -crf 23 -c:a aac -ar 48000 -ac 2 seg-s03.mp4
```

## A big screen and a phone together

A screen in a room and the phone of a guest go side by side, as they are used. Record both at the same time, in one script with two contexts, so that an answer on the phone is seen arriving on the big screen. `film()` in `recording-clips.md` films one page from start to end, so it can't do this as it is: open both pages first, note when each was created, then do each part on both and write its start and end for each recording. Lay them out at 1920x1080 and scale that to the size of the other segments:

- **The big screen, at the left:** its 1280x720 recording at 74,200, in a window frame with a 40 px title bar above it.
- **The phone, at the right:** its 390x844 recording at 1442,118, in a casing with a bezel of 14 px and a radius of 46 px, so the body is 418x872 at 1428,104.
- `pair-slide.png` is the background with the window frame, and `pair-bezel.png` is transparent except the phone's body, with the screen cut out. Both are 1920x1080. START-A and START-B are the marks of the same moment in each recording.

```bash
ffmpeg -hide_banner -v error -y -loop 1 -framerate 30 -i pair-slide.png -ss START-A -t LENGTH -i rec-room.webm -ss START-B -t LENGTH -i rec-phone.webm -i s04-n.wav -i pair-bezel.png -i logo.png \
  -filter_complex "[1:v]scale=1280:720,fps=30,tpad=stop_mode=clone:stop_duration=10[room];[2:v]scale=390:844,fps=30,tpad=stop_mode=clone:stop_duration=10[phone];[0:v][room]overlay=74:200[a1];[a1][phone]overlay=1442:118[a2];[a2][4:v]overlay=0:0[a3];[a3]scale=1280:720[a4];[a4][5:v]overlay=W-w-24:H-h-24,format=yuv420p[v];[3:a]apad=pad_dur=0.6[a]" \
  -map "[v]" -map "[a]" -t 10 -r 30 -c:v libx264 -crf 23 -c:a aac -ar 48000 -ac 2 seg-s04.mp4
```
