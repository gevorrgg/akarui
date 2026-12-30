/** Compare recently introduced kana without scheduling another review or teaching an unseen distractor. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { findKanaRow } from '../content/kanaRows.ts';
import type { Character } from '../content/types.ts';
import { toDayKey } from '../core/dates.ts';
import { toRomaji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import { ExerciseSelection } from './ExerciseSelection.ts';
import { createIntroductionCheck } from './introductionQuestions.ts';
import { lookAlike } from './progress.ts';
import type { ChosenQuestion } from './QuestionPicker.ts';
import type { TrainingOptions } from './trainingOptions.ts';

/** The first card may still be on screen. The comparison card must already have been confirmed
 * in a different row today, not simply marked known with the rest of its alphabet. */
export function recentKanaContrast(
  library: ContentLibrary, learner: Learner, character: Character, now: number,
): Character | undefined {
  if (character.script === 'kanji') return undefined;
  const today = toDayKey(now);
  const progress = learner.getProgress(character.symbol);
  if (progress && (progress.markedKnown || toDayKey(progress.introducedAt) !== today)) return undefined;

  const row = findKanaRow(character.symbol);
  let fallback: Character | undefined;
  for (const candidate of library.getKana(character.script)) {
    if (!lookAlike(character, candidate) || row === findKanaRow(candidate.symbol)) continue;
    const earlier = learner.getProgress(candidate.symbol);
    if (!earlier || earlier.markedKnown || toDayKey(earlier.introducedAt) !== today) continue;
    if (toRomaji(candidate.symbol) === toRomaji(character.symbol)) continue;
    if (shapeCue(character, candidate)) return candidate;
    fallback ??= candidate;
  }
  return fallback;
}

/** Short enough for the native card heading. The same cue works on either side of a confusion. */
const SHAPE_CUES: Record<string, string> = {
  ウク: 'ウ (u): top dot · ク (ku): slanted start',
  エコ: 'エ (e): center stem · コ (ko): open left',
  シツ: 'シ (shi): dots on the left · ツ (tsu): dots on top',
  ソン: 'ソ (so): sweep down · ン (n): sweep up',
  ぬめ: 'ぬ (nu): ends in a loop · め (me): no loop',
  ねれ: 'ね (ne): ends in a loop · れ (re): no loop',
  いこ: 'い (i): upright strokes · こ (ko): horizontal strokes',
  くし: 'く (ku): sharp bend · し (shi): curved base',
};

function shapeCue(target: Character, other: Character): string | undefined {
  return SHAPE_CUES[target.symbol + other.symbol] ?? SHAPE_CUES[other.symbol + target.symbol];
}

export function describeKanaContrast(target: Character, other: Character): string {
  return shapeCue(target, other) ?? `Compare ${target.symbol} (${target.romaji}) and ${other.symbol} (${other.romaji})`;
}

/** Replace the ordinary single check, never add a step. If there are too few known shapes,
 * keep the sound check with the previous kana's sound among the alternatives. */
export function createKanaContrastCheck(options: TrainingOptions, character: Character): ChosenQuestion | null {
  const { library, learner, automatic, getNow = Date.now, random } = options;
  if (!automatic || character.script === 'kanji' || !learner.isIntroduced(character.symbol)) return null;
  const other = recentKanaContrast(library, learner, character, getNow());
  if (!other) return null;

  const selection = new ExerciseSelection({ ...options, includesExtraExercises: true }, character.script);
  const available = selection.allCandidates;
  const exercise = available.find(({ id }) => id === 'spot-kana');
  if (exercise) {
    const knownSymbols = new Set(library.getKana(character.script).map(card => card.symbol).filter(symbol => learner.isIntroduced(symbol)));
    const question = exercise.generate({
      library, random, knownSymbols, kanaContrast: other.symbol,
      levels: [character.level], confusions: learner.confusions, traps: learner.traps,
      recentWordTexts: new Set(), shownWordTexts: new Set(), preferredReadings: learner.allPreferredReadings,
    }, character, { skill: 'recognition', difficulty: 1 });
    if (question?.kind === 'choice' && question.options.every(option => knownSymbols.has(option.value))) {
      return { exercise, question };
    }
  }

  return available.some(({ id }) => id === 'kana-romaji')
    ? createIntroductionCheck(options, character, [], [other])
    : null;
}
