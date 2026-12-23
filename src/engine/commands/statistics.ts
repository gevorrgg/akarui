/** Statistics that answer real questions: how much is known, how well it is remembered, what is hard. */
import { getLevelName } from '../../content/ContentLibrary.ts';
import { DAY, formatDuration } from '../../core/dates.ts';
import type { Learner } from '../../core/Learner.ts';
import { getNextReviewTime } from '../../core/memory.ts';
import { SKILL_NAMES } from '../../core/skills.ts';
import {
  countLearned, getAccuracy, getAverageStrengthBySkill, getDifficultCharacters, getProgressByLevel, getRetentionRate, getReviewForecast, getTotalTime,
} from '../../core/statistics.ts';
import { describeActivitySquares, describeChart, formatWeekday, type ChartMetric, type ChartRange } from '../activity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import type { EngineRequest } from '../protocol.ts';
import { readChoice } from '../requests.ts';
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
    activity: describeActivitySquares(learner.days, now, STATISTICS_WEEK_COUNT),
    chart: describeChart(learner.days, metric, range, now),
    levels: describeLevels(context, learner),
    forecast: describeForecast(learner, now),
    skills: skillStrengths,
    difficultCharacters,
    traps: describeCommonTraps(learner.traps),
  };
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

  return [...levelProgress, ...kanaProgress];
}

/** How many reviews fall due on each of the next days. */
function describeForecast(learner: Learner, now: number): unknown[] {
  function getNextReview(symbol: string): number | null {
    const memories = Object.values(learner.getProgress(symbol)?.memories ?? {});
    const reviewTimes = memories.map(memory => getNextReviewTime(memory, learner.reviewPolicy));

    if (reviewTimes.length === 0) {
      return null;
    }

    return Math.min(...reviewTimes);
  }

  const counts = getReviewForecast(learner, now, FORECAST_DAY_COUNT, getNextReview);

  return counts.map((count, index) => {
    const date = new Date(now + index * DAY);
    const label = index === 0 ? 'Today' : formatWeekday(date);

    return { label, count };
  });
}
