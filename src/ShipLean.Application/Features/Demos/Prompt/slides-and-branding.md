# Slides and branding (steps 9 and 10)

## Slides

Write the slides as HTML that uses the tokens in step 10, with Inter (`@fontsource-variable/inter`, or the system font), and screenshot each at 1280x720 with Playwright. **Not Marp**: it hangs on stdin. Dense but legible: at most 6 lines a slide.

**Points on the left, the feature on the right.** On every slide about a Feature, a capability or a bug, the right half is a screenshot, from the local copy, of the page that work changed.

- **A phone screen** (`phone-frames.md`) is screenshotted at phone size (390x844, `deviceScaleFactor` 2, `isMobile`) and sits in a **phone casing**: a dark rounded body with a thin bezel and a notch.
- **Anything else** is screenshotted at 1280x800 and sits in a **desktop browser frame**: a title bar with three dots and an address bar showing the page's path.
- Draw both frames in HTML and CSS, with nothing loaded from the web.
- **A little artistic licence is fine.** The frame may run slightly off the right or bottom edge, or tilt by a few degrees, as long as the part that matters stays on screen and clear of the logo in the bottom-right corner.
- With no local copy (slides alone), or no page that shows the change, use a mock-up of the Feature that you can open, labelled "Mock-up", in the frame its screen belongs in. With no mock-up, leave the picture out and let the points take the full width. Never draw a made-up screen.
- **Never show an empty frame.** Every frame on a slide holds a screenshot, or a labelled mock-up, that shows the screen it is about: not blank, not a loading spinner, not the sign-in page. Open each slide PNG and look at it. If a screenshot can't be had, drop that frame rather than show it empty.
- Title, intro, handover, closing, retro and measure slides need no picture.

## Branding

Step 10 has the logo and the tokens to save as `tokens.css`.

Slides use only `--color-bg`, `--color-surface`, `--color-text`, `--color-muted`, `--color-accent`, `--color-accent-fg` and `--font-sans`, through `var(--name)`. If the file's `@import` of a web font fails, carry on with the system font.

Render the logo, unchanged, to a transparent PNG at a fixed height of 40 px with Playwright (a page holding only the `<img>`, `omitBackground: true` on the screenshot). Don't recolour or stretch it. Overlay it bottom right on **every** frame, slides and clips alike, with ffmpeg `overlay` (step 11).
