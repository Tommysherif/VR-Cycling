$ErrorActionPreference = 'Stop'
$ollamaExecutable = Join-Path $PSScriptRoot 'runtime/ollama.exe'
$ollamaPidFile = Join-Path $PSScriptRoot 'ollama.pid'
if (-not (Test-Path -LiteralPath $ollamaExecutable)) { throw 'The portable Ollama runtime is missing. See README.md.' }
if (Test-Path -LiteralPath $ollamaPidFile) {
    $previousId = 0
    if ([int]::TryParse((Get-Content -LiteralPath $ollamaPidFile -Raw).Trim(), [ref]$previousId)) {
        $previous = Get-Process -Id $previousId -ErrorAction SilentlyContinue
        if ($previous -and $previous.Path -eq $ollamaExecutable) { Write-Output "Offline Ollama is already running (PID $previousId)."; exit 0 }
    }
}
$listener = Get-NetTCPConnection -LocalPort 11434 -State Listen -ErrorAction SilentlyContinue
if ($listener) { throw 'Port 11434 is occupied by another service. This launcher will not stop or reconfigure it.' }

# These settings apply only to this server process; user/system settings stay intact.
$env:OLLAMA_HOST = '127.0.0.1:11434'
$env:OLLAMA_MODELS = Join-Path $PSScriptRoot 'models'
$env:OLLAMA_NO_CLOUD = '1'
$env:OLLAMA_DEBUG = 'false'
$env:OLLAMA_DEBUG_LOG_REQUESTS = 'false'
$env:OLLAMA_NOHISTORY = '1'
$env:OLLAMA_CONTEXT_LENGTH = '4096'
$env:OLLAMA_NUM_PARALLEL = '1'
$env:OLLAMA_MAX_LOADED_MODELS = '1'
# Reserve 3 GiB on the 6 GiB laptop GPU for Unity; Ollama offloads remaining layers to CPU.
$env:OLLAMA_GPU_OVERHEAD = '3221225472'
# The v0.40 llama.cpp backend uses its own fit margin (MiB), so set both.
$env:LLAMA_ARG_FIT_TARGET = '3072'
New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'logs'), $env:OLLAMA_MODELS -Force | Out-Null
$server = Start-Process -FilePath $ollamaExecutable -ArgumentList 'serve' -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $PSScriptRoot 'logs/server.stdout.log') -RedirectStandardError (Join-Path $PSScriptRoot 'logs/server.stderr.log')
Set-Content -LiteralPath $ollamaPidFile -Value $server.Id -Encoding ascii
Write-Output "Offline Ollama started on http://127.0.0.1:11434 (PID $($server.Id))."
