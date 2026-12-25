"""Local ASR/TTS for VR Cycling. Runtime never downloads weights or logs spoken text."""
from __future__ import annotations

import argparse
import asyncio
from contextlib import asynccontextmanager, contextmanager, redirect_stderr, redirect_stdout
from dataclasses import dataclass, fields
from importlib.metadata import PackageNotFoundError, version
import io
import json
import logging
import os
from pathlib import Path
import re
import threading
import time
from typing import Literal
import wave

from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse, Response
import numpy as np
from pydantic import BaseModel, ConfigDict, Field

from offline_runtime import enforce_offline, local_address, model_identity

ROOT = Path(__file__).resolve().parent
LOGGER = logging.getLogger("offline_ai")
# Model libraries can initialize their own handlers while imports are quiet.
# Keep that sink alive for the process lifetime; a closed sink causes logging
# diagnostics to print the exception traceback, which could contain input text.
_MODEL_OUTPUT_SINK = open(os.devnull, "w")
if not LOGGER.handlers:
    LOGGER.addHandler(logging.StreamHandler())
LOGGER.setLevel(logging.INFO)
LOGGER.propagate = False


@contextmanager
def quiet_model_output():
    # Some model packages use a logging handler holding the original stderr, so
    # redirecting stdout/stderr alone does not prevent transcript-bearing logs.
    previous = logging.root.manager.disable
    logging.disable(logging.CRITICAL)
    try:
        with redirect_stdout(_MODEL_OUTPUT_SINK), redirect_stderr(_MODEL_OUTPUT_SINK):
            yield
    finally:
        logging.disable(previous)


@dataclass
class Settings:
    host: str = "127.0.0.1"
    port: int = 8000
    device: str = "auto"
    asr_backend: str = "sensevoice"
    asr_model_dir: str = "models/SenseVoiceSmall"
    tts_model_dir: str = "models/Qwen3-TTS-12Hz-0.6B-CustomVoice"
    female_voice: str = "Vivian"
    male_voice: str = "Ryan"
    asr_max_seconds: int = 60
    tts_max_characters: int = 2000
    tts_max_new_tokens: int = 2048

    @classmethod
    def load(cls, path: Path):
        data = json.loads(path.read_text(encoding="utf-8-sig"))
        for field in fields(cls):
            value = os.environ.get("OFFLINE_AI_" + field.name.upper())
            if value:
                data[field.name] = int(value) if field.name in ("port", "asr_max_seconds", "tts_max_characters", "tts_max_new_tokens") else value
        result = cls(**data)
        if result.asr_backend not in ("sensevoice", "faster-whisper"):
            raise ValueError("asr_backend must be sensevoice or faster-whisper")
        if not local_address(result.host, binding=True) or not 1 <= result.port <= 65535:
            raise ValueError("Bind host must be a local/private literal IP (or localhost)")
        if not 1 <= result.asr_max_seconds <= 120 or not 1 <= result.tts_max_characters <= 4000:
            raise ValueError("Invalid input limits")
        if not 64 <= result.tts_max_new_tokens <= 4096:
            raise ValueError("Invalid TTS token limit")
        return result

    def model_path(self, value: str) -> Path:
        path = Path(value).expanduser()
        return (ROOT / path).resolve() if not path.is_absolute() else path.resolve()


def package_version(name: str) -> str:
    try:
        return version(name)
    except PackageNotFoundError:
        return "not-installed"


def decode_wav(data: bytes, max_seconds: int) -> np.ndarray:
    try:
        with wave.open(io.BytesIO(data), "rb") as wav:
            if wav.getnchannels() != 1 or wav.getframerate() != 16000 or wav.getsampwidth() != 2 or wav.getcomptype() != "NONE":
                raise ValueError("wav_must_be_pcm16_16000hz_mono")
            count = wav.getnframes()
            if not 160 <= count <= max_seconds * 16000:
                raise ValueError("wav_duration_out_of_range")
            raw = wav.readframes(count)
            if len(raw) != count * 2:
                raise ValueError("wav_truncated")
            return np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0
    except (wave.Error, EOFError) as exc:
        raise ValueError("wav_invalid") from exc


def encode_wav(samples, sample_rate: int) -> bytes:
    audio = np.asarray(samples, dtype=np.float32).reshape(-1)
    if audio.size == 0 or sample_rate < 8000 or sample_rate > 96000 or not np.isfinite(audio).all():
        raise ValueError("tts_audio_invalid")
    pcm = (np.clip(audio, -1, 1) * 32767).astype("<i2").tobytes()
    output = io.BytesIO()
    with wave.open(output, "wb") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(sample_rate)
        wav.writeframes(pcm)
    return output.getvalue()


