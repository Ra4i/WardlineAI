<#
.SYNOPSIS
Backs up the demo database and the chat model.

.DESCRIPTION
Docker volumes are not backups: this machine's Docker data has been wiped once
already, taking the database and the 2.5 GB model with it. This writes both to
demo-backups/ as ordinary files, so a wipe costs minutes instead of a download
you may not be able to make at the venue.

The database goes to a timestamped file, so you keep the history. The model
goes to a single ollama-models.tgz, because the second copy of the same 2.5 GB
is worth nothing — demo-setup.ps1 looks for exactly that name.

demo-backups/ is git-ignored. Nothing here is ever committed.

.EXAMPLE
./scripts/demo-backup.ps1

.EXAMPLE
./scripts/demo-backup.ps1 -SkipModel
#>
[CmdletBinding()]
param(
    [string]$ProjectName = 'wardlineai',

    # The model tarball is 2.5 GB and only changes when the model does.
    [switch]$SkipModel,

    [switch]$NoGpu
)

. (Join-Path $PSScriptRoot '_demo-common.ps1')

$started = Get-Date
$settings = Read-DotEnv
$backups = Get-BackupDirectory

$postgres = Get-ContainerName -ProjectName $ProjectName -Service 'postgres'

if (-not (Test-ContainerExists -Container $postgres)) {
    Stop-WithMessage "$postgres is not running. Run ./scripts/demo-setup.ps1 first."
}

Write-Step 'Backing up the database'

$user = Get-EnvValue -Settings $settings -Name 'POSTGRES_USER'
$database = Get-EnvValue -Settings $settings -Name 'POSTGRES_DB'
$password = Get-EnvValue -Settings $settings -Name 'POSTGRES_PASSWORD'

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dumpPath = Join-Path $backups "db-$stamp.sql"

# --clean --if-exists so the dump can be restored straight over a database
# that already has these tables, which is what demo-restore.ps1 does.
#
# The dump is written by pg_dump itself, to a file inside the container, and
# copied out with docker cp: raw bytes, exactly as pg_dump wrote them (UTF-8,
# LF, no byte-order mark). It must never go through PowerShell's pipeline:
# Windows PowerShell 5.1 turns every line into a string and Out-File then adds
# a BOM and turns each LF into CR LF.
$remoteDump = '/tmp/wardlineai-backup.sql'

$dumped = Invoke-Native -IgnoreExitCode -ScriptBlock {
    docker exec -e "PGPASSWORD=$password" $postgres `
        pg_dump -U $user -d $database --clean --if-exists --no-owner --no-privileges -f $remoteDump
}

if ($dumped -eq 0) {
    $dumped = Invoke-Native -IgnoreExitCode -ScriptBlock {
        docker cp "${postgres}:${remoteDump}" $dumpPath
    }
}

Invoke-Native -IgnoreExitCode -ScriptBlock { docker exec $postgres rm -f $remoteDump } | Out-Null

if ($dumped -ne 0) {
    if (Test-Path -LiteralPath $dumpPath) {
        Remove-Item -LiteralPath $dumpPath -Force
    }

    Stop-WithMessage 'pg_dump failed. The half-written file was removed.'
}

$dumpSize = (Get-Item -LiteralPath $dumpPath).Length

if ($dumpSize -lt 1024) {
    Remove-Item -LiteralPath $dumpPath -Force
    Stop-WithMessage "The dump came out at $dumpSize bytes, which cannot be a real database. It was removed."
}

Write-Ok "$([System.IO.Path]::GetFileName($dumpPath))  ($([math]::Round($dumpSize / 1MB, 2)) MB)"

# A quick look at what is actually in it, so a backup that captured an empty
# database is obvious now rather than at the venue.
$counts = Invoke-Psql -Container $postgres -Settings $settings -Sql @'
select
  (select count(*) from users where deleted_at is null),
  (select count(*) from journal_entries),
  (select count(*) from action_plans),
  (select count(*) from messages);
'@

$row = @($counts | Where-Object { $_ -match '\|' })[0]

if ($row) {
    $parts = $row.Split('|')
    Write-Detail "contains: $($parts[0].Trim()) users, $($parts[1].Trim()) diary entries, $($parts[2].Trim()) plans, $($parts[3].Trim()) chat messages"
}

if (-not $SkipModel) {
    Write-Step 'Backing up the chat model'

    $volume = Get-VolumeName -ProjectName $ProjectName -Volume 'ollama-models'

    if (-not (Test-VolumeExists -Volume $volume)) {
        Stop-WithMessage "There is no volume $volume to back up. Run ./scripts/demo-setup.ps1 first."
    }

    $helper = Get-HelperImage
    Assert-ImageAvailable -Image $helper

    $archivePath = Join-Path $backups 'ollama-models.tgz'
    $temporaryName = "ollama-models.$stamp.part"

    Write-Detail 'This is about 2.5 GB and takes a couple of minutes.'

    # Written under a temporary name and moved into place, so an interrupted
    # run never leaves a truncated tarball that setup would trust.
    # id_ed25519 is Ollama's own identity keypair, regenerated on first start.
    # A backup file has no business carrying a private key, and the model does
    # not need it, so it is left out.
    $archived = Invoke-Native -IgnoreExitCode -ScriptBlock {
        docker run --rm `
            -v "${volume}:/data:ro" `
            -v "${backups}:/backup" `
            $helper tar -czf "/backup/$temporaryName" `
                --exclude=./id_ed25519 --exclude=./id_ed25519.pub `
                -C /data .
    }

    if ($archived -ne 0) {
        $partial = Join-Path $backups $temporaryName

        if (Test-Path -LiteralPath $partial) {
            Remove-Item -LiteralPath $partial -Force
        }

        Stop-WithMessage "Archiving $volume failed. The partial file was removed."
    }

    Move-Item -LiteralPath (Join-Path $backups $temporaryName) -Destination $archivePath -Force

    $archiveSize = (Get-Item -LiteralPath $archivePath).Length

    if ($archiveSize -lt 100MB) {
        Stop-WithMessage @"
ollama-models.tgz came out at $([math]::Round($archiveSize / 1MB, 2)) MB, which is too small to hold the model.
The volume may be empty. Check:  docker exec $(Get-ContainerName -ProjectName $ProjectName -Service 'ollama') ollama list
"@
    }

    Write-Ok "ollama-models.tgz  ($([math]::Round($archiveSize / 1GB, 2)) GB)"
}

$elapsed = [math]::Round(((Get-Date) - $started).TotalSeconds)

Write-Step "Backed up in $elapsed s"
Write-Detail "Folder: $backups"
Write-Host ''
Write-Host '  Copy that folder somewhere off this machine as well — a USB stick is enough.' -ForegroundColor White
Write-Host '  A wiped Docker takes the volumes with it, but not these files.' -ForegroundColor White
Write-Host ''
