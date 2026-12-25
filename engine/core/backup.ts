import {
  completeCharacterProgress, completeGeneralData, completeWordProgress, DATA_VERSION, isExportFile, isVersionOneData,
  upgradeFromVersionOne, type ExportFile,
} from './learnerData.ts';

export function parseBackup(text: string): ExportFile {
  let content: unknown;

  try {
    content = JSON.parse(text);
  } catch {
    throw new Error('This file is not a Akarui backup.');
  }

  if (isVersionOneData(content)) {
    const upgraded = upgradeFromVersionOne(content);

    return { ...upgraded, characters: upgraded.characters.map(completeCharacterProgress) };
  }

  if (isExportFile(content)) {
    return {
      ...content,
      version: DATA_VERSION,
      general: completeGeneralData(content.general),
      characters: content.characters.map(completeCharacterProgress),
      // Files from before version 4 know no words.
      words: (content.words ?? []).map(completeWordProgress),
      reviews: content.reviews ?? [],
    };
  }

  throw new Error('This file is not a Akarui backup.');
}
