# Video attachments play in ShipLean (SHIP-2486)

Mock-ups, not built yet. `screens/attachment-video.html`, with its PNGs next to it.

A video attached to a work item opens on its attachment page, the same page a Markdown file opens on and the page an MCP `open_url` links to. Today that page says "That attachment is not a Markdown file." and the lists only offer a download.

## Screens

| State | URL | Light | Dark |
|---|---|---|---|
| Paused mid-way, controls showing | `attachment-video.html` | `attachment-video.light.png` | `attachment-video.dark.png` |
| Before the first play | `?state=start` | `attachment-video-start.light.png` | `attachment-video-start.dark.png` |
| Speed menu open | `?state=speed` | `attachment-video-speed.light.png` | `attachment-video-speed.dark.png` |
| Can't play in this browser (an HEVC `.mov`) | `?state=error` | `attachment-video-error.light.png` | `attachment-video-error.dark.png` |
| A video row in the Feature rail and a Story's Attachments | `?state=lists` | `attachment-video-lists.light.png` | `attachment-video-lists.dark.png` |
| Phone, 390 × 844 | `attachment-video.html` at 390 wide | `attachment-video-phone.light.png` | `attachment-video-phone.dark.png` |

## The page

- **Header**: the item it belongs to (← on desktop, the top bar's ‹ on a phone), a type badge, the file name, size, who uploaded it and when (the server's label), and **Download**. There is no Replace for a video.
- **Stage**: always dark, whatever the theme, as in the image viewer. The player is 16:9, up to 1100 px wide, with the page's keyboard shortcuts listed under it on desktop.
- **Player**: Video.js 10's Neutral video skin (`NeutralVideoSkin` from `@videojs/react/video`), themed through its `--media-*` custom properties with ShipLean tokens: accent `--color-accent`, font Inter, radius `--radius-md`. Its own controls: play, time, seek with buffered range, mute and volume, speed (0.5× to 2×), picture in picture, fullscreen. It also brings the skin's shortcuts (Space/K, J/L and arrows, `<` `>`, M, F, I, 0–9) and its screen-reader announcements.
- **Before the first play**: the first frame (`preload="metadata"`) and the skin's big play button. No server-made poster.
- **Can't play**: when the browser raises a media error (an HEVC `.mov` in Chrome or Firefox), the player area says "This browser can't play this video", explains why in one sentence and offers **Download \<name\>**. Length and picture show "—".
- **Side panel** (below the stage on a phone): About this video (type, length, picture size from the video's metadata once loaded, file size, uploaded), Videos on \<item key\> (this one highlighted, the others link to their pages), and What plays here.

## The lists

The Feature's rail groups attachments by kind. Videos get their own **Videos · plays here** group, between Markdown and Images. The name of a video in that group (`RailItem`) and in a Story, Bug or Task's Attachments (`AttachmentRow`) opens its page instead of downloading, with a ▶ before it. Markdown, images and other files keep what they do today. A YouTube line from `publish_video` stays.

## Research (16 Dec 2026)

- **Libraries.** Video.js 10 went GA on 1 Oct 2026 (`@videojs/react` 10.9.0, Apache-2.0, React 18/19). It is the merged successor of Video.js, Plyr, Vidstack, Media Chrome and Mux Player. Vidstack is in security-only maintenance until January 2028 and points people to Video.js 10. The Neutral skin bundle, built with esbuild with React left out, is 88 KB gzipped JS plus 12 KB CSS, so it loads as its own chunk on this page only.
- **Formats.** GitHub (`.mp4`, `.mov`, `.webm`) and GitLab (`.mp4`, `.m4v`, `.mov`, `.webm`, `.ogv`) play videos in the browser's own `<video>` element and don't transcode. Chrome treats MOV as the MP4 container. Declaring `video/quicktime` can stop an H.264 `.mov` from playing. An iPhone records HEVC by default, which Safari plays and Chrome and Firefox play only with hardware support.
- **Transcoding.** Slack, Loom and Discourse transcode to H.264 MP4 or HLS in a background job. That is out of scope here.
