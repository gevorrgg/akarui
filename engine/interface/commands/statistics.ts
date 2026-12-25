/** Statistics that answer real questions: how much is known, how well it is remembered, what is hard. */
import { ALL_LEVELS, getLevelFileName, getLevelName } from '../../content/ContentLibrary.ts';
import type { KanjiLevelFile, Word } from '../../content/types.ts';
import { DAY, formatDuration } from '../../core/dates.ts';
import type { Learner } from '../../core/Learner.ts';
import { isWordLearned } from '../../core/LearnedWords.ts';
import type { WordProgress } from '../../core/learnerData.ts';
import { SKILL_NAMES } from '../../core/skills.ts';
import {
  countLearned, getAccuracy, getAverageStrengthBySkill, getDifficultCharacters, getProgressByLevel, getRetentionRate, getReviewForecast, getTotalTime,
} from '../../core/statistics.ts';
import { getScript } from '../../training/progress.ts';
import { getNextReviewOf } from '../../training/scheduledReviews.ts';
import { describeActivitySquares, describeChart, describeRangeChart, describeYearSquares, formatWeekday, listActivityYears, type ChartMetric, type ChartRange } from '../activity.ts';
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
  const reviews = context.storage.loadReviewsNow();
  const retention = getRetentionRate(reviews);
  const accuracy = getAccuracy(learner);

  const difficultCharacters = getDifficultCharacters(learner, DIFFICULT_CHARACTER_COUNT).map(difficult => {
    return { symbol: difficult.symbol, missCount: difficult.missCount, weakestSkill: SKILL_NAMES[difficult.weakestSkill] };
  });

  const skillStrengths = getAverageStrengthBySkill(learner, now).map(({ skill, strength }) => {
    return { skill, name: SKILL_NAMES[skill], strength };
  });

  return {
    coverage: describeCoverage(context, learner),
    totals: {
      timeText: formatDuration(getTotalTime(learner)),
      learnedCount: countLearned(learner),
      startedCount: learner.introducedSymbols.length,
      reviewCount: reviews.length,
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

/**
 * How much of the library is learned: the characters (every JLPT level and both kana scripts), and
 * the words that can be read because every character in them is learned. Words have no learning of
 * their own; they follow from their characters.
 */
/**
 * How much of the whole library is learned. It reads the level files without loading them for
 * study: a loaded level changes what exercises draw on (look-alikes, peers), and opening Progress
 * must not change the next session.
 */
function describeCoverage(context: EngineContext, learner: Learner): unknown {
  const { library } = context;
  const isLearned = (symbol: string) => Boolean(learner.getProgress(symbol)?.learnedAt);

  const symbols = [
    ...ALL_LEVELS.flatMap(level => library.getSymbolsOfLevel(level)),
    ...KANA_SCRIPTS.flatMap(script => library.getKana(script).map(({ symbol }) => symbol)),
  ];
  const taughtSymbols = new Set(symbols);
  const learnedCharacterCount = [...taughtSymbols].filter(isLearned).length;

  // Only the characters the library teaches count; marks such as ー or 々 are read with the rest.
  const words = listEveryWord(context);
  const readableWordCount = words.filter(word => {
    const taught = [...word.text].filter(character => taughtSymbols.has(character));
    return taught.length > 0 && taught.every(isLearned);
  }).length;

  return {
    learnedCharacterCount,
    characterCount: taughtSymbols.size,
    readableWordCount,
    wordCount: words.length,
  };
}

const everyWordByContext = new WeakMap<EngineContext, Word[]>();

/** Every word of every level, and of the kana, each once; read once and kept. */
function listEveryWord(context: EngineContext): Word[] {
  const kept = everyWordByContext.get(context);

  if (kept) {
    return kept;
  }

  const wordsByText = new Map<string, Word>();

  for (const level of ALL_LEVELS) {
    for (const word of context.readContentFile<KanjiLevelFile>(getLevelFileName(level)).words) {
      wordsByText.set(word.text, word);
    }
  }

  for (const word of context.library.getAllWords()) {
    if (!wordsByText.has(word.text)) {
      wordsByText.set(word.text, word);
    }
  }

  const words = [...wordsByText.values()];
  everyWordByContext.set(context, words);
  return words;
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

/** How many words had the right answers it takes to learn one, of those met so far, and of all everyday words. */
function describeWordProgress({ library }: EngineContext, learner: Learner): unknown[] {
  const isEveryday = ({ text }: WordProgress) => library.isEverydayWord(text);
  const shownWords = learner.shownWordTexts.map(text => learner.getWordProgress(text)!);
  const everydayWords = shownWords.filter(isEveryday);
  const otherWords = shownWords.filter(word => !isEveryday(word));

  return [
    { name: 'Everyday words', learnedCount: everydayWords.filter(isWordLearned).length, startedCount: everydayWords.length, totalCount: library.everydayWords.length },
    { name: 'Words with kanji', learnedCount: otherWords.filter(isWordLearned).length, startedCount: otherWords.length, totalCount: otherWords.length },
  ];
}

/** How many reviews fall due on each of the next days. */
function describeForecast({ library, hasAudio, now }: EngineContext, learner: Learner): unknown[] {
  const counts = getReviewForecast(learner, now, FORECAST_DAY_COUNT, symbol => {
    return getNextReviewOf(learner, symbol, getScript(symbol, library), hasAudio);
  });

  return counts.map((count, index) => {
    const date = new Date(now + index * DAY);
    const label = index === 0 ? 'Today' : formatWeekday(date);

    return { label, count };
  });
}
