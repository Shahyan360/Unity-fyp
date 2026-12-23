param([string]$Address = 'http://127.0.0.1:11435', [string]$Base = 'qwen3.5:2b-q4_K_M', [string]$Name = 'lumen-qwen3.5-2b-text')
# Lumen only sends text, so it does not need the base model's vision projector.
# The text-only tag reuses the same weight blob (no extra disk) and loads with
# ~1.2 GB less system memory and ~0.9 GB less GPU memory, with identical answers
# (measured 2026-12-23, D:\Lumen-Review-20261223\ModelFootprint).
$ErrorActionPreference = 'Stop'
$ollama = (Get-Command ollama -ErrorAction Stop).Source
$previousHost = $env:OLLAMA_HOST
try {
    $env:OLLAMA_HOST = ([Uri]$Address).Authority
    $installed = (Invoke-RestMethod "$Address/api/tags" -TimeoutSec 5).models.name
    if ($installed -contains "$Name`:latest" -or $installed -contains $Name) { return $Name }
    if (-not ($installed -contains $Base)) { return $Base }
    $source = & $ollama show $Base --modelfile 2>$null
    $lines = @($source | Where-Object { $_ -notmatch '^\s*#' })
    $from = @($lines | Where-Object { $_ -match '^FROM ' })
    if ($from.Count -lt 1) { return $Base }
    # Keep the first FROM (language weights); drop the projector and the long licence block.
    $keep = @($from[0]) + @($lines | Where-Object { $_ -match '^(TEMPLATE|RENDERER|PARSER|PARAMETER) ' })
    $file = Join-Path ([IO.Path]::GetTempPath()) ("lumen-text-" + [Guid]::NewGuid().ToString('N') + '.Modelfile')
    Set-Content -LiteralPath $file -Value $keep -Encoding utf8
    try { & $ollama create $Name -f $file | Out-Null } finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
    if ($LASTEXITCODE -ne 0) { return $Base }
    return $Name
} catch {
    return $Base
} finally {
    $env:OLLAMA_HOST = $previousHost
}
