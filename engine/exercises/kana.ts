import type { Character, Word } from '../content/types.ts';
import { getNearMisses, toHiragana, toKatakana } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import type { AnswerOption } from '../questions/types.ts';
import {
  chooseOtherCharacters, chooseOtherWords, chooseWord, FEWEST_WRONG_OPTIONS, getWrongOptionCount,
} from './distractors.ts';
import { createCharacterOption, createWordMeaningOption, describeMeaning } from './options.ts';
import { getKanaSpeech } from './readings.ts';
import { KANA_ONLY, type Exercise, type ExerciseContext } from './types.ts';

/** Pairs that sound the same in modern Japanese: ぢ and じ, づ and ず, を and お. */
const SAME_SOUND: Record<string, string> = { ぢ: 'じ', づ: 'ず', を: 'お' };

/** Other common ways of typing a kana, besides Hepburn. */
const OTHER_SPELLINGS: Record<string, string[]> = {
  し: ['si'], ち: ['ti'], つ: ['tu'], ふ: ['hu'], じ: ['zi'], ぢ: ['di', 'zi'], づ: ['du', 'dzu'], を: ['o'], ん: ['nn'],
  しゃ: ['sya'], しゅ: ['syu'], しょ: ['syo'], ちゃ: ['tya'], ちゅ: ['tyu'], ちょ: ['tyo'],
  じゃ: ['ja', 'zya', 'jya'], じゅ: ['zyu', 'jyu'], じょ: ['zyo', 'jyo'],
};

/** ぢ, づ and を cannot be told from じ, ず and お by ear. */
export function hasUniqueSound(character: Character): boolean {
  return SAME_SOUND[toHiragana(character.symbol)] === undefined;
}

function getSound(character: Character): string {
  const hiragana = toHiragana(character.symbol);

  return SAME_SOUND[hiragana] ?? hiragana;
}

function chooseOtherSounds(context: ExerciseContext, character: Character, count: number, difficulty: number): Character[] {
  return chooseOtherCharacters(context, character, count, difficulty, (candidate, alreadyChosen) => {
    const usedSounds = [character, ...alreadyChosen].map(getSound);

    return !usedSounds.includes(getSound(candidate));
  });
}

function getCounterpart(context: ExerciseContext, character: Character): Character | undefined {
  const isHiragana = character.script === 'hiragana';
  const counterpart = isHiragana ? toKatakana(character.symbol) : toHiragana(character.symbol);

  return context.library.find(counterpart);
}

function createSoundQuestion(isSpoken: boolean): Exercise['generate'] {
  return (context, character, { skill, difficulty }) => {
    const similarity = Math.max(difficulty, 0.4);
    const others = chooseOtherSounds(context, character, getWrongOptionCount(difficulty), similarity);

    if (others.length < FEWEST_WRONG_OPTIONS) {
      return null;
    }

    const speech = getKanaSpeech(character.symbol);

    return {
      kind: 'choice',
      symbol: character.symbol,
      skill,
      instruction: isSpoken ? 'Which one did you hear?' : `Which ${character.script} is this?`,
      prompt: isSpoken ? { kind: 'audio', speech } : { kind: 'text', text: character.romaji },
      options: context.random.shuffle([character, ...others]).map(createCharacterOption),
      solution: character.symbol,
      layout: 'list',
      speech,
    };
  };
}

function isReadable(word: Word): boolean {
  return word.reading.length >= 2;
}

