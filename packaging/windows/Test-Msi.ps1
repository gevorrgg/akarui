#Requires -Version 7.0
<#
.SYNOPSIS
  Check both installer formats on a disposable, interactive Windows account.
  Neither installer may take ownership of the other installation or the learner profile.
#>
param(
    [Parameter(Mandatory)] [string]$Installer,
    [Parameter(Mandatory)] [string]$Setup,
    [Parameter(Mandatory)] [string]$Version,
    [string]$PreviousSetup
)

$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $Installer).Path
$setupPath = (Resolve-Path -LiteralPath $Setup).Path
$program = Join-Path $env:LOCALAPPDATA 'Programs\Akarui'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Akarui.lnk'
$setupKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Akarui'
$msiKey = 'HKCU:\Software\Akarui\Installer'
$profileFolder = Join-Path $env:LOCALAPPDATA 'Akarui'
foreach ($location in @($program, $shortcut, $setupKey, $msiKey, $profileFolder)) {
    if (Test-Path -LiteralPath $location) {
        throw "Run this test on a clean Windows account: $location already exists."
    }
}

$launcher = Join-Path $program 'Akarui.exe'
$uninstaller = Join-Path $program 'Uninstall.exe'
$resourceIndex = Join-Path $program 'Akarui.pri'
$sentinel = Join-Path $profileFolder 'profile-sentinel.txt'
$unrelated = Join-Path $program 'not-installed-by-akarui.txt'
$testId = [guid]::NewGuid().ToString()

function Assert-ProfilePreserved {
    if ([IO.File]::ReadAllText($sentinel) -ne $testId) { throw 'The learner profile changed.' }
}

function Invoke-Setup([string]$Executable, [switch]$ExpectConflict) {
    $process = Start-Process -FilePath $Executable -ArgumentList '/S' -Wait -PassThru
    if (($process.ExitCode -ne 0) -ne $ExpectConflict.IsPresent) {
        throw "Unexpected exit from $Executable (code $($process.ExitCode))."
    }
    Assert-ProfilePreserved
}

function Invoke-Msi([string]$Operation, [switch]$ExpectConflict) {
    $log = Join-Path ([IO.Path]::GetTempPath()) "akarui-$testId-$Operation.log"
    $arguments = '/{0} "{1}" /qn /norestart /L*v "{2}"' -f $Operation, $package, $log
    $process = Start-Process -FilePath msiexec.exe -ArgumentList $arguments -Wait -PassThru
    if (($process.ExitCode -ne 0) -ne $ExpectConflict.IsPresent) {
        if (Test-Path -LiteralPath $log) {
            Select-String -LiteralPath $log -Pattern 'Return value 3' -Context 8,1 | Select-Object -First 3
            Get-Content -LiteralPath $log -Tail 10
        }
        throw "Unexpected msiexec /$Operation result $($process.ExitCode). See $log"
    }
    Assert-ProfilePreserved
}

function Assert-LearnOpens {
    & powershell.exe -NoProfile -File "$PSScriptRoot\Test-Startup.ps1" -Launcher $launcher
    if ($LASTEXITCODE -ne 0) { throw 'The installed application failed its startup check.' }
}

# Capture the actual Setup payload before switching formats. The native Arm64
# runner only needs the two installers, not a second copy of the publish tree.
function Get-SetupHashes {
    $hashes = @{}
    foreach ($file in Get-ChildItem -LiteralPath $program -File -Recurse) {
        if ($file.FullName -eq $uninstaller) { continue }
        $relative = [IO.Path]::GetRelativePath($program, $file.FullName)
        $hashes[$relative] = (Get-FileHash -LiteralPath $file.FullName).Hash
    }
    return $hashes
}

function Assert-InstalledFiles([hashtable]$ExpectedHashes) {
    if ((Get-ItemPropertyValue $msiKey 'MsiVersion') -ne $Version) { throw 'Wrong MSI version.' }
    if ((Test-Path $setupKey) -or (Test-Path $uninstaller)) { throw 'Unexpected EXE ownership.' }
    $shell = New-Object -ComObject WScript.Shell
    if ($shell.CreateShortcut($shortcut).TargetPath -ne $launcher) { throw 'Broken MSI shortcut.' }
    foreach ($relative in $ExpectedHashes.Keys) {
        $installed = Join-Path $program $relative
        if ((Get-FileHash -LiteralPath $installed).Hash -ne $ExpectedHashes[$relative]) {
            throw "Incorrect MSI payload: $relative"
        }
    }
    Write-Host "Verified $($ExpectedHashes.Count) installed files against Setup."
}

# The app uses a separate temporary profile in Test-Startup. This sentinel tests Setup itself.
New-Item -ItemType Directory -Path $profileFolder | Out-Null
[IO.File]::WriteAllText($sentinel, $testId)
if ($PreviousSetup) {
    Invoke-Setup (Resolve-Path -LiteralPath $PreviousSetup).Path
    $previousVersion = Get-ItemPropertyValue $setupKey 'DisplayVersion'
    if ([version]$previousVersion -ge [version]$Version) { throw 'Expected an older EXE installation.' }
    Write-Host "Updating EXE installation from $previousVersion to $Version."
}
Invoke-Setup $setupPath
Invoke-Msi i -ExpectConflict
if ((Get-ItemPropertyValue $setupKey 'DisplayVersion') -ne $Version -or (Test-Path $msiKey)) {
    throw 'MSI did not leave the EXE installation intact.'
}
if ($PreviousSetup) { Assert-LearnOpens }
$setupHashes = Get-SetupHashes
Invoke-Setup $uninstaller

Write-Host 'Checking MSI install, EXE conflict protection and startup.'
Invoke-Msi i
Invoke-Setup $setupPath -ExpectConflict
Assert-InstalledFiles $setupHashes
Assert-LearnOpens

Write-Host 'Checking MSI repair and removal.'
[IO.File]::WriteAllText($unrelated, $testId)
$originalHash = (Get-FileHash -LiteralPath $resourceIndex).Hash
Remove-Item -LiteralPath $resourceIndex
Invoke-Msi fa
if ((Get-FileHash -LiteralPath $resourceIndex).Hash -ne $originalHash) { throw 'Repair failed.' }
Invoke-Msi x
foreach ($location in @($launcher, $resourceIndex, $shortcut, $setupKey)) {
    if (Test-Path -LiteralPath $location) { throw "Unexpected path after removal: $location" }
}
if (Get-ItemPropertyValue $msiKey 'MsiVersion' -ErrorAction SilentlyContinue) { throw 'MSI marker left behind.' }
if ([IO.File]::ReadAllText($unrelated) -ne $testId) { throw 'Uninstaller modified an unrelated file.' }
Remove-Item -LiteralPath $unrelated, $sentinel
[IO.Directory]::Delete($program)
[IO.Directory]::Delete($profileFolder)