class ModelRuntime:
    def __init__(self, settings: Settings):
        self.settings = settings
        self.asr = None
        self.tts = None
        # Serialize both engines: a single client, bounded VRAM, no thread-unsafe model calls.
        self.lock = threading.Lock()
        self.states = {
            "asr": {"available": False, "model": "", "service": "FunASR/SenseVoice" if settings.asr_backend == "sensevoice" else "faster-whisper", "version": package_version("funasr" if settings.asr_backend == "sensevoice" else "faster-whisper"), "error": "not_loaded"},
            "tts": {"available": False, "model": "", "service": "qwen-tts", "version": package_version("qwen-tts"), "error": "not_loaded"},
        }

    def load(self):
        enforce_offline()
        for kind in ("asr", "tts"):
            try:
                path = self.settings.model_path(getattr(self.settings, kind + "_model_dir"))
                self.states[kind]["model"] = model_identity(path)
                # Libraries occasionally print input/outputs or remote errors. Never persist them.
                with quiet_model_output():
                    getattr(self, "_load_" + kind)(path)
                self.states[kind].update(available=True, error="")
                LOGGER.info("%s model loaded and warmed", kind)
            except Exception as exc:
                setattr(self, kind, None)
                code = "model_files_missing" if isinstance(exc, FileNotFoundError) else "load_or_warmup_" + type(exc).__name__
                self.states[kind].update(available=False, error=code)
                LOGGER.warning("%s unavailable: %s", kind, code)

    def _device(self):
        import torch
        if self.settings.device == "auto":
            return "cuda:0" if torch.cuda.is_available() else "cpu"
        return self.settings.device

    def _load_asr(self, path: Path):
        if self.settings.asr_backend == "sensevoice":
            from funasr import AutoModel
            from funasr.register import tables
            from funasr.tokenizer.sentencepiece_tokenizer import SentencepiecesTokenizer
            import sentencepiece

            class LocalSentencepiecesTokenizer(SentencepiecesTokenizer):
                def _build_sentence_piece_processor(self):
                    if self.sp is None:
                        # SentencePiece's C++ file API fails on some Windows
                        # non-ASCII paths. Python reads the exact same model bytes.
                        self.sp = sentencepiece.SentencePieceProcessor(model_proto=Path(self.bpemodel).read_bytes())

            tables.tokenizer_classes["LocalSentencepiecesTokenizer"] = LocalSentencepiecesTokenizer
            self.asr = AutoModel(model=str(path), tokenizer="LocalSentencepiecesTokenizer", device=self._device(), trust_remote_code=False, disable_update=True, disable_pbar=True, check_latest=False)
        else:
            from faster_whisper import WhisperModel
            device = self._device()
            self.asr = WhisperModel(str(path), device="cuda" if device.startswith("cuda") else "cpu", device_index=int(device.split(":")[1]) if ":" in device else 0, compute_type="float16" if device.startswith("cuda") else "int8", local_files_only=True)
        self._recognize(np.zeros(16000, dtype=np.float32), "en")

    def _load_tts(self, path: Path):
        import torch
        from qwen_tts import Qwen3TTSModel
        device = self._device()
        dtype = torch.float32 if device == "cpu" else torch.bfloat16 if torch.cuda.is_bf16_supported() else torch.float16
        self.tts = Qwen3TTSModel.from_pretrained(str(path), device_map=device, dtype=dtype, attn_implementation="sdpa", local_files_only=True)
        supported = {x.lower() for x in self.tts.get_supported_speakers()}
        if any(x.lower() not in supported for x in (self.settings.female_voice, self.settings.male_voice)):
            raise ValueError("configured_voice_not_supported")
        # Warm both presets/languages; only announce available after synthesis succeeds.
        self._synthesize("你好。", self.settings.female_voice, "zh")
        self._synthesize("Hello.", self.settings.male_voice, "en")

    def health(self):
        return {"status": "ok" if all(s["available"] for s in self.states.values()) else "degraded", "offline": True, **{k: dict(v) for k, v in self.states.items()}}

    def _recognize(self, audio: np.ndarray, language: str) -> str:
        if self.settings.asr_backend == "faster-whisper":
            segments, _ = self.asr.transcribe(audio, language=language, beam_size=1, vad_filter=False, condition_on_previous_text=False)
            return " ".join(s.text.strip() for s in segments).strip()
        # VAD already runs in Unity. Bounded chunks also support the 60s profile recorder.
        # Fixed boundaries may lose a word; ordinary utterances stay within one chunk.
        parts = []
        for start in range(0, len(audio), 20 * 16000):
            result = self.asr.generate(input=audio[start:start + 20 * 16000], cache={}, language=language, use_itn=True, batch_size=1, disable_pbar=True)
            for item in result:
                # Keep plain text; remove SenseVoice emotion/event metadata, not emoji substitutions.
                text = re.sub(r"<\|[^|]*\|>", "", item.get("text", "")).strip()
                if text:
                    parts.append(text)
        return ("" if language == "zh" else " ").join(parts)

    def _synthesize(self, text: str, voice: str, language: str) -> bytes:
        waveforms, rate = self.tts.generate_custom_voice(text=text, language="Chinese" if language == "zh" else "English", speaker=voice, non_streaming_mode=True, max_new_tokens=self.settings.tts_max_new_tokens)
        return encode_wav(waveforms[0], int(rate))

    def run_asr(self, audio: np.ndarray, language: str) -> str:
        with self.lock, quiet_model_output():
            return self._recognize(audio, language)

    def run_tts(self, text: str, voice: str, language: str) -> bytes:
        with self.lock, quiet_model_output():
            return self._synthesize(text, voice, language)


