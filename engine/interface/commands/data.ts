/** The learner's data as files: backups, erasing, and merging with other devices for sync. */
import type { ExportFile } from '../../core/learnerData.ts';
import { parseBackup } from '../../core/backup.ts';
import { Learner } from '../../core/Learner.ts';
import { advanceStudyRoute } from '../../training/studyRoute.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalStrings, readString } from '../requests.ts';
import { mergeProgressFiles } from '../sync.ts';
import { describeHome } from './home.ts';
import { validateSavedSettings } from '../settingsSchema.ts';
import { findProfileProblem } from './settings.ts';

export const BACKUP_FILE_PREFIX = 'akarui-backup';

export function createDataCommands(context: EngineContext): CommandTable {
  return {
    'backup.export': () => exportBackup(context),
    'backup.inspect': request => inspectBackup(request),
    'backup.import': request => importBackup(context, request),
    'progress.erase': () => eraseProgress(context),
    'sync.merge': request => mergeFromOtherDevices(context, request),
  };
}

function exportBackup(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const file = learner.createExportFile(context.now, context.storage.loadReviewsNow());
  const date = file.exportedAt.slice(0, 10);

  return { fileName: `${BACKUP_FILE_PREFIX}-${date}.json`, text: JSON.stringify(file), characterCount: file.characters.length };
}

/** Check the same controls the app uses, but allow exercise IDs retired since the file was made. */
function readProgressFile(text: string): ExportFile {
  const file = parseBackup(text);
  const { settings, profiles } = file.general;

  const settingsProblem = validateSavedSettings(settings);

  if (settingsProblem) {
    throw new Error(settingsProblem);
  }

  for (const profile of profiles) {
    const problem = findProfileProblem(profile, true);
    if (problem) {
      throw new Error(problem);
    }
  }

  return file;
}

function readBackup(request: EngineRequest): ExportFile {
  try {
    return readProgressFile(readString(request, 'text'));
  } catch (error) {
    const message = error instanceof Error ? error.message : 'This file could not be read.';
    throw new EngineFailure('invalid-backup', message);
  }
}

function inspectBackup(request: EngineRequest): unknown {
  const file = readBackup(request);
  const question = `Replace your current progress with this backup of ${file.characters.length} characters?`;

  return { characterCount: file.characters.length, reviewCount: file.reviews.length, exportedAt: file.exportedAt, question };
}

/** Prepare the entire replacement before touching the active learner, session or drawing. */
function adoptFile(context: EngineContext, file: ExportFile) {
  // Older files know nothing about a name or photo; a restore must not randomize either.
  file.general.identity ??= context.requireLearner().identity;
  const candidate = new Learner(context.storage, {
    characters: new Map(file.characters.map(progress => [progress.symbol, progress])),
    words: new Map(file.words.map(progress => [progress.text, progress])),
    general: file.general,
  });
  context.ensureStudyLevelsLoaded(candidate.settings.study.levels, candidate);
  advanceStudyRoute(candidate);
  const home = describeHome(context, candidate);

  // Include any stage change in the replacement itself. Earlier saves are superseded by it.
  const replacement = { ...file, general: { ...file.general, settings: candidate.settings } };
  context.storage.replaceEverything(replacement);
  context.learner = candidate;
  context.stopEverythingRunning();

  return { home, file: replacement };
}

function importBackup(context: EngineContext, request: EngineRequest): unknown {
  return adoptFile(context, readBackup(request)).home;
}

function eraseProgress(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const erased = learner.createErasedFile(context.now);
  const { study } = erased.general.settings;
  if (study.followsKanaCourse) {
    // Restart the same course from the beginning. A manually chosen script stays put.
    erased.general.settings = { ...erased.general.settings, study: { ...study, script: 'hiragana' } };
  }

  return adoptFile(context, erased).home;
}

/**
 * Combines this device's progress with files that other devices wrote to a shared folder.
 * The result is the same whichever device merges, and merging twice changes nothing.
 */
function mergeFromOtherDevices(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const texts = readOptionalStrings(request, 'texts') ?? [];
  const { readableFiles, unreadableFileCount } = readDeviceFiles(texts);

  const localFile = learner.createExportFile(context.now, context.storage.loadReviewsNow());
  const merged = mergeProgressFiles(localFile, readableFiles, context.now);

  const { home, file } = merged.hasChanges ? adoptFile(context, merged.file) : { home: describeHome(context), file: localFile };

  return {
    hasChanges: merged.hasChanges,
    addedReviewCount: merged.addedReviewCount,
    updatedCharacterCount: merged.updatedCharacterCount,
    unreadableFileCount,
    /** What this device writes to the shared folder for the others. */
    deviceFileText: JSON.stringify(file),
    home,
  };
}

/** A file still being copied by the sync service cannot be read yet; it is merged next time. */
function readDeviceFiles(texts: string[]): { readableFiles: ExportFile[]; unreadableFileCount: number } {
  const readableFiles: ExportFile[] = [];
  let unreadableFileCount = 0;

  for (const text of texts) {
    try {
      readableFiles.push(readProgressFile(text));
    } catch {
      unreadableFileCount += 1;
    }
  }

  return { readableFiles, unreadableFileCount };
}
