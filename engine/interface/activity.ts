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
  /** A day of the first or last week that belongs to the year before or after: drawn as a gap. */
  isOutside?: boolean;
}

export interface ActivitySquares {
  /** Monday first in each week, oldest week first. The last week ends today. */
  weeks: DaySquare[][];
  /** A short month name above the first week of each month, otherwise empty. */
  monthLabels: string[];
  streakDays: number;
  streakText: string;
}

/** Calendar keys preserve the day on which practice happened, even after travel or a DST change. */
export function describeStreak(days: Record<string, DayActivity>, now: number): string {
  const active = Object.keys(days).filter(key => days[key].answerCount > 0).sort();
  let best = 0;
  let run = 0;
  let previous = -Infinity;
  for (const key of active) {
    const ordinal = Date.parse(key + 'T00:00:00Z') / DAY;
    run = ordinal === previous + 1 ? run + 1 : 1;
    previous = ordinal;
    best = Math.max(run, best);
  }

  return [countStreak(days, now) + ' in a row', 'Best: ' + best, active.length + (active.length === 1 ? ' active day' : ' active days')].join(' · ');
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
  let day = hasStudied(now) ? now : getDaysBefore(now, 1).getTime();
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

  return { weeks, monthLabels, ...describeCurrentStreak(days, now) };
}

function describeCurrentStreak(days: Record<string, DayActivity>, now: number): { streakDays: number; streakText: string } {
  const streakDays = countStreak(days, now);
  const streakText = streakDays === 1 ? '1 day in a row' : `${streakDays} days in a row`;

  return { streakDays, streakText };
}

/** Noon of a calendar day, which no change of clocks moves to another day. */
function atNoon(year: number, month: number, day: number): Date {
  return new Date(year, month, day, 12);
}

/**
 * One calendar year as squares, Monday first in each week: from the week of 1 January to the week
 * of 31 December, or to this week for the year that is still going. Days of those weeks that fall
 * in the year before or after are marked outside.
 */
export function describeYearSquares(days: Record<string, DayActivity>, year: number, now: number): ActivitySquares {
  const today = atNoon(new Date(now).getFullYear(), new Date(now).getMonth(), new Date(now).getDate());
  const firstDay = atNoon(year, 0, 1);
  const lastDay = year >= today.getFullYear() ? today : atNoon(year, 11, 31);
  const start = atNoon(year, 0, 1 - getWeekday(firstDay));
  const end = atNoon(lastDay.getFullYear(), lastDay.getMonth(), lastDay.getDate() + 6 - getWeekday(lastDay));

  const weeks: DaySquare[][] = [];
  const monthLabels: string[] = [];
  let previousMonth = -1;

  for (let weekStart = start; weekStart <= end; weekStart = atNoon(weekStart.getFullYear(), weekStart.getMonth(), weekStart.getDate() + 7)) {
    const week: DaySquare[] = [];

    for (let weekday = 0; weekday < 7; weekday++) {
      const date = atNoon(weekStart.getFullYear(), weekStart.getMonth(), weekStart.getDate() + weekday);
      const key = toDayKey(date.getTime());
      const isOutside = date.getFullYear() !== year || date > lastDay;
      const activity = days[key] ?? createDay();

      week.push({
        key,
        shade: isOutside ? 0 : getShade(activity.answerCount),
        answerCount: isOutside ? 0 : activity.answerCount,
        description: isOutside ? '' : describeDay(date, activity),
        ...(isOutside ? { isOutside } : {}),
      });
    }

    // A month is named over the first week that has its first day, or that starts in it.
    const firstInYear = week.find(day => !day.isOutside);
    const month = firstInYear ? Number(firstInYear.key.slice(5, 7)) - 1 : previousMonth;
    monthLabels.push(month !== previousMonth ? shorten(MONTH_NAMES[month]) : '');
    previousMonth = month;
    weeks.push(week);
  }

  return { weeks, monthLabels, ...describeCurrentStreak(days, now) };
}

