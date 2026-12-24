/**
 * Builds Akarui for one platform and starts it. Called by run.cmd and run.sh:
 *
 *   run              the app for this computer
 *   run <platform>   web, windows, linux, android, macos or ios
 */
import { runAndroid } from './android.ts';
import { runIos, runMacos } from './apple.ts';
import { RunError } from './commands.ts';
import { runLinux, runWeb, runWindows } from './desktop.ts';

interface Platform {
  /** The systems (process.platform) this app can be built on. */
  buildsOn: NodeJS.Platform[];
  run: () => void | Promise<void>;
}

const PLATFORMS = new Map<string, Platform>([
  ['web', { buildsOn: ['win32', 'darwin', 'linux'], run: runWeb }],
  ['windows', { buildsOn: ['win32'], run: runWindows }],
  ['linux', { buildsOn: ['linux', 'win32'], run: runLinux }],
  ['android', { buildsOn: ['win32', 'darwin', 'linux'], run: runAndroid }],
  ['macos', { buildsOn: ['darwin'], run: runMacos }],
  ['ios', { buildsOn: ['darwin'], run: runIos }],
]);

const SYSTEM_NAMES: Partial<Record<NodeJS.Platform, string>> = {
  win32: 'Windows',
  darwin: 'a Mac',
  linux: 'Linux',
};

function getPlatformOfThisComputer(): string {
  if (process.platform === 'win32') {
    return 'windows';
  }

  if (process.platform === 'darwin') {
    return 'macos';
  }

  return 'linux';
}

async function runPlatform(name: string): Promise<void> {
  const platform = PLATFORMS.get(name);

  if (platform === undefined) {
    const knownNames = [...PLATFORMS.keys()].join(', ');
    throw new RunError(`Unknown platform "${name}". Choose one of: ${knownNames}.`);
  }

  const canBuildHere = platform.buildsOn.includes(process.platform);

  if (!canBuildHere) {
    const suitableSystems = platform.buildsOn.map(system => SYSTEM_NAMES[system]).join(' or ');
    throw new RunError(`The ${name} app can only be built on ${suitableSystems}.`);
  }

  await platform.run();
}

const requestedPlatform = process.argv[2] ?? getPlatformOfThisComputer();

try {
  await runPlatform(requestedPlatform.toLowerCase());
} catch (error) {
  if (!(error instanceof RunError)) {
    throw error;
  }

  console.error(`\n${error.message}`);
  process.exitCode = 1;
}
