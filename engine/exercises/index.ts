import type { Script } from '../content/types.ts';
import type { Category } from '../core/categories.ts';
import { everydayWordExercises } from './everydayWords.ts';
import { kanaExercises } from './kana.ts';
import { listeningExercises } from './listening.ts';
import { readingExercises } from './reading.ts';
import { recallExercises } from './recall.ts';
import { recognitionExercises } from './recognition.ts';
import { structureExercises } from './structure.ts';
import type { Exercise } from './types.ts';
import { vocabularyExercises } from './vocabulary.ts';
import { wordWritingExercises } from './wordWriting.ts';
import { writingExercises } from './writing.ts';

export const ALL_EXERCISES: Exercise[] = [
  ...recognitionExercises,
  ...readingExercises,
  ...writingExercises,
  ...wordWritingExercises,
  ...listeningExercises,
  ...vocabularyExercises,
  ...everydayWordExercises,
  ...structureExercises,
  ...recallExercises,
  ...kanaExercises,
];

const exercisesById = new Map(ALL_EXERCISES.map(exercise => [exercise.id, exercise]));

export function findExercise(id: string): Exercise | undefined {
  return exercisesById.get(id);
}

export function listExercises(script: Script, category?: Category): Exercise[] {
  return ALL_EXERCISES.filter(exercise => {
    const suitsScript = exercise.scripts.includes(script);
    const isInCategory = category === undefined || exercise.category === category;

    return suitsScript && isInCategory;
  });
}
