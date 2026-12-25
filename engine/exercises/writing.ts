import type { Character } from '../content/types.ts';
import type { Prompt } from '../questions/types.ts';
import { chooseWord } from './distractors.ts';
import { describeMeaning } from './options.ts';
import { getWordSpeech } from '../core/speech.ts';
import { describeCardReadings, getMainSound } from './readings.ts';
import { EVERY_SCRIPT, KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

function getStrokeCount(context: ExerciseContext, character: Character): number {
  return context.library.getStrokes(character.symbol).length;
}

/** Says what to write without showing it. */
function describeCharacter(context: ExerciseContext, character: Character): Prompt {
  if (character.script !== 'kanji') {
    return { kind: 'text', text: character.romaji, note: character.script };
  }

  return { kind: 'text', text: describeMeaning(character.meanings), note: describeCardReadings(context, character) };
}

function getSwapDistance(strokeCount: number, difficulty: number): number {
  if (difficulty < 0.5 && strokeCount > 5) {
    return 3;
  }

  return difficulty < 0.8 && strokeCount > 3 ? 2 : 1;
}

export const writingExercises: Exercise[] = [
  {
    id: 'trace',
    name: 'Guided strokes',
    category: 'writing',
    description: 'Trace over a faint model. Each stroke is checked for position, order and direction.',
    trains: 'Learning the stroke order by hand',
    scripts: EVERY_SCRIPT,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.45,
    targetSkills: ['writing'],
    supportingSkills: { recognition: 0.15 },
    generate(context, character, { skill, difficulty }) {
      if (getStrokeCount(context, character) === 0) {
        return null;
      }

      return {
        kind: 'drawing',
        symbol: character.symbol,
        skill,
        instruction: 'Trace the strokes in order.',
        prompt: describeCharacter(context, character),
        guidance: 'trace',
        difficulty,
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'delayed-copy',
    name: 'Look, cover, write',
    category: 'writing',
    description: 'Study the character for a few seconds. It disappears, and you write it.',
    trains: 'Holding the whole structure in short-term visual memory',
    scripts: EVERY_SCRIPT,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.6,
    targetSkills: ['writing'],
    supportingSkills: { recognition: 0.2 },
    generate(context, character, { skill, difficulty }) {
      const strokeCount = getStrokeCount(context, character);

      if (strokeCount === 0) {
        return null;
      }

      const comfortableSeconds = 2 + strokeCount * 0.35;
      const studySeconds = comfortableSeconds * (1.3 - difficulty * 0.7);

      return {
        kind: 'drawing',
        symbol: character.symbol,
        skill,
        instruction: 'Memorise it, then write it.',
        prompt: describeCharacter(context, character),
        guidance: 'none',
        studyMilliseconds: Math.round(studySeconds * 1000),
        difficulty,
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'missing-strokes',
    name: 'Finish the character',
    category: 'writing',
    description: 'Part of the character has been erased. Draw what is missing.',
    trains: 'Noticing exactly which strokes a character needs',
    scripts: EVERY_SCRIPT,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.65,
    targetSkills: ['writing'],
    supportingSkills: { recognition: 0.2 },
    generate(context, character, { skill, difficulty }) {
      const strokeCount = getStrokeCount(context, character);

      if (strokeCount < 3) {
        return null;
      }

      const missingShare = 0.25 + 0.4 * difficulty;
      const missingCount = Math.max(1, Math.round(strokeCount * missingShare));
      const firstMissing = context.random.integerBelow(strokeCount - missingCount + 1);
      const strokesToDraw = Array.from({ length: missingCount }, (_, index) => firstMissing + index);

      return {
        kind: 'drawing',
        symbol: character.symbol,
        skill,
        instruction: missingCount === 1 ? 'Draw the missing stroke.' : `Draw the ${missingCount} missing strokes.`,
        prompt: describeCharacter(context, character),
        guidance: 'none',
        strokesToDraw,
        difficulty,
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'write-meaning',
    name: 'Write from memory',
    category: 'writing',
    description: 'Only the meaning and readings are given. Write the character with nothing to look at.',
    trains: 'Full recall of the written form',
    scripts: EVERY_SCRIPT,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['writing'],
    supportingSkills: { recognition: 0.5, meaning: 0.4 },
    generate(context, character, { skill, difficulty }) {
      if (getStrokeCount(context, character) === 0) {
        return null;
      }

      const scriptName = character.script === 'kanji' ? 'kanji' : `${character.script} character`;

      return {
        kind: 'drawing',
        symbol: character.symbol,
        skill,
        instruction: `Write this ${scriptName} from memory.`,
        prompt: describeCharacter(context, character),
        guidance: 'none',
        difficulty,
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'write-sound',
    name: 'Write what you hear',
    category: 'writing',
    description: 'Hear a word, see which part is missing, and write the kanji.',
    trains: 'Going from sound straight to handwriting',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 5,
    evidence: 1,
    targetSkills: ['writing'],
    supportingSkills: { listening: 0.6, vocabulary: 0.4 },
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const { symbol } = character;
      const word = chooseWord(context, character, candidate => candidate.kanjiReadings[symbol] !== undefined);

      if (!word || getStrokeCount(context, character) === 0) {
        return null;
      }

      const hint = difficulty < 0.6 ? word.meanings[0] : undefined;

      return {
        kind: 'drawing',
        symbol,
        skill,
        instruction: 'Listen, then write the missing kanji.',
        prompt: { kind: 'audio', speech: getWordSpeech(word), wordText: word.text, hiddenKanji: symbol, note: hint },
        guidance: 'none',
        difficulty,
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'kakitori',
    name: 'Kakitori',
    category: 'writing',
    description: 'The dictation format of Japanese schools: a word with one part in kana. Write that part in kanji.',
    trains: 'Choosing and writing the right kanji for a word',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['writing', 'vocabulary'],
    supportingSkills: { recognition: 0.3 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const { symbol } = character;
      const word = chooseWord(context, character, candidate => {
        return candidate.kanjiReadings[symbol] !== undefined && candidate.text.length > 1;
      });

      if (!word || getStrokeCount(context, character) === 0) {
        return null;
      }

      return {
        kind: 'drawing',
        symbol,
        skill,
        instruction: 'Write the marked kana as a kanji.',
        prompt: { kind: 'word', wordText: word.text, asKana: symbol, note: describeMeaning(word.meanings) },
        guidance: 'none',
        difficulty,
        wordText: word.text,
        speech: getWordSpeech(word),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'stroke-order',
    name: 'Out of order',
    category: 'writing',
    description: 'Watch the character being written with two strokes swapped. Tap a stroke that came at the wrong time.',
    trains: 'Knowing stroke order well enough to catch mistakes',
    scripts: EVERY_SCRIPT,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.6,
    targetSkills: ['writing'],
    generate(context, character, { skill, difficulty }) {
      const strokeCount = getStrokeCount(context, character);

      if (strokeCount < 3 || strokeCount > 16) {
        return null;
      }

      const distance = getSwapDistance(strokeCount, difficulty);
      const firstStroke = context.random.integerBelow(strokeCount - distance);
      const secondStroke = firstStroke + distance;

      const shownOrder = Array.from({ length: strokeCount }, (_, index) => index);
      shownOrder[firstStroke] = secondStroke;
      shownOrder[secondStroke] = firstStroke;

      return {
        kind: 'stroke-order',
        symbol: character.symbol,
        skill,
        instruction: 'Two strokes are swapped. Tap one of them.',
        shownOrder,
        swappedStrokes: [firstStroke, secondStroke],
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'stroke-count',
    name: 'Count in your head',
    category: 'writing',
    description: 'Write the kanji in your mind and enter how many strokes it took.',
    trains: 'Mental rehearsal of writing',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 2,
    evidence: 0.35,
    targetSkills: ['writing'],
    generate(context, character, { skill }) {
      const strokeCount = getStrokeCount(context, character);

      if (strokeCount <= 3) {
        return null;
      }

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'How many strokes?',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: null, showsRows: true },
        input: 'number',
        solution: String(strokeCount),
        alsoAccepted: [],
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
];
