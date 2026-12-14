# Runs a command with the project secrets guaranteed in this process's environment.
# Secrets are pulled from Infisical via Scripts/sync-secrets.ps1 ONLY when a required key
# is absent; values are never printed. Nothing is persisted — same contract as sync-secrets.ps1
# (each new shell/process starts with an empty environment and needs its own load).
#
# Usage (in the same invocation as the command — no param() block on purpose, so every
# argument, including --flag style ones, lands in $args and passes through untouched):
#   ./Scripts/with-secrets.ps1 dotnet test --verbosity minimal --filter Category=HealthCheck
#   ./Scripts/with-secrets.ps1 ./Scripts/test-parallel-rerun.ps1

$ErrorActionPreference = 'Stop'

if ($args.Count -eq 0) {
    Write-Error 'usage: with-secrets.ps1 <command> [args...]'
    exit 2
}

$requiredKeys = @(
    'GITHUB_PAT',
    'GITHUB_UI_EMAIL',
    'GITHUB_UI_PASSWORD',
    'GITHUB_UI_PAT',
    'SLACK_BOT_TOKEN'
)
$missing = @($requiredKeys | Where-Object { [string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable($_)) })
if ($missing.Count -gt 0) {
    & (Join-Path $PSScriptRoot 'sync-secrets.ps1')
}

if ($args.Count -eq 1) {
    & $args[0]
}
else {
    & $args[0] $args[1..($args.Count - 1)]
}
exit $LASTEXITCODE
