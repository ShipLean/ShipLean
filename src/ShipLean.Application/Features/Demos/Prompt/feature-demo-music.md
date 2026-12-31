Music. Add music only when a music file listed in step 10 has a note that says it suits demos, whichever kind of demo the note names. Otherwise skip this part. Use one track. Join the segments into `voice.mp4` instead of `demo.mp4`, with the join command of step 11. Then mix the track under it. TRACK is the file name in the curl command of the track you chose, so look it up there and never guess its number. END is the length of `voice.mp4` in seconds, minus 3. A track shorter than the video loops.

```bash
{{ffmpeg}} -hide_banner -v error -y -i voice.mp4 -stream_loop -1 -i TRACK \
  -filter_complex "[1:a]loudnorm=I=-36:TP=-6,aresample=48000,afade=t=in:d=2,afade=t=out:st=END:d=3[music];[0:a][music]amix=inputs=2:duration=first:normalize=0[a]" \
  -map 0:v -map "[a]" -map_metadata 0 -map_chapters 0 -c:v copy -c:a aac -ar 48000 -ac 2 -movflags +faststart demo.mp4
{{ffmpeg}} -hide_banner -nostats -i voice.mp4 -map 0:a -af ebur128 -f null -
{{ffmpeg}} -hide_banner -nostats -i demo.mp4 -map 0:a -af ebur128 -f null -
```

The last two commands print the integrated level of the voices and of the mix. The mix must be within 1 LU of `voice.mp4`, and every word must still be easy to hear. If either is not true, join the segments into `demo.mp4` again without music, and say so in your closing comment.
