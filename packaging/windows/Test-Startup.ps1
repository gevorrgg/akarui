<#
.SYNOPSIS
  Verify that a published WinUI app reaches Learn on an interactive Windows runner.
  Run with Windows PowerShell 5.1, which provides the desktop UI Automation assemblies.
#>
param([Parameter(Mandatory)] [string]$Launcher)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
$executable = (Resolve-Path -LiteralPath $Launcher).Path
$folder = Split-Path $executable
$testProfile = Join-Path ([IO.Path]::GetTempPath()) ('akarui-start-' + [guid]::NewGuid())
$previousProfile = $env:AKARUI_DATA_FOLDER

function Test-LearnPage {
    # The window and sidebar exist before the engine is ready. Look for a control
    # built from the home response, not just a process or the Learn navigation tab.
    $startButton = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::NameProperty, 'Start Learning')
    $app = Start-Process -FilePath $executable -WorkingDirectory $folder -PassThru
    try {
        $elapsed = [Diagnostics.Stopwatch]::StartNew()
        while ($elapsed.Elapsed.TotalSeconds -lt 60) {
            if ($app.WaitForExit(250)) { throw "Akarui exited before Learn: $($app.ExitCode)" }
            $app.Refresh()
            if ($app.MainWindowHandle -eq [IntPtr]::Zero) { continue }

            $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
            $button = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $startButton)
            if ($button -and $button.Current.IsEnabled) {
                Write-Host "Learn ready: Start Learning enabled after $($elapsed.ElapsedMilliseconds) ms."
                if (!$app.CloseMainWindow() -or !$app.WaitForExit(15000) -or $app.ExitCode -ne 0) {
                    throw 'Akarui did not close cleanly.'
                }
                return
            }
        }
        throw 'Learn did not become ready within 60 seconds.'
    } finally {
        if (!$app.HasExited) {
            $app.Kill()
            $app.WaitForExit()
        }
        $app.Dispose()
    }
}

try {
    $env:AKARUI_DATA_FOLDER = $testProfile
    Test-LearnPage
    if (!(Test-Path -LiteralPath "$testProfile\progress.sqlite")) { throw 'Missing isolated profile.' }
    Test-LearnPage
} finally {
    $env:AKARUI_DATA_FOLDER = $previousProfile
    if (Test-Path -LiteralPath "$testProfile\errors.log") { Get-Content "$testProfile\errors.log" }
    if (Test-Path -LiteralPath $testProfile) { Remove-Item -LiteralPath $testProfile -Recurse -Force }
}
