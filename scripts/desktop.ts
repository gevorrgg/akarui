/** The web app, and the .NET apps for Windows and Linux. */
import { join } from 'node:path';
import {
  IS_WINDOWS,
  PROJECT_DIRECTORY,
  announce,
  buildEngine,
  installPackagesWhenMissing,
  mentionMissingReadingLibrary,
  requireProgram,
  run,
  runNpm,
} from './commands.ts';

/** Its global.json chooses the .NET SDK, so dotnet has to start here. */
const DOTNET_DIRECTORY = join(PROJECT_DIRECTORY, 'apps', 'dotnet');
const DOTNET_ADVICE = 'The .NET 10 SDK is missing: install it from https://dotnet.microsoft.com/download/dotnet/10.0';

const LINUX_PACKAGES_ADVICE = `The Linux app needs the .NET 10 SDK, GTK 4 and libadwaita. On Ubuntu or Debian:
  sudo apt install dotnet-sdk-10.0 libgtk-4-1 libadwaita-1-0`;

export function runWeb(): void {
  installPackagesWhenMissing();
  announce('Building the web app');
  runNpm('run', 'build');
  announce('Starting the web app (Ctrl+C stops it)');
  runNpm('run', 'preview', '--', '--open');
}

export function runWindows(): void {
  requireProgram('dotnet', ['--version'], DOTNET_ADVICE);
  buildEngine();
  mentionMissingReadingLibrary();
  announce('Building and starting the Windows app');
  run('dotnet', ['run', '--project', 'Akarui.Windows', '-c', 'Release'], { directory: DOTNET_DIRECTORY });
}

export function runLinux(): void {
  if (IS_WINDOWS) {
    runLinuxInsideWindows();
    return;
  }

  requireProgram('dotnet', ['--version'], LINUX_PACKAGES_ADVICE);
  buildEngine();
  mentionMissingReadingLibrary();
  announce('Building and starting the Linux app');
  run('dotnet', ['run', '--project', 'Akarui.Linux', '-c', 'Release'], { directory: DOTNET_DIRECTORY });
}

/** Runs the Linux app in WSL, whose windows appear on the Windows desktop. */
function runLinuxInsideWindows(): void {
  requireProgram('wsl.exe', ['--exec', 'true'], 'On Windows the Linux app runs in WSL. Install it with: wsl --install');
  requireLinuxPackagesInWsl();
  buildEngine();
  mentionMissingReadingLibrary();
  announce('Building and starting the Linux app in WSL');

  // Build files stay inside Linux: faster there, and apart from those of the Windows app.
  const runCommand = 'exec dotnet run --project Akarui.Linux -c Release --artifacts-path ~/.cache/akarui-build';
  run('wsl.exe', ['--cd', DOTNET_DIRECTORY, '--exec', 'bash', '-c', runCommand]);
}

function requireLinuxPackagesInWsl(): void {
  const checkCommand = 'dotnet --list-sdks | grep ^10 && ldconfig -p | grep libadwaita-1.so.0';
  requireProgram('wsl.exe', ['--exec', 'bash', '-c', checkCommand], LINUX_PACKAGES_ADVICE);
}
