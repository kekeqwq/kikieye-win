# 打安装包：当前用户、开始菜单、桌面、可卸载。
#   powershell -ExecutionPolicy Bypass -File pack.ps1
param(
    [string]$Rid = ""
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not $Rid) {
    $Rid = switch ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture) {
        "Arm64" { "win-arm64" }
        default { "win-x64" }
    }
}

$Ver = "1.4.0"
$AppOut = Join-Path $PSScriptRoot ".pack\app"
$Dist = Join-Path $PSScriptRoot "dist"
$Zip = Join-Path $PSScriptRoot "setup\payload.zip"
$SetupOut = Join-Path $PSScriptRoot ".pack\setup"

Write-Host "kikieye pack $Ver  rid=$Rid"

dotnet publish "$PSScriptRoot\KikiEye.csproj" -c Release -r $Rid --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $AppOut
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (Test-Path $Zip) { Remove-Item $Zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($AppOut, $Zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

dotnet publish "$PSScriptRoot\setup\KikiEye.Setup.csproj" -c Release -r $Rid --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $SetupOut
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

New-Item -ItemType Directory -Force -Path $Dist | Out-Null
$Name = "KikiEye-$Ver-$Rid-Setup.exe"
Copy-Item (Join-Path $SetupOut "KikiEyeSetup.exe") (Join-Path $Dist $Name) -Force
Write-Host "ok  $(Join-Path $Dist $Name)"
