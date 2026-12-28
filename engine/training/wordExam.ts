/** Word assessments share the ordinary exam dealer, never the learner's queue or introduction round. */
import { isKanji, toRomaji } from '../core/kana.ts';
import { findExercise } from '../exercises/index.ts';
import { describeMeaning } from '../exercises/options.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { ExamSkill } from './examQuestions.ts';
import type { PracticeWord } from './practiceWords.ts';
import type { QuestionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { createWordStep } from './wordQuestions.ts';

export function canMatchWords(first: PracticeWord, second: PracticeWord): boolean {
  return first.script === second.script && first.word.text !== second.word.text
    && toRomaji(first.word.reading) !== toRomaji(second.word.reading)
    && !meaningsOverlap(first.word.meanings, second.word.meanings);
}

/** Eligibility depends on available stroke models, not previous writing or word progress. */
export function wordExamModes(options: TrainingOptions, cards: PracticeWord[]) {
  const eligible = new Map<ExamSkill, Set<PracticeWord>>();
  if (!cards.length) return eligible;
  eligible.set('recognition', new Set(cards));
  eligible.set('reading', new Set(cards));
  if (options.hasAudio) eligible.set('listening', new Set(cards));
  const groups = new Map<string, PracticeWord[]>();
  for (const card of cards) {
    if (!groups.has(card.script)) groups.set(card.script, []);
    groups.get(card.script)!.push(card);
  }
  const matching = cards.filter(card => groups.get(card.script)!.some(other => canMatchWords(card, other)));
  if (matching.length) eligible.set('matching', new Set(matching));
  const prompts = new Map<string, PracticeWord | null>();
  for (const card of cards) {
    const drawn = card.parts.filter(part => card.script !== 'kanji' || isKanji(part));
    if (!drawn.length || !drawn.every(part => options.library.getStrokes(part).length)) continue;
    const prompt = card.script + ':' + describeMeaning(card.word.meanings);
    prompts.set(prompt, prompts.has(prompt) ? null : card);
  }
  const writable = [...prompts.values()].filter(card => card !== null);
  if (writable.length) eligible.set('writing', new Set(writable));
  return eligible;
}

/** Sample a bounded window, not a second shuffle of the entire dictionary for every question. */
export function wordExamQuestion(options: TrainingOptions, cards: PracticeWord[], scope: PracticeWord[],
  skill: ExamSkill, typed: boolean): QuestionStep {
  const target = cards[0];
  const { word } = target;
  const start = options.random.integerBelow(scope.length);
  const pool = skill === 'matching' ? cards : Array.from({ length: Math.min(48, scope.length) },
    (_, offset) => scope[(start + offset) % scope.length]).filter(other => other.script === target.script);
  const task = { target, pool, isRetry: false, exam: true };
  if (skill === 'matching') {
    const pairs = cards.map(({ word }) => ({ id: word.text, symbol: word.text, left: word.text, right: describeMeaning(word.meanings) }));
    const ids = pairs.map(pair => pair.id);
    return { kind: 'question', exercise: findExercise('match-pairs')!, isExam: true, isRetry: false, question: {
      kind: 'pairing', instruction: 'Match the words with their meanings.', pairs, symbol: target.symbols[0],
      wordText: word.text, wordSkill: 'meaning', skill: 'vocabulary', leftOrder: options.random.shuffle(ids),
      rightOrder: options.random.shuffle(ids), leftIsMarkup: false, showsReadings: false, rightIsJapanese: false,
    } };
  }
  const result = skill === 'writing' ? createWordStep(options, { ...task, skill: 'writing' }, 'write')
    : skill === 'reading' ? createWordStep(options, { ...task, skill: 'reading' }, typed ? 'type' : 'reading')
    : skill === 'listening' ? createWordStep(options, { ...task, skill: 'listening' }, typed ? 'dictation' : 'hear-word')
    : createWordStep(options, { ...task, skill: 'meaning' }, typed ? 'word' : 'meaning');
  if (result) return { ...result, isExam: true };
  if (skill === 'recognition') {
    return { kind: 'question', exercise: findExercise('type-meaning')!, isExam: true, isRetry: false, question: {
      kind: 'typing', symbol: target.symbols[0], wordText: word.text, wordSkill: 'meaning', skill: 'vocabulary',
      instruction: 'Type a meaning of this word.', input: 'meaning', prompt: { kind: 'text', text: word.text, isJapanese: true },
      solution: word.meanings[0], alsoAccepted: word.meanings.slice(1),
    } };
  }
  const listening = skill === 'listening';
  return { ...createWordStep(options, { ...task, skill: listening ? 'listening' : 'reading' }, listening ? 'dictation' : 'type')!, isExam: true };
}