export const kanaExercises: Exercise[] = [
  {
    id: 'kana-romaji',
    name: 'Which sound is it?',
    category: 'recognition',
    description: 'See a kana, choose its sound.',
    trains: 'Linking the shape to its sound',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.6,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const others = chooseOtherSounds(context, character, getWrongOptionCount(difficulty), difficulty);

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which sound is this?',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: null, showsRows: false },
        options: context.random.shuffle([character, ...others]).map(({ symbol, romaji }) => ({
          value: symbol,
          symbol,
          label: romaji,
          explanation: symbol,
          style: 'text',
          trap: 'look-alike',
        })),
        solution: character.symbol,
        layout: 'list',
        speech: getKanaSpeech(character.symbol),
      };
    },
  },
  {
    id: 'romaji-kana',
    name: 'Find the kana',
    category: 'recognition',
    description: 'See a sound in Latin letters, choose the kana.',
    trains: 'Going from a sound to its written form',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.65,
    targetSkills: ['recognition'],
    generate: createSoundQuestion(false),
  },
  {
    id: 'spot-kana',
    name: 'Spot the kana',
    category: 'recognition',
    description: 'A grid of similar kana. Tap the one that was asked for.',
    trains: 'Telling look-alikes such as シ and ツ apart',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.75,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const crowdSize = difficulty < 0.5 ? 5 : 8;
      const others = chooseOtherSounds(context, character, crowdSize, 1);

      if (others.length < crowdSize) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Tap the kana with this sound.',
        prompt: { kind: 'text', text: character.romaji },
        options: context.random.shuffle([character, ...others]).map(createCharacterOption),
        solution: character.symbol,
        layout: 'grid',
        speech: getKanaSpeech(character.symbol),
      };
    },
  },
  {
    id: 'kana-pairs',
    name: 'Hiragana meets katakana',
    category: 'recognition',
    description: 'Match hiragana with the katakana for the same sounds.',
    trains: 'Knowing both scripts side by side',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.5,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const pairCount = difficulty < 0.5 ? 4 : 5;
      const others = chooseOtherSounds(context, character, pairCount - 1, difficulty);
      const chosen = [character, ...others];
      const counterparts = chosen.map(kana => getCounterpart(context, kana));
      const isKnown = (kana: Character | undefined) => kana !== undefined && context.knownSymbols.has(kana.symbol);
      const areAllKnown = [...chosen, ...counterparts].every(isKnown);

      if (chosen.length < pairCount || !areAllKnown) {
        return null;
      }

      const symbols = chosen.map(({ symbol }) => symbol);

      return {
        kind: 'pairing',
        symbol: character.symbol,
        skill,
        instruction: 'Match the same sounds.',
        pairs: chosen.map((kana, index) => ({
          id: kana.symbol,
          symbol: kana.symbol,
          left: kana.symbol,
          right: counterparts[index]!.symbol,
        })),
        leftOrder: context.random.shuffle(symbols),
        rightOrder: context.random.shuffle(symbols),
        leftIsMarkup: false,
        showsReadings: false,
        rightIsJapanese: true,
      };
    },
  },
  {
    id: 'type-romaji',
    name: 'Type the sound',
    category: 'recall',
    description: 'See a kana and type its sound in Latin letters.',
    trains: 'Reading kana with nothing to choose from',
    scripts: KANA_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 1,
    targetSkills: ['recognition'],
    generate(_context, character, { skill }) {
      const otherSpellings = OTHER_SPELLINGS[toHiragana(character.symbol)] ?? [];

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type how this is read.',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: null, showsRows: false },
        input: 'romaji',
        solution: character.romaji,
        alsoAccepted: [...otherSpellings, character.symbol],
        speech: getKanaSpeech(character.symbol),
      };
    },
  },
  {
    id: 'listen-kana',
    name: 'Hear the kana',
    category: 'listening',
    description: 'Hear one sound and choose the kana.',
    trains: 'Connecting single sounds to kana',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 1,
    evidence: 0.6,
    targetSkills: ['listening'],
    needsAudio: true,
    generate: createSoundQuestion(true),
  },
  {
    id: 'write-kana-sound',
    name: 'Kana dictation',
    category: 'writing',
    description: 'Hear a sound and write the kana.',
    trains: 'Going from sound straight to handwriting',
    scripts: KANA_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['writing'],
    supportingSkills: { listening: 0.6, recognition: 0.3 },
    needsAudio: true,
    generate(context, character, { skill, difficulty }) {
      const hasStrokes = context.library.getStrokes(character.symbol).length > 0;

      if (!hasStrokes || !hasUniqueSound(character)) {
        return null;
      }

      const speech = getKanaSpeech(character.symbol);

      return {
        kind: 'drawing',
        symbol: character.symbol,
        skill,
        instruction: `Listen, then write it in ${character.script}.`,
        prompt: { kind: 'audio', speech },
        guidance: 'none',
        difficulty,
        speech,
      };
    },
  },
  {
    id: 'read-kana-word',
    name: 'Read a real word',
    category: 'reading',
    description: 'Type the reading of a short Japanese word.',
    trains: 'Reading several kana in one go',
    scripts: KANA_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 0.9,
    targetSkills: ['vocabulary'],
    supportingSkills: { recognition: 0.5 },
    needsWords: true,
    testsWordReading: true,
    generate(context, character, { skill }) {
      const word = chooseWord(context, character, isReadable);

      if (!word) {
        return null;
      }

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type how this word is read.',
        prompt: { kind: 'word', wordText: word.text, note: describeMeaning(word.meanings) },
        input: 'romaji',
        solution: word.reading,
        alsoAccepted: [],
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'listen-kana-word',
    name: 'Hear a real word',
    category: 'listening',
    description: 'Hear a short word and choose how it is spelled.',
    trains: 'Hearing long vowels, voicing and small っ',
    scripts: KANA_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.6,
    targetSkills: ['listening', 'vocabulary'],
    needsAudio: true,
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const isKatakana = character.script === 'katakana';
      const word = chooseWord(context, character, candidate => {
        const hiragana = toHiragana(candidate.reading);

        return isReadable(candidate) && !hiragana.includes('ー') && getNearMisses(hiragana).size >= FEWEST_WRONG_OPTIONS;
      });

      if (!word) {
        return null;
      }

      const nearMisses = context.random.shuffle([...getNearMisses(toHiragana(word.reading))]);
      const wrongCount = Math.min(3, getWrongOptionCount(difficulty));
      const wrongOptions = nearMisses.slice(0, wrongCount).map(([reading, trap]): AnswerOption => {
        const spelling = isKatakana ? toKatakana(reading) : reading;

        return { value: spelling, label: spelling, style: 'kana', trap };
      });
      const correctOption: AnswerOption = { value: word.text, label: word.text, style: 'kana' };

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which word did you hear?',
        prompt: { kind: 'audio', speech: getWordSpeech(word) },
        options: context.random.shuffle([correctOption, ...wrongOptions]),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
        note: `${word.text} means “${word.meanings[0]}”.`,
      };
    },
  },
  {
    id: 'loanword-meaning',
    name: 'Guess the loanword',
    category: 'vocabulary',
    description: 'Read a katakana word and work out what it means.',
    trains: 'Recognising borrowed words by sounding them out',
    scripts: ['katakana'],
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.65,
    targetSkills: ['vocabulary'],
    supportingSkills: { recognition: 0.4 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = chooseWord(context, character, isReadable);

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
        instruction: 'What does this word mean?',
        prompt: { kind: 'word', wordText: word.text },
        options: context.random.shuffle([word, ...others]).map(createWordMeaningOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
];
