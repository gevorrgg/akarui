/** Downloads files once into the cache, a few at a time and with pauses, as public archives ask. */
import { existsSync, mkdirSync, renameSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';

const USER_AGENT = 'AkaruiContentPipeline/1.0 (offline reading library build)';

export interface DownloadJob {
  url: string;
  path: string;
}

export interface DownloadOutcome {
  downloaded: number;
  alreadyThere: number;
  failed: { url: string; reason: string }[];
}

function pause(milliseconds: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, milliseconds));
}

async function downloadOne(job: DownloadJob): Promise<void> {
  const response = await fetch(job.url, { headers: { 'User-Agent': USER_AGENT } });

  if (!response.ok) {
    throw new Error(`HTTP ${response.status}`);
  }

  const bytes = Buffer.from(await response.arrayBuffer());
  mkdirSync(dirname(job.path), { recursive: true });
  // Written under another name first, so an interrupted run never leaves half a file behind.
  writeFileSync(`${job.path}.part`, bytes);
  renameSync(`${job.path}.part`, job.path);
}

export async function downloadAll(jobs: DownloadJob[], { parallel = 3, pauseMilliseconds = 250 } = {}): Promise<DownloadOutcome> {
  const outcome: DownloadOutcome = { downloaded: 0, alreadyThere: 0, failed: [] };
  const missing = jobs.filter(job => {
    const isThere = existsSync(job.path);
    outcome.alreadyThere += isThere ? 1 : 0;
    return !isThere;
  });
  let next = 0;

  async function worker(): Promise<void> {
    while (next < missing.length) {
      const job = missing[next];
      next += 1;

      try {
        await downloadOne(job);
        outcome.downloaded += 1;
      } catch (error) {
        outcome.failed.push({ url: job.url, reason: error instanceof Error ? error.message : String(error) });
      }

      if ((outcome.downloaded + outcome.failed.length) % 200 === 0) {
        console.log(`  ${outcome.downloaded + outcome.failed.length} of ${missing.length} downloaded`);
      }

      await pause(pauseMilliseconds);
    }
  }

  await Promise.all(Array.from({ length: parallel }, worker));

  return outcome;
}
