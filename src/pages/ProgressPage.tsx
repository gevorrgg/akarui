import { useEffect, useState } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { practiseOnly } from '../app/routes.ts';
import { ActivityChart } from '../components/ActivityChart.tsx';
import { ActivitySquares } from '../components/ActivitySquares.tsx';
import { CharacterTiles } from '../components/CharacterTiles.tsx';
import { Section } from '../components/controls.tsx';
import { getLevelName } from '../content/ContentLibrary.ts';
import { DAY, formatDuration } from '../core/dates.ts';
import type { ReviewRecord } from '../core/learnerData.ts';
import { getNextReviewTime } from '../core/memory.ts';
import { SKILL_NAMES } from '../core/skills.ts';
import {
  countLearned, getAccuracy, getAverageStrengthBySkill, getDifficultCharacters, getProgressByLevel, getRetentionRate, getReviewForecast, getTotalTime,
} from '../core/statistics.ts';
import { TRAP_EXPLANATIONS } from '../questions/traps.ts';
import type { Trap } from '../questions/types.ts';

function formatPercentage(share: number | null): string {
  return share === null ? '–' : `${Math.round(share * 100)}%`;
}

function Totals() {
  const learner = useLearner();
  const [reviews, setReviews] = useState<ReviewRecord[]>([]);

  useEffect(() => {
    learner.loadReviews().then(setReviews).catch(() => undefined);
  }, [learner]);

  return (
    <dl className="totals">
      <div className="main-total"><dt>Time in the app</dt><dd>{formatDuration(getTotalTime(learner))}</dd></div>
      <div className="main-total"><dt>Learned</dt><dd>{countLearned(learner)}</dd></div>
      <div><dt>Started</dt><dd>{learner.introducedSymbols.length}</dd></div>
      <div title="Right answers after at least a day without practice"><dt>Retention</dt><dd>{formatPercentage(getRetentionRate(reviews))}</dd></div>
      <div><dt>Accuracy</dt><dd>{formatPercentage(getAccuracy(learner))}</dd></div>
    </dl>
  );
}

function LevelProgressList() {
  const { library } = useApp();
  const learner = useLearner();

  return (
    <ul className="meters">
      {getProgressByLevel(learner, library).map(({ level, learnedCount, totalCount }) => (
        <li key={level}>
          <span>{getLevelName(level)}</span>
          <meter min={0} max={totalCount} value={learnedCount} />
          <small>{learnedCount} of {totalCount}</small>
        </li>
      ))}
      {(['hiragana', 'katakana'] as const).map(script => {
        const kana = library.getKana(script);
        const learnedCount = kana.filter(({ symbol }) => learner.getProgress(symbol)?.learnedAt).length;

        return (
          <li key={script}>
            <span className="capitalized">{script}</span>
            <meter min={0} max={kana.length} value={learnedCount} />
            <small>{learnedCount} of {kana.length}</small>
          </li>
        );
      })}
    </ul>
  );
}

function Forecast() {
  const learner = useLearner();
  const now = Date.now();

  function getNextReview(symbol: string): number | null {
    const memories = Object.values(learner.getProgress(symbol)?.memories ?? {});
    const reviewTimes = memories.map(memory => getNextReviewTime(memory, learner.reviewPolicy));

    return reviewTimes.length > 0 ? Math.min(...reviewTimes) : null;
  }

  const counts = getReviewForecast(learner, now, 7, getNextReview);
  const highestCount = Math.max(1, ...counts);

  return (
    <ul className="meters">
      {counts.map((count, index) => {
        const date = new Date(now + index * DAY);
        const label = index === 0 ? 'Today' : date.toLocaleDateString('en', { weekday: 'long' });

        return <li key={index}><span>{label}</span><meter min={0} max={highestCount} value={count} /><small>{count}</small></li>;
      })}
    </ul>
  );
}

function Traps() {
  const { traps } = useLearner();
  const mostCommon = Object.entries(traps).toSorted(([, first], [, second]) => second - first).slice(0, 4) as [Trap, number][];

  if (mostCommon.length === 0) {
    return null;
  }

  return (
    <Section title="Mistakes that repeat">
      <ul className="trap-list">
        {mostCommon.map(([trap, count]) => (
          <li key={trap}><strong>{TRAP_EXPLANATIONS[trap].name}</strong><span>{count}×</span><small>{TRAP_EXPLANATIONS[trap].advice}</small></li>
        ))}
      </ul>
    </Section>
  );
}

export function ProgressPage() {
  const learner = useLearner();
  const difficultCharacters = getDifficultCharacters(learner, 12);
  const difficultSymbols = difficultCharacters.map(({ symbol }) => symbol);
  const skillStrengths = getAverageStrengthBySkill(learner, Date.now());
  const hasStarted = learner.introducedSymbols.length > 0;

  return (
    <main className="page">
      <header className="page-header"><h1>Progress</h1></header>
      <Totals />
      <Section title="Activity"><ActivitySquares weekCount={26} /></Section>
      <Section title="Over time"><ActivityChart /></Section>
      <Section title="By level"><LevelProgressList /></Section>
      {hasStarted && <Section title="Reviews ahead"><Forecast /></Section>}
      {skillStrengths.length > 0 && (
        <Section title="Strength by skill">
          <ul className="meters">
            {skillStrengths.map(({ skill, strength }) => (
              <li key={skill}><span>{SKILL_NAMES[skill]}</span><meter min={0} max={1} value={strength} /><small>{formatPercentage(strength)}</small></li>
            ))}
          </ul>
        </Section>
      )}
      {difficultSymbols.length > 0 && (
        <Section title="Difficult for you" action={<button type="button" className="text-button" onClick={() => practiseOnly(difficultSymbols)}>Practise these</button>}>
          <CharacterTiles symbols={difficultSymbols} />
        </Section>
      )}
      <Traps />
    </main>
  );
}
