<#
.SYNOPSIS
Brings the demo stack up and makes sure the chat model is loaded.

.DESCRIPTION
Written for demo day, where the network may be bad or missing. By default it
builds nothing and pulls nothing: it starts the images already on the machine,
and restores the model from demo-backups/ollama-models.tgz if the volume is
empty. A pull is the last resort and it says so before trying.

.EXAMPLE
./scripts/demo-setup.ps1

.EXAMPLE
./scripts/demo-setup.ps1 -Rebuild
#>
[CmdletBinding()]
param(
    [string]$ProjectName = 'wardlineai',

    # Rebuilds the backend and ai-service images. Needs the network (NuGet and
    # PyPI), and with Avast HTTPS scanning on, pip inside the build fails.
    [switch]$Rebuild,

    [switch]$NoGpu,

    [int]$HealthTimeoutSeconds = 240,

    # Skips the warm-up request. The first real message is then a cold load,
    # tens of seconds, which on stage looks like the app is broken.
    [switch]$SkipWarmUp
)

. (Join-Path $PSScriptRoot '_demo-common.ps1')

$started = Get-Date
$settings = Read-DotEnv
$compose = Get-ComposeArguments -ProjectName $ProjectName -NoGpu:$NoGpu

$model = Get-EnvValue -Settings $settings -Name 'LLM_CHAT_MODEL' `
    -Default 'hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M'
$apiPort = Get-EnvValue -Settings $settings -Name 'API_PORT' -Default '5242'
$aiPort = Get-EnvValue -Settings $settings -Name 'AI_SERVICE_PORT' -Default '8001'

Write-Step "Checking Docker"
Assert-DockerRunning
Write-Ok 'Docker is responding.'

Write-Step "Starting the stack (project: $ProjectName)"

if ($Rebuild) {
    Write-Warn 'Rebuilding images. This needs the network (NuGet and PyPI).'

    # Built as its own step rather than with `up --build`, so a build that
    # fails is reported as a build failure, with the builder's own output,
    # instead of as a stack that would not start.
    Invoke-ComposeBuild -ComposeArguments $compose

    Write-Ok 'Images built.'

    Invoke-Compose -ComposeArguments $compose -Command @('up', '-d') `
        -FailureMessage 'The images built, but the stack did not start. Look at what the containers said:  docker compose logs'
}
else {
    # No --build on purpose: compose reuses the images already here, so this
    # works with no network at all.
    Invoke-Compose -ComposeArguments $compose -Command @('up', '-d') `
        -FailureMessage @'
The stack did not start. If compose says it needs to build an image, that image
is missing from this machine: run once with -Rebuild while you have a network.
'@
}

Write-Step 'Waiting for health'
Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'postgres') -TimeoutSeconds $HealthTimeoutSeconds
Wait-ForDatabase -Container (Get-ContainerName -ProjectName $ProjectName -Service 'postgres') -Settings $settings
Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'ollama') -TimeoutSeconds $HealthTimeoutSeconds
Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'ai-service') -TimeoutSeconds $HealthTimeoutSeconds
Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'backend') -TimeoutSeconds $HealthTimeoutSeconds

$ollama = Get-ContainerName -ProjectName $ProjectName -Service 'ollama'

Write-Step "Checking the chat model"

$present = (Get-NativeOutput -ScriptBlock { docker exec $ollama ollama list }) |
    Select-String -SimpleMatch $model -Quiet

if ($present) {
    Write-Ok "$model is already in the volume."
}
else {
    $archive = Join-Path (Get-BackupDirectory) 'ollama-models.tgz'

    if (Test-Path -LiteralPath $archive) {
        Write-Detail "The model is missing. Restoring it from $archive (no network needed)."

        $volume = Get-VolumeName -ProjectName $ProjectName -Volume 'ollama-models'
        $helper = Get-HelperImage
        Assert-ImageAvailable -Image $helper

        $backupMount = Get-BackupDirectory

        Invoke-Native -ScriptBlock {
            docker run --rm `
                -v "${volume}:/data" `
                -v "${backupMount}:/backup:ro" `
                $helper tar -xzf /backup/ollama-models.tgz -C /data
        } -FailureMessage "Unpacking $archive into $volume failed." | Out-Null

        # Ollama reads its manifests at startup, so it has to see the restored
        # files rather than the empty directory it started with.
        Invoke-Compose -ComposeArguments $compose -Command @('restart', 'ollama')
        Wait-ForHealthy -Container $ollama -TimeoutSeconds $HealthTimeoutSeconds

        $present = (Get-NativeOutput -ScriptBlock { docker exec $ollama ollama list }) |
            Select-String -SimpleMatch $model -Quiet

        if (-not $present) {
            Stop-WithMessage @"
$archive was unpacked but $model is still not listed.
The tarball may be from a different model. Check:  docker exec $ollama ollama list
"@
        }

        Write-Ok "Restored $model from the backup."
    }
    else {
        Write-Warn 'The model is missing and there is no demo-backups/ollama-models.tgz to restore from.'
        Write-Warn 'Pulling it needs the network (about 2.5 GB). This is the one step that cannot be done offline.'

        Invoke-Native -ScriptBlock { docker exec $ollama ollama pull $model } -FailureMessage @"
Pulling $model failed. With no network there is nothing more this script can do.
Once you have the model again, run ./scripts/demo-backup.ps1 so the next setup
can restore it offline.
"@ | Out-Null

        Write-Ok "Pulled $model."
        Write-Warn 'Run ./scripts/demo-backup.ps1 now, so you never need the network for this again.'
    }

    # The AI service warms the model at its own startup, which already happened
    # while the model was missing.
    Invoke-Compose -ComposeArguments $compose -Command @('restart', 'ai-service')
    Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'ai-service') -TimeoutSeconds $HealthTimeoutSeconds
}

