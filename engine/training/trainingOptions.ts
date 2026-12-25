import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { KanjiLevel } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { TrainingProfile } from '../core/profiles.ts';
import type { RandomSource } from '../core/random.ts';

export interface TrainingOptions {
  library: ContentLibrary;
  learner: Learner;
  profile: TrainingProfile;
  random: RandomSource;
  hasAudio: boolean;
  /** Practise only these characters. */
  onlySymbols?: string[];
  /** Practise the kanji of this level only, whatever the learner studies otherwise. */
  onlyLevel?: KanjiLevel;
  /** The learner started one kind of exercise on its own, so its extra exercises take part too. */
  includesExtraExercises?: boolean;
  getNow?: () => number;
}
