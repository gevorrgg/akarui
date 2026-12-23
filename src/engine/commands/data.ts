/** The learner's data as files: backups, erasing, and merging with other devices for sync. */
import type { ExportFile } from '../../core/learnerData.ts';
import { parseBackup } from '../../services/backup.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalStrings, readString } from '../requests.ts';
import { mergeProgressFiles } from '../sync.ts';
import { describeHome } from './home.ts';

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

function readBackup(request: EngineRequest): ExportFile {
  try {
    return parseBackup(readString(request, 'text'));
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

/** Replaces all progress with a file; the host saves it as one change. */
function adoptFile(context: EngineContext, file: ExportFile): void {
  const learner = context.requireLearner();
  context.stopEverythingRunning();
  context.storage.replaceEverything(file);
  learner.adoptEverything(file);
  context.ensureLevelsLoaded(learner.settings.study.levels);
}

function importBackup(context: EngineContext, request: EngineRequest): unknown {
  const file = readBackup(request);
  adoptFile(context, file);

  return describeHome(context);
}

function eraseProgress(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const erasedFile = learner.createErasedFile(context.now);
  adoptFile(context, erasedFile);

  return describeHome(context);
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

  if (merged.hasChanges) {
    adoptFile(context, merged.file);
  }

  const ownFile = merged.hasChanges ? merged.file : localFile;

  return {
    hasChanges: merged.hasChanges,
    addedReviewCount: merged.addedReviewCount,
    updatedCharacterCount: merged.updatedCharacterCount,
    unreadableFileCount,
    /** What this device writes to the shared folder for the others. */
    deviceFileText: JSON.stringify(ownFile),
    home: describeHome(context),
  };
}

/** A file still being copied by the sync service cannot be read yet; it is merged next time. */
function readDeviceFiles(texts: string[]): { readableFiles: ExportFile[]; unreadableFileCount: number } {
  const readableFiles: ExportFile[] = [];
  let unreadableFileCount = 0;

  for (const text of texts) {
    try {
      readableFiles.push(parseBackup(text));
    } catch {
      unreadableFileCount += 1;
    }
  }

  return { readableFiles, unreadableFileCount };
}
