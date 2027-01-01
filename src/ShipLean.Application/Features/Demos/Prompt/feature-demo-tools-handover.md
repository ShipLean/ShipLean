Check `docker version`. **If it prints a server version, use the image** (With Docker). If the command fails or Docker isn't there, install the tools as below (Without Docker).

**With Docker.** The image holds every tool this demo needs: `demo-python` (Python 3.10 or later with `pocket_tts`, `soundfile`, `pygments` and Playwright for Python with its Chromium), `ffmpeg`, `ffprobe`, `curl`, `git`, `dotnet`, `node` and `pnpm`, the Pocket TTS model and voices and the project's demo-start scripts in `/opt/demo-tools`, and a Postgres that is already running. Install nothing. Run it from the project checkout, a plain clone or a worktree, and start one container for the whole demo:

```bash
docker pull {{demo_image}}
docker rm -f demo-{{demo_item}} 2>/dev/null || true
GITDIR=$(git rev-parse --path-format=absolute --git-common-dir)
docker run -d --init --shm-size=1g --memory 8g --name demo-{{demo_item}} --user "$(id -u):$(id -g)" \
  -v "$PWD:$PWD" -v "$GITDIR:$GITDIR" -v feature-demo-cache:/cache -w "$PWD" \
  {{demo_image}} sleep infinity
for i in $(seq 60); do docker exec demo-{{demo_item}} pg_isready -q -h 127.0.0.1 -U postgres && break; sleep 1; done
docker exec demo-{{demo_item}} demo-image-check
```

If the folder is not a git checkout, leave out the `GITDIR` mount. Everything the demo runs goes through `docker exec demo-{{demo_item}} <command>`: `demo-python`, `ffmpeg`, `ffprobe`, the demo-start scripts and the project's start commands. Wherever a command in this prompt or its files starts with `demo-python`, `python3`, `ffmpeg` or `ffprobe`, put `docker exec -w "$PWD" demo-{{demo_item}}` in front of it, so it runs in your working folder. Your working folder is mounted at the same path inside, so file names mean the same on both sides. No port is published: every call to the local copy from your shell goes through `docker exec demo-{{demo_item}} curl ...`, and Playwright inside the container reaches it at `localhost`. Claude Code itself, the Read and Write tools and the upload `curl` stay on this machine; the container is only the toolbox and the box the local copy runs in. Use `docker exec -i` when a command reads standard input.

**Remove the container at the end, also when anything fails.** Run `docker rm -f demo-{{demo_item}}` as your last step, and before you stop on an error. The `feature-demo-cache` volume keeps the package caches between demos and holds no credentials; leave it.

If the pull, `docker run` or `demo-image-check` fails (the check runs only after Postgres answers, so a failure then is real), remove the container (`docker rm -f demo-{{demo_item}}`), then use Without Docker. If that fails too, `comment` on `{{demo_item}}` with the exact failure and stop.

**Without Docker.** Check `ffmpeg`, Playwright and Python 3.10 or later. Install what is missing under `~/.local/demo-tools`:

```bash
mkdir -p ~/.local/demo-tools && cd ~/.local/demo-tools
command -v uv >/dev/null || export PATH="$HOME/.local/bin:$PATH"
CPU=https://download.pytorch.org/whl/cpu
if command -v uv >/dev/null; then
  uv venv venv && uv pip install --python venv/bin/python pocket-tts==4.0.1 "tokenizers<1" soundfile imageio-ffmpeg playwright pygments \
    --extra-index-url $CPU --index-strategy unsafe-best-match
else
  rm -rf venv && python3 -m venv venv && venv/bin/pip install pocket-tts==4.0.1 "tokenizers<1" soundfile imageio-ffmpeg playwright pygments \
    --extra-index-url $CPU
fi
venv/bin/playwright install chromium
HF_HOME="$PWD/hf" venv/bin/python -c 'from pocket_tts import TTSModel; m = TTSModel.load_model(); [m.get_state_for_audio_prompt(v) for v in ("anna", "stuart_bell", "cosette")]'
FF=$(venv/bin/python -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())')
```

The extra index installs the CPU build of torch. Without it, Linux pulls the CUDA build and several GB of NVIDIA wheels. The `HF_HOME` line downloads the Pocket TTS model and the three voices (about 228 MB) into `hf`; it needs no Hugging Face login.

`$FF` has libx264, aac, loudnorm and overlay, and **no ffprobe**. Read an audio duration with `soundfile` (`soundfile.info(path).duration`) and a video duration by parsing the `Duration:` line of `$FF -hide_banner -i file.mp4 2>&1` (the command exits non-zero without an output; that is fine). The commands above install Playwright for Python and its Chromium; another Playwright you already have works as well. `$FF` is a shell variable: set it again in every new shell. If neither `uv` nor `python3 -m venv` works, that is a tool you can't have: comment and stop.

Whenever a command in this prompt or its files starts with `ffmpeg`, use `$FF` in its place, never an `ffmpeg` that happens to be on your PATH. The narration script reads the model and voices from the `hf` folder inside the folder `DEMO_TOOLS` names, so set it in every new shell before you run Python:

```bash
export DEMO_TOOLS="$HOME/.local/demo-tools"
```

If a tool can't be had, `comment` on `{{demo_item}}` with the exact failure and stop.
