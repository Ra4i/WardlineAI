<#
.SYNOPSIS
Restores the demo database and the chat model from demo-backups/.

.DESCRIPTION
For the moment at the venue when something has gone wrong. It overwrites the
database in the given compose project, so it asks first and names exactly what
it is about to replace.

The backend is stopped for the restore: pg_dump's --clean drops the tables, and
that cannot happen under a running API holding connections to them.

One thing to know: the phone's session survives a restore only if
JWT_SIGNING_KEY in .env is the same as when the session was issued. Restoring
the database does not reissue tokens — if you changed that key, the app has to
clear its data and start a new session, and then the restored data belongs to a
user the phone no longer is.

.EXAMPLE
./scripts/demo-restore.ps1

.EXAMPLE
./scripts/demo-restore.ps1 -DumpPath demo-backups/db-20261108-181500.sql -Force
#>
[CmdletBinding()]
param(
    [string]$ProjectName = 'wardlineai',

    # Defaults to the newest db-*.sql in demo-backups/.
    [string]$DumpPath,

    # Leaves the model volume alone and restores only the database.
    [switch]$SkipModel,

    # Skips the confirmation. For scripted runs only.
    [switch]$Force,

    [switch]$NoGpu,

    [int]$HealthTimeoutSeconds = 240
)

. (Join-Path $PSScriptRoot '_demo-common.ps1')

$started = Get-Date
$settings = Read-DotEnv
$backups = Get-BackupDirectory
$compose = Get-ComposeArguments -ProjectName $ProjectName -NoGpu:$NoGpu

$postgres = Get-ContainerName -ProjectName $ProjectName -Service 'postgres'

if ([string]::IsNullOrWhiteSpace($DumpPath)) {
    $newest = Get-ChildItem -LiteralPath $backups -Filter 'db-*.sql' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if (-not $newest) {
        Stop-WithMessage @"
There is no db-*.sql in $backups to restore from.
Run ./scripts/demo-backup.ps1 while the stack is healthy, or pass -DumpPath.
"@
    }

    $DumpPath = $newest.FullName
}

if (-not [System.IO.Path]::IsPathRooted($DumpPath)) {
    $DumpPath = Join-Path (Get-RepoRoot) $DumpPath
}

if (-not (Test-Path -LiteralPath $DumpPath)) {
    Stop-WithMessage "No such dump: $DumpPath"
}

$dump = Get-Item -LiteralPath $DumpPath
$archivePath = Join-Path $backups 'ollama-models.tgz'
$restoreModel = (-not $SkipModel) -and (Test-Path -LiteralPath $archivePath)

Write-Step 'About to restore'
Write-Detail "project:  $ProjectName"
Write-Detail "database: $($dump.Name)  ($([math]::Round($dump.Length / 1MB, 2)) MB, written $($dump.LastWriteTime))"

if ($restoreModel) {
    $archive = Get-Item -LiteralPath $archivePath
    Write-Detail "model:    ollama-models.tgz  ($([math]::Round($archive.Length / 1GB, 2)) GB, written $($archive.LastWriteTime))"
}
elseif ($SkipModel) {
    Write-Detail 'model:    left alone (-SkipModel)'
}
else {
    Write-Warn 'model:    no ollama-models.tgz found, so the model volume is left alone'
}

Write-Host ''
Write-Warn "This REPLACES the database in project '$ProjectName'. Anything in it now is lost."
Confirm-Action -Question 'Restore?' -Force:$Force

if (-not (Test-ContainerExists -Container $postgres)) {
    Write-Step 'Starting Postgres'
    Invoke-Compose -ComposeArguments $compose -Command @('up', '-d', 'postgres')
}

Wait-ForHealthy -Container $postgres -TimeoutSeconds $HealthTimeoutSeconds
Wait-ForDatabase -Container $postgres -Settings $settings

# The API holds connections to the tables the dump is about to drop.
Write-Step 'Stopping the backend'
Invoke-Compose -ComposeArguments $compose -Command @('stop', 'backend')
Write-Ok 'Stopped.'

Write-Step 'Restoring the database'

$user = Get-EnvValue -Settings $settings -Name 'POSTGRES_USER'
$database = Get-EnvValue -Settings $settings -Name 'POSTGRES_DB'
$password = Get-EnvValue -Settings $settings -Name 'POSTGRES_PASSWORD'

# The dump is copied into the container as raw bytes and read by psql there:
# nothing goes through PowerShell's text pipeline, which in Windows PowerShell
# 5.1 re-encodes it (the Cyrillic is lost). Older dumps were themselves written
# by that pipeline, so inside the container, before psql reads it:
#   - a UTF-8 BOM at the start is cut off, and
#   - if the first line ends in CR LF, every CR is removed. pg_dump never writes
#     a raw CR (a CR in data is the two characters \r), so those are all line
#     endings, and left in they would end up in the last column of every row.
# A dump that is already plain UTF-8 with LF is not touched.
$remoteDump = '/tmp/wardlineai-restore.sql'

