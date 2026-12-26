import { withoutOkuriganaDot } from '../core/kana.ts';
import type { CardRow } from '../questions/types.ts';
import { chooseOtherCharacters, chooseOtherReadings, hasDistinctMeaning, WRONG_OPTION_COUNT } from './distractors.ts';
import { createCharacterOption, createMeaningOption, describeMeaning } from './options.ts';
import { getCardReadings, getMainSound } from './readings.ts';
import { EVERY_SCRIPT, KANJI_ONLY, type Exercise } from './types.ts';

function getSecondsToDecide(difficulty: number): number {
  if (difficulty < 0.3) {
    return 8;
  }

  return difficulty < 0.7 ? 5 : 3.5;
}

export const recognitionExercises: Exercise[] = [
  {
    id: 'kanji-meaning',
    name: 'What does it mean?',
    category: 'recognition',
    description: 'See the kanji, choose its meaning. Wrong options come from characters that look like it.',
    trains: 'Linking the shape to its meaning',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.6,
    targetSkills: ['recognition', 'meaning'],
    generate(context, character, { skill, difficulty }) {
      const others = chooseOtherCharacters(context, character, WRONG_OPTION_COUNT, difficulty, hasDistinctMeaning(character));

      if (others.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'What does this kanji mean?',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: 'meaning', showsRows: true },
        options: context.random.shuffle([character, ...others]).map(createMeaningOption),
        solution: character.symbol,
        layout: 'list',
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'meaning-kanji',
    name: 'Find the kanji',
    category: 'recognition',
    description: 'See a meaning, choose the kanji among look-alikes.',
    trains: 'Going from an idea to its written form',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.65,
    targetSkills: ['recognition', 'meaning'],
    generate(context, character, { skill, difficulty }) {
      const similarity = Math.max(difficulty, 0.4);
      const others = chooseOtherCharacters(context, character, WRONG_OPTION_COUNT, similarity, hasDistinctMeaning(character));

      if (others.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which kanji has this meaning?',
        prompt: { kind: 'text', text: describeMeaning(character.meanings, 3) },
        options: context.random.shuffle([character, ...others]).map(createCharacterOption),
        solution: character.symbol,
        layout: 'list',
        speech: getMainSound(context, character),
      };
    },
  },
  {
    // Keep the former binary exercise's ID for saved practice plans.
    id: 'true-false',
    name: 'Quick match',
    category: 'recognition',
    description: 'Match a kanji to its meaning before time runs out.',
    trains: 'Automatic recognition, without time to reason it out',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.4,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const similarity = Math.max(difficulty, 0.5);
      const others = chooseOtherCharacters(context, character, WRONG_OPTION_COUNT, similarity, hasDistinctMeaning(character));

      if (others.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Choose the meaning before time runs out.',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: 'meaning', showsRows: false },
        options: context.random.shuffle([character, ...others]).map(createMeaningOption),
        solution: character.symbol,
        layout: 'list',
        timeLimitSeconds: getSecondsToDecide(difficulty),
        speech: getMainSound(context, character),
      };
    },
  },
  {
    id: 'spot-kanji',
    name: 'Needle in a haystack',
    category: 'recognition',
    description: 'A grid full of near-identical characters. Tap the one that was asked for.',
    trains: 'Telling a kanji apart from its closest look-alikes',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.75,
    targetSkills: ['recognition'],
    generate(context, character, { skill }) {
      const others = chooseOtherCharacters(context, character, WRONG_OPTION_COUNT, 1, hasDistinctMeaning(character));

      if (others.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Tap the kanji with this meaning.',
        prompt: { kind: 'text', text: describeMeaning(character.meanings) },
        options: context.random.shuffle([character, ...others]).map(createCharacterOption),
        solution: character.symbol,
        layout: 'grid',
        speech: getMainSound(context, character),
      };
    },
  },
  {
    id: 'flash',
    name: 'Blink',
    category: 'recognition',
    description: 'The character appears for a fraction of a second, then is covered. Pick what you saw.',
    trains: 'Taking in the whole shape at reading speed',
    scripts: EVERY_SCRIPT,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.6,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const others = chooseOtherCharacters(context, character, WRONG_OPTION_COUNT, 1);

      if (others.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which one did you see?',
        prompt: { kind: 'flash', symbol: character.symbol, visibleMilliseconds: Math.round(900 - 650 * difficulty) },
        options: context.random.shuffle([character, ...others]).map(createCharacterOption),
        solution: character.symbol,
        layout: 'list',
        speech: getMainSound(context, character),
      };
    },
  },
  {
    id: 'spot-lie',
    name: 'Proofread the card',
    category: 'recognition',
    description: 'A complete kanji card where one row may have been swapped. Find the mistake, or approve the card.',
    trains: 'Checking meaning and both readings against each other',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.7,
    targetSkills: ['meaning', 'onyomi', 'kunyomi'],
    supportingSkills: { meaning: 0.25 },
    generate(context, character, { skill, difficulty }) {
      const { on, kun } = getCardReadings(context, character);

      if (!on || !kun) {
        return null;
      }

      const correctTexts: Record<CardRow, string> = {
        meaning: describeMeaning(character.meanings),
        on,
        kun: withoutOkuriganaDot(kun),
      };

      function getTestedRow(): CardRow {
        if (skill === 'onyomi') {
          return 'on';
        }

        return skill === 'kunyomi' ? 'kun' : 'meaning';
      }

      function createFalseText(row: CardRow): string | undefined {
        if (row === 'meaning') {
          const [other] = chooseOtherCharacters(context, character, 1, difficulty, hasDistinctMeaning(character));

          return other && describeMeaning(other.meanings);
        }

        const correctReading = correctTexts[row];
        const [otherReading] = chooseOtherReadings(context, character, { kind: row, correctReading, count: 1, difficulty });

        return otherReading;
      }

      const testedRow = getTestedRow();
      const falseText = createFalseText(testedRow);

      if (!falseText) {
        return null;
      }

      const hasNoMistake = context.random.chance(0.25);
      const falseRow = hasNoMistake ? null : testedRow;
      const rows = (['meaning', 'on', 'kun'] as const).map(row => ({
        row,
        text: row === falseRow ? falseText : correctTexts[row],
      }));

      return {
        kind: 'proofreading',
        symbol: character.symbol,
        skill,
        instruction: 'One row may be wrong. Which one?',
        rows,
        falseRow,
        correctText: correctTexts[testedRow],
        speech: getMainSound(context, character),
      };
    },
  },
];
