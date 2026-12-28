/** Lets one simulated person study with one engine for some days, and measures what comes of it. */
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import type { Script } from '../../engine/content/types.ts';
import type { RandomSource } from '../../engine/core/random.ts';
import { DAY, HumanMemory, type PersonAbility } from './HumanMemory.ts';

/** The parts of the engine the simulation uses. Loaded by path, so that an older version can be compared. */
export interface EngineModules {
  library: any;
  Learner: any;
  createGeneralData: any;
  createProfile: any;
  RandomSource: new (seed: number) => RandomSource;
  Session: any;
  evaluation: any;
  getTodaysWork: any;
  /** Absent in versions that rated answers in the session itself. */
  suggestRating?: any;
}

export interface DailyRecord {
  answerCount: number;
  correctCount: number;
  overdueCount: number;
  minutes: number;
  reading: number;
  writing: number;
  recognition: number;
  tracing: number;
  reviews: number;
  correctReviews: number;
}

export interface StudyResult {
  days: DailyRecord[];
  introducedCount: number;
  studiedWordCount: number;
  knownCharacterCount: number;
  writableCharacterCount: number;
  knownWordCount: number;
  /** Known words of two or more kanji and nothing else, such as 火山. */
  knownCompoundCount: number;
  /** Questions whose answer the person had never seen. */
  unseenCount: number;
}

const START = new Date(2026, 0, 5, 18).getTime();
const MINUTE = 60_000;
const MINUTES_PER_DAY = 25;
const SECONDS_FOR_CARD = 8;
const SECONDS_TO_CHOOSE = 5;
const SECONDS_TO_TYPE = 9;
const SECONDS_TO_DRAW = 14;
const LEVELS = [5, 4, 3];

export async function loadEngine(root: string): Promise<EngineModules> {
  const load = (path: string) => import(pathToFileURL(`${root}/engine/${path}`).href);
  const [content, learner, learnerData, profiles, random, session, evaluation, progress] = await Promise.all([
    load('content/ContentLibrary.ts'), load('core/Learner.ts'), load('core/learnerData.ts'), load('core/profiles.ts'), load('core/random.ts'),
    load('training/Session.ts'), load('questions/evaluateAnswer.ts'), load('training/progress.ts'),
  ]);
  const reviews = await load('training/answerReviews.ts').catch(() => ({}));
  const library = new content.ContentLibrary(async (fileName: string) => JSON.parse(readFileSync(`${root}/public/content/${fileName}`, 'utf8')));
  await library.loadBasics();
  await library.loadLevels(LEVELS);

  return {
    library, evaluation, Learner: learner.Learner, createGeneralData: learnerData.createGeneralData, createProfile: profiles.createProfile,
    RandomSource: random.RandomSource, Session: session.Session, getTodaysWork: progress.getTodaysWork, suggestRating: reviews.suggestRating,
  };
}

export function createLearner(engine: EngineModules, settings: object): any {
  const ignore = () => {};
  const storage = { saveCharacter: ignore, deleteCharacter: ignore, saveWord: ignore, deleteWord: ignore, saveGeneralData: ignore, addReviews: ignore };
  const learner = new engine.Learner(storage, { characters: new Map(), words: new Map(), general: engine.createGeneralData() });
  learner.changeSettings('study', settings);

  return learner;
}

/** What has to be remembered to answer. The same for every engine. */
function listTopics(question: any): string[] {
  const { symbol, skill, wordText, kind } = question;

  if (kind === 'word-drawing') {
    return question.parts.filter((part: any) => part.isDrawn).map((part: any) => `writing ${part.text}`);
  }

  if (skill === 'writing') {
    return [`writing ${symbol}`];
  }

  if (wordText) {
    return [`word ${wordText}`];
  }

  return skill === 'onyomi' || skill === 'kunyomi' ? [`reading ${symbol} ${skill}`] : [`meaning ${symbol}`];
}

/** The card shows one on'yomi and one kun'yomi too. */
export function listTopicsOnCard(symbol: string): string[] {
  return [`meaning ${symbol}`, `writing ${symbol}`, `reading ${symbol} onyomi`, `reading ${symbol} kunyomi`];
}

function getGuessChance({ kind, options, guidance }: any): number {
  if (kind === 'drawing' && guidance === 'trace') {
    return 0.95;
  }

  return kind === 'choice' ? 1 / options.length : 0;
}

export function getSeconds(question: any, answerMode: string): number {
  if (question.kind === 'pairing') {
    // Matching takes two taps per pair. The whole board is still one question.
    return 3 * question.pairs.length;
  }

  if (question.kind === 'word-drawing') {
    return SECONDS_TO_DRAW * question.parts.filter((part: any) => part.isDrawn).length;
  }

  if (question.kind === 'drawing') {
    return SECONDS_TO_DRAW;
  }

  return answerMode === 'recall' ? SECONDS_TO_TYPE : SECONDS_TO_CHOOSE;
}

