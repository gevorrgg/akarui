import { completeGeneralData, DATA_VERSION, isExportFile, isVersionOneData, upgradeFromVersionOne, type ExportFile } from '../core/learnerData.ts';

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
    return { ...content, version: DATA_VERSION, general: completeGeneralData(content.general), reviews: content.reviews ?? [] };
  }

  throw new Error('This file is not a Akarui backup.');
}

export function downloadBackup(file: ExportFile): void {
  const content = new Blob([JSON.stringify(file)], { type: 'application/json' });
  const url = URL.createObjectURL(content);
  const link = document.createElement('a');
  link.href = url;
  link.download = `akarui-backup-${file.exportedAt.slice(0, 10)}.json`;
  link.click();
  URL.revokeObjectURL(url);
}
