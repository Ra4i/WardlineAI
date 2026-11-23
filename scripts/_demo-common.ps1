# Shared helpers for the demo-day scripts. Dot-sourced, never run on its own.
#
# Every script here stops at the first failure with a message you can act on,
# and none of them print a secret: credentials are read from .env and handed to
# containers through the environment, never echoed.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Windows PowerShell 5.1 wraps every stderr line from a native executable in an
# ErrorRecord, and under $ErrorActionPreference = 'Stop' that aborts the script
# even when the command exited 0 — and docker compose writes its progress to
# stderr. So native commands go through these two: 'Stop' stays in force for
# cmdlets, while here the exit code is what decides.
function Invoke-Native {
    param(
        [Parameter(Mandatory)][scriptblock]$ScriptBlock,
        [string]$FailureMessage,
        [switch]$IgnoreExitCode
    )

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'

    try {
        & $ScriptBlock
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }

    if (-not $IgnoreExitCode -and $code -ne 0) {
        if ([string]::IsNullOrWhiteSpace($FailureMessage)) {
            $FailureMessage = "A command exited with code $code."
        }

        Stop-WithMessage $FailureMessage
    }

    return $code
}

# Same relaxation, but hands back what the command printed and leaves the exit
# code in $script:LastNativeExitCode for the caller to check if it cares.
function Get-NativeOutput {
    param([Parameter(Mandatory)][scriptblock]$ScriptBlock)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'

    try {
        $output = & $ScriptBlock 2>$null
        $script:LastNativeExitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }

    return $output
}

# Same relaxation again, but prints every line as it arrives and hands the
# lines back as well. For a long command whose output is worth watching and
# worth keeping: silence for minutes looks like a hang, and the lines are the
# only explanation when it fails. stderr is merged in because that is where a
# builder writes its progress.
function Invoke-NativeTee {
    param([Parameter(Mandatory)][scriptblock]$ScriptBlock)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $lines = New-Object System.Collections.Generic.List[string]

    try {
        & $ScriptBlock 2>&1 | ForEach-Object {
            # With stderr merged, each of those lines arrives as an
            # ErrorRecord; its text is what the command printed.
            $line = if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.Exception.Message } else { "$_" }

            $lines.Add($line)
            Write-Host "    $line" -ForegroundColor DarkGray
        }

        $script:LastNativeExitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }

    # The comma keeps this a list: returning a collection otherwise unrolls
    # it, and a one-line result would come back as a bare string.
    return , $lines
}

