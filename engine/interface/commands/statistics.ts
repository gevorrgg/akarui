/** Statistics that answer real questions: how much is known, how well it is remembered, what is hard. */
import { ALL_LEVELS, getLevelFileName, getLevelName } from '../../content/ContentLibrary.ts';
import { listSpellingSymbols } from '../../training/wordSymbols.ts';
import type { KanjiLevelFile } from '../../content/types.ts';
import { formatDuration, getStartOfDayAfter } from '../../core/dates.ts';
import type { Learner } from '../../core/Learner.ts';
import type { WordProgress } from '../../core/learnerData.ts';
import { SKILL_NAMES } from '../../core/skills.ts';
import {
  countLearned, getAnswerTotals, getAverageStrengthBySkill, getDifficultCharacters, getProgressByLevel, getRetentionRate, getReviewForecast, getTotalTime,
} from '../../core/statistics.ts';
import { isWordKnown } from '../../training/learningPlan.ts';
import { getScript } from '../../training/progress.ts';
import { getNextReviewOf } from '../../training/scheduledReviews.ts';
import { examHistory } from './exams.ts';
import { describeActivitySquares, describeStreak, describeChart, describeRangeChart, describeYearSquares, formatWeekday, listActivityYears, type ChartMetric, type ChartRange } from '../activity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import type { EngineRequest } from '../protocol.ts';
import { readChoice, readOptionalNumber, readOptionalText } from '../requests.ts';
import { capitalize, describeCommonTraps, formatPercentage } from '../wording.ts';

const STATISTICS_WEEK_COUNT = 26;
const FORECAST_DAY_COUNT = 7;
const DIFFICULT_CHARACTER_COUNT = 12;
const KANA_SCRIPTS = ['hiragana', 'katakana'] as const;

export function createStatisticsCommands(context: EngineContext): CommandTable {
  return {
    statistics: request => describeStatistics(context, request),
  };
}

/** A chart range change should not read the entire SQLite review log or rescan every word. */
const snapshots = new WeakMap<Learner, {
  revision: number;
  coverage: ReturnType<typeof describeCoverage>;
  retention: number | null;
}>();

function statisticsSnapshot(context: EngineContext, learner: Learner) {
  const revision = learner.getChangeCount();
  const cached = snapshots.get(learner);
  if (cached?.revision === revision) {
    return cached;
  }

  const snapshot = { revision, coverage: describeCoverage(context, learner), retention: getRetentionRate(context.storage.loadReviewsNow()) };
  snapshots.set(learner, snapshot);

  return snapshot;
}

function describeStatistics(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const { now } = context;
  const metric = readChoice<ChartMetric>(request.metric, ['time', 'learned', 'answers'], 'time');
  const range = readChoice<ChartRange>(request.range, ['week', 'month', 'year'], 'week');
  // Optional: the first and last day of the chart ("2026-12-23"), and a calendar year for the squares.
  const chartStart = readDayKey(readOptionalText(request, 'chartStart'));
  const chartEnd = readDayKey(readOptionalText(request, 'chartEnd'));
  const squaresYear = readOptionalNumber(request, 'squaresYear');
  // Optional too: how many weeks of squares, when no year is asked for (a year back is 53).
  const squaresWeeks = Math.min(60, Math.max(1, Math.trunc(readOptionalNumber(request, 'squaresWeeks') ?? STATISTICS_WEEK_COUNT)));
  const { coverage, retention } = statisticsSnapshot(context, learner);
  const { answerCount, accuracy } = getAnswerTotals(learner);

  const difficultCharacters = getDifficultCharacters(learner, DIFFICULT_CHARACTER_COUNT).map(difficult => {
    return { symbol: difficult.symbol, missCount: difficult.missCount, weakestSkill: SKILL_NAMES[difficult.weakestSkill] };
  });

  const skillStrengths = getAverageStrengthBySkill(learner, now).map(({ skill, strength }) => {
    const practice = { recognition: 'characters', meaning: 'characters', onyomi: 'type-reading', kunyomi: 'type-reading',
      vocabulary: 'words', writing: 'handwriting', listening: context.hasAudio ? 'listening' : '' };
    const quickId = (skill === 'onyomi' || skill === 'kunyomi') && learner.settings.study.script !== 'kanji' ? '' : practice[skill];
    return { skill, name: SKILL_NAMES[skill], strength, quickId };
  });

  return {
    coverage,
    examHistory: examHistory(learner.exams),
    streakText: describeStreak(learner.days, now),
    knownWordCount: learner.shownWordTexts.filter(text => isWordKnown(learner.getWordProgress(text)!)).length,
    totals: {
      timeText: formatDuration(getTotalTime(learner)),
      learnedCount: countLearned(learner),
      startedCount: learner.introducedSymbols.length,
      reviewCount: answerCount,
      retention,
      retentionText: formatPercentage(retention),
      accuracy,
      accuracyText: formatPercentage(accuracy),
    },
    activity: squaresYear === undefined
      ? describeActivitySquares(learner.days, now, squaresWeeks)
      : describeYearSquares(learner.days, Math.trunc(squaresYear), now),
    activityYears: listActivityYears(learner.days, now),
    chart: chartStart !== undefined && chartEnd !== undefined
      ? describeRangeChart(learner.days, metric, chartStart, chartEnd, now)
      : describeChart(learner.days, metric, range, now),
    levels: describeLevels(context, learner),
    forecast: describeForecast(context, learner),
    skills: skillStrengths,
    difficultCharacters,
    traps: describeCommonTraps(learner.traps),
  };
}