Invoke-Native -ScriptBlock { docker cp $DumpPath "${postgres}:${remoteDump}" } `
    -FailureMessage "Copying $($dump.Name) into the container failed. Nothing was restored." | Out-Null

# No double quotes in it: Windows PowerShell 5.1 mangles them inside an
# argument to a native command. $1 and $2 are the user and database.
$prepare = 'f=' + $remoteDump + '; ' +
    'if [ x$(head -c 3 $f | od -An -tx1 | tr -d '' \n'') = xefbbbf ]; then tail -c +4 $f > $f.1 && mv $f.1 $f; fi; ' +
    'if head -n 1 $f | grep -q $(printf ''\r''); then tr -d ''\r'' < $f > $f.1 && mv $f.1 $f; fi; ' +
    'psql -U $1 -d $2 -X -q -v ON_ERROR_STOP=1 -f $f 2>&1'

# ON_ERROR_STOP so a failed statement fails the restore instead of leaving the
# database half-replaced and looking fine. psql's own message is the only thing
# that explains a failed restore, so stderr is folded into the output (2>&1,
# inside the container) and shown rather than swallowed.
$psqlOutput = Get-NativeOutput -ScriptBlock {
    docker exec -e "PGPASSWORD=$password" $postgres sh -c $prepare restore $user $database
}

$psqlExit = $script:LastNativeExitCode

Invoke-Native -IgnoreExitCode -ScriptBlock { docker exec $postgres rm -f $remoteDump } | Out-Null

# psql exits non-zero on an error under ON_ERROR_STOP; the text is checked as
# well, so an error can never scroll past as success.
$psqlFailed = $psqlExit -ne 0 -or [bool](@($psqlOutput) | Select-String -Pattern '(^|\s)(ERROR|FATAL):|^psql: error' -Quiet)

if ($psqlFailed) {
    Write-Host ''
    Write-Host '  psql said:' -ForegroundColor Yellow

    foreach ($line in @($psqlOutput | Select-Object -Last 15)) {
        Write-Host "    $line"
    }

    Stop-WithMessage @"
Restoring $($dump.Name) failed, and the database may now be half-replaced.
Try again with an older dump, or recreate the project's volumes and restore into a clean one.
"@
}

Write-Ok 'Restored.'

if ($restoreModel) {
    Write-Step 'Restoring the chat model'

    $volume = Get-VolumeName -ProjectName $ProjectName -Volume 'ollama-models'
    $helper = Get-HelperImage
    Assert-ImageAvailable -Image $helper

    Write-Warn "This replaces everything in the volume $volume."
    Confirm-Action -Question 'Replace the model volume?' -Force:$Force

    Invoke-Compose -ComposeArguments $compose -Command @('stop', 'ollama')

    # Emptied first: unpacking over a half-present model leaves manifests that
    # point at blobs which are not there.
    Invoke-Native -ScriptBlock {
        docker run --rm `
            -v "${volume}:/data" `
            -v "${backups}:/backup:ro" `
            $helper sh -c 'rm -rf /data/* /data/.[!.]* 2>/dev/null; tar -xzf /backup/ollama-models.tgz -C /data'
    } -FailureMessage "Unpacking ollama-models.tgz into $volume failed. The volume may be incomplete." | Out-Null

    Invoke-Compose -ComposeArguments $compose -Command @('up', '-d', 'ollama')
    Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'ollama') -TimeoutSeconds $HealthTimeoutSeconds

    $model = Get-EnvValue -Settings $settings -Name 'LLM_CHAT_MODEL' `
        -Default 'hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M'

    $ollama = Get-ContainerName -ProjectName $ProjectName -Service 'ollama'
    $present = (Get-NativeOutput -ScriptBlock { docker exec $ollama ollama list }) |
        Select-String -SimpleMatch $model -Quiet

    if (-not $present) {
        Stop-WithMessage "The volume was restored but $model is not listed. Check:  docker exec $ollama ollama list"
    }

    Write-Ok "$model is back."
}

Write-Step 'Starting everything again'
Invoke-Compose -ComposeArguments $compose -Command @('up', '-d')

Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'ai-service') -TimeoutSeconds $HealthTimeoutSeconds
Wait-ForHealthy -Container (Get-ContainerName -ProjectName $ProjectName -Service 'backend') -TimeoutSeconds $HealthTimeoutSeconds

$seeded = Invoke-Psql -Container $postgres -Settings $settings -Sql @'
select count(*) from users where deleted_at is null and mode is not null;
'@

$elapsed = [math]::Round(((Get-Date) - $started).TotalSeconds)

Write-Step "Restored in $elapsed s"
Write-Detail "Users with a mode set: $(@($seeded | Where-Object { $_ -match '^\d+$' }) -join '')"
Write-Host ''
Write-Host '  On the phone: pull to refresh.' -ForegroundColor White
Write-Host '  If it shows an empty account instead, its session belongs to a different user —' -ForegroundColor White
Write-Host '  that happens when JWT_SIGNING_KEY in .env changed since the session was issued.' -ForegroundColor White
Write-Host '  Then: clear the app data, choose a mode, and run ./scripts/demo-seed.ps1.' -ForegroundColor White
Write-Host ''
Write-Host '  Warm the model up before you present:  ./scripts/demo-setup.ps1' -ForegroundColor White
Write-Host ''
