/** Bars over time. The learner chooses what they show and how far back they go. */
import { useState } from 'react';
import { useLearner } from '../app/AppContext.tsx';
import { formatDuration, listRecentDays, MINUTE, toDayKey } from '../core/dates.ts';
import { createDay, type DayActivity } from '../core/learnerData.ts';
import { sum } from '../core/numbers.ts';
import { SegmentedControl } from './controls.tsx';

type Metric = 'time' | 'learned' | 'answers';
type Range = 'week' | 'month' | 'year';

interface MetricDescription {
  label: string;
  getValue: (day: DayActivity) => number;
  format: (value: number) => string;
  /** Short, for the narrow space beside the bars. */
  formatOnAxis: (value: number) => string;
  /** Rounds the top of the scale up to a readable number. */
  scaleSteps: number[];
}

const METRICS: Record<Metric, MetricDescription> = {
  time: {
    label: 'Time',
    getValue: day => day.activeMilliseconds / MINUTE,
    format: minutes => formatDuration(minutes * MINUTE),
    formatOnAxis: minutes => minutes < 60 ? `${minutes} m` : `${minutes / 60} h`,
    scaleSteps: [10, 20, 30, 60, 90, 120, 180, 240, 480, 600, 1200, 2400, 4800],
  },
  learned: {
    label: 'Learned',
    getValue: day => day.learnedCount,
    format: count => `${count} learned`,
    formatOnAxis: String,
    scaleSteps: [5, 10, 20, 30, 50, 100, 200, 300, 500, 1000],
  },
  answers: {
    label: 'Answers',
    getValue: day => day.answerCount,
    format: count => `${count} answers`,
    formatOnAxis: String,
    scaleSteps: [20, 50, 100, 200, 300, 500, 1000, 2000, 5000, 10000],
  },
};

interface Bar {
  key: string;
  title: string;
  axisLabel: string;
  value: number;
}

const CHART = { width: 640, height: 200, left: 6, right: 58, top: 12, bottom: 24 };

function getDailyBars(days: Record<string, DayActivity>, metric: MetricDescription, now: number, dayCount: number): Bar[] {
  const isWeek = dayCount === 7;

  return listRecentDays(now, dayCount).map((date, index) => {
    const daysFromEnd = dayCount - 1 - index;
    const isLabelled = isWeek || daysFromEnd % 7 === 0;
    const label = isWeek
      ? date.toLocaleDateString('en', { weekday: 'short' })
      : date.toLocaleDateString('en', { day: 'numeric', month: 'short' });

    return {
      key: toDayKey(date.getTime()),
      title: date.toLocaleDateString('en', { weekday: 'long', day: 'numeric', month: 'long' }),
      axisLabel: isLabelled ? label : '',
      value: metric.getValue(days[toDayKey(date.getTime())] ?? createDay()),
    };
  });
}

function getMonthlyBars(days: Record<string, DayActivity>, metric: MetricDescription, now: number): Bar[] {
  const today = new Date(now);

  return Array.from({ length: 12 }, (_, index) => {
    const month = new Date(today.getFullYear(), today.getMonth() - 11 + index, 1, 12);
    const monthKey = toDayKey(month.getTime()).slice(0, 7);
    const daysOfMonth = Object.entries(days).filter(([key]) => key.startsWith(monthKey));

    return {
      key: monthKey,
      title: month.toLocaleDateString('en', { month: 'long', year: 'numeric' }),
      axisLabel: month.toLocaleDateString('en', { month: 'short' }),
      value: sum(daysOfMonth.map(([, day]) => metric.getValue(day))),
    };
  });
}

function getBars(days: Record<string, DayActivity>, metric: MetricDescription, range: Range, now: number): Bar[] {
  if (range === 'year') {
    return getMonthlyBars(days, metric, now);
  }

  return getDailyBars(days, metric, now, range === 'week' ? 7 : 30);
}

