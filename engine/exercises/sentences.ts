import { getText, parseFurigana, type FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { Character, Word } from '../content/types.ts';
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

export function chooseSentence(context: ExerciseContext, character: Character, requirements: SentenceRequirements = {}): ChosenSentence | null {
  const { isUninflected = false, isWordAllowed = () => true } = requirements;
  const wordsWithSentences = rankWords(context, character, word => word.sentences.length > 0 && isWordAllowed(word));

  for (const word of wordsWithSentences) {
    for (const sentence of context.random.shuffle(word.sentences)) {
      const segments = parseFurigana(sentence.markup);
      const targetSegments = segments.filter(segment => segment.isTarget);
      const isDictionaryForm = getText(targetSegments) === word.text;

      if (isDictionaryForm || !isUninflected) {
        return { word, segments, targetSegments, text: getText(segments), translation: sentence.translation };
      }
    }
  }

  return null;
}
