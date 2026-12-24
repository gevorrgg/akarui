/**
 * The Android app: on a connected phone if there is one, otherwise on an emulator, which is started
 * (and the first time created) when needed.
 */
import { spawn } from 'node:child_process';
import { existsSync, globSync, readFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, join } from 'node:path';
import { setTimeout as wait } from 'node:timers/promises';
import {
  IS_WINDOWS,
  PROJECT_DIRECTORY,
  RunError,
  announce,
  buildEngine,
  mentionMissingReadingLibrary,
  readOutput,
  run,
} from './commands.ts';

const ANDROID_DIRECTORY = join(PROJECT_DIRECTORY, 'apps', 'android');
const APK_PATH = join(ANDROID_DIRECTORY, 'app', 'build', 'outputs', 'apk', 'debug', 'app-debug.apk');
const MAIN_ACTIVITY = 'app.akarui.android/.MainActivity';

const EMULATOR_NAME = 'akarui';
const EMULATOR_DEVICE = 'pixel_9';
const EMULATOR_ABI = process.arch === 'arm64' ? 'arm64-v8a' : 'x86_64';
const DEFAULT_SYSTEM_IMAGE = `system-images;android-36;google_apis;${EMULATOR_ABI}`;

const OLDEST_JAVA_VERSION = 17;
const START_TIMEOUT_MINUTES = 5;
const START_CHECK_INTERVAL_MS = 2000;

interface AndroidTools {
  sdkDirectory: string;
  adb: string;
  emulator: string;
  avdmanager: string;
  sdkmanager: string;
  environment: NodeJS.ProcessEnv;
}

export async function runAndroid(): Promise<void> {
  const tools = findAndroidTools();
  buildEngine();
  mentionMissingReadingLibrary();

  const hasDevice = findConnectedDevice(tools) !== null;

  if (!hasDevice) {
    // It starts while the app is being built.
    startEmulator(tools);
  }

  announce('Building the Android app (the first time takes several minutes)');
  const gradle = join(ANDROID_DIRECTORY, IS_WINDOWS ? 'gradlew.bat' : 'gradlew');
  run(gradle, ['assembleDebug'], { directory: ANDROID_DIRECTORY, environment: tools.environment });

  announce('Waiting for the device');
  const device = await waitForDevice(tools);

  announce(`Starting the Android app on ${device}`);
  run(tools.adb, ['-s', device, 'install', '-r', APK_PATH]);
  run(tools.adb, ['-s', device, 'shell', 'am', 'start', '-n', MAIN_ACTIVITY]);
}

function findAndroidTools(): AndroidTools {
  const sdkDirectory = findSdkDirectory();
  const javaDirectory = findJavaDirectory();
  const commandLineTools = join(sdkDirectory, 'cmdline-tools', 'latest', 'bin');
  const programSuffix = IS_WINDOWS ? '.exe' : '';
  const scriptSuffix = IS_WINDOWS ? '.bat' : '';

  return {
    sdkDirectory,
    adb: join(sdkDirectory, 'platform-tools', `adb${programSuffix}`),
    emulator: join(sdkDirectory, 'emulator', `emulator${programSuffix}`),
    avdmanager: join(commandLineTools, `avdmanager${scriptSuffix}`),
    sdkmanager: join(commandLineTools, `sdkmanager${scriptSuffix}`),
    environment: { ANDROID_HOME: sdkDirectory, JAVA_HOME: javaDirectory },
  };
}

function findSdkDirectory(): string {
  const candidates = [
    process.env.ANDROID_HOME,
    process.env.ANDROID_SDK_ROOT,
    join(process.env.LOCALAPPDATA ?? homedir(), 'Android', 'Sdk'),
    join(homedir(), 'Library', 'Android', 'sdk'),
  ];
  const sdkDirectory = candidates.find(candidate => {
    return candidate !== undefined && existsSync(join(candidate, 'platform-tools'));
  });

  if (sdkDirectory === undefined) {
    throw new RunError(
      'The Android SDK is missing: install Android Studio (https://developer.android.com/studio) and open it once.',
    );
  }

  return sdkDirectory;
}

/** JAVA_HOME when it is new enough, otherwise the oldest installed JDK that is. */
function findJavaDirectory(): string {
  const currentJava = process.env.JAVA_HOME;

  if (currentJava !== undefined && isJavaNewEnough(currentJava)) {
    return currentJava;
  }

  const programFiles = (process.env.ProgramFiles ?? 'C:/Program Files').replaceAll('\\', '/');
  const usualPlaces = [
    `${programFiles}/{Microsoft,Java,Eclipse Adoptium}/*/release`,
    `${programFiles}/Android/Android Studio/jbr/release`,
    '/Applications/Android Studio.app/Contents/jbr/Contents/Home/release',
    '/Library/Java/JavaVirtualMachines/*/Contents/Home/release',
    '/usr/lib/jvm/*/release',
    '/opt/android-studio/jbr/release',
  ];
  const installedJava = globSync(usualPlaces).map(releaseFile => dirname(releaseFile));
  const usableJava = installedJava.filter(isJavaNewEnough);
  const oldestFirst = usableJava.sort((first, second) => readJavaVersion(first) - readJavaVersion(second));
  const chosenJava = oldestFirst[0];

  if (chosenJava === undefined) {
    throw new RunError(
      `JDK ${OLDEST_JAVA_VERSION} or later is missing: install it from https://adoptium.net/ or set JAVA_HOME.`,
    );
  }

  return chosenJava;
}

