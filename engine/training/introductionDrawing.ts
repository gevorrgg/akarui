/** The two writing steps of a new card use the same prompts and stroke models as ordinary practice. */
import type { Character } from '../content/types.ts';
import { RandomSource } from '../core/random.ts';
import { findExercise } from '../exercises/index.ts';
import type { ExerciseContext } from '../exercises/types.ts';
import type { ChosenQuestion } from './QuestionPicker.ts';
import type { TrainingOptions } from './trainingOptions.ts';

/** Trace the whole character first, then write it from its meaning or sound with no preview. */
export function createIntroductionDrawing(
  { library, learner }: Pick<TrainingOptions, 'library' | 'learner'>,
  character: Character,
  stage: 'guided' | 'independent',
): ChosenQuestion | null {
  const exercise = findExercise(stage === 'guided' ? 'trace' : 'write-meaning')!;
  // Both exercises use only this card. No word pools or draws from the scheduled session are needed.
  const context: ExerciseContext = {
    library,
    random: new RandomSource(0),
    knownSymbols: new Set([character.symbol]),
    levels: [character.level],
    confusions: learner.confusions,
    traps: learner.traps,
    recentWordTexts: new Set(),
    shownWordTexts: new Set(),
    preferredReadings: learner.allPreferredReadings,
  };
  const question = exercise.generate(context, character, { skill: 'writing', difficulty: 0 });

  // Ordinary trace prompts may speak on entry; the card has just pronounced this one.
  return question ? { exercise, question: { ...question, opensWithSpeech: false } } : null;
}