/** The years that have any study in them, and this year, newest first. */
export function listActivityYears(days: Record<string, DayActivity>, now: number): number[] {
  const years = new Set([new Date(now).getFullYear()]);

  for (const [key, day] of Object.entries(days)) {
    if (day.answerCount > 0) {
      years.add(Number(key.slice(0, 4)));
    }
  }

  return [...years].sort((first, second) => second - first);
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
  /** The last day the bars reach, as "2026-12-23". */
  endKey: string;
  /** Whether that day is today. */
  isLatest: boolean;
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

/** Months with more days than this show as bars per month instead of per day. */
const LONGEST_DAILY_RANGE = 62;
/** At most this many labels under the bars of a range. */
const RANGE_LABEL_COUNT = 10;

/** "3 Dec – 17 Dec 2026", "28 Nov 2025 – 3 Jan 2026", "Thu 10 Dec 2026" */
function describeDayRange(first: Date, last: Date): string {
  const dayMonth = (date: Date) => `${date.getDate()} ${shorten(MONTH_NAMES[date.getMonth()])}`;

  if (toDayKey(first.getTime()) === toDayKey(last.getTime())) {
    return `${formatShortDate(last)} ${last.getFullYear()}`;
  }

  if (first.getFullYear() === last.getFullYear()) {
    return `${dayMonth(first)} – ${dayMonth(last)} ${last.getFullYear()}`;
  }

  return `${dayMonth(first)} ${first.getFullYear()} – ${dayMonth(last)} ${last.getFullYear()}`;
}

/** Bars for each day from `first` to `last`, a label under every few of them. */
function listRangeDailyBars(days: Record<string, DayActivity>, metric: MetricDescription, first: Date, dayCount: number): ChartBar[] {
  const labelEvery = Math.max(1, Math.ceil(dayCount / RANGE_LABEL_COUNT));

  return Array.from({ length: dayCount }, (_, index): ChartBar => {
    const date = atNoon(first.getFullYear(), first.getMonth(), first.getDate() + index);
    const key = toDayKey(date.getTime());
    const value = metric.getValue(days[key] ?? createDay());
    const label = dayCount <= 7 ? shorten(WEEKDAY_NAMES[date.getDay()]) : `${date.getDate()} ${shorten(MONTH_NAMES[date.getMonth()])}`;

    return { key, title: formatLongDate(date), axisLabel: index % labelEvery === 0 ? label : '', value, valueText: metric.format(value) };
  });
}

/** Bars for each month the range touches, counting only the days inside the range. */
function listRangeMonthlyBars(days: Record<string, DayActivity>, metric: MetricDescription, first: Date, last: Date): ChartBar[] {
  const firstKey = toDayKey(first.getTime());
  const lastKey = toDayKey(last.getTime());
  const monthCount = (last.getFullYear() - first.getFullYear()) * 12 + last.getMonth() - first.getMonth() + 1;
  const labelEvery = Math.max(1, Math.ceil(monthCount / RANGE_LABEL_COUNT));

  return Array.from({ length: monthCount }, (_, index): ChartBar => {
    const month = atNoon(first.getFullYear(), first.getMonth() + index, 1);
    const monthKey = toDayKey(month.getTime()).slice(0, 7);
    const daysOfMonth = Object.entries(days).filter(([key]) => key.startsWith(monthKey) && key >= firstKey && key <= lastKey);
    const value = sum(daysOfMonth.map(([, day]) => metric.getValue(day)));
    const monthName = MONTH_NAMES[month.getMonth()];
    const label = monthCount > 12 ? `${shorten(monthName)} ${String(month.getFullYear()).slice(2)}` : shorten(monthName);

    return {
      key: monthKey,
      title: `${monthName} ${month.getFullYear()}`,
      axisLabel: index % labelEvery === 0 ? label : '',
      value,
      valueText: metric.format(value),
    };
  });
}

/** Bars for the latest days or months. */
export function describeChart(days: Record<string, DayActivity>, metricName: ChartMetric, range: ChartRange, now: number): Chart {
  const metric = METRICS[metricName];
  const bars = range === 'year'
    ? listMonthlyBars(days, metric, now)
    : listDailyBars(days, metric, now, range === 'week' ? 7 : 30);

  return finishChart(metricName, range, bars, toDayKey(now), true, RANGE_CAPTIONS[range]);
}

/**
 * Bars for the days from `start` to `end` (timestamps on those days, in either order; nothing
 * after today): a bar per day up to two months, a bar per month for longer.
 */
export function describeRangeChart(days: Record<string, DayActivity>, metricName: ChartMetric, start: number, end: number, now: number): Chart {
  const metric = METRICS[metricName];
  const toNoon = (timestamp: number) => {
    const date = new Date(timestamp);
    return atNoon(date.getFullYear(), date.getMonth(), date.getDate());
  };
  const today = toNoon(now);
  const [earlier, later] = start <= end ? [start, end] : [end, start];
  const last = toNoon(Math.min(later, today.getTime()));
  const first = toNoon(Math.min(earlier, last.getTime()));
  const dayCount = Math.round((last.getTime() - first.getTime()) / DAY) + 1;
  const isDaily = dayCount <= LONGEST_DAILY_RANGE;
  const bars = isDaily ? listRangeDailyBars(days, metric, first, dayCount) : listRangeMonthlyBars(days, metric, first, last);
  const dayWord = dayCount === 1 ? 'day' : 'days';
  const caption = `${describeDayRange(first, last)} · ${dayCount} ${dayWord}`;

  return finishChart(metricName, isDaily ? 'month' : 'year', bars, toDayKey(last.getTime()), toDayKey(last.getTime()) === toDayKey(now), caption);
}

function finishChart(metricName: ChartMetric, range: ChartRange, bars: ChartBar[], endKey: string, isLatest: boolean, caption: string): Chart {
  const metric = METRICS[metricName];
  const total = sum(bars.map(bar => bar.value));
  const highestValue = Math.max(...bars.map(bar => bar.value));
  const readableTop = metric.scaleSteps.find(step => step >= highestValue) ?? highestValue;
  const scaleTop = Math.max(1, readableTop);

  return {
    metric: metricName,
    range,
    endKey,
    isLatest,
    bars,
    scaleTop,
    scaleTopText: metric.formatOnAxis(scaleTop),
    totalText: metric.format(total),
    caption,
  };
}