/** Noon of the local day a "2026-12-23" key names, or undefined for anything else. */
function readDayKey(key: string): number | undefined {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(key);

  if (!match) {
    return undefined;
  }

  const date = new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]), 12);

  return Number.isNaN(date.getTime()) ? undefined : date.getTime();
}

/** Reading every symbol does not imply that a word's meaning or pronunciation is known. */
function describeCoverage(context: EngineContext, learner: Learner) {
  const { library } = context;
  const isLearned = (symbol: string) => learner.getProgress(symbol)?.learnedAt != null;
  const taughtSymbols = new Set([
    ...ALL_LEVELS.flatMap(level => library.getSymbolsOfLevel(level)),
    ...KANA_SCRIPTS.flatMap(script => library.getKana(script).map(({ symbol }) => symbol)),
  ]);
  const spellings = spellingRequirements(context);
  return {
    learnedCharacterCount: [...taughtSymbols].filter(isLearned).length,
    characterCount: taughtSymbols.size,
    readableWordCount: spellings.filter(symbols => symbols.length > 0 && symbols.every(isLearned)).length,
    wordCount: spellings.length,
  };
}

const requirementsByContext = new WeakMap<EngineContext, string[][]>();

/** Only index spellings. Loading study levels here would change the next session's distractor pool. */
function spellingRequirements(context: EngineContext): string[][] {
  const cached = requirementsByContext.get(context);
  if (cached) return cached;

  const spellings = new Set(context.library.indexedSpellings ?? ALL_LEVELS.flatMap(level =>
    context.readContentFile<KanjiLevelFile>(getLevelFileName(level)).words.map(word => word.text)));
  context.library.getAllWords().forEach(word => spellings.add(word.text));
  const requirements = [...spellings].map(text => listSpellingSymbols(context.library, text));
  requirementsByContext.set(context, requirements);
  return requirements;
}

/** Use exactly the same definition as Progress, counting only spellings unlocked during this session. */
export function countNewlyReadable(context: EngineContext, before: Set<string>): number {
  const learner = context.requireLearner();
  const added = new Set(learner.introducedSymbols.filter(symbol => !before.has(symbol) && learner.getProgress(symbol)?.learnedAt != null));
  if (!added.size) return 0;
  return spellingRequirements(context).filter(symbols =>
    symbols.some(symbol => added.has(symbol)) && symbols.every(symbol => before.has(symbol) || added.has(symbol)),
  ).length;
}

/** Progress through each JLPT level, then through each kana script. */
function describeLevels(context: EngineContext, learner: Learner): unknown[] {
  const levelProgress = getProgressByLevel(learner, context.library).map(progress => {
    return { name: getLevelName(progress.level), learnedCount: progress.learnedCount, startedCount: progress.startedCount, totalCount: progress.totalCount };
  });

  const kanaProgress = KANA_SCRIPTS.map(script => {
    const kana = context.library.getKana(script);
    const learnedKana = kana.filter(({ symbol }) => learner.getProgress(symbol)?.learnedAt);

    return { name: capitalize(script), learnedCount: learnedKana.length, startedCount: 0, totalCount: kana.length };
  });

  return [...levelProgress, ...kanaProgress, ...describeWordProgress(context, learner)];
}

/** How many words were recalled on different days, of those met so far, and of all everyday words. */
function describeWordProgress({ library }: EngineContext, learner: Learner): unknown[] {
  const isEveryday = ({ text }: WordProgress) => library.isEverydayWord(text);
  const shownWords = learner.shownWordTexts.map(text => learner.getWordProgress(text)!);
  const everydayWords = shownWords.filter(isEveryday);
  const otherWords = shownWords.filter(word => !isEveryday(word));

  return [
    { name: 'Everyday words', learnedCount: everydayWords.filter(isWordKnown).length, startedCount: everydayWords.length, totalCount: library.everydayWords.length },
    { name: 'Words with kanji', learnedCount: otherWords.filter(isWordKnown).length, startedCount: otherWords.length, totalCount: otherWords.length },
  ];
}

/** How many reviews fall due on each of the next days. */
function describeForecast({ library, hasAudio, now }: EngineContext, learner: Learner): unknown[] {
  const counts = getReviewForecast(learner, now, FORECAST_DAY_COUNT, symbol => {
    return getNextReviewOf(learner, library, symbol, getScript(symbol, library), hasAudio);
  });

  return counts.map((count, index) => {
    const date = new Date(getStartOfDayAfter(now, index));
    const label = index === 0 ? 'Today' : formatWeekday(date);

    return { label, count };
  });
}
