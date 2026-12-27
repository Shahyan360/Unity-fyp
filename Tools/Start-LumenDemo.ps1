param([Parameter(Mandatory=$true)][string]$Player, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Player -PathType Leaf)) { throw "Player not found: $Player" }
$playerPath = (Resolve-Path -LiteralPath $Player).Path
$address = 'http://127.0.0.1:5000'
if (-not (Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue)) {
    if ($CheckOnly) { throw 'Start the local backend before checking the demo.' }
    $env:LUMEN_CONVERSATION_PROVIDER = 'local'
    $launch = Join-Path $PSScriptRoot 'Start-LumenBackend.ps1'
    $logs = Join-Path (Split-Path -Parent $PSScriptRoot) 'Builds\LocalLLM'
    New-Item -ItemType Directory -Path $logs -Force | Out-Null
    $logName = 'demo-backend-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
    Start-Process -FilePath 'powershell.exe' -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File "' + $launch + '"') -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logs ($logName+'.out.log')) -RedirectStandardError (Join-Path $logs ($logName+'.err.log')) | Out-Null
}
$deadline = [DateTime]::UtcNow.AddSeconds(100)
do {
    $config = $speech = $null
    try {
        $config = Invoke-RestMethod "$address/conversation/config" -TimeoutSec 2
        $speech = Invoke-RestMethod "$address/speech/config" -TimeoutSec 2
    } catch { }
    if ($config -and ($config.provider -ne 'local' -or $config.answer_engine -ne 'ollama' -or $config.cloud_answers)) {
        throw 'The running service is not configured for the tested local demonstration. Restart it with Start-Lumen-Backend.cmd.'
    }
    if ($config -and $speech.engine -in @('kokoro','piper') -and $speech.ready) { break }
    if ($CheckOnly) { throw 'The local model or the local voice (Kokoro or Piper) is not ready yet.' }
    Start-Sleep -Milliseconds 500
} while ([DateTime]::UtcNow -lt $deadline)
if (-not $config -or $speech.engine -notin @('kokoro','piper') -or -not $speech.ready) { throw 'Local startup did not finish. Check the backend logs in Builds\LocalLLM.' }
$probeBody = @{query='Reply with the single word Ready.';scenario='general_assistant'} | ConvertTo-Json
$probe = Invoke-RestMethod "$address/chat/stream" -Method Post -ContentType 'application/json' -Body $probeBody -TimeoutSec 35
$packets = @(([string]$probe -split '\r?\n') | Where-Object {$_ -and $_.Trim()} | ForEach-Object {$_ | ConvertFrom-Json})
$answer = @($packets | Where-Object {$_.event -eq 'done'})
if ($answer.Count -ne 1 -or $answer[0].result.response_source -ne 'ollama') {
    throw 'The local model did not complete its readiness answer. Restart the local model service before presenting.'
}
if ($CheckOnly) {
    [pscustomobject]@{ Player=$playerPath; Provider=$config.provider; Model=$config.model; LocalSpeech=$speech.engine; Ready=$speech.ready }
    return
}
$profile = Join-Path (Split-Path -Parent $playerPath) 'DemoProfile'
New-Item -ItemType Directory -Path $profile -Force | Out-Null
$preferences = Join-Path $profile 'isolated-preferences.json'
$store = if (Test-Path -LiteralPath $preferences) {
    Get-Content -LiteralPath $preferences -Raw | ConvertFrom-Json
} else {
    [pscustomobject]@{ entries=@(
        [pscustomobject]@{key='Lumen.SpeechVolume';value='90'},
        [pscustomobject]@{key='Lumen.MuteVoice';value='0'}
    ) }
}
$store.entries = @($store.entries | Where-Object {$_.key -ne 'Lumen.Offline'}) + @([pscustomobject]@{key='Lumen.Offline';value='0'})
$store | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $preferences -Encoding UTF8
Start-Process -FilePath $playerPath -WorkingDirectory (Split-Path -Parent $playerPath) -ArgumentList @('-lumen-test-profile',('"'+$profile+'"'))
