import { hideTarget, type FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { Word } from '../content/types.ts';
import { isKanji } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import type { WordPart } from '../questions/types.ts';
import { describeMeaning } from './options.ts';
import { chooseSentence } from './sentences.ts';
import { KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

/** Every kanji of the word has been met and can be drawn. A repeated one would be judged twice, so such words are left out. */
function canBeWritten(context: ExerciseContext, word: Word): boolean {
  const kanjiInWord = [...word.text].filter(isKanji);
  const isEachDifferent = new Set(kanjiInWord).size === kanjiInWord.length;
  const canEachBeDrawn = kanjiInWord.every(symbol => {
    return context.knownSymbols.has(symbol) && context.library.getStrokes(symbol).length > 0;
  });

  return kanjiInWord.length > 0 && isEachDifferent && canEachBeDrawn;
}

/** 食べる becomes 食 to draw and べる in its place. */
function splitIntoParts(segments: FuriganaSegment[]): WordPart[] {
  const parts: WordPart[] = [];

  for (const letter of segments.flatMap(segment => [...segment.text])) {
    const lastPart = parts.at(-1);

    if (isKanji(letter)) {
      parts.push({ text: letter, isDrawn: true });
    } else if (lastPart && !lastPart.isDrawn) {
      lastPart.text += letter;
    } else {
      parts.push({ text: letter, isDrawn: false });
    }
  }

  return parts;
}

export const wordWritingExercises: Exercise[] = [
  {
    id: 'write-in-japanese',
    name: 'Write it in Japanese',
    category: 'writing',
    description: 'An English word and a Japanese sentence with a gap. Write the word that belongs there, one kanji at a time.',
    trains: 'Going from an idea to the written Japanese word',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 5,
    evidence: 1,
    targetSkills: ['writing'],
    supportingSkills: { meaning: 0.3, vocabulary: 0.4 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const sentence = chooseSentence(context, character, {
        isWordAllowed: word => word.text.includes(character.symbol) && canBeWritten(context, word),
      });

      if (!sentence) {
        return null;
      }

      const { word, segments, targetSegments, translation } = sentence;

      return {
        kind: 'word-drawing',
        symbol: character.symbol,
        skill,
        instruction: 'Write this word in Japanese.',
        meaning: describeMeaning(word.meanings, 1),
        prompt: { kind: 'sentence', segments: hideTarget(segments), translation, target: 'hidden' },
        parts: splitIntoParts(targetSegments),
        reading: word.reading,
        difficulty,
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
];
