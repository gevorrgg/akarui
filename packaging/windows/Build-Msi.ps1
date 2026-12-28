#Requires -Version 7.0
<#
.SYNOPSIS
  Compile a self-contained, per-user MSI from a checked Windows publish.
  Run prepare-installer.mjs first. Tools are installed locally, never globally.
#>
param(
    [Parameter(Mandatory)] [string]$BuildFolder,
    [Parameter(Mandatory)] [ValidateSet('x64','arm64')] [string]$Architecture,
    [Parameter(Mandatory)] [string]$Version
)

$ErrorActionPreference = 'Stop'
$wixVersion = '5.0.2'
$processor = if ($Architecture -eq 'x64') { 'AMD64' } else { 'ARM64' }
Push-Location -LiteralPath $BuildFolder
try {
    $tools = Join-Path $PWD 'tools'
    dotnet tool install wix --tool-path $tools --version $wixVersion --allow-roll-forward
    if ($LASTEXITCODE -ne 0) { throw 'Could not install the WiX toolset.' }
    $wix = Join-Path $tools 'wix.exe'
    & $wix extension add "WixToolset.UI.wixext/$wixVersion"
    if ($LASTEXITCODE -ne 0) { throw 'Could not install the Windows Installer dialogs.' }
    & $wix build Installer.wxs Payload.wxs -arch $Architecture -ext WixToolset.UI.wixext `
        -d "Version=$Version" -d "Processor=$processor" -out "Akarui-windows-$Architecture.msi"
    if ($LASTEXITCODE -ne 0) { throw 'MSI build failed.' }
} finally {
    Pop-Location
}