/** A mismatched pair is a miss for that symbol only, not for the whole row. */
export function answerQuestion(engine: EngineModules, memory: HumanMemory, question: any, isRecall: boolean, now: number) {
  if (question.kind === 'pairing') {
    const mistakenIds: string[] = [];
    let isUnseen = false;

    for (const { id, symbol } of question.pairs) {
      const topic = question.wordSkill ? `word ${id}` : `meaning ${symbol}`;
      isUnseen ||= memory.getRecallChance(topic, now) === 0;
      if (!memory.answer([topic], 0, false, now)) {
        mistakenIds.push(id);
      }
    }

    const evaluation = engine.evaluation.evaluateAnswer(question, { mistakenIds });

    return { evaluation, isRight: engine.evaluation.isPassed(evaluation), isUnseen };
  }

  const topics = listTopics(question);
  const isUnseen = topics.some(topic => memory.getRecallChance(topic, now) === 0);
  const isRight = memory.answer(topics, getGuessChance(question), isRecall, now);
  const evaluation = isRight
    ? engine.evaluation.evaluateAnswer(question, engine.evaluation.getPerfectAnswer(question))
    : engine.evaluation.evaluateGivingUp();

  return { evaluation, isRight, isUnseen };
}

export function studyDays(engine: EngineModules, ability: PersonAbility, seed: number, dayCount: number, newPerDay: number, script: Script = 'kanji'): StudyResult {
  const { library } = engine;
  const random = new engine.RandomSource(seed);
  const memory = new HumanMemory(ability, new engine.RandomSource(seed + 1000));
  const learner = createLearner(engine, { levels: LEVELS, newPerDay, script, kanaGroups: ['basic', 'voiced', 'combined'] });
  const profile = engine.createProfile({ adaptsToWeakSkills: true });
  const days: DailyRecord[] = [];
  // Count a review once per graded question, not once for every FSRS row it creates.
  const seenOnEarlierDays = new Set<string>();
  let unseenCount = 0;
  let now = START;
  const getWork = () => engine.getTodaysWork(library, learner, now, true);

  for (let day = 0; day < dayCount; day++) {
    now = START + day * DAY;
    const endOfStudy = now + MINUTES_PER_DAY * MINUTE;
    const record: DailyRecord = {
      answerCount: 0, correctCount: 0, overdueCount: 0, minutes: 0,
      reading: 0, writing: 0, recognition: 0, tracing: 0, reviews: 0, correctReviews: 0,
    };
    const askedToday = new Set<string>();
    let hasWork = true;

    // Session after session until the time is up, or until neither a review nor anything new is left.
    while (now < endOfStudy && hasWork) {
      const session = new engine.Session({ library, learner, profile, random, hasAudio: true, getNow: () => now });
      let step = session.getNextStep();

      // A card that is already on the screen is still read when the time is up.
      while (step.kind !== 'end' && (now < endOfStudy || step.kind !== 'question')) {
        if (step.kind !== 'question') {
          now += SECONDS_FOR_CARD * 1000;
          const seen = step.word ? [`word ${step.word.text}`] : listTopicsOnCard(step.character.symbol);
          seen.forEach(topic => memory.see(topic, now));
        } else {
          const { question, exercise } = step;
          const milliseconds = getSeconds(question, exercise.answerMode) * 1000;
          now += milliseconds;
          const { evaluation, isRight, isUnseen } = answerQuestion(engine, memory, question, exercise.answerMode === 'recall', now);
          unseenCount += isUnseen ? 1 : 0;
          const rating = engine.suggestRating?.(learner, exercise, evaluation, milliseconds) ?? session.suggestRating(step, evaluation, milliseconds);
          session.recordAnswer(step, evaluation, rating, milliseconds);
          record.answerCount += 1;
          record.correctCount += isRight ? 1 : 0;
          if (question.kind === 'drawing' || question.kind === 'word-drawing') {
            record.writing++;
            if (question.guidance === 'trace') {
              record.tracing++;
            }
          } else if (question.skill === 'onyomi' || question.skill === 'kunyomi' || exercise.testsWordReading || exercise.id === 'type-romaji') {
            record.reading++;
          } else {
            record.recognition++;
          }

          if (!step.introductionCheck) {
            const target = question.wordText === undefined ? `character ${question.symbol}` : `word ${question.wordText}`;
            const topic = `${target} ${question.skill}`;
            if (!step.isRetry && seenOnEarlierDays.has(topic) && !askedToday.has(topic)) {
              record.reviews++;
              record.correctReviews += isRight ? 1 : 0;
            }
            askedToday.add(topic);
          }
        }

        step = session.getNextStep();
      }

      const work = getWork();
      hasWork = session.results.length > 0 && (work.dueSymbols.length > 0 || work.dueEverydayWords?.length > 0 || work.newSymbols.length > 0);
    }

    record.minutes = (now - (START + day * DAY)) / MINUTE;
    askedToday.forEach(topic => seenOnEarlierDays.add(topic));
    const remainingWork = getWork();
    record.overdueCount = remainingWork.dueSymbols.length + (remainingWork.dueEverydayWords?.length ?? 0);
    days.push(record);
  }

  // Measured a day after the last session, when only what lasted is left.
  const end = START + dayCount * DAY;

  return {
    days, unseenCount,
    introducedCount: learner.introducedSymbols.length,
    studiedWordCount: learner.shownWordTexts.length,
    knownCharacterCount: memory.countKnown('meaning', end),
    writableCharacterCount: memory.countKnown('writing', end),
    knownWordCount: memory.countKnown('word', end),
    knownCompoundCount: memory.listKnown('word', end).filter(topic => /^word [\u4e00-\u9fff]{2,}$/.test(topic)).length,
  };
}
