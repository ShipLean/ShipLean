**With Docker:**

```bash
for f in s*.wav; do docker exec demo-{{demo_item}} ffmpeg -hide_banner -v error -y -i "$f" -af loudnorm=I=-16:TP=-1.5:LRA=11 -ar 24000 "${f%.wav}-n.wav"; done
```

**Without Docker:**

```bash
for f in s*.wav; do $FF -hide_banner -v error -y -i "$f" -af loudnorm=I=-16:TP=-1.5:LRA=11 -ar 24000 "${f%.wav}-n.wav"; done
```