function isJavaNewEnough(javaDirectory: string): boolean {
  return readJavaVersion(javaDirectory) >= OLDEST_JAVA_VERSION;
}

/** The major version from the "release" file every JDK has, or 0 when this is not a JDK. */
function readJavaVersion(javaDirectory: string): number {
  const releaseFile = join(javaDirectory, 'release');

  if (!existsSync(releaseFile)) {
    return 0;
  }

  const release = readFileSync(releaseFile, 'utf8');
  const version = /JAVA_VERSION="(\d+)/.exec(release)?.[1];

  return Number(version ?? 0);
}

/** The serial number of a device that accepts commands: a phone before an emulator. */
function findConnectedDevice(tools: AndroidTools): string | null {
  const listing = readOutput(tools.adb, ['devices']) ?? '';
  const deviceLines = listing.split(/\r?\n/).filter(line => line.endsWith('\tdevice'));
  const devices = deviceLines.map(line => line.replace('\tdevice', ''));
  const phone = devices.find(device => !device.startsWith('emulator-'));

  return phone ?? devices[0] ?? null;
}

function startEmulator(tools: AndroidTools): void {
  const emulatorName = findExistingEmulator(tools) ?? createEmulator(tools);

  announce(`Starting the emulator "${emulatorName}"`);
  const emulator = spawn(tools.emulator, ['-avd', emulatorName], {
    detached: true,
    stdio: 'ignore',
    env: { ...process.env, ...tools.environment },
  });
  emulator.on('error', error => console.error(`The emulator did not start: ${error.message}`));
  // The emulator stays open after this script ends.
  emulator.unref();
}

function findExistingEmulator(tools: AndroidTools): string | null {
  const listing = readOutput(tools.emulator, ['-list-avds']) ?? '';
  // Names have no spaces; the notices the emulator may print between them do.
  const names = listing.split(/\r?\n/).filter(line => /^[\w.-]+$/.test(line));

  if (names.includes(EMULATOR_NAME)) {
    return EMULATOR_NAME;
  }

  return names[0] ?? null;
}

function createEmulator(tools: AndroidTools): string {
  if (!existsSync(tools.avdmanager)) {
    throw new RunError(
      'There is no phone and no emulator. Connect a phone with USB debugging, or create a device in Android Studio > Device Manager.',
    );
  }

  const systemImage = findInstalledSystemImage(tools) ?? DEFAULT_SYSTEM_IMAGE;
  installEmulatorWhenMissing(tools, systemImage);

  announce(`Creating the emulator "${EMULATOR_NAME}"`);
  const createArguments = [
    'create', 'avd',
    '--name', EMULATOR_NAME,
    '--package', systemImage,
    '--device', EMULATOR_DEVICE,
  ];
  run(tools.avdmanager, createArguments, { environment: tools.environment });

  return EMULATOR_NAME;
}

function installEmulatorWhenMissing(tools: AndroidTools, systemImage: string): void {
  const imageDirectory = join(tools.sdkDirectory, ...systemImage.split(';'));
  const isInstalled = existsSync(imageDirectory) && existsSync(tools.emulator);

  if (isInstalled) {
    return;
  }

  announce('Installing the Android emulator (a large download)');
  run(tools.sdkmanager, ['emulator', systemImage], { environment: tools.environment });
}

/** The newest installed image, named as sdkmanager does: "system-images;android-36;google_apis;x86_64". */
function findInstalledSystemImage(tools: AndroidTools): string | null {
  const imagePaths = globSync(`system-images/android-*/google_apis*/${EMULATOR_ABI}`, { cwd: tools.sdkDirectory });
  const packageNames = imagePaths.map(path => path.replaceAll(/[\\/]/g, ';'));
  const oldestFirst = packageNames.sort((first, second) => first.localeCompare(second, 'en', { numeric: true }));

  return oldestFirst.at(-1) ?? null;
}

async function waitForDevice(tools: AndroidTools): Promise<string> {
  const deadline = Date.now() + START_TIMEOUT_MINUTES * 60_000;

  while (Date.now() < deadline) {
    const device = findConnectedDevice(tools);

    if (device !== null && hasFinishedStarting(tools, device)) {
      return device;
    }

    await wait(START_CHECK_INTERVAL_MS);
  }

  throw new RunError(
    `No Android device was ready within ${START_TIMEOUT_MINUTES} minutes. Check that the emulator starts, or allow USB debugging on the phone.`,
  );
}

function hasFinishedStarting(tools: AndroidTools, device: string): boolean {
  const bootState = readOutput(tools.adb, ['-s', device, 'shell', 'getprop', 'sys.boot_completed']);

  return bootState?.trim() === '1';
}
