<#
.SYNOPSIS
  Exercise the finished installer on a disposable Windows runner with a matching CPU.
  Never uninstall an existing copy or change a learner's profile.
#>
param(
    [Parameter(Mandatory)] [string]$Installer,
    [Parameter(Mandatory)] [string]$Version
)

$ErrorActionPreference = "Stop"
$program = Join-Path $env:LOCALAPPDATA 'Programs\Akarui'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Akarui.lnk'
$registration = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Akarui'
$profileFolder = Join-Path $env:LOCALAPPDATA 'Akarui'
foreach ($location in @($program, $shortcut, $registration, $profileFolder)) {
    if (Test-Path -LiteralPath $location) {
        throw "Run this test on a clean Windows account: $location already exists."
    }
}

function Invoke-Setup([string]$Executable) {
    $process = Start-Process -FilePath $Executable -ArgumentList '/S' -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$Executable returned $($process.ExitCode)" }
}

# Check an installation, repair and removal. The app itself must not start silently.
$installerPath = (Resolve-Path -LiteralPath $Installer).Path
$published = Join-Path (Split-Path $installerPath) 'Akarui'
$launcher = Join-Path $program 'Akarui.exe'
$uninstaller = Join-Path $program 'Uninstall.exe'
Invoke-Setup $installerPath
if ((Get-ItemProperty $registration).DisplayVersion -ne $Version) { throw 'Incorrect installed version.' }
$shell = New-Object -ComObject WScript.Shell
if ($shell.CreateShortcut($shortcut).TargetPath -ne $launcher) { throw 'Broken Start menu shortcut.' }

& powershell.exe -NoProfile -File "$PSScriptRoot\Test-Startup.ps1" -Launcher $launcher
if ($LASTEXITCODE -ne 0) { throw 'The installed application failed its startup check.' }

$unrelated = Join-Path $program 'not-installed-by-setup.txt'
Set-Content -LiteralPath $unrelated -Value 'Preserve this file'
Remove-Item -LiteralPath (Join-Path $program 'Engine\akarui-engine.js')
Remove-Item -LiteralPath (Join-Path $program 'Akarui.pri')
Invoke-Setup $installerPath
foreach ($source in Get-ChildItem -LiteralPath $published -File -Recurse) {
    $relative = [IO.Path]::GetRelativePath($published, $source.FullName)
    $installed = Join-Path $program $relative
    if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $source.FullName).Hash) {
        throw "Incorrect installed payload: $relative"
    }
}
Invoke-Setup $uninstaller
foreach ($location in @($launcher, $uninstaller, $shortcut, $registration, $profileFolder)) {
    if (Test-Path -LiteralPath $location) { throw "Unexpected path after removal: $location" }
}
if (!(Test-Path -LiteralPath $unrelated)) { throw 'Uninstaller removed a file it did not own.' }
Remove-Item -LiteralPath $unrelated
[IO.Directory]::Delete($program)
