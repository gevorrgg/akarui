/**
 * Study activity over time, ready to draw: squares per day and bars per day or month.
 * Dates are written out here rather than with Intl, which not every JavaScript engine has.
 */
import { DAY, formatDuration, getDaysBefore, listRecentDays, MINUTE, toDayKey } from '../core/dates.ts';
import { createDay, type DayActivity } from '../core/learnerData.ts';
import { sum } from '../core/numbers.ts';

const WEEKDAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const MONTH_NAMES = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const ANSWERS_BY_SHADE = [1, 15, 40, 80];

function shorten(name: string): string {
  return name.slice(0, 3);
}

/** "Wed 23 Dec" */
export function formatShortDate(date: Date): string {
  const weekday = shorten(WEEKDAY_NAMES[date.getDay()]);
  const month = shorten(MONTH_NAMES[date.getMonth()]);

  return `${weekday} ${date.getDate()} ${month}`;
}

/** "Wednesday 23 December" */
export function formatLongDate(date: Date): string {
  return `${WEEKDAY_NAMES[date.getDay()]} ${date.getDate()} ${MONTH_NAMES[date.getMonth()]}`;
}

export function formatWeekday(date: Date): string {
  return WEEKDAY_NAMES[date.getDay()];
}

// Squares, one per day

export interface DaySquare {
  key: string;
  /** 0 means no study, 4 means a lot. */
  shade: number;
  answerCount: number;
  description: string;
}

export interface ActivitySquares {
  /** Monday first in each week, oldest week first. The last week ends today. */
  weeks: DaySquare[][];
  /** A short month name above the first week of each month, otherwise empty. */
  monthLabels: string[];
  streakDays: number;
  streakText: string;
}

function getShade(answerCount: number): number {
  const reachedThresholds = ANSWERS_BY_SHADE.filter(threshold => answerCount >= threshold);

  return reachedThresholds.length;
}

/** Monday is 0. */
function getWeekday(date: Date): number {
  return (date.getDay() + 6) % 7;
}

function describeDay(date: Date, activity: DayActivity): string {
  const dateText = formatShortDate(date);

  if (activity.answerCount === 0) {
    return `${dateText}: no study`;
  }

  const timeText = formatDuration(activity.activeMilliseconds);

  return `${dateText}: ${activity.answerCount} answers, ${timeText}, ${activity.learnedCount} learned`;
}

export function countStreak(days: Record<string, DayActivity>, now: number): number {
  const hasStudied = (timestamp: number) => (days[toDayKey(timestamp)]?.answerCount ?? 0) > 0;
  let day = hasStudied(now) ? now : now - DAY;
  let streak = 0;

  while (hasStudied(day)) {
    streak += 1;
    day = getDaysBefore(day, 1).getTime();
  }

  return streak;
}

export function describeActivitySquares(days: Record<string, DayActivity>, now: number, weekCount: number): ActivitySquares {
  const daysSinceMonday = getWeekday(new Date(now));
  const dayCount = (weekCount - 1) * 7 + daysSinceMonday + 1;
  const dates = listRecentDays(now, dayCount);

  const squares = dates.map((date): DaySquare => {
    const key = toDayKey(date.getTime());
    const activity = days[key] ?? createDay();

    return { key, shade: getShade(activity.answerCount), answerCount: activity.answerCount, description: describeDay(date, activity) };
  });

  const weeks: DaySquare[][] = [];
  const monthLabels: string[] = [];

  for (let week = 0; week < weekCount; week++) {
    const firstIndex = week * 7;
    weeks.push(squares.slice(firstIndex, firstIndex + 7));

    const firstDate = dates[firstIndex];
    const previousFirstDate = dates[firstIndex - 7];
    const isNewMonth = previousFirstDate !== undefined && previousFirstDate.getMonth() !== firstDate.getMonth();
    monthLabels.push(isNewMonth ? shorten(MONTH_NAMES[firstDate.getMonth()]) : '');
  }

  const streakDays = countStreak(days, now);
  const streakText = streakDays === 1 ? '1 day in a row' : `${streakDays} days in a row`;

  return { weeks, monthLabels, streakDays, streakText };
}

// Bars over time

export type ChartMetric = 'time' | 'learned' | 'answers';
export type ChartRange = 'week' | 'month' | 'year';

