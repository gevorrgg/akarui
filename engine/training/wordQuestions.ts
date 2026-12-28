/** Words uses existing question kinds, with a separate skill for the word memory actually tested. */
import type { Word } from '../content/types.ts';
import { isKanji, toRomaji } from '../core/kana.ts';
import { WRONG_OPTION_COUNT } from '../exercises/distractors.ts';
import { findExercise } from '../exercises/index.ts';
import { describeMeaning } from '../exercises/options.ts';
import { listReadingsOfLoneKanji } from '../exercises/readings.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { AnswerOption, Prompt, Question } from '../questions/types.ts';
import { isHeldInMemory } from './learningPlan.ts';
import { isStandaloneKanji, type PracticeWord, type WordSkill } from './practiceWords.ts';
import type { QuestionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export type WordMode = 'meaning' | 'word' | 'reading' | 'type' | 'hear-meaning' | 'hear-word' | 'dictation' | 'pair' | 'restore' | 'write' | 'recall' | 'type-meaning';

const EXERCISE_IDS: Record<WordMode, string> = {
  meaning: 'word-meaning', word: 'everyday-word-meaning', reading: 'compound-reading', type: 'type-word',
  'hear-meaning': 'listen-meaning', 'hear-word': 'listen-kana-word', dictation: 'listen-type',
  'type-meaning': 'type-meaning', recall: 'type-word', pair: 'match-pairs', restore: 'build-word', write: 'write-in-japanese',
};

export const MODES: Record<WordSkill, WordMode[]> = {
  meaning: ['meaning', 'word', 'pair', 'restore', 'type-meaning'],
  reading: ['reading', 'type'],
  listening: ['hear-meaning', 'hear-word', 'dictation'],
  recall: ['recall'],
  writing: ['write'],
};

export function canWriteWord(options: TrainingOptions, target: PracticeWord): boolean {
  const { library, learner } = options;
  const progress = learner.getWordProgress(target.word.text);
  if (!isHeldInMemory(progress?.reading) || !progress?.meaning?.wasLastAnswerCorrect) {
    return false;
  }

  const signs = target.parts.filter(part => target.script !== 'kanji' || isKanji(part));
  return signs.length > 0 && signs.every(sign => library.getStrokes(sign).length > 0 && isHeldInMemory(learner.getMemory(sign, 'writing')));
}

interface WordTask {
  target: PracticeWord;
  pool: PracticeWord[];
  skill: WordSkill;
  isRetry: boolean;
  exam?: boolean;
}

function alternatives(options: TrainingOptions, { target, pool }: WordTask): PracticeWord[] {
  const { library, random } = options;
  const { word, symbols } = target;
  const readings = new Set([word.reading, ...word.otherReadings ?? [], ...listReadingsOfLoneKanji(library.get(symbols.find(isKanji) ?? symbols[0]), word)].map(toRomaji));
  const choices = [target];

  for (const candidate of random.shuffle(pool)) {
    const sounds = [candidate.word.reading, ...candidate.word.otherReadings ?? []].map(toRomaji);
    if (sounds.some(sound => readings.has(sound)) || choices.some(other => meaningsOverlap(other.word.meanings, candidate.word.meanings))) {
      continue;
    }
    choices.push(candidate);
    sounds.forEach(sound => readings.add(sound));
    if (choices.length === WRONG_OPTION_COUNT + 1) {
      break;
    }
  }

  return choices;
}

function readingLabel({ word, script }: PracticeWord): string {
  return script === 'kanji' ? word.reading : toRomaji(word.reading);
}

function choiceLabel(candidate: PracticeWord, mode: WordMode): string {
  switch (mode) {
    case 'word':
    case 'hear-word': return candidate.word.text;
    case 'reading': return readingLabel(candidate);
    default: return describeMeaning(candidate.word.meanings);
  }
}

function createOptions(options: TrainingOptions, task: WordTask, mode: WordMode): AnswerOption[] | null {
  const showsSpelling = mode === 'word' || mode === 'hear-word';
  const style = showsSpelling ? 'word' : 'text';
  const choices = alternatives(options, task).map(candidate => choiceLabel(candidate, mode));
  if (new Set(choices).size !== WRONG_OPTION_COUNT + 1) {
    return null;
  }

  return options.random.shuffle(choices).map(label => ({ value: label, label, style }));
}

function wordPrompt(word: Word): Prompt {
  return { kind: 'text', text: word.text, isJapanese: true };
}

function createQuestion(options: TrainingOptions, task: WordTask, mode: WordMode): Question | null {
  const { random, library, learner } = options;
  const { target, skill } = task;
  const { word, script, symbols, parts } = target;
  const { text, reading } = word;
  const symbol = symbols.find(isKanji) ?? symbols[0];
  const meaning = describeMeaning(word.meanings);
  const audio: Prompt = { kind: 'audio', speech: reading };
  const base = {
    symbol, wordText: text, speech: reading, wordSkill: skill,
    skill: skill === 'reading' || skill === 'meaning' || skill === 'recall' ? 'vocabulary' as const : skill,
  };

  if (mode === 'type-meaning') {
    return { ...base, kind: 'typing', input: 'meaning', instruction: 'Type a meaning of this word.',
      prompt: wordPrompt(word), solution: word.meanings[0], alsoAccepted: word.meanings.slice(1) };
  }

  if (mode === 'recall') {
    if (task.pool.some(other => other !== target && meaningsOverlap(other.word.meanings, word.meanings))) return null;
    return { ...base, kind: 'typing', input: script === 'kanji' ? 'kana' : 'romaji',
      instruction: 'Recall the word. Type its reading.', prompt: { kind: 'text', text: meaning },
      solution: reading, alsoAccepted: [readingLabel(target), ...word.otherReadings ?? []] };
  }

  if (mode === 'type' || mode === 'dictation') {
    const isDictation = mode === 'dictation';
    // Accept the spelling taught in multiple choice, e.g. koohii for コーヒー.
    // A lone kanji has other valid readings, but only one was spoken in dictation.
    const otherReadings = script !== 'kanji' ? [readingLabel(target)]
      : isDictation ? [] : [...word.otherReadings ?? [], ...listReadingsOfLoneKanji(library.get(symbol), word)];
    return {
      ...base, kind: 'typing', input: script === 'kanji' ? 'kana' : 'romaji',
      instruction: isDictation ? 'Type what you hear.' : 'Type the reading of this word.',
      prompt: isDictation ? audio : wordPrompt(word), solution: reading, alsoAccepted: otherReadings,
    };
  }

  if (mode === 'pair') {
    const shown = task.exam ? task.pool : task.pool.filter(candidate =>
      !isStandaloneKanji(candidate) && learner.isWordShown(candidate.word.text));
    const choices = alternatives(options, { ...task, pool: shown });
    if (choices.length < 2) {
      return null;
    }
    const pairs = choices.map(({ word }) => ({ id: word.text, symbol: word.text, left: word.text, right: describeMeaning(word.meanings) }));
    const ids = pairs.map(pair => pair.id);

    return {
      ...base, kind: 'pairing', instruction: 'Match the words with their meanings.', pairs,
      leftOrder: random.shuffle(ids), rightOrder: random.shuffle(ids), leftIsMarkup: false, showsReadings: false, rightIsJapanese: false,
    };
  }

  if (mode === 'restore') {
    if (new Set(parts).size < 2) {
      return null;
    }
    const tiles = random.shuffle(parts);
    if (tiles.join('') === text) {
      tiles.push(tiles.shift()!);
    }
    return {
      ...base, kind: 'tiles', instruction: 'Rebuild the word from its meaning.', prompt: { kind: 'text', text: meaning },
      tiles, solution: parts, orderMatters: true, showsComponentNames: false,
    };
  }

  if (mode === 'write') {
    if (!task.exam && !canWriteWord(options, target)) {
      return null;
    }
    const writingHint = script === 'kanji' ? 'Fill in the kanji.' : `Use ${script}.`;
    return {
      // "Show the reading" must not put the actual kana to copy above the pad.
      ...base, kind: 'word-drawing', instruction: 'Write the word from memory.', meaning, reading: readingLabel(target),
      prompt: { kind: 'text', text: writingHint }, difficulty: 0.45,
      parts: parts.map(text => ({ text, isDrawn: script !== 'kanji' || isKanji(text) })),
    };
  }

  const labels = createOptions(options, task, mode);
  if (!labels) {
    return null;
  }

  const instructions = {
    meaning: 'What does this word mean?', word: 'Which word has this meaning?', reading: 'How is this word read?',
    'hear-word': 'Which word did you hear?', 'hear-meaning': 'What does the word you heard mean?',
  };
  const prompt: Prompt = mode === 'word' ? { kind: 'text', text: meaning } : skill === 'listening' ? audio : wordPrompt(word);
  return {
    ...base, kind: 'choice', instruction: instructions[mode], prompt, layout: 'list',
    options: labels, solution: choiceLabel(target, mode),
  };
}

/** Never thin a four-way choice. If the known alphabet only spells one word, use typing or tiles instead. */
export function createWordStep(options: TrainingOptions, task: WordTask, mode: WordMode): QuestionStep | null {
  const question = createQuestion(options, task, mode);
  if (!question) {
    return null;
  }

  const template = findExercise(EXERCISE_IDS[mode])!;
  // Generic exercise descriptions can themselves contain examples from another alphabet.
  const exercise = {
    ...template, name: question.instruction, description: question.instruction, trains: `Word ${task.skill}`,
    answerMode: question.kind === 'tiles' ? 'choosing' as const : template.answerMode,
  };
  return { kind: 'question', question, exercise, isRetry: task.isRetry };
}
