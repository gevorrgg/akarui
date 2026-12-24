/** Starting other programs, and the build steps the platforms share. */
import { spawnSync } from 'node:child_process';
import type { SpawnSyncReturns } from 'node:child_process';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { PACK_FILE, PROJECT_DIRECTORY } from '../tools/reading/paths.ts';

export { PROJECT_DIRECTORY };
export const IS_WINDOWS = process.platform === 'win32';

/** A failure the user can act on: shown as its message alone, without a stack trace. */
export class RunError extends Error {}

export interface CommandOptions {
  /** The folder to run in; the project's folder when not given. */
  directory?: string;
  environment?: NodeJS.ProcessEnv;
}

export function announce(step: string): void {
  console.log(`\n=== ${step}`);
}

/** Runs a program with its output on the screen, and stops everything when it fails. */
export function run(program: string, programArguments: string[], options: CommandOptions = {}): void {
  const result = start(program, programArguments, options, 'inherit');

  if (result.error !== undefined) {
    throw new RunError(`Could not start ${program}: ${result.error.message}`);
  }

  if (result.status !== 0) {
    const commandLine = [program, ...programArguments].join(' ');
    throw new RunError(`This command failed, see its output above:\n  ${commandLine}`);
  }
}

/** The output of a program, or null when it is missing or fails. */
export function readOutput(program: string, programArguments: string[], options: CommandOptions = {}): string | null {
  const result = start(program, programArguments, options, 'pipe');
  const hasSucceeded = result.error === undefined && result.status === 0;

  return hasSucceeded ? result.stdout : null;
}

/** Stops with the advice unless the program runs successfully with the given arguments. */
export function requireProgram(program: string, checkArguments: string[], advice: string): void {
  const isUsable = readOutput(program, checkArguments) !== null;

  if (!isUsable) {
    throw new RunError(advice);
  }
}

function start(
  program: string,
  programArguments: string[],
  options: CommandOptions,
  output: 'inherit' | 'pipe',
): SpawnSyncReturns<string> {
  const spawnOptions = {
    cwd: options.directory ?? PROJECT_DIRECTORY,
    env: { ...process.env, ...options.environment },
    stdio: output,
    encoding: 'utf8',
  } as const;
  const isBatchFile = /\.(cmd|bat)$/.test(program);

  if (isBatchFile) {
    // Windows runs batch files only through its command line.
    const commandLine = [program, ...programArguments].map(quoteWhenNeeded).join(' ');

    return spawnSync(commandLine, { ...spawnOptions, shell: true });
  }

  return spawnSync(program, programArguments, spawnOptions);
}

/** Plain names stay unquoted: npm.cmd, found through the PATH, looks in the wrong folder when quoted. */
function quoteWhenNeeded(commandPart: string): string {
  const isPlain = /^[\w.:\\/-]+$/.test(commandPart);

  return isPlain ? commandPart : `"${commandPart}"`;
}

export function runNpm(...npmArguments: string[]): void {
  const npm = IS_WINDOWS ? 'npm.cmd' : 'npm';
  run(npm, npmArguments);
}

export function installPackagesWhenMissing(): void {
  const hasPackages = existsSync(join(PROJECT_DIRECTORY, 'node_modules'));

  if (!hasPackages) {
    announce('Installing packages');
    runNpm('ci');
  }
}

/** Builds the engine bundle that every native app contains. */
export function buildEngine(): void {
  installPackagesWhenMissing();
  announce('Building the learning engine');
  runNpm('run', 'engine');
}

export function hasReadingLibrary(): boolean {
  return existsSync(PACK_FILE);
}

/** Says how to add the reading library; the app works without it. */
export function mentionMissingReadingLibrary(): void {
  if (hasReadingLibrary()) {
    return;
  }

  console.log('\nThe reading library is not built, so the Reading page will have no texts. To add them, run once:');
  console.log('  npm run reading:acquire');
  console.log('  npm run reading');
}
