import { getReading, getText, hideTarget } from '../content/furiganaMarkup.ts';
import { isKanji } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { CardRow } from '../questions/types.ts';
import { chooseWord } from './distractors.ts';
import { describeMeaning } from './options.ts';
import { getCardReadings, getMainSound, listReadingsOfLoneKanji } from './readings.ts';
import { chooseSentence, type ChosenSentence } from './sentences.ts';
import { KANJI_ONLY, type Exercise } from './types.ts';

const PASSAGE_LINE_COUNT = 3;

export const recallExercises: Exercise[] = [
  {
    id: 'card-recall',
    name: 'Classic card',
    category: 'recall',
    description: 'Say everything you remember, turn the card over, and grade each row yourself.',
    trains: 'Honest self-testing of the whole card',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 0.7,
    targetSkills: ['meaning', 'onyomi', 'kunyomi'],
    supportingSkills: { recognition: 0.4 },
    generate(context, character, { skill }) {
      const { on, kun } = getCardReadings(context, character);
      const rows: CardRow[] = ['meaning'];

      if (on) {
        rows.push('on');
      }

      if (kun) {
        rows.push('kun');
      }

      return {
        kind: 'card-recall',
        symbol: character.symbol,
        skill,
        instruction: 'Recall the meaning and readings, then turn the card.',
        rows,
        speech: getMainSound(context, character),
      };
    },
  },
  {
    id: 'type-meaning',
    name: 'Say what it means',
    category: 'recall',
    description: 'Type the meaning in English. Small typos and any listed meaning are accepted.',
    trains: 'Recalling meaning with no options to lean on',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 1,
    targetSkills: ['meaning'],
    supportingSkills: { recognition: 0.6 },
    generate(context, character, { skill }) {
      const wordAlone = context.library.findWord(character.symbol);

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'What does this kanji mean?',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: 'meaning', showsRows: true },
        input: 'meaning',
        solution: character.meanings[0],
        alsoAccepted: [...character.meanings, ...(wordAlone?.meanings ?? [])],
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'translate',
    name: 'Say it in Japanese',
    category: 'recall',
    description: 'English in, Japanese out. Answer in kana or kanji; synonyms from the dictionary count.',
    trains: 'Actively producing vocabulary',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['vocabulary'],
    supportingSkills: { meaning: 0.4, kunyomi: 0.2 },
    needsWords: true,
    generate(context, character, { skill }) {
      const word = chooseWord(context, character, candidate => candidate.kanjiReadings[character.symbol] !== undefined);

      if (!word) {
        return null;
      }

      const wordsWithSameMeaning = context.library.getAllWords().filter(candidate => {
        return candidate !== word && candidate.meanings[0] === word.meanings[0];
      });
      const kanjiHint = describeMeaning(character.meanings, 1);

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type this in Japanese.',
        prompt: {
          kind: 'text',
          text: describeMeaning(word.meanings, 3),
          note: `Contains the kanji for “${kanjiHint}” · ${word.reading.length} kana`,
        },
        input: 'kana',
        solution: word.reading,
        alsoAccepted: [word.text],
        synonyms: [...wordsWithSameMeaning.flatMap(({ text, reading }) => [text, reading]), ...listReadingsOfLoneKanji(character, word)],
        wordText: word.text,
        speech: getWordSpeech(word),
        note: `${word.text}（${word.reading}）`,
      };
    },
  },
  {
    id: 'read-sentence',
    name: 'Read it in context',
    category: 'recall',
    description: 'Type the reading of the marked word, in whatever form the sentence uses.',
    trains: 'Reading inflected words in running text',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['vocabulary', 'kunyomi'],
    supportingSkills: { recognition: 0.3 },
    needsWords: true,
    testsWordReading: true,
    generate(context, character, { skill }) {
      const needsKunReading = skill === 'kunyomi';
      const sentence = chooseSentence(context, character, {
        isWordAllowed: word => !needsKunReading || word.kanjiReadings[character.symbol]?.kind === 'kun',
      });

      if (!sentence) {
        return null;
      }

      const { word, segments, targetSegments, translation, text } = sentence;

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type the reading of the marked word.',
        prompt: { kind: 'sentence', segments, translation, target: 'marked', hidesTranslation: true },
        input: 'kana',
        solution: getReading(targetSegments),
        alsoAccepted: [],
        wrongKind: {
          answers: listReadingsOfLoneKanji(character, word),
          note: `${character.symbol} can be read like that too, but in this sentence it is ${getReading(targetSegments)}.`,
        },
        wordText: word.text,
        speech: text,
      };
    },
  },
  {
    id: 'complete-sentence',
    name: 'Finish the sentence',
    category: 'recall',
    description: 'A sentence with a gap and its translation. Supply the missing word yourself.',
    trains: 'Retrieving the right word in the right place',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 5,
    evidence: 1,
    targetSkills: ['vocabulary'],
    supportingSkills: { meaning: 0.3 },
    needsWords: true,
    generate(context, character, { skill }) {
      const sentence = chooseSentence(context, character, { isUninflected: true });

      if (!sentence) {
        return null;
      }

      const { word, segments, targetSegments, translation, text } = sentence;

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: 'Type the missing word.',
        prompt: { kind: 'sentence', segments: hideTarget(segments), translation, target: 'hidden', note: word.meanings[0] },
        input: 'kana',
        solution: getReading(targetSegments),
        alsoAccepted: [getText(targetSegments)],
        wordText: word.text,
        speech: text,
      };
    },
  },
  {
    id: 'passage-hunt',
    name: 'Passage hunt',
    category: 'recall',
    description: 'A few lines of real Japanese. Tap the kanji for each meaning you are given.',
    trains: 'Finding known kanji in running text',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.65,
    targetSkills: ['recognition', 'meaning'],
    supportingSkills: { vocabulary: 0.2 },
    needsWords: true,
    generate(context, character, { skill }) {
      const { library, random, knownSymbols } = context;
      const ownSentence = chooseSentence(context, character);

      if (!ownSentence) {
        return null;
      }

      const sentences: ChosenSentence[] = [ownSentence];
      const otherKnownKanji = random.shuffle([...knownSymbols])
        .map(symbol => library.get(symbol))
        .filter(known => known.script === 'kanji' && known !== character);

      for (const knownKanji of otherKnownKanji.slice(0, 14)) {
        const sentence = chooseSentence(context, knownKanji);
        const isNew = sentence !== null && sentences.every(({ text }) => text !== sentence.text);

        if (isNew && sentences.length < PASSAGE_LINE_COUNT) {
          sentences.push(sentence);
        }
      }

      const passageText = sentences.map(({ text }) => text).join('');
      const kanjiInPassage = [...new Set(passageText)].filter(letter => isKanji(letter) && library.has(letter));
      const passageKanji = kanjiInPassage.map(symbol => library.get(symbol));

      function hasUniqueMeaning(kanji: typeof character): boolean {
        return passageKanji.every(other => other === kanji || !meaningsOverlap(kanji.meanings, other.meanings));
      }

      const isTargetVisible = kanjiInPassage.includes(character.symbol);

      if (!isTargetVisible || !hasUniqueMeaning(character) || passageKanji.length < 4) {
        return null;
      }

      const otherGoals = passageKanji.filter(kanji => {
        return kanji !== character && knownSymbols.has(kanji.symbol) && hasUniqueMeaning(kanji);
      });
      const goals = [character, ...random.shuffle(otherGoals).slice(0, 2)];

      return {
        kind: 'passage',
        symbol: character.symbol,
        skill,
        instruction: 'Tap the kanji for this meaning.',
        lines: random.shuffle(sentences).map(({ segments, translation }) => ({ segments, translation })),
        goals: random.shuffle(goals).map(({ symbol, meanings }) => ({ symbol, meaning: describeMeaning(meanings) })),
      };
    },
  },
  {
    id: 'word-sprint',
    name: 'Word sprint',
    category: 'recall',
    description: 'One kanji, 45 seconds. Type as many words containing it as you can remember.',
    trains: 'Free recall of everything connected to a kanji',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 5,
    evidence: 1,
    targetSkills: ['vocabulary'],
    needsWords: true,
    generate(context, character, { skill, difficulty }) {
      const { symbol } = character;
      const words = context.library.getWordsFor(symbol);
      const shownWordCount = words.filter(word => context.shownWordTexts.has(word.text)).length;
      const goalCount = difficulty < 0.5 ? 2 : 3;

      if (shownWordCount < goalCount) {
        return null;
      }

      return {
        kind: 'word-sprint',
        symbol,
        skill,
        instruction: `Type words that contain ${symbol}.`,
        goalCount,
        timeLimitSeconds: 45,
        acceptedWords: words.map(({ text, reading, meanings }) => ({ text, reading, meaning: meanings[0] })),
        speech: getMainSound(context, character),
      };
    },
  },
];
