param([string]$Config = "")
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$taskPython = Join-Path $PSScriptRoot ".venv\Scripts\python.exe"
if (-not (Test-Path -LiteralPath $taskPython)) {
    Write-Error "Offline AI environment is missing. Follow README.md installation and download steps first. Startup never downloads dependencies or models."
    exit 1
}
if ([string]::IsNullOrWhiteSpace($Config)) {
    $Config = if ($env:OFFLINE_AI_CONFIG) { $env:OFFLINE_AI_CONFIG } else { Join-Path $PSScriptRoot "server_config.json" }
}
$env:HF_HUB_OFFLINE = "1"
$env:TRANSFORMERS_OFFLINE = "1"
$env:HF_DATASETS_OFFLINE = "1"
$env:HF_HUB_DISABLE_TELEMETRY = "1"
$env:MODELSCOPE_OFFLINE = "1"
$env:GRADIO_ANALYTICS_ENABLED = "False"
$env:DO_NOT_TRACK = "1"
$env:PYTHONUTF8 = "1"
& $taskPython server.py --config $Config
exit $LASTEXITCODE
