param(
    [string]$Version = "0.4.0",
    [string]$OutDir = "f:\NETX\artifacts\release-$Version"
)

$ErrorActionPreference = "Stop"
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "C:\Users\RSD\AppData\Local\dotnet10\dotnet.exe" }
$wix = if (Get-Command wix -ErrorAction SilentlyContinue) { "wix" } else { "C:\Users\RSD\.dotnet\tools\wix.exe" }

New-Item -ItemType Directory -Force -Path "$OutDir\App", "$OutDir\Service" | Out-Null

Write-Host "Publishing NETX.App (win-x64 Release)..."
& $dotnet publish "f:\NETX\src\NETX.App\NETX.App.csproj" -c Release -p:Platform=x64 -r win-x64 --self-contained false -o "$OutDir\App" --nologo

Write-Host "Publishing NETX.Service (win-x64 Release)..."
& $dotnet publish "f:\NETX\services\NETX.Service\NETX.Service.csproj" -c Release -r win-x64 --self-contained false -o "$OutDir\Service" --nologo

$zipPath = "f:\NETX\artifacts\NETX-$Version-win-x64.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path "$OutDir\*" -DestinationPath $zipPath
$zipHash = (Get-FileHash $zipPath -Algorithm SHA256).Hash
"$zipHash  NETX-$Version-win-x64.zip" | Out-File "$zipPath.sha256" -Encoding ascii
Write-Host "Release ZIP: $zipPath"
Write-Host "ZIP SHA-256: $zipHash"

if (Test-Path $wix) {
    $msiPath = "f:\NETX\artifacts\NETX-$Version-x64.msi"
    if (Test-Path $msiPath) { Remove-Item $msiPath -Force }
    Write-Host "Building WiX MSI installer..."
    & $wix build "f:\NETX\installer\NETX.Installer\Package.wxs" `
        -arch x64 `
        -d "Version=$Version" `
        -d "AppPublishDir=$OutDir\App" `
        -d "ServicePublishDir=$OutDir\Service" `
        -o $msiPath
    if ($LASTEXITCODE -ne 0) { throw "WiX build failed with exit code $LASTEXITCODE" }
    $msiHash = (Get-FileHash $msiPath -Algorithm SHA256).Hash
    "$msiHash  NETX-$Version-x64.msi" | Out-File "$msiPath.sha256" -Encoding ascii
    Write-Host "Release MSI: $msiPath"
    Write-Host "MSI SHA-256: $msiHash"
} else {
    Write-Warning "WiX Toolset not found; skipped MSI build."
}
