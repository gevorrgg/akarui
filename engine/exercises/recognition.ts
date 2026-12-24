import { withoutOkuriganaDot } from '../core/kana.ts';
import type { CardRow } from '../questions/types.ts';
import { chooseOtherCharacters, chooseOtherReadings, FEWEST_WRONG_OPTIONS, getWrongOptionCount, hasDistinctMeaning } from './distractors.ts';
import { createCharacterOption, createMeaningOption, describeMeaning } from './options.ts';
import { getCardReadings, getMainSound } from './readings.ts';
import { EVERY_SCRIPT, KANJI_ONLY, type Exercise } from './types.ts';

function getSecondsToDecide(difficulty: number): number {
  if (difficulty < 0.3) {
    return 8;
  }

  return difficulty < 0.7 ? 5 : 3.5;
}

function getCrowdSize(difficulty: number): number {
  if (difficulty < 0.35) {
    return 5;
  }

  return difficulty < 0.7 ? 8 : 11;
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
      const wrongCount = getWrongOptionCount(difficulty);
      const others = chooseOtherCharacters(context, character, wrongCount, difficulty, hasDistinctMeaning(character));

      if (others.length < FEWEST_WRONG_OPTIONS) {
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
      const wrongCount = getWrongOptionCount(difficulty);
      const similarity = Math.max(difficulty, 0.4);
      const others = chooseOtherCharacters(context, character, wrongCount, similarity, hasDistinctMeaning(character));

      if (others.length < FEWEST_WRONG_OPTIONS) {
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
    id: 'true-false',
    name: 'True or false',
    category: 'recognition',
    description: 'A kanji is paired with a meaning. Decide whether they belong together before the time runs out.',
    trains: 'Automatic recognition, without time to reason it out',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.4,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const similarity = Math.max(difficulty, 0.5);
      const [other] = chooseOtherCharacters(context, character, 1, similarity, hasDistinctMeaning(character));

      if (!other) {
        return null;
      }

      const isTrue = context.random.chance(0.5);
      const shownMeaning = describeMeaning(isTrue ? character.meanings : other.meanings);

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Do these belong together?',
        prompt: { kind: 'pair', symbol: character.symbol, text: shownMeaning },
        options: [
          { value: 'true', label: 'True', style: 'text' },
          { value: 'false', label: 'False', style: 'text' },
        ],
        solution: String(isTrue),
        layout: 'list',
        timeLimitSeconds: getSecondsToDecide(difficulty),
        speech: getMainSound(context, character),
        note: isTrue ? undefined : `${other.symbol} means “${describeMeaning(other.meanings)}”.`,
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
    generate(context, character, { skill, difficulty }) {
      const crowdSize = getCrowdSize(difficulty);
      const others = chooseOtherCharacters(context, character, crowdSize, 1, hasDistinctMeaning(character));

      if (others.length < crowdSize) {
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
      const others = chooseOtherCharacters(context, character, getWrongOptionCount(difficulty), 1);

      if (others.length < FEWEST_WRONG_OPTIONS) {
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
