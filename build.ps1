param(
    [switch]$NoInstall,
    [switch]$Pack
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $root "bin\Release"

Write-Host "Building NiteSteam (Release)..." -ForegroundColor Cyan
dotnet build (Join-Path $root "NiteSteam.csproj") -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Defensively strip any Playnite host assemblies or debug symbols
Get-ChildItem $outDir -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -like 'Playnite*.dll' -or $_.Extension -eq '.pdb' } |
    Remove-Item -Force -ErrorAction SilentlyContinue

if (-not $NoInstall) {
    $playnite = Get-Process Playnite.DesktopApp, Playnite.FullscreenApp -ErrorAction SilentlyContinue
    if ($playnite) {
        Write-Host "Stopping Playnite to release DLL locks..." -ForegroundColor Yellow
        $playnite | Stop-Process -Force
        Start-Sleep -Seconds 2
    }

    $targetDir = Join-Path $env:APPDATA "Playnite\Extensions\goover_NiteSteam_Plugin"
    New-Item -ItemType Directory -Force -Path $targetDir | Out-Null

    Get-ChildItem $outDir -File -Filter "*.dll" |
        Where-Object { $_.Name -notlike 'Playnite*' } |
        Copy-Item -Destination $targetDir -Force

    Copy-Item (Join-Path $root "extension.yaml") -Destination $targetDir -Force
    if (Test-Path (Join-Path $root "icon.png")) {
        Copy-Item (Join-Path $root "icon.png") -Destination $targetDir -Force
    }
    if (Test-Path (Join-Path $outDir "Localization")) {
        Copy-Item (Join-Path $outDir "Localization") -Destination $targetDir -Recurse -Force
    }

    Get-ChildItem $targetDir -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like 'Playnite*.dll' -or $_.Extension -eq '.pdb' } |
        Remove-Item -Force -ErrorAction SilentlyContinue

    Write-Host "Installed NiteSteam to $targetDir" -ForegroundColor Green
}

if ($Pack) {
    $verLine = (Select-String -Path (Join-Path $root "extension.yaml") -Pattern "^Version:\s*(.+)$").Matches[0].Groups[1].Value.Trim()
    $verSafe = $verLine -replace '\.', '_'
    $distDir = Join-Path $root "dist"
    New-Item -ItemType Directory -Force -Path $distDir | Out-Null
    $pextPath = Join-Path $distDir "goover_NiteSteam_Plugin_${verSafe}.pext"
    if (Test-Path $pextPath) { Remove-Item $pextPath -Force }

    $stageDir = Join-Path $distDir "_stage"
    if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

    Get-ChildItem $outDir -File -Filter "*.dll" |
        Where-Object { $_.Name -notlike 'Playnite*' } |
        Copy-Item -Destination $stageDir -Force
    Copy-Item (Join-Path $root "extension.yaml") -Destination $stageDir -Force
    if (Test-Path (Join-Path $root "icon.png")) { Copy-Item (Join-Path $root "icon.png") -Destination $stageDir -Force }
    if (Test-Path (Join-Path $outDir "Localization")) { Copy-Item (Join-Path $outDir "Localization") -Destination $stageDir -Recurse -Force }

    Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath "$pextPath.zip" -Force
    Move-Item "$pextPath.zip" $pextPath -Force
    Remove-Item $stageDir -Recurse -Force

    # Verify .pext contents
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($pextPath)
    try {
        $entries = $zip.Entries | Select-Object -ExpandProperty FullName
        if (-not ($entries -contains "extension.yaml") -or -not ($entries -contains "NiteSteam.dll")) {
            throw "Package verification failed: extension.yaml or NiteSteam.dll missing!"
        }
        if ($entries | Where-Object { $_ -like 'Playnite*.dll' }) {
            throw "Package verification failed: Playnite host DLL bundled!"
        }
    } finally {
        $zip.Dispose()
    }

    Write-Host "Packed verified .pext: $pextPath" -ForegroundColor Green
}
