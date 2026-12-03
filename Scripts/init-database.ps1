
# =====================================================
# Distributed Messaging Lab
# SQL Server - Database Initialization
# Execute all SQL scripts in alphabetical order
# =====================================================

$ErrorActionPreference = "Stop"

$containerName = "messaging-sqlserver"
$sqlcmdPath = "/opt/mssql-tools18/bin/sqlcmd"

Write-Host "`nInitializing RabbitMQLab..." -ForegroundColor Cyan

# =====================================================
# 1. PROJECT PATHS
# =====================================================

$projectRoot = Split-Path $PSScriptRoot -Parent

$envFile = Join-Path $projectRoot ".env"
$scriptsDirectory = Join-Path $projectRoot "database/scripts"

# =====================================================
# 2. CHECK ENVIRONMENT FILE
# =====================================================

if (-not (Test-Path $envFile)) {
    throw ".env file not found. Copy .env.example to .env first."
}

$envLine = Get-Content $envFile |
    Where-Object { $_ -match '^MSSQL_SA_PASSWORD=' } |
    Select-Object -First 1

if (-not $envLine) {
    throw "MSSQL_SA_PASSWORD not found in .env."
}

$password = $envLine.Substring("MSSQL_SA_PASSWORD=".Length)

if ([string]::IsNullOrWhiteSpace($password)) {
    throw "MSSQL_SA_PASSWORD is empty."
}

# =====================================================
# 3. CHECK SQL SERVER CONTAINER
# =====================================================

$running = docker inspect -f '{{.State.Running}}' $containerName

if ($LASTEXITCODE -ne 0 -or $running -ne "true") {
    throw "SQL Server container is not running. Run: docker compose up -d"
}

# =====================================================
# 4. LOCATE SQL SCRIPTS
# =====================================================

if (-not (Test-Path $scriptsDirectory)) {
    throw "SQL scripts directory not found: $scriptsDirectory"
}

$sqlFiles = @(
    Get-ChildItem -Path $scriptsDirectory -Filter "*.sql" -File |
    Sort-Object Name
)

if ($sqlFiles.Count -eq 0) {
    throw "No SQL scripts found in $scriptsDirectory"
}

Write-Host "`nFound $($sqlFiles.Count) SQL script(s):" -ForegroundColor Cyan

foreach ($sqlFile in $sqlFiles) {
    Write-Host " - $($sqlFile.Name)"
}

# =====================================================
# 5. EXECUTE SQL SCRIPTS
# =====================================================

foreach ($sqlFile in $sqlFiles) {

    $containerScriptPath = "/Scripts/Scripts/$($sqlFile.Name)"

    Write-Host "`nExecuting: $($sqlFile.Name)" -ForegroundColor Yellow

    docker exec $containerName $sqlcmdPath `
        -S localhost `
        -U sa `
        -P $password `
        -C `
        -b `
        -i $containerScriptPath

    if ($LASTEXITCODE -ne 0) {
        throw "Execution failed: $($sqlFile.Name)"
    }

    Write-Host "Completed: $($sqlFile.Name)" -ForegroundColor Green
}

# =====================================================
# 6. COMPLETION
# =====================================================

Write-Host "`nAll SQL scripts executed successfully!" -ForegroundColor Green
Write-Host "RabbitMQLab initialized successfully!" -ForegroundColor Green