export interface ChartBar {
  key: string;
  title: string;
  /** Empty where the axis would get crowded. */
  axisLabel: string;
  value: number;
  valueText: string;
}

export interface Chart {
  metric: ChartMetric;
  range: ChartRange;
  bars: ChartBar[];
  /** The top of the scale, rounded up to a readable number. */
  scaleTop: number;
  scaleTopText: string;
  totalText: string;
  caption: string;
}

interface MetricDescription {
  getValue: (day: DayActivity) => number;
  format: (value: number) => string;
  formatOnAxis: (value: number) => string;
  scaleSteps: number[];
}

const METRICS: Record<ChartMetric, MetricDescription> = {
  time: {
    getValue: day => day.activeMilliseconds / MINUTE,
    format: minutes => formatDuration(minutes * MINUTE),
    formatOnAxis: minutes => minutes < 60 ? `${minutes} m` : `${minutes / 60} h`,
    scaleSteps: [10, 20, 30, 60, 90, 120, 180, 240, 480, 600, 1200, 2400, 4800],
  },
  learned: {
    getValue: day => day.learnedCount,
    format: count => `${count} learned`,
    formatOnAxis: String,
    scaleSteps: [5, 10, 20, 30, 50, 100, 200, 300, 500, 1000],
  },
  answers: {
    getValue: day => day.answerCount,
    format: count => `${count} answers`,
    formatOnAxis: String,
    scaleSteps: [20, 50, 100, 200, 300, 500, 1000, 2000, 5000, 10000],
  },
};

const RANGE_CAPTIONS: Record<ChartRange, string> = { week: 'Last 7 days', month: 'Last 30 days', year: 'Last 12 months' };

function listDailyBars(days: Record<string, DayActivity>, metric: MetricDescription, now: number, dayCount: number): ChartBar[] {
  const isWeek = dayCount === 7;

  return listRecentDays(now, dayCount).map((date, index): ChartBar => {
    const key = toDayKey(date.getTime());
    const daysFromEnd = dayCount - 1 - index;
    const isLabelled = isWeek || daysFromEnd % 7 === 0;
    const label = isWeek ? shorten(WEEKDAY_NAMES[date.getDay()]) : `${date.getDate()} ${shorten(MONTH_NAMES[date.getMonth()])}`;
    const value = metric.getValue(days[key] ?? createDay());

    return { key, title: formatLongDate(date), axisLabel: isLabelled ? label : '', value, valueText: metric.format(value) };
  });
}

function listMonthlyBars(days: Record<string, DayActivity>, metric: MetricDescription, now: number): ChartBar[] {
  const today = new Date(now);
  const bars: ChartBar[] = [];

  for (let index = 0; index < 12; index++) {
    const month = new Date(today.getFullYear(), today.getMonth() - 11 + index, 1, 12);
    const monthKey = toDayKey(month.getTime()).slice(0, 7);
    const daysOfMonth = Object.entries(days).filter(([key]) => key.startsWith(monthKey));
    const value = sum(daysOfMonth.map(([, day]) => metric.getValue(day)));
    const monthName = MONTH_NAMES[month.getMonth()];

    bars.push({
      key: monthKey,
      title: `${monthName} ${month.getFullYear()}`,
      axisLabel: shorten(monthName),
      value,
      valueText: metric.format(value),
    });
  }

  return bars;
}

export function describeChart(days: Record<string, DayActivity>, metricName: ChartMetric, range: ChartRange, now: number): Chart {
  const metric = METRICS[metricName];
  const bars = range === 'year'
    ? listMonthlyBars(days, metric, now)
    : listDailyBars(days, metric, now, range === 'week' ? 7 : 30);

  const total = sum(bars.map(bar => bar.value));
  const highestValue = Math.max(...bars.map(bar => bar.value));
  const readableTop = metric.scaleSteps.find(step => step >= highestValue) ?? highestValue;
  const scaleTop = Math.max(1, readableTop);

  return {
    metric: metricName,
    range,
    bars,
    scaleTop,
    scaleTopText: metric.formatOnAxis(scaleTop),
    totalText: metric.format(total),
    caption: RANGE_CAPTIONS[range],
  };
}
