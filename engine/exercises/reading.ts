import { parseFurigana } from '../content/furiganaMarkup.ts';
import type { Character, ReadingKind, Word } from '../content/types.ts';
import { getNearMisses, isKanji, readingStem, toHiragana, withoutOkuriganaDot } from '../core/kana.ts';
import type { Skill } from '../core/skills.ts';
import type { AnswerOption } from '../questions/types.ts';
import {
  chooseOtherCharacters, chooseOtherReadings, chooseWord, getWordReadingStem, WRONG_OPTION_COUNT,
} from './distractors.ts';
import { createCharacterOption, createReadingOption, describeMeaning } from './options.ts';
import { getAcceptedForms, getAllKunReadings, getAllOnReadings, getCardReadings } from './readings.ts';
import { KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

const READING_NAMES: Record<ReadingKind, string> = { on: "on'yomi", kun: "kun'yomi" };
const SKILL_BY_KIND: Record<ReadingKind, Skill> = { on: 'onyomi', kun: 'kunyomi' };

function createReadingChoice(kind: ReadingKind, description: string, trains: string): Exercise {
  const readingName = READING_NAMES[kind];

  return {
    id: `${kind}-choice`,
    name: `Choose the ${readingName}`,
    category: 'reading',
    description,
    trains,
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.6,
    targetSkills: [SKILL_BY_KIND[kind]],
    supportingSkills: { recognition: 0.2 },
    generate(context, character, { skill, difficulty }) {
      const cardReading = getCardReadings(context, character)[kind];

      if (!cardReading) {
        return null;
      }

      const correctReading = withoutOkuriganaDot(cardReading);
      const wrongReadings = chooseOtherReadings(context, character, { kind, correctReading, count: WRONG_OPTION_COUNT, difficulty });

      if (wrongReadings.length < WRONG_OPTION_COUNT) {
        return null;
      }

      const readings = context.random.shuffle([correctReading, ...wrongReadings]);

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: `Which is the ${readingName}?`,
        prompt: { kind: 'card', symbol: character.symbol, askedRow: kind, showsRows: true },
        options: readings.map(reading => createReadingOption(reading, correctReading)),
        solution: correctReading,
        layout: 'list',
        speech: correctReading,
      };
    },
  };
}

/** The readings of a kanji the learner has met first: those on its card, then those in shown words, then the rest. */
function listReadingsMetFirst(context: ExerciseContext, character: Character): string[] {
  const { on, kun } = getCardReadings(context, character);
  const shownWords = context.library.getWordsFor(character.symbol).filter(word => context.shownWordTexts.has(word.text));
  const readingsInWords = shownWords.flatMap(word => word.kanjiReadings[character.symbol]?.reading ?? []);
  const metReadings = [on, kun, ...readingsInWords].filter(reading => reading !== null);
  const allReadings = [...character.onReadings, ...character.kunReadings];

  return [...metReadings.filter(reading => allReadings.includes(reading)), ...allReadings];
}

/** Prefer the kanji's other readings in context. For a lone kanji any of its own readings could be right. */
function chooseWrongStems(context: ExerciseContext, character: Character, word: Word, difficulty: number): AnswerOption[] {
  const { symbol } = character;
  const correctReading = getWordReadingStem(word, symbol);
  // In 火山, 山's dictionary reading サン and its actual sound ざん are both defensible.
  const spoken = parseFurigana(word.markup).filter(part => part.text === symbol && part.reading);
  const used = new Set([toHiragana(correctReading), ...spoken.map(part => toHiragana(part.reading!))]);
  const options: AnswerOption[] = [];
  const ownReadings = word.text === symbol ? [] : listReadingsMetFirst(context, character);

  for (const reading of ownReadings) {
    const stem = readingStem(reading);

    if (!used.has(toHiragana(stem))) {
      const explanation = character.onReadings.includes(reading) ? 'on' : 'kun';
      options.push({ value: stem, label: stem, explanation, style: 'kana', trap: 'on-kun' });
      used.add(toHiragana(stem));
    }

    if (options.length === WRONG_OPTION_COUNT) {
      return options;
    }
  }

  const kind = word.kanjiReadings[symbol].kind;
  const alternatives = chooseOtherReadings(context, character, {
    kind, correctReading, count: WRONG_OPTION_COUNT + spoken.length, difficulty, stemsOnly: true,
  });
  const others = alternatives.filter(reading => !used.has(toHiragana(reading)));

  return [...options, ...others.map(reading => createReadingOption(reading, correctReading))].slice(0, WRONG_OPTION_COUNT);
}

function putKnownFirst(context: ExerciseContext, characters: Character[]): Character[] {
  const { knownSymbols } = context;

  return characters.toSorted((first, second) => {
    return Number(knownSymbols.has(second.symbol)) - Number(knownSymbols.has(first.symbol));
  });
}