class TTSRequest(BaseModel):
    model_config = ConfigDict(extra="forbid")
    text: str = Field(min_length=1, max_length=4000)
    voice: str = Field(min_length=1, max_length=64)
    language: Literal["zh", "en", "Chinese", "English"] = "en"


def create_app(settings: Settings | None = None, runtime=None) -> FastAPI:
    settings = settings or Settings.load(Path(os.environ.get("OFFLINE_AI_CONFIG", str(ROOT / "server_config.json"))))
    runtime = runtime or ModelRuntime(settings)

    @asynccontextmanager
    async def lifespan(app):
        await asyncio.to_thread(runtime.load)
        yield

    app = FastAPI(title="VR Cycling Offline AI", lifespan=lifespan, docs_url=None, redoc_url=None)
    app.state.runtime = runtime
    # No validation response should echo submitted text/audio.
    @app.exception_handler(RequestValidationError)
    async def bad_input(request, exc):
        return JSONResponse(status_code=422, content={"detail": "invalid_request_fields"})

    @app.get("/health")
    def health():
        return runtime.health()

    @app.post("/asr")
    async def asr(file: UploadFile = File(...), language: Literal["zh", "en"] = Form(...)):
        if not runtime.states["asr"]["available"]:
            raise HTTPException(503, "asr_unavailable")
        start = time.perf_counter()
        maximum = settings.asr_max_seconds * 16000 * 2 + 65536
        try:
            data = await file.read(maximum + 1)
        finally:
            await file.close()
        if len(data) > maximum:
            raise HTTPException(413, "audio_too_large")
        try:
            audio = decode_wav(data, settings.asr_max_seconds)
        except ValueError as exc:
            raise HTTPException(422, str(exc)) from None
        try:
            text = await asyncio.to_thread(runtime.run_asr, audio, language)
        except Exception as exc:
            LOGGER.warning("asr inference failed: %s", type(exc).__name__)
            raise HTTPException(503, "asr_inference_failed") from None
        state = runtime.states["asr"]
        return {"text": text, "model": state["model"], "service": state["service"], "version": state["version"], "duration_ms": round((time.perf_counter() - start) * 1000, 2)}

    @app.post("/tts")
    async def tts(body: TTSRequest):
        if not runtime.states["tts"]["available"]:
            raise HTTPException(503, "tts_unavailable")
        if body.voice not in (settings.female_voice, settings.male_voice):
            raise HTTPException(422, "voice_not_configured")
        text = body.text.strip()
        if not text or len(text) > settings.tts_max_characters:
            raise HTTPException(422, "text_length_out_of_range")
        language = "zh" if body.language in ("zh", "Chinese") else "en"
        start = time.perf_counter()
        try:
            wav = await asyncio.to_thread(runtime.run_tts, text, body.voice, language)
        except Exception as exc:
            LOGGER.warning("tts inference failed: %s", type(exc).__name__)
            raise HTTPException(503, "tts_inference_failed") from None
        state = runtime.states["tts"]
        return Response(wav, media_type="audio/wav", headers={"X-AI-Model": state["model"], "X-AI-Service": state["service"], "X-AI-Version": state["version"], "X-AI-Voice": body.voice, "X-Duration-Ms": str(round((time.perf_counter() - start) * 1000, 2)), "Cache-Control": "no-store"})

    return app


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--config", type=Path, default=Path(os.environ.get("OFFLINE_AI_CONFIG", str(ROOT / "server_config.json"))))
    args = parser.parse_args()
    settings = Settings.load(args.config)
    import uvicorn
    # One worker: do not duplicate both GPU models. Access logs never include query text.
    uvicorn.run(create_app(settings), host=settings.host, port=settings.port, workers=1, access_log=False, log_level="info")


if __name__ == "__main__":
    main()
