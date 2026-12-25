import { completeGeneralData, DATA_VERSION, isExportFile, isVersionOneData, upgradeFromVersionOne, type ExportFile } from './learnerData.ts';

export function parseBackup(text: string): ExportFile {
  let content: unknown;

  try {
    content = JSON.parse(text);
  } catch {
    throw new Error('This file is not a Akarui backup.');
  }

  if (isVersionOneData(content)) {
    return upgradeFromVersionOne(content);
  }

  if (isExportFile(content)) {
    return {
      ...content,
      version: DATA_VERSION,
      general: completeGeneralData(content.general),
      // Files from before version 4 know no words.
      words: content.words ?? [],
      reviews: content.reviews ?? [],
    };
  }

  throw new Error('This file is not a Akarui backup.');
}
