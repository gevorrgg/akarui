/** Cards owns the scope. A client never has to reproduce a filter or enumerate exam questions. */
import { getLevelName } from '../../content/ContentLibrary.ts';
import type { Character } from '../../content/types.ts';
import { toDayKey } from '../../core/dates.ts';
import { EXAM_MODES, MAX_EXAM_LENGTH, type ExamEntry } from '../../core/exams.ts';
import { RandomSource } from '../../core/random.ts';
import { hasUniqueSound } from '../../exercises/kana.ts';
import { choosePairLabels } from '../../training/introductionQuestions.ts';
import { Exam, type ExamPlan } from '../../training/Exam.ts';
import { gloss, readings, type ExamSkill } from '../../training/examQuestions.ts';
import type { EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { capitalize } from '../wording.ts';
import { wordScope } from './wordBrowser.ts';
import { asPracticeWord, type PracticeWord } from '../../training/practiceWords.ts';
import { wordExamModes } from '../../training/wordExam.ts';
import { browse } from './characters.ts';

/** Exam setup and launch are separate requests. Recheck actual membership every time
 * (even if the filter label is unchanged) but classify the same 11k words only once.
 * The one-entry cache contains no answers, profile, progress or random source.
 */
const lastWordBank = new WeakMap<EngineContext, {
  texts: string[];
  cards: PracticeWord[];
  eligible: ReturnType<typeof wordExamModes>;
  hasAudio: boolean;
}>();

function examScope(context: EngineContext, request: EngineRequest): Omit<ExamPlan, 'mode' | 'questionCount'> {
  if (request.script === 'words') {
    const { texts, examKey, search, filter, savedOnly } = wordScope(context, request);
    const learner = context.requireLearner();
    const { library, hasAudio } = context;
    const category = ['Words', savedOnly ? 'Saved' : '', filter === 'all' ? '' : capitalize(filter), search].filter(Boolean).join(' · ');
    const wordOptions = { library, learner, profile: learner.activeProfile, hasAudio, random: new RandomSource(0) };
    let bank = lastWordBank.get(context);
    if (!bank || bank.hasAudio !== hasAudio || bank.texts.length !== texts.length
        || bank.texts.some((text, index) => texts[index] !== text)) {
      context.ensureSymbolsLoaded(new Set(texts.join('')));
      const cards = texts.flatMap(text => asPracticeWord(library, learner, library.getWord(text), true) ?? []);
      bank = { texts, cards, eligible: wordExamModes(wordOptions, cards), hasAudio };
      lastWordBank.set(context, bank);
    }
    return { key: examKey, category, cards: bank.cards, eligible: bank.eligible, wordOptions };
  }
  const page = browse(context, request);
  const { script, filter, level, search } = page;
  const cards = page.tiles.flatMap(({ symbol }) => {
    const card = context.findCharacter(symbol);
    return card.script === script && (script !== 'kanji' || card.level === level) && gloss(card) ? [card] : [];
  });
  const name = script === 'kanji' ? 'Kanji · ' + (level === 0 ? 'Advanced' : getLevelName(level)) : capitalize(script);
  const suffix = filter === 'all' ? '' : ' · ' + page.filters.find(choice => choice.value === filter)!.label;
  const category = name + (page.savedOnly ? ' · Saved' : '') + suffix + (search ? ' · ' + search : '');
  const eligible = new Map<ExamSkill, Set<Character>>();
  const add = (mode: ExamSkill, candidates: Character[]) => {
    if (candidates.length) eligible.set(mode, new Set(candidates));
  };
  add('recognition', cards);
  add('reading', cards.filter(card => readings(card).length));
  const drawable = cards.filter(card => context.library.getStrokes(card.symbol).length);
  if (script === 'kanji') {
    // Some variants, e.g. 祐 and 佑, have the same meaning and both displayed readings.
    // They remain available for the other skills, but a blank pad cannot tell them apart.
    const byPrompt = new Map<string, Character | null>();
    for (const card of drawable) {
      const key = JSON.stringify([gloss(card), ...readings(card).slice(0, 2)]);
      byPrompt.set(key, byPrompt.has(key) ? null : card);
    }
    add('writing', [...byPrompt.values()].filter(card => card !== null));
  } else {
    add('writing', drawable);
  }
  if (context.hasAudio) {
    add('listening', cards.filter(card => readings(card).length && (card.script === 'kanji' || hasUniqueSound(card))));
  }
  if (cards.some(card => choosePairLabels([cards[0], card]).size === 2)) add('matching', cards);
  return { category, cards, eligible, key: page.examKey };
}

export function examOptions(context: EngineContext, request: EngineRequest) {
  const { category, cards, eligible } = examScope(context, request);
  const preferences = context.requireLearner().examPreferences;
  const modes = EXAM_MODES.flatMap(value => {
    const count = value === 'mixed' ? cards.length : eligible.get(value)?.size ?? 0;
    return count ? [{ value, label: capitalize(value), count }] : [];
  });

  return { category, count: cards.length, modes, questionCount: preferences.questionCount,
    mode: modes.find(choice => choice.value === preferences.mode)?.value ?? 'mixed' };
}

function readPlan(context: EngineContext, request: EngineRequest): ExamPlan {
  const scope = examScope(context, request);
  const mode = EXAM_MODES.find(value => value === (request.mode ?? 'mixed'));
  const questionCount = request.questionCount ?? 20;
  if (!mode || typeof questionCount !== 'number' || !Number.isSafeInteger(questionCount)
    || questionCount < 0 || questionCount > MAX_EXAM_LENGTH) {
    throw new EngineFailure('invalid-request', 'Choose an exam mode and 1 to 10,000 questions or All.');
  }
  const cards = mode === 'mixed' ? scope.cards : [...scope.eligible.get(mode) ?? []];
  if (!cards.length) throw new EngineFailure('invalid-request', 'No cards match this exam.');
  return { ...scope, mode, cards, questionCount };
}

export function startExam(context: EngineContext, request: EngineRequest, seed?: number) {
  if (request.retake !== true && (!request.exam || typeof request.exam !== 'object' || Array.isArray(request.exam))) {
    throw new EngineFailure('invalid-request', 'Choose an exam category.');
  }
  const plan = request.retake === true ? context.lastExam?.plan : readPlan(context, request.exam as EngineRequest);
  if (!plan) throw new EngineFailure('invalid-request', 'There is no exam to retake.');
  const exam = new Exam(plan, new RandomSource(seed));
  context.requireLearner().saveExamPreferences({ mode: plan.mode, questionCount: plan.questionCount });
  return exam;
}

function percent(right: number, count: number): number {
  return Math.round(100 * right / count);
}

/** Compare like with like, and compute the trend after sync rather than freezing a stale delta. */
export function examHistory(entries: ExamEntry[]) {
  const previous = new Map<string, number>();
  return [...entries].reverse().map(entry => {
    const { key, mode, rightCount, questionCount, finishedAt, category } = entry;
    // Legacy records store only the actual length. Never guess which of them meant All.
    const comparable = JSON.stringify([key, mode, entry.coversAll ? 'all' : questionCount]);
    const priorScore = previous.get(comparable);
    const score = percent(rightCount, questionCount);
    previous.set(comparable, score);
    const difference = score - (priorScore ?? score);
    const changeText = priorScore === undefined ? '' : (difference > 0 ? '+' : '') + difference + ' pp';
    return { date: toDayKey(finishedAt), category, mode: capitalize(mode), questionCount, rightCount, scoreText: score + '%', changeText };
  }).reverse();
}

export function finishExam(context: EngineContext, exam: Exam, startedAt: number) {
  const entry = exam.completedAt(context.now);
  const learner = context.requireLearner();
  learner.finishExam(entry, exam.confusions);
  context.lastExam = { plan: exam.plan, missed: entry.missedSymbols, missedWords: entry.missedWords };
  const result = examHistory(learner.exams)[0];
  const skills = [...exam.totals].map(([skill, { right, count }]) => ({
    name: capitalize(skill), scoreText: percent(right, count) + '%',
  }));
  return {
    title: 'Exam Complete', isEmpty: false, text: entry.category,
    newSymbols: [], newWords: [], missedSymbols: entry.missedSymbols, missedWords: entry.missedWords ?? [], categories: [],
    accuracyText: result.scoreText, durationText: elapsedTime(context.now - startedAt), readableWordCount: 0, isQuick: false,
    exam: { ...result, skills, mistakes: exam.mistakes },
  };
}

export function elapsedTime(milliseconds: number): string {
  const seconds = Math.max(0, Math.round(milliseconds / 1000));
  return (seconds >= 60 ? Math.floor(seconds / 60) + ' min ' : '') + seconds % 60 + ' s';
}
