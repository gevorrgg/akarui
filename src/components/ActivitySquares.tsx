/** One square per day, one column per week, as on GitHub. */
import { useState } from 'react';
import { useLearner } from '../app/AppContext.tsx';
import { DAY, formatDuration, getDaysBefore, toDayKey } from '../core/dates.ts';
import { createDay } from '../core/learnerData.ts';

const ANSWERS_BY_SHADE = [1, 15, 40, 80];
const WEEKDAY_LABELS = ['Mon', '', 'Wed', '', 'Fri', '', ''];

function getShade(answerCount: number): number {
  return ANSWERS_BY_SHADE.filter(threshold => answerCount >= threshold).length;
}

/** Monday is 0. */
function getWeekday(date: Date): number {
  return (date.getDay() + 6) % 7;
}

function listWeeks(now: number, weekCount: number): Date[][] {
  const daysSinceMonday = getWeekday(new Date(now));
  const dayCount = (weekCount - 1) * 7 + daysSinceMonday + 1;
  const days = Array.from({ length: dayCount }, (_, index) => getDaysBefore(now, dayCount - 1 - index));

  return Array.from({ length: weekCount }, (_, week) => days.slice(week * 7, week * 7 + 7));
}

function getMonthLabel(week: Date[], previousWeek: Date[] | undefined): string {
  const month = week[0].getMonth();
  const isNewMonth = previousWeek !== undefined && previousWeek[0].getMonth() !== month;

  return isNewMonth ? week[0].toLocaleDateString('en', { month: 'short' }) : '';
}

export function countStreak(days: Record<string, { answerCount: number }>, now: number): number {
  const hasStudied = (timestamp: number) => (days[toDayKey(timestamp)]?.answerCount ?? 0) > 0;
  let day = hasStudied(now) ? now : now - DAY;
  let streak = 0;

  while (hasStudied(day)) {
    streak += 1;
    day = getDaysBefore(day, 1).getTime();
  }

  return streak;
}

export function ActivitySquares({ weekCount }: { weekCount: number }) {
  const { days } = useLearner();
  const now = Date.now();
  const weeks = listWeeks(now, weekCount);
  const [selectedDay, setSelectedDay] = useState<Date | null>(null);

  function describe(date: Date): string {
    const activity = days[toDayKey(date.getTime())] ?? createDay();
    const dateText = date.toLocaleDateString('en', { weekday: 'short', day: 'numeric', month: 'short' });

    if (activity.answerCount === 0) {
      return `${dateText}: no study`;
    }

    return `${dateText}: ${activity.answerCount} answers, ${formatDuration(activity.activeMilliseconds)}, ${activity.learnedCount} learned`;
  }

  return (
    <div className="activity">
      <div className="activity-grid" style={{ '--weeks': weekCount } as React.CSSProperties}>
        <div className="weekday-labels" aria-hidden="true">
          <span />
          {WEEKDAY_LABELS.map((label, index) => <span key={index}>{label}</span>)}
        </div>
        {weeks.map((week, index) => (
          <div key={week[0].getTime()} className="week">
            <span className="month-label" aria-hidden="true">{getMonthLabel(week, weeks[index - 1])}</span>
            {week.map(date => {
              const answerCount = days[toDayKey(date.getTime())]?.answerCount ?? 0;

              return (
                <button
                  key={date.getTime()}
                  type="button"
                  className="day-square"
                  data-shade={getShade(answerCount)}
                  aria-label={describe(date)}
                  onPointerEnter={() => setSelectedDay(date)}
                  onFocus={() => setSelectedDay(date)}
                  onClick={() => setSelectedDay(date)}
                />
              );
            })}
          </div>
        ))}
      </div>
      <div className="activity-footer">
        <span>{selectedDay ? describe(selectedDay) : `${countStreak(days, now)} days in a row`}</span>
        <span className="shade-legend" aria-hidden="true">
          Less {[0, 1, 2, 3, 4].map(shade => <i key={shade} className="day-square" data-shade={shade} />)} More
        </span>
      </div>
    </div>
  );
}
