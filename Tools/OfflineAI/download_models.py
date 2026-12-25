"""Explicit ONLINE preparation command. The server never calls this module."""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import json
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SPECS = {
    "sensevoice": ("FunAudioLLM/SenseVoiceSmall", "SenseVoiceSmall"),
    "tts": ("Qwen/Qwen3-TTS-12Hz-0.6B-CustomVoice", "Qwen3-TTS-12Hz-0.6B-CustomVoice"),
    "tts-1.7b": ("Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice", "Qwen3-TTS-12Hz-1.7B-CustomVoice"),
    "whisper": ("Systran/faster-whisper-small", "faster-whisper-small"),
}


def main():
    parser = argparse.ArgumentParser(description="Download model snapshots once while online; record immutable revisions.")
    parser.add_argument("models", nargs="*", choices=tuple(SPECS), default=["sensevoice", "tts"])
    parser.add_argument("--revision", default="main", help="Optional fixed Hub commit for a single selected model")
    args = parser.parse_args()
    if args.revision != "main" and len(args.models) != 1:
        parser.error("--revision requires exactly one model")
    # This command is deliberately online; do not inherit server launch offline flags.
    for key in ("HF_HUB_OFFLINE", "TRANSFORMERS_OFFLINE", "HF_DATASETS_OFFLINE", "MODELSCOPE_OFFLINE"):
        os.environ.pop(key, None)
    os.environ["HF_HUB_DISABLE_TELEMETRY"] = "1"
    from huggingface_hub import HfApi, snapshot_download
    api = HfApi()
    for name in args.models:
        repo, folder = SPECS[name]
        destination = ROOT / "models" / folder
        sha = api.model_info(repo, revision=args.revision).sha
        # Download all tokenizer/config/weight files, including Qwen speech_tokenizer/.
        snapshot_download(repo_id=repo, revision=sha, local_dir=destination)
        manifest = {"repo_id": repo, "revision": sha, "downloaded_utc": datetime.now(timezone.utc).isoformat()}
        (destination / "offline_manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        print(f"Prepared {repo}@{sha}: {destination}")


if __name__ == "__main__":
    main()
