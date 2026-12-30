/**
 * The contract every exercise follows. To add an exercise, describe it with these fields and list
 * it in index.ts. Scheduling, sessions, the exercise library and statistics read the description.
 */
import type { ContentLibrary, PreferredReadings } from '../content/ContentLibrary.ts';
import type { Character, KanjiLevel, Script } from '../content/types.ts';
import type { Category } from '../core/categories.ts';
import type { RandomSource } from '../core/random.ts';
import type { Skill } from '../core/skills.ts';
import type { Question } from '../questions/types.ts';

export interface ExerciseContext {
  library: ContentLibrary;
  random: RandomSource;
  knownSymbols: Set<string>;
  /** A recently taught look-alike to include if this exercise accepts it. */
  kanaContrast?: string;
  levels: KanjiLevel[];
  /** confusions[待][持] counts how often 持 was given for 待. */
  confusions: Record<string, Record<string, number>>;
  traps: Record<string, number>;
  recentWordTexts: Set<string>;
  /** Words whose card the learner has seen. Only these may be asked. */
  shownWordTexts: Set<string>;
  /** Set when the question must be about this word. */
  onlyWordText?: string;
  preferredReadings: Record<string, PreferredReadings>;
}

export interface GenerationRequest {
  skill: Skill;
  /** 0 to 1. */
  difficulty: number;
}

export interface Exercise {
  id: string;
  name: string;
  category: Category;
  /** What the learner does. */
  description: string;
  /** The ability it builds. */
  trains: string;
  scripts: Script[];
  /** "recall" means producing the answer with nothing to choose from. */
  answerMode: 'choosing' | 'recall';
  /** 1 to 5. Matched to how well the learner knows the character. */
  cognitiveLoad: number;
  /** 0 to 1: how conclusive a right answer is. */
  evidence: number;
  targetSkills: Skill[];
  /** Skills that a right answer also strengthens, with how much weight. */
  supportingSkills?: Partial<Record<Skill, number>>;
  needsAudio?: boolean;
  /** Asks about a word, so it needs one that was shown. */
  needsWords?: boolean;
  /** Asks about a common word written in kana, whatever character it is given. */
  isAboutEverydayWords?: boolean;
  /** A right answer shows that the learner can read the word. */
  testsWordReading?: boolean;
  /** A right answer shows that the learner knows which word has this meaning, and how it is written. */
  testsWordMeaning?: boolean;
  /** Pure. Returns null when this character does not suit the exercise. */
  generate(context: ExerciseContext, character: Character, request: GenerationRequest): Question | null;
}

export const KANJI_ONLY: Script[] = ['kanji'];
export const KANA_ONLY: Script[] = ['hiragana', 'katakana'];
export const EVERY_SCRIPT: Script[] = ['kanji', 'hiragana', 'katakana'];
