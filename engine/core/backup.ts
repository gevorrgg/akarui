import {
  completeCharacterProgress, completeGeneralData, completeWordProgress, DATA_VERSION, isExportFile, isVersionOneData,
  upgradeFromVersionOne, type ExportFile,
} from './learnerData.ts';
import { validateGeneral, validateSavedRows } from './backupValidation.ts';

/** Both a restore and a sync must reject a broken file before it reaches the current learner. */
export function parseBackup(text: string): ExportFile {
  let content: unknown;

  try {
    content = JSON.parse(text);
  } catch {
    throw new Error('This file is not an Akarui backup.');
  }

  if (isVersionOneData(content)) {
    content = upgradeFromVersionOne(content);
  }

  if (!isExportFile(content)) {
    throw new Error('This file is not an Akarui backup.');
  }

  validateSavedRows(content);
  const general = completeGeneralData(content.general);
  validateGeneral(general);

  return {
    ...content,
    version: DATA_VERSION,
    general,
    characters: content.characters.map(completeCharacterProgress),
    // Files from before version 4 know no words.
    words: (content.words ?? []).map(completeWordProgress),
    reviews: content.reviews ?? [],
  };
}
