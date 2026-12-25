import { getReading, getText, parseFurigana, type FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { Character, Word } from '../content/types.ts';
import { isKanji } from '../core/kana.ts';
import { rankWords } from './distractors.ts';
import type { ExerciseContext } from './types.ts';

export interface ChosenSentence {
  word: Word;
  segments: FuriganaSegment[];
  targetSegments: FuriganaSegment[];
  text: string;
  translation: string;
}

interface SentenceRequirements {
  /** Only sentences where the word appears in its dictionary form. */
  isUninflected?: boolean;
  isWordAllowed?: (word: Word) => boolean;
}

/** Sentences are chosen among this many with the fewest unfamiliar kanji, so that they vary. */
const CONSIDERED_SENTENCES = 2;

/**
 * Whether the kanji of the word are read as on its card. 食べた still reads 食 as た, but 来た reads 来 as き,
 * which the card of 来る never showed.
 */
function keepsShownReading(word: Word, targetSegments: FuriganaSegment[]): boolean {
  if (getText(targetSegments) === word.text) {
    return getReading(targetSegments) === word.reading;
  }

  const listKanjiReadings = (segments: FuriganaSegment[]) => segments.filter(({ reading }) => reading !== null).map(({ text, reading }) => `${text}${reading}`);
  const shownReadings = listKanjiReadings(parseFurigana(word.markup));

  return listKanjiReadings(targetSegments).join() === shownReadings.join();
}

function countUnfamiliarKanji(context: ExerciseContext, markup: string): number {
  const kanji = new Set([...getText(parseFurigana(markup))].filter(isKanji));

  return [...kanji].filter(symbol => !context.knownSymbols.has(symbol)).length;
}

export function chooseSentence(context: ExerciseContext, character: Character, requirements: SentenceRequirements = {}): ChosenSentence | null {
  const { isUninflected = false, isWordAllowed = () => true } = requirements;
  const wordsWithSentences = rankWords(context, character, word => word.sentences.length > 0 && isWordAllowed(word));

  for (const word of wordsWithSentences) {
    const sentence = chooseSentenceOf(context, word, isUninflected);

    if (sentence) {
      return sentence;
    }
  }

  return null;
}

/** @param isUninflected Only sentences where the word appears in its dictionary form. */
export function chooseSentenceOf(context: ExerciseContext, word: Word, isUninflected: boolean): ChosenSentence | null {
  const easiestFirst = word.sentences.toSorted((first, second) => {
    return countUnfamiliarKanji(context, first.markup) - countUnfamiliarKanji(context, second.markup);
  });
  const variedSentences = [...context.random.shuffle(easiestFirst.slice(0, CONSIDERED_SENTENCES)), ...easiestFirst.slice(CONSIDERED_SENTENCES)];

  for (const sentence of variedSentences) {
    const segments = parseFurigana(sentence.markup);
    const targetSegments = segments.filter(segment => segment.isTarget);
    const isDictionaryForm = getText(targetSegments) === word.text;

    const isFormAllowed = isDictionaryForm || !isUninflected;

    if (isFormAllowed && keepsShownReading(word, targetSegments)) {
      return { word, segments, targetSegments, text: getText(segments), translation: sentence.translation };
    }
  }

  return null;
}
