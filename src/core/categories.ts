export type Category = 'recognition' | 'reading' | 'writing' | 'listening' | 'vocabulary' | 'structure' | 'recall';

export const ALL_CATEGORIES: Category[] = ['recognition', 'reading', 'writing', 'listening', 'vocabulary', 'structure', 'recall'];

export const CATEGORY_NAMES: Record<Category, string> = {
  recognition: 'Recognition',
  reading: 'Reading',
  writing: 'Writing',
  listening: 'Listening',
  vocabulary: 'Words',
  structure: 'Structure',
  recall: 'Recall',
};

export const CATEGORY_DESCRIPTIONS: Record<Category, string> = {
  recognition: 'Tell characters apart and know them at a glance',
  reading: 'Connect characters with their sounds',
  writing: 'Draw strokes in the right order, from memory',
  listening: 'Understand what you hear',
  vocabulary: 'Meet characters inside real words',
  structure: 'See the parts a kanji is built from',
  recall: 'Answer with nothing to choose from',
};
