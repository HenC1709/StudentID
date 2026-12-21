<#
.SYNOPSIS
    Starts StudentID Backend (ASP.NET Core) and Frontend (Vite) in a single PowerShell window.
.DESCRIPTION
    Respects D-013: database migrations are NOT applied automatically unless -Migrate is passed.
    Press Ctrl+C to stop both processes cleanly.
.EXAMPLE
    .\dev.ps1
.EXAMPLE
    .\dev.ps1 -Migrate
#>
[CmdletBinding()]
param(
    [switch]$Migrate
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
$apiProject = Join-Path $repoRoot 'Backend\StudentID.Api\StudentID.Api.csproj'
$infraProject = Join-Path $repoRoot 'Backend\StudentID.Infrastructure\StudentID.Infrastructure.csproj'
$dbPath = Join-Path $repoRoot 'Backend\StudentID.Api\App_Data\studentid.db'
$frontendDir = Join-Path $repoRoot 'Frontend'
$nodeModulesDir = Join-Path $frontendDir 'node_modules'

function Assert-CommandAvailable {
    param([Parameter(Mandatory = $true)][string]$Name)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Required command '$Name' was not found in PATH."
    }
}

function Stop-ProcessTree {
    param([System.Diagnostics.Process]$Process)
    if ($null -eq $Process) {
        return
    }
    try {
        if (-not $Process.HasExited) {
            & taskkill.exe /PID $Process.Id /T /F 2>$null | Out-Null
        }
    }
    catch {
        # Ignore cleanup errors if the process already exited.
    }
}

Assert-CommandAvailable -Name 'dotnet'
Assert-CommandAvailable -Name 'npm'

if (-not (Test-Path $nodeModulesDir)) {
    Write-Host 'Frontend dependencies not found. Run: npm --prefix Frontend install' -ForegroundColor Yellow
    exit 1
}

if ($Migrate) {
    Write-Host 'Applying pending EF Core migrations...' -ForegroundColor Cyan
    & dotnet tool run dotnet-ef database update --project $infraProject --startup-project $apiProject
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
elseif (-not (Test-Path $dbPath)) {
    Write-Host 'SQLite database not found at Backend\StudentID.Api\App_Data\studentid.db.' -ForegroundColor Yellow
    Write-Host 'Run ".\dev.ps1 -Migrate" (or "dotnet tool run dotnet-ef database update ...") first.' -ForegroundColor Yellow
    exit 1
}

Write-Host ''
Write-Host 'Starting StudentID development servers...' -ForegroundColor Cyan
Write-Host '  Backend : http://localhost:5183' -ForegroundColor Green
Write-Host '  Frontend: http://localhost:5173' -ForegroundColor Green
Write-Host 'Press Ctrl+C to stop both servers.' -ForegroundColor DarkGray
Write-Host ''

$backendProc = $null
$frontendProc = $null

try {
    $backendProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList ('run --project "{0}"' -f $apiProject) `
        -WorkingDirectory $repoRoot `
        -NoNewWindow `
        -PassThru

    $npmCmd = (Get-Command 'npm.cmd' -ErrorAction SilentlyContinue).Source
    if (-not $npmCmd) {
        $npmCmd = 'npm'
    }

    $frontendProc = Start-Process -FilePath $npmCmd `
        -ArgumentList 'run dev' `
        -WorkingDirectory $frontendDir `
        -NoNewWindow `
        -PassThru

    while (-not $backendProc.HasExited -and -not $frontendProc.HasExited) {
        Start-Sleep -Milliseconds 300
    }

    if ($backendProc.HasExited -and $backendProc.ExitCode -ne 0) {
        Write-Host "Backend exited with code $($backendProc.ExitCode)." -ForegroundColor Red
    }
    if ($frontendProc.HasExited -and $frontendProc.ExitCode -ne 0) {
        Write-Host "Frontend exited with code $($frontendProc.ExitCode)." -ForegroundColor Red
    }
}
finally {
    Write-Host ''
    Write-Host 'Stopping StudentID development servers...' -ForegroundColor Yellow
    Stop-ProcessTree -Process $frontendProc
    Stop-ProcessTree -Process $backendProc
}