if (-not $SkipWarmUp) {
    Write-Step 'Warming up the model'

    $apiKey = Get-EnvValue -Settings $settings -Name 'AI_SERVICE_API_KEY'

    $body = @{
        messages = @(@{ role = 'user'; content = 'Здравей' })
    } | ConvertTo-Json -Depth 5

    # Sent as UTF-8 bytes, not as a string: Windows PowerShell 5.1 encodes a
    # string body as ISO-8859-1, which turns the Cyrillic into bytes the
    # service cannot decode, and the request comes back 400.
    $payload = [System.Text.Encoding]::UTF8.GetBytes($body)

    try {
        # Loading 2.5 GB onto the GPU takes the best part of a minute from cold.
        Invoke-WebRequest -Uri "http://localhost:$aiPort/chat" -Method Post `
            -Headers @{ 'X-Api-Key' = $apiKey } `
            -ContentType 'application/json; charset=utf-8' `
            -Body $payload -TimeoutSec 180 -UseBasicParsing | Out-Null

        Write-Ok 'The model answered, so it is loaded and the first real message will be fast.'
    }
    catch {
        Write-Warn "The warm-up request did not succeed: $($_.Exception.Message)"
        Write-Warn 'The stack is up; the first chat message will just be slow while the model loads.'
    }
}

$elapsed = [math]::Round(((Get-Date) - $started).TotalSeconds)

Write-Step "Ready in $elapsed s"
Write-Host ''
Write-Host '  On the phone:' -ForegroundColor White
Write-Host '    1. Make sure the phone is on the same network as this machine.'
Write-Host "    2. The app must point at this machine: WardlineApiBaseUrl = http://<this-machine-ip>:$apiPort"
Write-Host '    3. Clear the app data (Android: App info -> Storage -> Clear data), so it starts a new session.'
Write-Host '    4. Open the app and choose a mode on the first screen.'
Write-Host '    5. Back here, run:  ./scripts/demo-seed.ps1'
Write-Host ''
Write-Host '  Then back up, so the venue needs no network:' -ForegroundColor White
Write-Host '    ./scripts/demo-backup.ps1'
Write-Host ''
