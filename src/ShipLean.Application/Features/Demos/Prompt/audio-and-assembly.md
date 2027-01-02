# Audio and assembly (steps 8 and 11)

## The audio

```python
import json, os, soundfile as sf
D = ...  # the `D =` line in step 8
os.environ.setdefault("HF_HOME", D + "/hf")
os.environ.setdefault("HF_HUB_OFFLINE", "1")
from pocket_tts import TTSModel
m = TTSModel.load_model()  # load once: it is slow
voices = {v: m.get_state_for_audio_prompt(v) for v in ("anna", "stuart_bell", "cosette")}
segments = [{"id": "s01", "voice": "anna", "text": "Hello, I'm Ann."}]  # all of them
durations = {}
for s in segments:
    audio = m.generate_audio(voices[s["voice"]], s["text"])   # 1-D torch tensor
    sf.write(s["id"] + ".wav", audio.numpy(), m.sample_rate)
    durations[s["id"]] = audio.shape[0] / m.sample_rate
json.dump(durations, open("durations.json", "w"))
```

## Assembly (step 11)

Build one MP4 segment per narration segment, so slides and clips join the same way. Each has the segment's levelled WAV, padded with a short pause; `-t` is the segment's duration plus 0.6 s, and at least 10 s for a clip segment that shows a screen (step 7). The clip was filmed before the narration, so cut it to fit: START and LENGTH come from its part in the `marks.json` of its Feature's folder (`start`, and `end` less `start`). With a longer segment the last frame stands still for up to 10 s, and the next part never starts early. With a shorter one the hold is cut.

```bash
# A slide segment (slide.png is the 1280x720 screenshot, logo.png the 40 px logo):
ffmpeg -hide_banner -v error -y -loop 1 -framerate 30 -i slide.png -i s01-n.wav -i logo.png \
  -filter_complex "[0:v]scale=1280:720[bg];[bg][2:v]overlay=W-w-24:H-h-24,format=yuv420p[v];[1:a]apad=pad_dur=0.6[a]" \
  -map "[v]" -map "[a]" -t 3.6 -r 30 -c:v libx264 -crf 23 -c:a aac -ar 48000 -ac 2 seg-s01.mp4

# A clip segment (rec.webm is the recording; START is the part's mark and LENGTH how long the part lasts, in seconds):
ffmpeg -hide_banner -v error -y -ss START -t LENGTH -i rec.webm -i s02-n.wav -i logo.png \
  -filter_complex "[0:v]scale=1280:720,fps=30,tpad=stop_mode=clone:stop_duration=10[bg];[bg][2:v]overlay=W-w-24:H-h-24,format=yuv420p[v];[1:a]apad=pad_dur=0.6[a]" \
  -map "[v]" -map "[a]" -t 2.6 -c:v libx264 -crf 23 -c:a aac -ar 48000 -ac 2 seg-s02.mp4
```

Join them in order, with the chapters as ffmetadata. `list.txt` has one `file 'seg-s01.mp4'` line per segment. `meta.txt` starts `;FFMETADATA1` and has one `[CHAPTER]` per chapter, milliseconds:

```
;FFMETADATA1
[CHAPTER]
TIMEBASE=1/1000
START=0
END=3600
title=Intro
```

```bash
ffmpeg -hide_banner -v error -y -f concat -safe 0 -i list.txt -i meta.txt -map 0:v -map 0:a -map_metadata 1 \
  -c copy -pix_fmt yuv420p -movflags +faststart demo.mp4
```
