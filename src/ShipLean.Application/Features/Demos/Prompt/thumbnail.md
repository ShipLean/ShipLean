# The thumbnail (step 11)

People decide from this picture whether to press play, often at the size of a stamp. Make one HTML page at 1280x720, screenshot it with Playwright as `thumbnail.png`, and send it with the video.

- **The background** is the slides' own: the tokens from step 10, and the same font.
- **The title, at the left,** is bold, on one or two lines, in a column of about 560 px. Start at 120 px and go smaller until each line fits the column, but not under 80 px: if it still doesn't fit, shorten the words. Choose the line break yourself, and set `white-space: nowrap`. Step 11 says what it is.
- **Under it, one short line** of about 45 px, at most two lines when it wraps, in the accent colour if that reads well. It follows the title in the page's flow, never at a fixed place, so the two can't overlap. Step 11 says what it is. No key, no date and no list.
- **At the right, one or two screens of the real product,** from the clips or screenshots already in the video, large and tilted by a few degrees. With two, they overlap, and the front one is the biggest Feature's. Crop to the part that changed, so it can still be read when small. They may run off the top or right edge.
- **The frame follows the screen here too:** a phone screen sits in a phone casing (`phone-frames.md`), anything else in a window.
- **Never code, JSON, a terminal, a chart of build times or an empty page.** When the video shows no screen, use the title and the line alone, over the whole width.
- **Keep the bottom right corner clear,** about 200x80 px. YouTube puts the video's length there. Put the logo at the top left.
- **PNG, under 2 MB.** If it is larger, leave out the second screen.

Then look at it twice, at full size and at 320 px wide:

```bash
ffmpeg -hide_banner -v error -y -i thumbnail.png -vf scale=320:-1 thumbnail-small.png
```

At 320 px you can read the title and tell what the front screen is. Nothing overlaps the title or is cut off by accident, no frame is empty, and the corner is clear. Fix it and look again.
