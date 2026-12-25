import { getReading } from '../content/furiganaMarkup.ts';
import type { Character, Word } from '../content/types.ts';
import { getNearMisses, toHiragana } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import type { AnswerOption } from '../questions/types.ts';
import { chooseOtherWords, chooseWord, FEWEST_WRONG_OPTIONS, getWrongOptionCount } from './distractors.ts';
import { createWordMeaningOption, createWordOption } from './options.ts';
import { describeWord } from './reading.ts';
import { chooseSentence } from './sentences.ts';
import { KANJI_ONLY, type Exercise } from './types.ts';

function usesKnownReading(character: Character): (word: Word) => boolean {
  return word => word.kanjiReadings[character.symbol] !== undefined;
}

export function isWrittenInKana(reading: string): boolean {
  return /^[ぁ-んー]+$/.test(reading);
}

export const listeningExercises: Exercise[] = [
  {
    id: 'listen-kanji',
    name: 'Hear it, find it',
    category: 'listening',
    description: 'Hear a word and pick how it is written.',
    trains: 'Connecting sound to the written word',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.6,
    targetSkills: ['listening'],
    supportingSkills: { vocabulary: 0.3 },
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = chooseWord(context, character, usesKnownReading(character));

      if (!word) {
        return null;
      }

      const similarity = Math.max(difficulty, 0.4);
      const others = chooseOtherWords(context, character, word, getWrongOptionCount(difficulty), similarity);

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which word did you hear?',
        prompt: { kind: 'audio', speech: getWordSpeech(word) },
        options: context.random.shuffle([word, ...others]).map(createWordOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
        note: describeWord(word),
      };
    },
  },
  {
    id: 'listen-meaning',
    name: 'Hear it, understand it',
    category: 'listening',
    description: 'Hear a word and choose what it means. No Japanese text is shown.',
    trains: 'Understanding speech without reading',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.6,
    targetSkills: ['listening'],
    supportingSkills: { vocabulary: 0.35 },
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = chooseWord(context, character, usesKnownReading(character));

      if (!word) {
        return null;
      }

      const others = chooseOtherWords(context, character, word, getWrongOptionCount(difficulty), difficulty);

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'What does it mean?',
        prompt: { kind: 'audio', speech: getWordSpeech(word) },
        options: context.random.shuffle([word, ...others]).map(createWordMeaningOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'minimal-pair',
    name: 'Sharp ears',
    category: 'listening',
    description: 'One word, several near-identical spellings: a longer vowel, a voiced consonant, a small っ.',
    trains: 'Hearing vowel length, voicing and doubled consonants',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.6,
    targetSkills: ['listening'],
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const isSuitable = usesKnownReading(character);
      const word = chooseWord(context, character, candidate => {
        const hasEnoughNearMisses = getNearMisses(candidate.reading).size >= FEWEST_WRONG_OPTIONS;

        return isSuitable(candidate) && isWrittenInKana(candidate.reading) && hasEnoughNearMisses;
      });

      if (!word) {
        return null;
      }

      const shuffledNearMisses = context.random.shuffle([...getNearMisses(word.reading)]);
      const personalTrapsFirst = shuffledNearMisses.toSorted(([, firstTrap], [, secondTrap]) => {
        return (context.traps[secondTrap] ?? 0) - (context.traps[firstTrap] ?? 0);
      });
      const wrongCount = Math.min(3, getWrongOptionCount(difficulty));
      const chosenNearMisses = personalTrapsFirst.slice(0, wrongCount);

      const correctOption: AnswerOption = { value: word.reading, label: word.reading, style: 'kana' };
      const wrongOptions = chosenNearMisses.map(([reading, trap]): AnswerOption => {
        return { value: reading, label: reading, style: 'kana', trap };
      });

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Exactly which one did you hear?',
        prompt: { kind: 'audio', speech: getWordSpeech(word) },
        options: context.random.shuffle([correctOption, ...wrongOptions]),
        solution: word.reading,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
        note: describeWord(word),
      };
    },
  },
  {
    id: 'listen-type',
    name: 'Dictation',
    category: 'listening',
    description: 'Hear a word and type it in kana.',
    trains: 'Hearing every sound precisely',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['listening'],
    supportingSkills: { vocabulary: 0.3 },
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill }) {
      const isSuitable = usesKnownReading(character);
      const word = chooseWord(context, character, candidate => isSuitable(candidate) && isWrittenInKana(candidate.reading));

      if (!word) {
        return null;
      }

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type what you hear.',
        prompt: { kind: 'audio', speech: getWordSpeech(word) },
        input: 'kana',
        solution: word.reading,
        alsoAccepted: [],
        wordText: word.text,
        speech: getWordSpeech(word),
        note: describeWord(word),
      };
    },
  },
  {
    id: 'listen-sentence',
    name: 'Catch the word',
    category: 'listening',
    description: 'Hear a whole sentence and pick the word that was in it.',
    trains: 'Picking a known word out of connected speech',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 4,
    evidence: 0.65,
    targetSkills: ['listening'],
    supportingSkills: { vocabulary: 0.4 },
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const sentence = chooseSentence(context, character, { isUninflected: true });

      if (!sentence) {
        return null;
      }

      const { word, segments, text, translation } = sentence;
      const spokenText = toHiragana(getReading(segments));
      const wrongCount = getWrongOptionCount(difficulty);
      const others = chooseOtherWords(context, character, word, wrongCount, difficulty, candidate => {
        const isSpoken = spokenText.includes(toHiragana(candidate.reading));

        return !isSpoken && !text.includes(candidate.text);
      });

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which word was in the sentence?',
        prompt: { kind: 'audio', speech: text },
        revealedPrompt: { kind: 'sentence', segments, translation, target: 'marked' },
        options: context.random.shuffle([word, ...others]).map(createWordOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: text,
      };
    },
  },
];
