import { readFile } from 'node:fs/promises';
import { ALL_LEVELS, ContentLibrary } from '../../src/content/ContentLibrary.ts';
import type { Script } from '../../src/content/types.ts';
import { DAY } from '../../src/core/dates.ts';
import { Learner, type LearnerStorage } from '../../src/core/Learner.ts';
import { createGeneralData, type ExportFile, type LearnerData, type ReviewRecord } from '../../src/core/learnerData.ts';
import { createProfile, type TrainingProfile } from '../../src/core/profiles.ts';
import { RandomSource } from '../../src/core/random.ts';
import type { Settings } from '../../src/core/settings.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../src/questions/evaluateAnswer.ts';
import { Session, type QuestionStep } from '../../src/training/Session.ts';

export async function loadLibrary(levels = ALL_LEVELS): Promise<ContentLibrary> {
  const library = new ContentLibrary(async fileName => {
    const text = await readFile(`public/content/${fileName}`, 'utf8');

    return JSON.parse(text);
  });
  await library.loadBasics();
  await library.loadLevels(levels);

  return library;
}

export class MemoryStorage implements LearnerStorage {
  reviews: ReviewRecord[] = [];

  async load(): Promise<LearnerData> {
    return { characters: new Map(), general: createGeneralData() };
  }

  saveCharacter(): void {}
  deleteCharacter(): void {}
  saveGeneralData(): void {}

  addReviews(reviews: ReviewRecord[]): void {
    this.reviews.push(...reviews);
  }

  async loadReviews(): Promise<ReviewRecord[]> {
    return this.reviews;
  }

  async replaceEverything(file: ExportFile): Promise<void> {
    this.reviews = [...file.reviews];
  }
}

export function createLearner(study: Partial<Settings['study']> = {}): Learner {
  const learner = new Learner(new MemoryStorage(), { characters: new Map(), general: createGeneralData() });
  learner.changeSettings('study', study);

  return learner;
}

export const START = new Date(2026, 0, 5, 9).getTime();

interface SimulationOptions {
  library: ContentLibrary;
  learner: Learner;
  profile?: Partial<TrainingProfile>;
  dayCount: number;
  seed?: number;
  script?: Script;
  hasAudio?: boolean;
  /** The chance that the simulated learner answers this step correctly. */
  getSuccessChance: (step: QuestionStep) => number;
}

/** Studies one session a day and returns every question asked. */
export function simulateLearner(options: SimulationOptions): QuestionStep[] {
  const { library, learner, dayCount, seed = 1, hasAudio = true, getSuccessChance } = options;
  const random = new RandomSource(seed);
  const profile = createProfile(options.profile ?? {});
  const askedSteps: QuestionStep[] = [];

  for (let day = 0; day < dayCount; day++) {
    let now = START + day * DAY;
    const session = new Session({ library, learner, profile, random, hasAudio, getNow: () => now });

    for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
      now += 8000;

      if (step.kind === 'introduction') {
        continue;
      }

      const isRemembered = random.chance(getSuccessChance(step));
      const evaluation = isRemembered ? evaluateAnswer(step.question, getPerfectAnswer(step.question)) : evaluateGivingUp();
      const rating = session.suggestRating(step, evaluation, 8000);
      session.recordAnswer(step, evaluation, rating, 8000);
      askedSteps.push(step);
    }
  }

  return askedSteps;
}
