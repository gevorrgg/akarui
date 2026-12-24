/**
 * Step 1 of the reading library build: fetches the source data of every remote collection into
 * tools/.cache/reading, once. Files already there are not fetched again, so this can be rerun to
 * finish an interrupted download or to pick up works added to a collection since.
 *
 *   npm run reading:acquire
 */
import { basename, join } from 'node:path';
import { writeFileSync } from 'node:fs';
import { chooseWorks, downloadCatalogue } from './sources/aozoraCatalogue.ts';
import { downloadAll } from './sources/download.ts';
import { CACHE_DIRECTORY } from './paths.ts';

export const AOZORA_DIRECTORY = join(CACHE_DIRECTORY, 'aozora');

/** Where the text archive of a work is kept: its file name carries the file's revision. */
export function aozoraArchivePath(textUrl: string): string {
  return join(AOZORA_DIRECTORY, 'files', basename(new URL(textUrl).pathname));
}

async function acquire(): Promise<void> {
  await downloadCatalogue(AOZORA_DIRECTORY);
  const { accepted, rejections } = chooseWorks(AOZORA_DIRECTORY);
  console.log(`Aozora Bunko: ${accepted.length} works can be used`);

  for (const [reason, count] of Object.entries(rejections)) {
    console.log(`  left out, ${reason}: ${count}`);
  }

  const jobs = accepted.map(work => ({ url: work.textUrl, path: aozoraArchivePath(work.textUrl) }));
  const outcome = await downloadAll(jobs);
  console.log(`  ${outcome.downloaded} downloaded, ${outcome.alreadyThere} already there, ${outcome.failed.length} failed`);
  writeFileSync(join(AOZORA_DIRECTORY, 'download-failures.json'), JSON.stringify(outcome.failed, null, 2));
}

if (import.meta.main) {
  await acquire();
}
