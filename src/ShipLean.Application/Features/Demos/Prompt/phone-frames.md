# Mobile changes are shown on a phone (step 8)

Step 8 says which capability is a **mobile change**.

- **Record it at phone size:** a context of its own with `viewport` 390x844, `deviceScaleFactor` 2, `isMobile` and `hasTouch` on, and `recordVideo` at 390x844. Act with taps (`page.tap`), and scroll as a thumb would.
- **Show it in the phone frame** from `slides-and-branding.md`, at the right of a 1280x720 slide, with the capability's name and points at the left. Render two PNGs with Playwright: `phone-slide.png`, the slide with the points and an empty space for the phone; and `phone-bezel.png`, 1280x720 and transparent except the phone's body, with the screen cut out. Measure where the screen sits in pixels and write those numbers into the command.
- **A mobile clip segment** puts the recording into the screen and the bezel over it (here the screen is 300x650 at 820,35):

```bash
ffmpeg -hide_banner -v error -y -loop 1 -framerate 30 -i phone-slide.png -ss START -i rec-phone.webm -i s03-n.wav -i phone-bezel.png -i logo.png \
  -filter_complex "[1:v]scale=300:650,fps=30,tpad=stop_mode=clone:stop_duration=10[clip];[0:v][clip]overlay=820:35[a1];[a1][3:v]overlay=0:0[a2];[a2][4:v]overlay=W-w-24:H-h-24,format=yuv420p[v];[2:a]apad=pad_dur=0.6[a]" \
  -map "[v]" -map "[a]" -t 4.2 -r 30 -c:v libx264 -crf 23 -c:a aac -ar 48000 -ac 2 seg-s03.mp4
```
