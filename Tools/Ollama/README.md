# 本地对话模型 / Local chat model

AI 陪骑的对话由 Ollama 上的 `qwen3:8b` 生成。

The AI companions' replies come from `qwen3:8b` running on Ollama.

1. 下载 [Ollama v0.40.19 便携版](https://github.com/ollama/ollama/releases/download/v0.40.19/ollama-windows-amd64.zip)，解压到 `runtime/`。
   Download the [portable Ollama v0.40.19](https://github.com/ollama/ollama/releases/download/v0.40.19/ollama-windows-amd64.zip) and extract it to `runtime/`.
2. 双击 `start_ollama.cmd`。服务地址是 `127.0.0.1:11434`，只使用本地模型。
   Double-click `start_ollama.cmd`. It serves on `127.0.0.1:11434` and uses local models only.
3. 首次使用时下载模型，约 5.2 GB：
   Download the model on first use, about 5.2 GB:

```powershell
.\runtime\ollama.exe pull qwen3:8b
```

启动脚本会给 Unity 预留 3 GB 显存，其余部分放不下时由 CPU 运行。

The start script keeps 3 GB of GPU memory free for Unity. Layers that do not fit run on the CPU.