/** 毎日 for the ニチ of 日: a word that shows the reading at work, one the learner has been shown if possible. */
function describeReadingAtWork(context: ExerciseContext, character: Character, reading: string): string | undefined {
  const words = context.library.getWordsFor(character.symbol).filter(word => word.kanjiReadings[character.symbol]?.reading === reading);
  const example = words.find(({ text }) => context.shownWordTexts.has(text)) ?? words[0];

  return example && `${withoutOkuriganaDot(reading)}, as in ${example.text} (${example.reading}).`;
}

/** Try misplaced boundaries first, then misspellings of the tail for short words like 食べる. */
function listPossibleSpellings(symbol: string, word: Word): string[] {
  const splitPositions = Array.from({ length: word.reading.length - 1 }, (_, index) => index + 1);
  const splits = splitPositions.map(position => symbol + word.reading.slice(position));
  const tail = word.text.slice(symbol.length);
  const misspellings = [...getNearMisses(tail).keys()].map(changed => symbol + changed);

  return [...new Set([...splits, symbol + word.reading, ...misspellings, word.text.slice(0, -1), symbol])];
}

export const readingExercises: Exercise[] = [
  createReadingChoice('on', 'Pick the Sino-Japanese reading from near-misses.', "The on'yomi used in compounds"),
  createReadingChoice('kun', 'Pick the native reading, okurigana included.', "The kun'yomi used on its own"),
  {
    id: 'type-reading',
    name: 'Type the reading',
    category: 'reading',
    description: "Type the on'yomi or kun'yomi. Romaji turns into kana as you type.",
    trains: 'Producing a reading with nothing to choose from',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 1,
    targetSkills: ['onyomi', 'kunyomi'],
    supportingSkills: { recognition: 0.3 },
    generate(context, character, { skill }) {
      const askedKind: ReadingKind = skill === 'kunyomi' ? 'kun' : 'on';
      const otherKind: ReadingKind = askedKind === 'on' ? 'kun' : 'on';
      const cardReading = getCardReadings(context, character)[askedKind];

      if (!cardReading) {
        return null;
      }

      const readings = { on: getAllOnReadings(character), kun: getAllKunReadings(character) };
      const askedName = READING_NAMES[askedKind];
      const otherName = READING_NAMES[otherKind];

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: askedKind === 'on' ? "Type an on'yomi of this kanji." : "Type a kun'yomi of this kanji.",
        prompt: { kind: 'card', symbol: character.symbol, askedRow: askedKind, showsRows: true },
        input: 'kana',
        solution: withoutOkuriganaDot(cardReading),
        alsoAccepted: readings[askedKind].flatMap(getAcceptedForms),
        wrongKind: {
          answers: readings[otherKind].flatMap(getAcceptedForms),
          note: `That is a ${otherName}. This question asked for the ${askedName}.`,
        },
        speech: withoutOkuriganaDot(cardReading),
        note: describeReadingAtWork(context, character, cardReading),
      };
    },
  },
  {
    id: 'reading-kanji',
    name: 'Same sound, different kanji',
    category: 'reading',
    description: "Several kanji share one on'yomi. Select all of them.",
    trains: 'Going from sound to character, and sorting homophones',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.55,
    targetSkills: ['onyomi'],
    generate(context, character, { skill, difficulty }) {
      const { library, random, knownSymbols } = context;
      const reading = getCardReadings(context, character).on;

      if (!reading) {
        return null;
      }

      const homophones = library.getKanjiWithOnReading(reading).filter(candidate => {
        const isSameKanji = candidate.symbol === character.symbol;
        const hasItAsMainReading = getCardReadings(context, candidate).on === reading;
        // Each of them has to be found, so each must have been shown with this reading.
        const isKnown = knownSymbols.has(candidate.symbol);

        return !isSameKanji && hasItAsMainReading && isKnown;
      });

      if (homophones.length === 0) {
        return null;
      }

      const homophoneCount = difficulty < 0.4 ? 1 : 3;
      const chosenHomophones = putKnownFirst(context, random.shuffle(homophones)).slice(0, homophoneCount);
      const matching = [character, ...chosenHomophones];
      const others = chooseOtherCharacters(context, character, 8 - matching.length, difficulty, candidate => {
        return !getAllOnReadings(candidate).includes(reading);
      });

      if (others.length < 3) {
        return null;
      }

      return {
        kind: 'selection',
        symbol: character.symbol,
        skill,
        instruction: `Select every kanji read ${reading}.`,
        prompt: { kind: 'text', text: reading, isJapanese: true, note: `${matching.length} to find` },
        options: random.shuffle([...matching, ...others]).map(createCharacterOption),
        solutions: matching.map(match => match.symbol),
        speech: reading,
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'reading-in-word',
    name: 'Which reading is it here?',
    category: 'reading',
    description: 'One kanji, several readings of its own. Decide which one this word uses.',
    trains: "Switching between on'yomi and kun'yomi by context",
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['onyomi', 'kunyomi'],
    supportingSkills: { vocabulary: 0.3 },
    needsWords: true,
    testsWordReading: true,
    generate(context, character, { skill, difficulty }) {
      const { symbol } = character;
      const askedKind: ReadingKind = skill === 'kunyomi' ? 'kun' : 'on';
      const word = chooseWord(context, character, candidate => candidate.kanjiReadings[symbol]?.kind === askedKind);

      if (!word) {
        return null;
      }

      const correctReading = getWordReadingStem(word, symbol);
      const wrongOptions = chooseWrongStems(context, character, word, difficulty);

      if (wrongOptions.length < WRONG_OPTION_COUNT) {
        return null;
      }

      const correctOption = { ...createReadingOption(correctReading, correctReading), explanation: askedKind };

      return {
        kind: 'choice',
        symbol,
        skill,
        instruction: `Which reading does ${symbol} have in this word?`,
        prompt: { kind: 'word', wordText: word.text, highlight: symbol, note: word.meanings[0] },
        options: context.random.shuffle([correctOption, ...wrongOptions]),
        solution: correctReading,
        layout: 'list',
        wordText: word.text,
        speech: word.reading,
        note: `${word.text} is read ${word.reading}.`,
      };
    },
  },
  {
    id: 'okurigana',
    name: 'Where does the kanji end?',
    category: 'reading',
    description: 'Choose the spelling that splits the word correctly between kanji and kana.',
    trains: 'Okurigana, the kana tail that native words carry',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['kunyomi'],
    supportingSkills: { vocabulary: 0.3 },
    needsWords: true,
    generate(context, character, { skill }) {
      const { symbol } = character;

      function hasKanaTail(word: Word): boolean {
        const [firstLetter, ...tail] = word.text;
        const isTailKana = tail.length > 0 && /^[ぁ-ん]+$/.test(tail.join(''));
        const isKunReading = word.kanjiReadings[symbol]?.kind === 'kun';

        return firstLetter === symbol && isTailKana && isKunReading && word.reading.length >= 3;
      }

      const word = chooseWord(context, character, hasKanaTail);

      if (!word) {
        return null;
      }

      const possibleSpellings = listPossibleSpellings(symbol, word);
      const wrongSpellings = possibleSpellings.filter(spelling => !context.library.findCourseWord(spelling)).slice(0, WRONG_OPTION_COUNT);

      if (wrongSpellings.length < WRONG_OPTION_COUNT) {
        return null;
      }

      return {
        kind: 'choice',
        symbol,
        skill,
        instruction: 'Which spelling is correct?',
        prompt: { kind: 'text', text: word.reading, isJapanese: true, note: word.meanings[0] },
        options: context.random.shuffle([word.text, ...wrongSpellings]).map(spelling => ({
          value: spelling,
          label: spelling,
          style: 'word',
          trap: 'okurigana',
        })),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        speech: word.reading,
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'phonetic',
    name: 'Sound detective',
    category: 'reading',
    description: "Kanji built around the same phonetic part often share an on'yomi. Use its relatives to work this one out.",
    trains: 'Predicting readings from the phonetic component',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 4,
    evidence: 0.55,
    targetSkills: ['onyomi'],
    generate(context, character, { skill, difficulty }) {
      const { symbol, phoneticComponent } = character;
      const reading = getCardReadings(context, character).on;

      if (!reading || !phoneticComponent) {
        return null;
      }

      const family = context.library.getKanjiWithPhonetic(phoneticComponent);
      const relatives = family.filter(candidate => candidate.symbol !== symbol && candidate.onReadings[0] === reading);
      const mostCommonFirst = relatives.toSorted((first, second) => first.frequencyRank - second.frequencyRank);
      const shownRelatives = putKnownFirst(context, mostCommonFirst).slice(0, 3);

      const wrongReadings = chooseOtherReadings(context, character, { kind: 'on', correctReading: reading, count: WRONG_OPTION_COUNT, difficulty });

      if (shownRelatives.length === 0 || wrongReadings.length < WRONG_OPTION_COUNT) {
        return null;
      }

      const readings = context.random.shuffle([reading, ...wrongReadings]);

      return {
        kind: 'choice',
        symbol,
        skill,
        instruction: `These share the part ${phoneticComponent}. What is the on'yomi of ${symbol}?`,
        prompt: { kind: 'family', symbol, relatives: shownRelatives.map(relative => relative.symbol) },
        options: readings.map(option => createReadingOption(option, reading)),
        solution: reading,
        layout: 'list',
        speech: reading,
      };
    },
  },
];

/** A word written only in kanji, each used once: 学校, but not 食べる or 人々. */
export function isKanjiCompound(word: Word): boolean {
  const letters = [...word.text];
  const consistsOfKanji = letters.length >= 2 && letters.every(letter => isKanji(letter) && letter !== '々');
  const hasNoRepetition = new Set(letters).size === letters.length;

  return consistsOfKanji && hasNoRepetition;
}

export function describeWord(word: Word): string {
  return `${word.text} (${word.reading}) means “${describeMeaning(word.meanings, 1)}”.`;
}
