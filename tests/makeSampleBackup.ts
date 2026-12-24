/** Writes a backup of a simulated learner, for looking at the app with some history in it. */
import { writeFileSync } from 'node:fs';
import { DAY, MINUTE, toDayKey } from '../engine/core/dates.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './unit/helpers.ts';

const DAY_COUNT = 80;

export async function createSampleBackup(): Promise<string> {
  const library = await loadLibrary([5, 4]);
  const learner = createLearner({ levels: [5, 4], newPerDay: 4 });
  simulateLearner({
    library, learner, dayCount: DAY_COUNT, profile: { questionCount: 25 },
    getSuccessChance: step => step.question.skill === 'kunyomi' ? 0.6 : 0.88,
  });

  for (let day = 0; day < DAY_COUNT; day++) {
    const minutes = 5 + (day * 7) % 23;
    learner.addActiveTime(minutes * MINUTE, START + day * DAY);
  }

  const backup = await learner.exportEverything(START);
  const shift = Math.floor((Date.now() - START) / DAY) * DAY - (DAY_COUNT - 1) * DAY;
  const text = JSON.stringify(backup, (key, value) => {
    const isTimestamp = ['introducedAt', 'learnedAt', 'lastReviewedAt', 'reviewedAt'].includes(key) && typeof value === 'number';

    return isTimestamp ? value + shift : value;
  });

  const shifted = JSON.parse(text);
  const days = Object.entries(shifted.general.days).filter((_, index) => index % 6 !== 4 && index !== DAY_COUNT - 9);
  shifted.general.days = Object.fromEntries(days.map(([key, day]) => [toDayKey(new Date(`${key}T12:00`).getTime() + shift), day]));

  return JSON.stringify(shifted);
}

const [, scriptPath, outputPath] = process.argv;

if (scriptPath?.endsWith('makeSampleBackup.ts') && outputPath) {
  writeFileSync(outputPath, await createSampleBackup());
}