function Write-Step {
    param([Parameter(Mandatory)][string]$Message)

    Write-Host ''
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Write-Detail {
    param([Parameter(Mandatory)][string]$Message)

    Write-Host "    $Message"
}

function Write-Ok {
    param([Parameter(Mandatory)][string]$Message)

    Write-Host "    $Message" -ForegroundColor Green
}

function Write-Warn {
    param([Parameter(Mandatory)][string]$Message)

    Write-Host "    $Message" -ForegroundColor Yellow
}

function Stop-WithMessage {
    param([Parameter(Mandatory)][string]$Message)

    Write-Host ''
    Write-Host "FAILED: $Message" -ForegroundColor Red
    exit 1
}

function Get-RepoRoot {
    return (Split-Path -Parent $PSScriptRoot)
}

function Get-BackupDirectory {
    $path = Join-Path (Get-RepoRoot) 'demo-backups'

    if (-not (Test-Path $path)) {
        New-Item -ItemType Directory -Path $path | Out-Null
    }

    return $path
}

# .env is the single source for credentials and ports, so the scripts and the
# stack can never disagree about them.
function Read-DotEnv {
    $path = Join-Path (Get-RepoRoot) '.env'

    if (-not (Test-Path $path)) {
        Stop-WithMessage "No .env in the repository root. Copy .env.example to .env and fill it in."
    }

    $values = @{}

    foreach ($line in Get-Content -LiteralPath $path -Encoding UTF8) {
        $trimmed = $line.Trim()

        if ($trimmed -eq '' -or $trimmed.StartsWith('#')) {
            continue
        }

        $separator = $trimmed.IndexOf('=')

        if ($separator -lt 1) {
            continue
        }

        $name = $trimmed.Substring(0, $separator).Trim()
        $value = $trimmed.Substring($separator + 1).Trim()

        $values[$name] = $value
    }

    return $values
}

function Get-EnvValue {
    param(
        [Parameter(Mandatory)][hashtable]$Settings,
        [Parameter(Mandatory)][string]$Name,
        [string]$Default
    )

    if ($Settings.ContainsKey($Name) -and -not [string]::IsNullOrWhiteSpace($Settings[$Name])) {
        return $Settings[$Name]
    }

    if ($PSBoundParameters.ContainsKey('Default')) {
        return $Default
    }

    Stop-WithMessage "$Name is not set in .env, and the scripts need it."
}

function Get-ComposeArguments {
    param(
        [Parameter(Mandatory)][string]$ProjectName,
        [switch]$NoGpu
    )

    $root = Get-RepoRoot

    $arguments = @(
        'compose'
        '--project-name', $ProjectName
        '--env-file', (Join-Path $root '.env')
        '-f', (Join-Path $root 'docker-compose.yml')
        '-f', (Join-Path $root 'docker-compose.override.yml')
    )

    # The demo setup runs Ollama on the GPU. -NoGpu is for a machine without
    # one, where the model runs on the CPU and may miss the first-token
    # deadline (see README, "Local chat model").
    if (-not $NoGpu) {
        $arguments += @('-f', (Join-Path $root 'docker-compose.gpu.yml'))
    }

    return $arguments
}

function Invoke-Compose {
    param(
        [Parameter(Mandatory)][string[]]$ComposeArguments,
        [Parameter(Mandatory)][string[]]$Command,
        [string]$FailureMessage
    )

    if ([string]::IsNullOrWhiteSpace($FailureMessage)) {
        $FailureMessage = "docker compose $($Command -join ' ') failed."
    }

    Invoke-Native -ScriptBlock { & docker @ComposeArguments @Command } -FailureMessage $FailureMessage | Out-Null
}

# Declared here so reading it before the first probe is not an error under
# Set-StrictMode, which a caller may have turned on.
$script:ComposeHasProgressFlag = $null

# True when this docker compose takes the top-level --progress flag. It is
# top-level only: `docker compose --progress plain build`, never
# `docker compose build --progress plain`. Probed once and remembered.
function Test-ComposeProgressFlag {
    if ($null -eq $script:ComposeHasProgressFlag) {
        $help = Get-NativeOutput -ScriptBlock { docker compose --help }

        $script:ComposeHasProgressFlag =
            $script:LastNativeExitCode -eq 0 -and
            [bool]($help | Select-String -SimpleMatch '--progress')
    }

    return $script:ComposeHasProgressFlag
}

# Builds images and shows what the builder is doing.
#
# BuildKit's default progress UI (--progress auto) redraws itself with ANSI
# control codes and wants a console handle. Everything here runs through a
# PowerShell pipeline, which is not one, so on Windows the build dies before
# it starts with "failed to get console: The handle is invalid". Plain
# progress is one line at a time and needs no console. BUILDKIT_PROGRESS is
# set as well, for a compose too old to have the flag and for the builder it
# shells out to.
#
# A failed build prints what Docker actually said. The cause is usually in
# those lines — a missing base image, a full disk, a compile error — and
# guessing at one cause sends people looking in the wrong place.
function Invoke-ComposeBuild {
    param(
        [Parameter(Mandatory)][string[]]$ComposeArguments,
        [string[]]$Services = @()
    )

    $arguments = @($ComposeArguments)

    if (Test-ComposeProgressFlag) {
        $arguments += @('--progress', 'plain')
    }

    $arguments += 'build'
    $arguments += $Services

    $previousProgress = $env:BUILDKIT_PROGRESS
    $env:BUILDKIT_PROGRESS = 'plain'

    try {
        $output = Invoke-NativeTee -ScriptBlock { & docker @arguments }
    }
    finally {
        # Assigning $null would leave it set to an empty string, so a
        # variable that was not there before is removed rather than emptied.
        if ($null -eq $previousProgress) {
            Remove-Item Env:BUILDKIT_PROGRESS -ErrorAction SilentlyContinue
        }
        else {
            $env:BUILDKIT_PROGRESS = $previousProgress
        }
    }

    if ($script:LastNativeExitCode -eq 0) {
        return
    }

    Write-Host ''
    Write-Host '  docker said:' -ForegroundColor Yellow

    foreach ($line in @($output | Select-Object -Last 25)) {
        Write-Host "    $line"
    }

    # Only named when the output shows it, because this one is invisible
    # otherwise: an antivirus intercepting HTTPS breaks package downloads
    # inside the build with a certificate error and nothing else.
    $certificate = $output | Select-String -Pattern 'CERTIFICATE_VERIFY_FAILED|self[- ]signed certificate|certificate verify failed|unable to get local issuer' -Quiet

    $hint = if ($certificate) {
        'A package download could not verify a certificate. Something is intercepting HTTPS (Avast and other antivirus do this). Turn HTTPS scanning off for the build, and never disable certificate verification instead.'
    }
    else {
        'The lines above are the build''s own error.'
    }

    Stop-WithMessage @"
Building the images failed (docker compose build exited $script:LastNativeExitCode).
$hint
"@
}

function Assert-DockerRunning {
    Get-NativeOutput -ScriptBlock { docker info --format '{{.ServerVersion}}' } | Out-Null

    if ($script:LastNativeExitCode -ne 0) {
        Stop-WithMessage 'Docker is not responding. Start Docker Desktop and wait for it to say "Engine running".'
    }
}

function Get-ContainerName {
    param(
        [Parameter(Mandatory)][string]$ProjectName,
        [Parameter(Mandatory)][string]$Service
    )

    return "$ProjectName-$Service-1"
}

function Test-ContainerExists {
    param([Parameter(Mandatory)][string]$Container)

    Get-NativeOutput -ScriptBlock { docker container inspect $Container } | Out-Null

    return $script:LastNativeExitCode -eq 0
}

# Waits on Docker's own health check, which is what compose uses to order
# startup, so this agrees with the stack rather than guessing at readiness.
function Wait-ForHealthy {
    param(
        [Parameter(Mandatory)][string]$Container,
        [int]$TimeoutSeconds = 180
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $lastStatus = 'unknown'

    while ((Get-Date) -lt $deadline) {
        if (Test-ContainerExists -Container $Container) {
            $lastStatus = Get-NativeOutput -ScriptBlock {
                docker container inspect --format '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' $Container
            }

            if ($lastStatus -eq 'healthy') {
                Write-Ok "$Container is healthy."
                return
            }

            if ($lastStatus -eq 'none') {
                Write-Ok "$Container is running (it defines no health check)."
                return
            }
        }

        Start-Sleep -Seconds 3
    }

    Stop-WithMessage @"
$Container did not become healthy within $TimeoutSeconds seconds (last status: $lastStatus).
Look at what it said:  docker logs --tail 50 $Container
"@
}

# Docker's health check for Postgres is pg_isready, which can pass against the
# bootstrap server that initdb runs while it is still setting the cluster up on
# a brand-new volume. A restore started in that window fails. So before writing
# to the database, wait until it actually answers a query.
function Wait-ForDatabase {
    param(
        [Parameter(Mandatory)][string]$Container,
        [Parameter(Mandatory)][hashtable]$Settings,
        [int]$TimeoutSeconds = 120
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)

    while ((Get-Date) -lt $deadline) {
        $answer = Invoke-Psql -Container $Container -Settings $Settings -Sql 'select 1;' -AllowFailure

        if ($script:LastNativeExitCode -eq 0 -and ($answer -join '') -match '1') {
            Write-Ok 'The database is answering queries.'
            return
        }

        Start-Sleep -Seconds 2
    }

    Stop-WithMessage "The database in $Container did not answer a query within $TimeoutSeconds seconds."
}

# A container that already has tar and psql, so the scripts never pull a
# helper image. That matters at the venue, where there may be no network.
function Get-HelperImage {
    return 'postgres:16'
}

function Assert-ImageAvailable {
    param([Parameter(Mandatory)][string]$Image)

    Get-NativeOutput -ScriptBlock { docker image inspect $Image } | Out-Null

    if ($script:LastNativeExitCode -ne 0) {
        Stop-WithMessage @"
The image $Image is not on this machine, and pulling it needs the network.
Pull it once while you have a connection:  docker pull $Image
"@
    }
}

function Get-VolumeName {
    param(
        [Parameter(Mandatory)][string]$ProjectName,
        [Parameter(Mandatory)][string]$Volume
    )

    return "${ProjectName}_$Volume"
}

function Test-VolumeExists {
    param([Parameter(Mandatory)][string]$Volume)

    Get-NativeOutput -ScriptBlock { docker volume inspect $Volume } | Out-Null

    return $script:LastNativeExitCode -eq 0
}

function Confirm-Action {
    param(
        [Parameter(Mandatory)][string]$Question,
        [switch]$Force
    )

    if ($Force) {
        Write-Warn 'Confirmed by -Force.'
        return
    }

    $answer = Read-Host "$Question [y/N]"

    if ($answer -ne 'y' -and $answer -ne 'Y') {
        Write-Host ''
        Write-Host 'Nothing was changed.' -ForegroundColor Yellow
        exit 1
    }
}

# One psql query, returned as plain rows. The password goes in through the
# environment so it is never part of a command line or any output.
function Invoke-Psql {
    param(
        [Parameter(Mandatory)][string]$Container,
        [Parameter(Mandatory)][hashtable]$Settings,
        [Parameter(Mandatory)][string]$Sql,
        [switch]$AllowFailure
    )

    $user = Get-EnvValue -Settings $Settings -Name 'POSTGRES_USER'
    $database = Get-EnvValue -Settings $Settings -Name 'POSTGRES_DB'
    $password = Get-EnvValue -Settings $Settings -Name 'POSTGRES_PASSWORD'

    $output = Get-NativeOutput -ScriptBlock {
        docker exec -e "PGPASSWORD=$password" $Container `
            psql -U $user -d $database -t -A -F '|' -v ON_ERROR_STOP=1 -c $Sql
    }

    if ($script:LastNativeExitCode -ne 0 -and -not $AllowFailure) {
        # $output can carry the server's own message, which never contains the
        # password; the command line never did either.
        Stop-WithMessage "A database query failed: $($output -join ' ')"
    }

    return $output
}
