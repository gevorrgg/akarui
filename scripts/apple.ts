/** The SwiftUI apps for Mac and iPhone, built with Xcode. */
import { join } from 'node:path';
import {
  PROJECT_DIRECTORY,
  RunError,
  announce,
  buildEngine,
  hasReadingLibrary,
  readOutput,
  requireProgram,
  run,
  runNpm,
} from './commands.ts';

const APPLE_DIRECTORY = join(PROJECT_DIRECTORY, 'apps', 'apple');
const PRODUCTS_DIRECTORY = join(APPLE_DIRECTORY, 'DerivedData', 'Build', 'Products');
const MAC_APP = join(PRODUCTS_DIRECTORY, 'Debug', 'Akarui-macOS.app');
const IPHONE_APP = join(PRODUCTS_DIRECTORY, 'Debug-iphonesimulator', 'Akarui-iOS.app');
const BUNDLE_IDENTIFIER = 'app.akarui.Akarui';

interface Simulator {
  udid: string;
  name: string;
  state: string;
}

export function runMacos(): void {
  prepareXcodeProject();
  announce('Building the Mac app');
  // Signed for this Mac only, so no developer team is needed.
  buildScheme('Akarui-macOS', 'platform=macOS', ['CODE_SIGN_IDENTITY=-']);
  announce('Starting the Mac app');
  run('open', [MAC_APP]);
}

export function runIos(): void {
  prepareXcodeProject();
  const simulator = chooseIphoneSimulator();

  announce(`Building the iPhone app for ${simulator.name}`);
  buildScheme('Akarui-iOS', `id=${simulator.udid}`);

  announce(`Starting the iPhone app on ${simulator.name}`);
  // Starts the simulator when needed, and waits until it is ready.
  run('xcrun', ['simctl', 'bootstatus', simulator.udid, '-b']);
  run('open', ['-a', 'Simulator']);
  run('xcrun', ['simctl', 'install', simulator.udid, IPHONE_APP]);
  run('xcrun', ['simctl', 'launch', '--terminate-running-process', simulator.udid, BUNDLE_IDENTIFIER]);
}

function prepareXcodeProject(): void {
  requireProgram('xcodebuild', ['-version'], 'Xcode is missing: install it from the App Store and open it once.');
  requireProgram('xcodegen', ['--version'], 'XcodeGen is missing: install it with: brew install xcodegen');
  buildEngine();
  buildReadingLibraryWhenMissing();
  announce('Generating the Xcode project');
  run('xcodegen', [], { directory: APPLE_DIRECTORY });
}

/** Unlike the other apps, the Xcode project always bundles the reading library. */
function buildReadingLibraryWhenMissing(): void {
  if (hasReadingLibrary()) {
    return;
  }

  announce('Building the reading library (only once: a download of about 100 MB, then a few minutes)');
  runNpm('run', 'reading:acquire');
  runNpm('run', 'reading');
}

function buildScheme(scheme: string, destination: string, buildSettings: string[] = []): void {
  const buildArguments = [
    'build',
    '-quiet',
    '-project', 'Akarui.xcodeproj',
    '-scheme', scheme,
    '-configuration', 'Debug',
    '-destination', destination,
    '-derivedDataPath', 'DerivedData',
    ...buildSettings,
  ];
  run('xcodebuild', buildArguments, { directory: APPLE_DIRECTORY });
}

/** The iPhone simulator already running, or else the last one Xcode lists. */
function chooseIphoneSimulator(): Simulator {
  const listing = readOutput('xcrun', ['simctl', 'list', 'devices', 'available', '--json']) ?? '{"devices":{}}';
  const { devices } = JSON.parse(listing) as { devices: Record<string, Simulator[]> };
  const simulators = Object.values(devices).flat();
  const iphones = simulators.filter(simulator => simulator.name.startsWith('iPhone'));
  const runningIphone = iphones.find(iphone => iphone.state === 'Booted');
  const chosenIphone = runningIphone ?? iphones.at(-1);

  if (chosenIphone === undefined) {
    throw new RunError('There is no iPhone simulator: add one in Xcode > Settings > Components.');
  }

  return chosenIphone;
}
