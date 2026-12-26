/** Assessment prompts use existing question kinds but never require introduced material. */
import type { Character } from '../content/types.ts';
import { findKanaRow } from '../content/kanaRows.ts';
import type { ExamMode } from '../core/exams.ts';
import { normalizeReading, toRomaji, withoutOkuriganaDot } from '../core/kana.ts';
import type { RandomSource } from '../core/random.ts';
import { findExercise } from '../exercises/index.ts';
import { otherKanaSpellings } from '../exercises/kana.ts';
import { getAllReadings, getKanaSpeech } from '../exercises/readings.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { AnswerOption, Question, TypingQuestion } from '../questions/types.ts';
import { createIntroductionMix } from './introductionQuestions.ts';
import type { QuestionStep } from './Session.ts';

export type ExamSkill = Exclude<ExamMode, 'mixed'>;

export interface ExamTask {
  skill: ExamSkill;
  cards: Character[];
}

export function gloss(card: Character): string {
  return card.romaji || card.meanings[0] || '';
}

export function readings(card: Character): string[] {
  return card.romaji ? [card.romaji] : [...card.onReadings, ...card.kunReadings].map(withoutOkuriganaDot);
}

function sound(card: Character): string {
  return card.romaji ? getKanaSpeech(card.symbol) : readings(card)[0];
}

/** Rare readings and kun stems are valid answers even though we never set them as a test. */
function allPronunciations(card: Character): Set<string> {
  return new Set([...getAllReadings(card)].map(reading => toRomaji(normalizeReading(reading))));
}

/** Homophones cannot be distinguished by listening and synonyms must not compete for one meaning. */
function distinct(first: Character, second: Character, skill: ExamSkill): boolean {
  if (first.symbol === second.symbol) return false;
  if (first.romaji) return toRomaji(first.symbol) !== toRomaji(second.symbol);
  if (skill === 'reading' || skill === 'listening') {
    const accepted = allPronunciations(first);
    return [...allPronunciations(second)].every(reading => !accepted.has(reading));
  }
  return gloss(first) !== gloss(second) && !meaningsOverlap(first.meanings, second.meanings);
}

function step(id: string, question: Question): QuestionStep {
  return { kind: 'question', exercise: findExercise(id)!, question, isRetry: false, isExam: true };
}

function otherAnswers(card: Character, skill: ExamSkill): string[] {
  if (card.romaji) return otherKanaSpellings(card);
  if (skill === 'recognition') return card.meanings.slice(1);
  if (skill === 'listening') return [];

  return [...getAllReadings(card)].filter(reading => normalizeReading(reading) !== '');
}

function typed(card: Character, skill: ExamSkill): QuestionStep {
  const kana = Boolean(card.romaji);
  const meaning = skill === 'recognition' && !kana;
  const answers = meaning ? card.meanings : readings(card);
  const listening = skill === 'listening';
  const question: TypingQuestion = {
    kind: 'typing', symbol: card.symbol, skill: listening ? 'listening' : meaning ? 'meaning' : kana ? 'recognition' : card.onReadings.length ? 'onyomi' : 'kunyomi',
    instruction: listening ? 'Type what you hear.' : meaning ? 'Type a meaning.' : kana ? 'Type the sound in romaji.' : 'Type a reading.',
    prompt: listening ? { kind: 'audio', speech: sound(card) } : { kind: 'text', text: card.symbol, isJapanese: true },
    input: meaning ? 'meaning' : kana ? 'romaji' : 'kana',
    solution: answers[0], alsoAccepted: otherAnswers(card, skill),
    ...(listening ? { speech: sound(card) } : {}),
  };
  return step(listening ? 'listen-type' : meaning ? 'type-meaning' : kana ? 'type-romaji' : 'type-reading', question);
}

/** A spoken 'ji' or 'zu' alone cannot specify which row to draw. */
function writingNote(card: Character): string {
  if (!card.romaji) return readings(card).slice(0, 2).join(' · ');
  const row = findKanaRow(card.symbol);
  if (row && (card.romaji === 'ji' || card.romaji === 'zu')) {
    const first = toRomaji(row.symbols[0]);
    return card.script + ' · ' + first[0].toUpperCase() + first.slice(1) + ' row';
  }

  return card.script;
}

/** A tiny filtered set switches to recall instead of importing options from another level. */
export function examQuestion(task: ExamTask, pool: Character[], random: RandomSource, recall: boolean): QuestionStep {
  const { cards, skill } = task;
  const [card] = cards;
  const { symbol } = card;
  const kana = Boolean(card.romaji);
  if (skill === 'matching') {
    const board = createIntroductionMix(cards, random);
    if (board) return { ...board, kind: 'question', isRetry: false, isExam: true };
  }
  if (skill === 'writing') {
    return step('write-meaning', {
      kind: 'drawing', symbol, skill: 'writing', guidance: 'none', difficulty: 0.7,
      instruction: kana ? 'Write the kana.' : 'Write the kanji.',
      prompt: { kind: 'text', text: gloss(card), note: writingNote(card) },
    });
  }

  const listening = skill === 'listening';
  const reading = skill === 'reading';
  if (recall && !listening) return typed(card, skill);

  const options = [card];
  const start = random.integerBelow(pool.length);
  for (let offset = 0; offset < pool.length && options.length < 4; offset++) {
    const candidate = pool[(offset + start) % pool.length];
    if ((listening || reading) && !readings(candidate).length) continue;
    if (gloss(candidate) && options.every(other => distinct(other, candidate, skill))) options.push(candidate);
  }
  if (options.length < 4) return typed(card, skill);

  const labels = options.map((option): AnswerOption => ({
    value: option.symbol, symbol: option.symbol,
    label: listening ? option.symbol : reading ? readings(option)[0] : gloss(option),
    style: listening ? 'character' : reading && !kana ? 'kana' : 'text',
  }));
  const exercise = listening ? (kana ? 'listen-kana' : 'listen-kanji') : kana ? 'kana-romaji' : reading ? 'on-choice' : 'kanji-meaning';
  return step(exercise, {
    kind: 'choice', symbol, skill: listening ? 'listening' : reading && !kana ? card.onReadings.length ? 'onyomi' : 'kunyomi' : 'recognition',
    instruction: listening ? 'Which character did you hear?' : kana ? 'Which sound is this?' : reading ? 'Choose a reading.' : 'What does this kanji mean?',
    prompt: listening ? { kind: 'audio', speech: sound(card) } : { kind: 'text', text: symbol, isJapanese: true },
    ...(listening ? { speech: sound(card) } : {}),
    options: random.shuffle(labels), solution: symbol, layout: 'grid',
  });
}
