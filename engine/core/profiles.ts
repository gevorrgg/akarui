import { ALL_CATEGORIES, type Category } from './categories.ts';
import { ALL_SKILLS, type Skill } from './skills.ts';

export type Difficulty = 'adaptive' | 'easy' | 'normal' | 'hard';
export type CharacterSource = 'new-and-known' | 'known' | 'missed' | 'custom';
export type ExerciseFrequency = 'rarely' | 'normal' | 'often';
export type LearningOrder = 'recommended' | 'frequency' | 'strokes';

/** Everything that shapes a session. */
export interface TrainingProfile {
  id: string;
  name: string;
  description: string;
  questionCount: number;
  categoryShares: Record<Category, number>;
  /** Moves the shares toward skills that are slipping. */
  adaptsToWeakSkills: boolean;
  enabledSkills: Skill[];
  disabledExerciseIds: string[];
  exerciseFrequencies: Record<string, ExerciseFrequency>;
  exactQuestionCounts: Record<string, number>;
  difficulty: Difficulty;
  /** 0: only choosing from options. 100: only producing answers unaided. */
  recallShare: number;
  source: CharacterSource;
  customSymbols: string;
  order: LearningOrder;
  /** 0 means no limit. */
  maximumStrokes: number;
  skipsMastered: boolean;
}

export const DEFAULT_PROFILE_ID = 'smart';
export const MY_LIST_ID = 'my-list';

function createShares(shares: Partial<Record<Category, number>>): Record<Category, number> {
  const entries = ALL_CATEGORIES.map(category => [category, shares[category] ?? 0]);

  return Object.fromEntries(entries) as Record<Category, number>;
}

/** The mix of a session type that favours nothing. Other shares are compared with it. */
export const BALANCED_SHARES = createShares({
  recognition: 15, reading: 20, writing: 20, listening: 15, vocabulary: 15, structure: 5, recall: 10,
});

export function createProfile(changes: Partial<TrainingProfile>): TrainingProfile {
  return {
    id: `profile-${Date.now().toString(36)}`,
    name: 'My session',
    description: 'Your own mix.',
    questionCount: 20,
    categoryShares: { ...BALANCED_SHARES },
    adaptsToWeakSkills: false,
    enabledSkills: [...ALL_SKILLS],
    disabledExerciseIds: [],
    exerciseFrequencies: {},
    exactQuestionCounts: {},
    difficulty: 'adaptive',
    recallShare: 50,
    source: 'new-and-known',
    customSymbols: '',
    order: 'recommended',
    maximumStrokes: 0,
    skipsMastered: false,
    ...changes,
  };
}

export function createBuiltInProfiles(): TrainingProfile[] {
  return [
    createProfile({
      id: DEFAULT_PROFILE_ID,
      name: 'Smart session',
      description: 'A bit of everything, more of what you forget',
      adaptsToWeakSkills: true,
    }),
    createProfile({
      id: 'writer',
      name: 'Handwriting',
      description: 'From guided strokes to writing from memory',
      categoryShares: createShares({ writing: 75, recognition: 10, structure: 10, reading: 5 }),
      recallShare: 60,
    }),
    createProfile({
      id: 'reader',
      name: 'Reading',
      description: 'Readings and words in context',
      categoryShares: createShares({ reading: 45, vocabulary: 30, recognition: 10, recall: 10, listening: 5 }),
    }),
    createProfile({
      id: 'listener',
      name: 'Listening',
      description: 'Ears first, text second',
      categoryShares: createShares({ listening: 75, reading: 10, vocabulary: 10, writing: 5 }),
    }),
    createProfile({
      id: 'five-way',
      name: 'Five-way mix',
      description: 'Writing 30, reading 25, listening 20, recognition 15, words 10',
      categoryShares: createShares({ writing: 30, reading: 25, listening: 20, recognition: 15, vocabulary: 10 }),
    }),
    createProfile({
      id: 'rescue',
      name: 'Weak spots',
      description: 'Only what you have missed before',
      source: 'missed',
      adaptsToWeakSkills: true,
      recallShare: 60,
    }),
  ];
}

export function isBuiltInProfile(id: string): boolean {
  return createBuiltInProfiles().some(profile => profile.id === id);
}
