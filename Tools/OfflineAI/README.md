# 本地语音服务 / Local speech service

给 AI 陪骑提供本地语音识别和语音合成。准备好后，日常使用不需要联网。

Local speech recognition and synthesis for the AI companions. Once set up, everyday use needs no internet connection.

- 语音识别 / Speech recognition: SenseVoice-Small（可换成 faster-whisper / can be switched to faster-whisper）
- 语音合成 / Speech synthesis: Qwen3-TTS 0.6B CustomVoice
- 对话模型 / Chat model: 见 [../Ollama](../Ollama/README.md) / see [../Ollama](../Ollama/README.md)

## 安装 / Install

需要 Windows x64 和 Python 3.11。在本目录打开 PowerShell：

Needs Windows x64 and Python 3.11. Open PowerShell in this folder:

```powershell
py -3.11 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
.\.venv\Scripts\python.exe download_models.py sensevoice tts
```

使用 NVIDIA 显卡时，再安装对应的 CUDA 版本：

For an NVIDIA GPU, also install the CUDA build:

```powershell
.\.venv\Scripts\python.exe -m pip install --force-reinstall --no-deps torch==2.8.0 torchaudio==2.8.0 --index-url https://download.pytorch.org/whl/cu128
```

## 启动 / Start

双击 `start_offline_ai.cmd`，然后打开 `http://127.0.0.1:8000/health` 查看状态。按 Ctrl+C 关闭。

Double-click `start_offline_ai.cmd`, then open `http://127.0.0.1:8000/health` to check the status. Press Ctrl+C to stop.

设置在 `server_config.json`，每一项都可以用 `OFFLINE_AI_<字段大写>` 环境变量覆盖。

Settings are in `server_config.json`. Each one can be overridden with an `OFFLINE_AI_<FIELD>` environment variable.

## 接口 / Endpoints

| 接口 / Endpoint | 输入 / Input | 输出 / Output |
|---|---|---|
| `GET /health` | | 两个模型的状态 / Status of both models |
| `POST /asr` | 16 kHz 单声道 PCM16 WAV，`language` 为 `zh` 或 `en` / 16 kHz mono PCM16 WAV, `language` `zh` or `en` | 识别文字 / Recognised text |
| `POST /tts` | `{ "text": "你好。", "voice": "Vivian", "language": "zh" }` | WAV 音频 / WAV audio |

服务不保存音频和文字。

The service does not store audio or text.

## 测试 / Test

```powershell
.\.venv\Scripts\python.exe -m unittest -v test_server.py
```

测试用的是假模型，只检查接口，不检查真实音质和速度。

The tests use stand-in models. They check the endpoints, not real voice quality or speed.
