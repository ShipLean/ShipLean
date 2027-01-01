# Filming with subagents (steps 7 and 12)

You lead the demo: you prepare, look and write. Subagents film. Your context already holds the prompt and the data, and an agent whose context is full starts to skip screens. Each subagent starts empty and has one Feature to think about.

## Before you start one

1. Write `screens.md`, start the local copy and the before copy, and add the data that several Features share.
2. Sign in once with Playwright and save it: `context.storage_state(path="signed-in.json")`.
3. If a subagent can't open the files of this prompt itself, save `recording-clips.md` and `phone-frames.md` to disk for it, word for word.

## Starting them

- **One for each Feature that changed a screen,** with the `Agent` tool and a mid-size model (Sonnet, in Claude Code). Split a Feature with many screens over two. Other work with a new screen gets one too.
- **In the foreground.** Wait for the answers: your run must not end while one still works.
- **At most two at a time.** They share the local copy and the machine. Two that change the same data, the same live session or a setting run one after the other, never together. So do two that need different before copies.

## What you give each one

A subagent knows only what its prompt says. Put in:

- The Feature's title and key, and its stories with their criteria, from the data.
- Its rows of `screens.md`, with the frame and the data of each.
- The addresses of the local copy and the before copy, `signed-in.json`, and how commands run here (step 6).
- The project's own tools for sample data or guests.
- The file to read first: `recording-clips.md`, and `phone-frames.md` when a row is a phone screen.
- Its own folder, such as `clips/KEY-1/`. It writes nowhere else, and it doesn't stop or restart the local copy.
- The job and the answer you want, as below.

Never give it the upload link, or the whole prompt.

**Its job:** every row gets a clip. Only after a real try that failed does a row get the next best source, in the order of step 7. It films the before of each changed screen too. It looks at the start and the end of every clip, and films again when a page is empty, cut off or still loading.

**Its answer,** in at most 30 lines and without its log: for each row the file, its length by the marks and what is seen in it, second by second in a few words. For anything but a clip, also what it tried and the error. And the path of one contact sheet for the Feature (`recording-clips.md` has the commands).

## When one answers

Look at its contact sheet yourself. Send the Feature back, saying what is wrong, when a screen is missing, empty, cut off or too small to read. Then put the files in `screens.md`. Write the narration only when every Feature is back, from what the pictures show.

## The check before the upload

Start one fresh subagent that filmed nothing. Give it `demo.mp4`, `chapters.json` and `screens.md`. It takes frames from every Feature's chapter, one every 5 seconds, looks at them and lists, with the time in the video:

- each new or changed screen that is never seen,
- each slide of text cards that stands in for a screen,
- each phone screen without a casing,
- each empty page.

It changes nothing. You fix what it lists, then upload.
