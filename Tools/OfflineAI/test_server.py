"""Contract/failure/privacy tests use fake models; no weights or external requests."""
from __future__ import annotations

import io
import tempfile
import json
import subprocess
import sys
from pathlib import Path
import unittest
from unittest.mock import patch
import wave

from fastapi.testclient import TestClient
import numpy as np

from offline_runtime import local_address, model_identity
from server import ModelRuntime, Settings, create_app, decode_wav, encode_wav


def fixture_wav(rate=16000, channels=1, seconds=0.1):
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as wav:
        wav.setnchannels(channels)
        wav.setsampwidth(2)
        wav.setframerate(rate)
        wav.writeframes(b"\x00\x00" * int(rate * seconds) * channels)
    return buffer.getvalue()


class FakeRuntime:
    def __init__(self):
        self.states = {kind: {"available": True, "model": "test/model@abc123", "service": "fake-" + kind, "version": "1", "error": ""} for kind in ("asr", "tts")}
        self.calls = []
        self.fail = False

    def load(self):
        pass

    def health(self):
        return self.states

    def run_asr(self, audio, language):
        self.calls.append(("asr", audio.shape, language))
        if self.fail:
            raise RuntimeError("PRIVATE text must not leave error boundary")
        return "你好" if language == "zh" else "Hello"

    def run_tts(self, text, voice, language):
        self.calls.append(("tts", text, voice, language))
        if self.fail:
            raise RuntimeError("PRIVATE text must not leave error boundary")
        return fixture_wav(rate=24000)


class ServiceTests(unittest.TestCase):
    def setUp(self):
        self.runtime = FakeRuntime()
        self.client = TestClient(create_app(Settings(), self.runtime))

    def test_asr_pcm_contract_and_identity(self):
        response = self.client.post("/asr", files={"file": ("speech.wav", fixture_wav(), "audio/wav")}, data={"language": "zh"})
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.json()["text"], "你好")
        self.assertEqual(response.json()["model"], "test/model@abc123")
        self.assertEqual(self.runtime.calls, [("asr", (1600,), "zh")])

    def test_asr_rejects_stereo_rate_and_corruption(self):
        for wav in (fixture_wav(channels=2), fixture_wav(rate=44100), b"bad", fixture_wav()[:-3]):
            with self.subTest(payload_bytes=len(wav)):
                result = self.client.post("/asr", files={"file": ("speech.wav", wav)}, data={"language": "en"})
                self.assertEqual(result.status_code, 422)
        self.assertFalse(self.runtime.calls)

    def test_language_required(self):
        response = self.client.post("/asr", files={"file": ("speech.wav", fixture_wav())})
        self.assertEqual(response.status_code, 422)

    def test_tts_returns_pcm_wav_and_actual_voice(self):
        response = self.client.post("/tts", json={"text": "A sentence.", "voice": "Ryan", "language": "English"})
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.headers["content-type"], "audio/wav")
        self.assertEqual(response.headers["x-ai-voice"], "Ryan")
        self.assertEqual(response.headers["x-ai-model"], "test/model@abc123")
        with wave.open(io.BytesIO(response.content)) as wav:
            self.assertEqual((wav.getnchannels(), wav.getsampwidth(), wav.getframerate()), (1, 2, 24000))

    def test_legacy_voice_and_url_not_accepted(self):
        for voice in ("Cherry", "Ethan", "https://example.com/voice"):
            self.assertEqual(self.client.post("/tts", json={"text": "hello", "voice": voice}).status_code, 422)

    def test_validation_does_not_echo_text(self):
        result = self.client.post("/tts", json={"text": "PRIVATE", "voice": "Ryan", "language": "invalid"})
        self.assertEqual(result.status_code, 422)
        self.assertNotIn("PRIVATE", result.text)

    def test_inference_failure_sanitized_and_health_remains(self):
        self.runtime.fail = True
        response = self.client.post("/tts", json={"text": "PRIVATE", "voice": "Vivian"})
        self.assertEqual(response.status_code, 503)
        self.assertNotIn("PRIVATE", response.text)
        self.assertEqual(self.client.get("/health").status_code, 200)

    def test_partial_failure_keeps_other_service(self):
        self.runtime.states["asr"]["available"] = False
        self.assertFalse(self.client.get("/health").json()["asr"]["available"])
        self.assertEqual(self.client.post("/asr", files={"file": ("speech.wav", fixture_wav())}, data={"language": "en"}).status_code, 503)
        self.assertEqual(self.client.post("/tts", json={"text": "hello", "voice": "Ryan"}).status_code, 200)

    def test_size_and_duration_limits(self):
        app = create_app(Settings(asr_max_seconds=1), self.runtime)
        client = TestClient(app)
        for duration, expected in ((2, 422), (4, 413)):
            self.assertEqual(client.post("/asr", files={"file": ("speech.wav", fixture_wav(seconds=duration))}, data={"language": "en"}).status_code, expected)

    def test_wave_encoder_clips_and_rejects_nan(self):
        audio = decode_wav(encode_wav([-2, 2] * 800, 16000), 1)
        self.assertTrue(np.all(np.abs(audio) <= 1))
        with self.assertRaises(ValueError):
            encode_wav([np.nan], 16000)

    def test_private_address_policy(self):
        for host in ("127.0.0.1", "localhost", "10.0.0.2", "172.31.2.1", "192.168.1.2", "::1", "fc00::1", "::ffff:192.168.1.2"):
            self.assertTrue(local_address(host), host)
        for host in ("8.8.8.8", "172.32.0.1", "169.254.169.254", "example.com", "localhost.example.com", "0.0.0.0", "2001:4860:4860::8888"):
            self.assertFalse(local_address(host), host)

    def test_missing_model_manifest_fails_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(FileNotFoundError):
                model_identity(Path(directory))

    def test_partial_model_startup_failure_isolated(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory)
            (path / "offline_manifest.json").write_text(json.dumps({"repo_id": "test/model", "revision": "123"}), encoding="utf-8")
            runtime = ModelRuntime(Settings(asr_model_dir=directory, tts_model_dir=directory))
            with patch("server.enforce_offline"), patch.object(runtime, "_load_asr", side_effect=RuntimeError("PRIVATE")), patch.object(runtime, "_load_tts"):
                runtime.load()
            self.assertFalse(runtime.health()["asr"]["available"])
            self.assertTrue(runtime.health()["tts"]["available"])
            self.assertNotIn("PRIVATE", json.dumps(runtime.health()))

    def test_network_guard_blocks_public_before_connect_or_dns(self):
        # Isolate process-wide guard from TestClient's own socketpair lifecycle.
        code = """
import socket
from offline_runtime import enforce_offline
enforce_offline()
for operation in (lambda: socket.getaddrinfo('example.com', 80), lambda: socket.socket().connect(('8.8.8.8', 80)), lambda: socket.socket().connect_ex(('8.8.8.8', 80))):
    try:
        operation()
        raise AssertionError('public network operation was allowed')
    except OSError as exc:
        assert str(exc) == 'offline_policy_blocked'
assert socket.getaddrinfo('localhost', 8000)
"""
        subprocess.run([sys.executable, "-c", code], cwd=Path(__file__).parent, check=True, timeout=5)


if __name__ == "__main__":
    unittest.main()
