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
  /** Always offer the other member of this confusing pair when it has a distinct answer. */
  contrastPair?: string[];
  /** A built-in lesson may span sessions. Look it up lazily, only for new kanji. */
  getKanjiLesson?: (symbol: string) => string[];
  /** Practise the kanji of this level only, whatever the learner studies otherwise. */
  onlyLevel?: KanjiLevel;
  /** The learner started one kind of exercise on its own, so its extra exercises take part too. */
  includesExtraExercises?: boolean;
  /** Smart Learn handles new vocabulary as its own short turn. */
  characterTurn?: boolean;
  /** Learn uses scheduled work first. A voluntary mixed turn has a bounded practice pool. */
  automatic?: boolean;
  courseRhythm?: import('./courseRhythm.ts').CourseRhythm;
  practiceTargets?: ReadonlySet<string>;
  getNow?: () => number;
}
