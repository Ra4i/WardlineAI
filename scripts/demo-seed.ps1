<#
.SYNOPSIS
Fills the phone's own user with demo data.

.DESCRIPTION
The phone creates its own anonymous user on first launch, so the demo data has
to land on that one and not on a user some script created. This picks the
newest user that has a mode set.

Why that rule: POST /session creates a user with no mode, so anything created
by curl or by a health check is invisible to it. The app sets a mode as soon
as you choose one on the first screen. The newest such user is therefore the
phone you just set up — and if there is more than one recent candidate the
script lists them and stops rather than guessing.

seed-demo itself is unchanged: this resolves an id and passes it to the
existing --user-id, which already refuses an id that does not exist.

.EXAMPLE
./scripts/demo-seed.ps1

.EXAMPLE
./scripts/demo-seed.ps1 -UserId 3faf7c52-49d4-49c7-a955-7a6d2a503058 -Reset
#>
[CmdletBinding()]
param(
    [string]$ProjectName = 'wardlineai',

    # Skips the search and seeds exactly this user.
    [string]$UserId,

    # Replaces demo rows the user already has. Without it, seed-demo refuses to
    # touch a user that has any.
    [switch]$Reset,

    [switch]$NoGpu
)

. (Join-Path $PSScriptRoot '_demo-common.ps1')

$settings = Read-DotEnv
$compose = Get-ComposeArguments -ProjectName $ProjectName -NoGpu:$NoGpu

$postgres = Get-ContainerName -ProjectName $ProjectName -Service 'postgres'
$backend = Get-ContainerName -ProjectName $ProjectName -Service 'backend'

foreach ($container in @($postgres, $backend)) {
    if (-not (Test-ContainerExists -Container $container)) {
        Stop-WithMessage "$container is not running. Run ./scripts/demo-setup.ps1 first."
    }
}

if ([string]::IsNullOrWhiteSpace($UserId)) {
    Write-Step 'Finding the phone''s user'

    # Mode set, not deleted, newest first. A curl-created user has no mode and
    # cannot be picked by accident.
    $candidates = Invoke-Psql -Container $postgres -Settings $settings -Sql @'
select id, mode, to_char(created_at, 'YYYY-MM-DD HH24:MI:SS')
from users
where deleted_at is null and mode is not null
order by created_at desc
limit 5;
'@

    $rows = @($candidates | Where-Object { $_ -match '\|' })

    if ($rows.Count -eq 0) {
        $anyUser = Invoke-Psql -Container $postgres -Settings $settings `
            -Sql 'select count(*) from users where deleted_at is null;'

        Stop-WithMessage @"
No user has a mode set, so there is nothing that can be the phone's user.
Users in the database: $($anyUser -join '')

Open the app and choose a mode on the first screen, then run this again.
"@
    }

    $first = $rows[0].Split('|')
    $UserId = $first[0].Trim()
    $mode = $first[1].Trim()
    $createdAt = $first[2].Trim()

    Write-Detail "Newest user with a mode: $UserId"
    Write-Detail "  mode: $mode, created: $createdAt UTC"

    if ($rows.Count -gt 1) {
        Write-Host ''
        Write-Warn "$($rows.Count) users have a mode. The others, newest first:"

        foreach ($row in $rows[1..($rows.Count - 1)]) {
            $parts = $row.Split('|')
            Write-Warn "  $($parts[0].Trim())  mode: $($parts[1].Trim())  created: $($parts[2].Trim()) UTC"
        }

        Write-Host ''
        Write-Detail 'If the one above is not the phone you just set up, stop and pass -UserId instead.'
        Confirm-Action -Question "Seed ${UserId}?"
    }
}
else {
    Write-Step "Seeding the user you named"
    Write-Detail $UserId
}

Write-Step 'Seeding'

# With ASPNETCORE_ENVIRONMENT=Development the API logs every SQL statement, and
# the seeder runs hundreds — 77 KB of output that buries its own summary. These
# quiet the log for this one command so the summary is what you see.
#
# The base image has no Kerberos libraries, so Npgsql prints "Cannot load
# library libgssapi_krb5.so.2" on the first connection. It is harmless: Npgsql
# falls back and the password authentication works.
$arguments = @('exec',
    '-e', 'Demo__SeedEnabled=true',
    '-e', 'Logging__LogLevel__Default=Warning',
    '-e', 'Logging__LogLevel__Microsoft.EntityFrameworkCore=Warning',
    'backend',
    'dotnet', 'WardlineAI.Api.dll', 'seed-demo', '--user-id', $UserId)

if ($Reset) {
    $arguments += '--reset'
}

# seed-demo prints its own summary — counts and ids only, never a token or a
# connection string — so its output is the report.
Invoke-Compose -ComposeArguments $compose -Command $arguments -FailureMessage @"
seed-demo refused or failed. Its message above says why. The usual causes:
  - the user already has demo rows      -> run again with -Reset
  - Demo:SeedEnabled is not true        -> this script sets it; check appsettings overrides
  - the database is not migrated yet    -> start the backend once and let it migrate
"@

# Exit code 0 is not enough. seed-demo refuses by printing a reason, and a
# warning from the runtime on the way past can make a failed run look fine, so
# the rows themselves are the proof.
Write-Step 'Checking what landed'

$verified = Invoke-Psql -Container $postgres -Settings $settings -Sql @"
select
  (select count(*) from risk_assessments where user_id = '$UserId'),
  (select count(*) from action_plans where user_id = '$UserId'),
  (select count(*) from journal_entries where user_id = '$UserId'),
  (select count(*) from progress_snapshots where user_id = '$UserId'),
  (select count(*) from diary_insights where user_id = '$UserId'),
  (select coalesce(sum(total_points), 0) from user_points where user_id = '$UserId');
"@

$row = @($verified | Where-Object { $_ -match '\|' })[0]

if (-not $row) {
    Stop-WithMessage "Could not read back what was seeded for $UserId."
}

$counts = $row.Split('|') | ForEach-Object { [int]$_.Trim() }

Write-Detail "risk assessments:   $($counts[0])"
Write-Detail "action plans:       $($counts[1])"
Write-Detail "diary entries:      $($counts[2])"
Write-Detail "progress snapshots: $($counts[3])"
Write-Detail "diary insights:     $($counts[4])"
Write-Detail "points:             $($counts[5])"

if ($counts[0] -lt 1 -or $counts[1] -lt 1 -or $counts[2] -lt 1) {
    Stop-WithMessage @"
seed-demo exited without an error but $UserId has no demo data.
Read its output above: it prints the reason it refused.
"@
}

Write-Ok 'The data is there.'

Write-Step 'Done'
Write-Detail "Seeded user: $UserId"
Write-Host ''
Write-Host '  On the phone:' -ForegroundColor White
Write-Host '    1. FULLY close the app (swipe it away from the recents list, not just Back).'
Write-Host '    2. Open it again.'
Write-Host '       Screens loaded before the seeding keep what they already had, so a'
Write-Host '       pull to refresh is not always enough; a restart reloads everything.'
Write-Host '    3. The dashboard, diary and progress screens should all be full.'
Write-Host ''
Write-Host '  Then back up, so the venue needs no network:' -ForegroundColor White
Write-Host '    ./scripts/demo-backup.ps1'
Write-Host ''
