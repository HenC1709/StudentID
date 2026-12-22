param(
    [Parameter(Mandatory = $true)][string]$DbPath,
    [Parameter(Mandatory = $true)][string]$PhotosPath,
    [Parameter(Mandatory = $true)][string]$AdminEmail,
    [Parameter(Mandatory = $true)][string]$AdminPassword,
    [string]$ApiUrl = 'http://localhost:5199',
    [string]$FrontendUrl = 'http://localhost:5179'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$infraProject = Join-Path $repoRoot 'Backend\StudentID.Infrastructure\StudentID.Infrastructure.csproj'
$apiProject = Join-Path $repoRoot 'Backend\StudentID.Api\StudentID.Api.csproj'

$dbDir = Split-Path -Parent $DbPath
if (-not (Test-Path $dbDir)) {
    New-Item -ItemType Directory -Path $dbDir -Force | Out-Null
}
if (-not (Test-Path $PhotosPath)) {
    New-Item -ItemType Directory -Path $PhotosPath -Force | Out-Null
}

foreach ($suffix in @('', '-wal', '-shm')) {
    $file = "$DbPath$suffix"
    if (Test-Path $file) {
        Remove-Item -LiteralPath $file -Force
    }
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = "Data Source=$DbPath"
$env:Storage__PhotosPath = $PhotosPath
$env:Frontend__BaseUrl = $FrontendUrl
$env:BootstrapAdmin__Email = $AdminEmail
$env:BootstrapAdmin__Password = $AdminPassword
$env:BootstrapAdmin__FullName = 'E2E System Administrator'

Push-Location $repoRoot
try {
    & dotnet tool run dotnet-ef database update --project $infraProject --startup-project $apiProject --no-build
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    & dotnet run --no-build --project $apiProject --no-launch-profile --urls $ApiUrl
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
