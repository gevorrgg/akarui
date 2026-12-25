import { hideTarget, parseFurigana } from '../content/furiganaMarkup.ts';
import type { Character, Word } from '../content/types.ts';
import { getNearMisses, readingStem, toHiragana } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { AnswerOption, Trap } from '../questions/types.ts';
import { chooseOtherCharacters, chooseOtherWords, chooseWord, FEWEST_WRONG_OPTIONS, getWrongOptionCount, rankWords } from './distractors.ts';
import { createCharacterOption, createWordMeaningOption, createWordOption, describeMeaning } from './options.ts';
import { isKanjiCompound } from './reading.ts';
import { listReadingsOfLoneKanji } from './readings.ts';
import { chooseSentence } from './sentences.ts';
import { KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

/** 学校 read with another reading of each kanji in turn: まなこう, がっきょう… */
function listMistakenReadings(context: ExerciseContext, word: Word): Map<string, Trap> {
  const segments = parseFurigana(word.markup);
  const mistakes = new Map<string, Trap>();

  segments.forEach((segment, position) => {
    const kanji = context.library.find(segment.text);

    if (!kanji) {
      return;
    }

    const onReadings = kanji.onReadings.slice(0, 3).map(toHiragana);
    const kunReadings = kanji.kunReadings.slice(0, 2).map(readingStem);

    for (const reading of [...onReadings, ...kunReadings]) {
      const parts = segments.map((other, index) => index === position ? reading : other.reading ?? other.text);
      mistakes.set(parts.join(''), 'on-kun');
    }
  });

  return mistakes;
}

interface WordPair {
  character: Character;
  word: Word;
}

/** The word for this character plus words for others the learner has met, no two of which could be confused. */
function collectPairs(context: ExerciseContext, character: Character, word: Word, count: number): WordPair[] {
  const { library, random, knownSymbols } = context;
  const pairs: WordPair[] = [{ character, word }];
  const knownPeers = [...knownSymbols].map(symbol => library.get(symbol)).filter(({ script }) => script === character.script);

  for (const candidate of random.shuffle(knownPeers)) {
    const isAlreadyUsed = pairs.some(pair => pair.character === candidate);

    if (isAlreadyUsed) {
      continue;
    }

    const matchingWord = rankWords(context, candidate).slice(0, 3).find(candidateWord => {
      return pairs.every(pair => {
        const isDifferentWord = pair.word.text !== candidateWord.text;

        return isDifferentWord && !meaningsOverlap(pair.word.meanings, candidateWord.meanings);
      });
    });

    if (matchingWord) {
      pairs.push({ character: candidate, word: matchingWord });
    }

    if (pairs.length === count) {
      break;
    }
  }

  return pairs;
}

export const vocabularyExercises: Exercise[] = [
  {
    id: 'word-meaning',
    name: 'Meaning from its parts',
    category: 'vocabulary',
    description: 'A compound with the meaning of each kanji underneath. Work out what the word means.',
    trains: 'Inferring compound words from kanji you know',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.6,
    targetSkills: ['vocabulary'],
    supportingSkills: { meaning: 0.3 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = chooseWord(context, character, isKanjiCompound);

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
        prompt: { kind: 'word', wordText: word.text, showsKanjiMeanings: difficulty < 0.65 },
        options: context.random.shuffle([word, ...others]).map(createWordMeaningOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
        opensWithSpeech: true,
        note: `Read ${word.reading}.`,
      };
    },
  },
  {
    id: 'match-pairs',
    name: 'Pair up',
    category: 'vocabulary',
    description: 'Match words with their meanings on one board.',
    trains: 'Fast retrieval across several words at once',
    scripts: ['kanji', 'katakana'],
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.45,
    targetSkills: ['vocabulary'],
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const pairCount = difficulty < 0.4 ? 4 : 5;
      const word = chooseWord(context, character);

      if (!word) {
        return null;
      }

      const pairs = collectPairs(context, character, word, pairCount);

      if (pairs.length < pairCount) {
        return null;
      }

      const wordTexts = pairs.map(pair => pair.word.text);

      return {
        kind: 'pairing',
        symbol: character.symbol,
        skill,
        instruction: 'Match each word with its meaning.',
        pairs: pairs.map(pair => ({
          id: pair.word.text,
          symbol: pair.character.symbol,
          left: pair.word.markup,
          right: describeMeaning(pair.word.meanings, 1),
        })),
        leftOrder: context.random.shuffle(wordTexts),
        rightOrder: context.random.shuffle(wordTexts),
        leftIsMarkup: true,
        showsReadings: difficulty < 0.4,
        rightIsJapanese: false,
        wordText: word.text,
      };
    },
  },
  {
    id: 'missing-kanji',
    name: 'Complete the word',
    category: 'vocabulary',
    description: 'One kanji has dropped out of a word. Choose the one that belongs, not its look-alike. The reading appears after the answer.',
    trains: 'Spelling words with the right kanji',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['vocabulary'],
    supportingSkills: { recognition: 0.4 },
    needsWords: true,
    testsWordMeaning: true,
    generate(context, character, { skill, difficulty }) {
      const { symbol } = character;
      const word = chooseWord(context, character, candidate => {
        return candidate.text.length > 1 && candidate.kanjiReadings[symbol] !== undefined;
      });

      if (!word) {
        return null;
      }

      const similarity = Math.max(0.5, difficulty);
      const others = chooseOtherCharacters(context, character, getWrongOptionCount(difficulty), similarity, candidate => {
        const formedWord = word.text.replaceAll(symbol, candidate.symbol);

        // A kanji that already stands in the word is too easy to rule out.
        return !word.text.includes(candidate.symbol) && context.library.findWord(formedWord) === undefined;
      });

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      // The reading would give the kanji away, so neither the prompt nor the voice tells it before the answer.
      const note = describeMeaning(word.meanings);

      return {
        kind: 'choice',
        symbol,
        skill,
        instruction: 'Which kanji completes the word?',
        prompt: { kind: 'word', wordText: word.text, blank: symbol, showsReading: false, note },
        revealedPrompt: { kind: 'word', wordText: word.text, highlight: symbol, showsReading: true, note },
        options: context.random.shuffle([character, ...others]).map(createCharacterOption),
        solution: symbol,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'compound-reading',
    name: 'Read the compound',
    category: 'vocabulary',
    description: 'Choose how a compound is read. The wrong options are the mistakes people actually make.',
    trains: 'Combining readings, with their sound changes',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['vocabulary'],
    supportingSkills: { onyomi: 0.4 },
    needsWords: true,
    testsWordReading: true,
    generate(context, character, { skill, difficulty }) {
      const word = chooseWord(context, character, isKanjiCompound);

      if (!word) {
        return null;
      }

      const mistakenReadings: [string, Trap][] = [...listMistakenReadings(context, word)];
      const nearMisses: [string, Trap][] = difficulty < 0.3 ? [] : [...getNearMisses(word.reading)];
      const candidates = new Map([...mistakenReadings, ...nearMisses]);
      candidates.delete(toHiragana(word.reading));

      const wrongReadings = context.random.shuffle([...candidates]).slice(0, getWrongOptionCount(difficulty));

      if (wrongReadings.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      const correctOption: AnswerOption = { value: word.reading, label: word.reading, style: 'kana' };
      const wrongOptions = wrongReadings.map(([reading, trap]): AnswerOption => {
        return { value: reading, label: reading, style: 'kana', trap };
      });

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'How is this word read?',
        prompt: { kind: 'word', wordText: word.text, note: word.meanings[0] },
        options: context.random.shuffle([correctOption, ...wrongOptions]),
        solution: word.reading,
        layout: 'list',
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'type-word',
    name: 'Read the word',
    category: 'vocabulary',
    description: 'Type the full reading of a word, sound changes included.',
    trains: 'Reading words without prompts',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['vocabulary'],
    supportingSkills: { onyomi: 0.3, recognition: 0.3 },
    needsWords: true,
    testsWordReading: true,
    generate(context, character, { skill }) {
      const word = chooseWord(context, character, candidate => candidate.kanjiReadings[character.symbol] !== undefined);

      if (!word) {
        return null;
      }

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type the reading of this word.',
        prompt: { kind: 'word', wordText: word.text, note: word.meanings[0] },
        input: 'kana',
        solution: word.reading,
        alsoAccepted: [],
        synonyms: listReadingsOfLoneKanji(character, word),
        wordText: word.text,
        speech: getWordSpeech(word),
      };
    },
  },
  {
    id: 'build-word',
    name: 'Build the word',
    category: 'vocabulary',
    description: 'Given a meaning and reading, put the right kanji tiles in the right order.',
    trains: 'Assembling compounds from memory',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 0.8,
    targetSkills: ['vocabulary'],
    supportingSkills: { recognition: 0.3 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const { library, random } = context;
      const word = chooseWord(context, character, candidate => {
        return isKanjiCompound(candidate) && [...candidate.text].every(symbol => library.has(symbol));
      });

      if (!word) {
        return null;
      }

      const kanjiInWord = [...word.text];
      const similarity = Math.max(difficulty, 0.5);
      const lookAlikes = kanjiInWord.flatMap(symbol => chooseOtherCharacters(context, library.get(symbol), 2, similarity));
      const lookAlikeSymbols = new Set(lookAlikes.map(({ symbol }) => symbol));
      const extraTiles = [...lookAlikeSymbols].filter(symbol => !kanjiInWord.includes(symbol));
      const extraTileCount = difficulty < 0.4 ? 3 : 5;

      return {
        kind: 'tiles',
        symbol: character.symbol,
        skill,
        instruction: 'Build the word.',
        prompt: { kind: 'text', text: describeMeaning(word.meanings), note: word.reading },
        tiles: random.shuffle([...kanjiInWord, ...extraTiles.slice(0, extraTileCount)]),
        solution: kanjiInWord,
        orderMatters: true,
        showsComponentNames: false,
        wordText: word.text,
        speech: getWordSpeech(word),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'sentence-cloze',
    name: 'Fill the gap',
    category: 'vocabulary',
    description: 'A real sentence with one word removed. Choose the word that fits.',
    trains: 'Using words where they belong',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['vocabulary'],
    supportingSkills: { meaning: 0.25 },
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const sentence = chooseSentence(context, character, { isUninflected: true });

      if (!sentence) {
        return null;
      }

      const { word, segments, translation, text } = sentence;
      const wrongCount = getWrongOptionCount(difficulty);
      const others = chooseOtherWords(context, character, word, wrongCount, difficulty * 0.6, candidate => {
        return candidate.wordClass === word.wordClass;
      });

      if (others.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which word fits the gap?',
        prompt: { kind: 'sentence', segments: hideTarget(segments), translation, target: 'hidden' },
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
