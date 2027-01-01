# Filming with subagents (steps 7 and 12)

You lead the demo: you prepare, look and write. Subagents film. Your context already holds the prompt and the data, and an agent whose context is full starts to skip screens. Each subagent starts empty and has one Feature to think about.

## Before you start one

1. Write `screens.md`, start the local copy and the before copy, and add the data that several Features share. Run a tool yourself when everybody films what it makes, such as a deck or a live session, and hand out the result: running it again can end the first one. When a tool lacks something a Feature needs, such as a new slide type, add it before you start anyone.
2. Sign in once with Playwright on each copy and save it: `context.storage_state(path="signed-in.json")`, and `signed-in-before.json` for the before copy.
3. If a subagent can't open the files of this prompt itself, save `recording-clips.md` and `phone-frames.md` to disk for it, word for word.

## Starting them

- **One for each Feature that changed a screen,** with the `Agent` tool and a mid-size model (Sonnet, in Claude Code). Split a Feature with many screens over two. Other work gets one too, for its walkthrough and each of its new or changed screens.
- **In the foreground.** If the tool can also run one in the background, turn that off. Wait for the answers: your run must not end while one still works.
- **At most two at a time.** They share the local copy and the machine. Two that change the same data, the same live session or a setting run one after the other, never together. So do Features that need a before copy, because one before copy runs at a time. You switch it, check its merges and sign in again before you start the next one. When the steps give one before copy for all Features, there is nothing to switch, and those Features can go two at a time.

## What you give each one

A subagent knows only what its prompt says. Put in:

- The Feature's title and key, its pull requests, and its stories with their criteria, from the data. And where its mock-up is, or that it has none.
- The folder the repository is checked out in, and the folder you run in. Every path below starts from that one.
- Its rows of `screens.md`, with the frame and the data of each.
- The addresses of the local copy and the before copy, the saved sign-in of each and how you signed in, and how commands run here (step 6), word for word.
- **The project's steps for the local copy, word for word** (step 5), without the ones that start and stop it. They hold the addresses it may open and the ones it must never open, how to sign in, and how to film. It films only the local copies, never production.
- The project's own tools for sample data or guests, and what you already made with them.
- The file to read first: `recording-clips.md`, and `phone-frames.md` when a row is a phone screen.
- Its own folder, such as `clips/KEY-1/`. Every file it makes goes there, its scripts and frames too, because another subagent may be at work beside it. It writes nowhere else, and it doesn't stop or restart the local copy.
- The job and the answer you want, as below.

Never give it the upload link, or the whole prompt.

**Its job:** every row gets a clip. Only after a real try that failed does a row get the next best source, in the order of step 7. It films the before of each changed screen too. It looks at the start and the end of every clip, and films again when a page is empty, cut off or still loading.

**Its answer,** in at most 30 lines and without its log: for each row the file, its length by the marks and what is seen in it, second by second in a few words. For anything but a clip, also what it tried and the error. The same for each before clip. And the paths of the Feature's `marks.json`, which you need for cutting the clips, and of one contact sheet (`recording-clips.md` has the commands).

## When one answers

Look at its contact sheet yourself. Send the Feature back, saying what is wrong, when a screen is missing, empty, cut off or too small to read. Then put the files in `screens.md`. Write the narration only when every Feature is back, from what the pictures show.

## The check before the upload

Start one fresh subagent that filmed nothing. Give it `demo.mp4`, `chapters.json` and `screens.md`, how commands run here (step 6), and a folder of its own for its frames, such as `check/`. It takes frames from every Feature's chapter, one every 5 seconds, looks at them and lists, with the time in the video:

- each new or changed screen that is never seen,
- each slide of text cards that stands in for a screen,
- each phone screen without a casing,
- each empty page,
- each Feature whose `clips` or `pictures` in `chapters.json` is higher than what the video shows.

It changes nothing. You fix what it lists, then upload.