/** A bar with a rounded top, standing on the baseline. */
function getBarPath(x: number, y: number, width: number, height: number): string {
  const radius = Math.min(4, width / 2, height);

  return `M${x} ${y + height}V${y + radius}Q${x} ${y} ${x + radius} ${y}H${x + width - radius}Q${x + width} ${y} ${x + width} ${y + radius}V${y + height}Z`;
}

export function ActivityChart() {
  const { days } = useLearner();
  const [metricName, setMetricName] = useState<Metric>('time');
  const [range, setRange] = useState<Range>('week');
  const [selectedKey, setSelectedKey] = useState<string | null>(null);

  const metric = METRICS[metricName];
  const bars = getBars(days, metric, range, Date.now());
  const selectedBar = bars.find(bar => bar.key === selectedKey);
  const total = sum(bars.map(bar => bar.value));
  const highestValue = Math.max(...bars.map(bar => bar.value));
  const scaleTop = metric.scaleSteps.find(step => step >= highestValue) ?? highestValue;

  const plotWidth = CHART.width - CHART.left - CHART.right;
  const plotHeight = CHART.height - CHART.top - CHART.bottom;
  const baseline = CHART.top + plotHeight;
  const slotWidth = plotWidth / bars.length;
  const barWidth = Math.min(28, slotWidth - 3);
  const headline = selectedBar ? metric.format(selectedBar.value) : metric.format(total);
  const caption = selectedBar ? selectedBar.title : { week: 'Last 7 days', month: 'Last 30 days', year: 'Last 12 months' }[range];

  return (
    <div className="chart">
      <div className="chart-controls">
        <SegmentedControl<Metric>
          label="Show"
          value={metricName}
          onChange={setMetricName}
          choices={[{ value: 'time', label: 'Time' }, { value: 'learned', label: 'Learned' }, { value: 'answers', label: 'Answers' }]}
        />
        <SegmentedControl<Range>
          label="Period"
          value={range}
          onChange={newRange => {
            setRange(newRange);
            setSelectedKey(null);
          }}
          choices={[{ value: 'week', label: 'Week' }, { value: 'month', label: 'Month' }, { value: 'year', label: 'Year' }]}
        />
      </div>
      <p className="chart-headline" aria-live="polite"><strong>{headline}</strong> <span>{caption}</span></p>
      <svg viewBox={`0 0 ${CHART.width} ${CHART.height}`} role="img" aria-label={`${metric.label}, ${caption}: ${metric.format(total)} in total`} onPointerLeave={() => setSelectedKey(null)}>
        {[0, 0.5, 1].map(share => {
          const y = baseline - share * plotHeight;

          return (
            <g key={share} className="gridline">
              <path d={`M${CHART.left} ${y}H${CHART.width - CHART.right}`} />
              {share > 0 && <text x={CHART.width} y={y + 4} textAnchor="end">{metric.formatOnAxis(scaleTop * share)}</text>}
            </g>
          );
        })}
        {bars.map((bar, index) => {
          const slotX = CHART.left + index * slotWidth;
          const x = slotX + (slotWidth - barWidth) / 2;
          const height = (bar.value / scaleTop) * plotHeight;
          const isSelected = bar.key === selectedKey;

          return (
            <g key={bar.key} onPointerEnter={() => setSelectedKey(bar.key)} onPointerDown={() => setSelectedKey(bar.key)}>
              <rect x={slotX} y={CHART.top} width={slotWidth} height={plotHeight} className="bar-target" />
              {height > 0 && <path d={getBarPath(x, baseline - height, barWidth, height)} className={isSelected ? 'bar selected' : 'bar'} />}
              <text x={slotX + slotWidth / 2} y={CHART.height - 6} textAnchor="middle">{bar.axisLabel}</text>
            </g>
          );
        })}
      </svg>
      <details className="chart-table">
        <summary>Show as a table</summary>
        <table>
          <tbody>{bars.map(bar => <tr key={bar.key}><th scope="row">{bar.title}</th><td>{metric.format(bar.value)}</td></tr>)}</tbody>
        </table>
      </details>
    </div>
  );
}
