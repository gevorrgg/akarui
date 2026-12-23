import { useApp, useLearner } from '../app/AppContext.tsx';
import { goTo } from '../app/routes.ts';
import { ActivitySquares } from '../components/ActivitySquares.tsx';
import { Icon } from '../components/Icon.tsx';
import { SegmentedControl } from '../components/controls.tsx';
import { getTodaysWork, type TodaysWork } from '../training/progress.ts';
import type { Script } from '../content/types.ts';
import { formatDuration } from '../core/dates.ts';

function describeWork({ dueSymbols, newSymbols }: TodaysWork, source: string): string {
  const isReviewOnly = source === 'known' || source === 'missed';
  const parts: string[] = [];

  if (dueSymbols.length > 0) {
    parts.push(`${dueSymbols.length} to review`);
  }

  if (newSymbols.length > 0 && !isReviewOnly) {
    parts.push(`${newSymbols.length} new`);
  }

  return parts.length > 0 ? parts.join(' · ') : 'All reviews done. Extra practice is always there.';
}

export function LearnPage() {
  const { library, openCharacter } = useApp();
  const learner = useLearner();
  const now = Date.now();
  const { script, questionsPerDay } = learner.settings.study;
  const work = getTodaysWork(library, learner, now);
  const today = learner.getDay(now);
  const nextSymbol = work.dueSymbols[0] ?? work.newSymbols[0] ?? learner.introducedSymbols[0] ?? 'あ';
  const hasReachedLimit = today.answerCount >= questionsPerDay;

  return (
    <main className="page learn-page">
      <SegmentedControl<Script>
        label="What to learn"
        value={script}
        onChange={newScript => learner.changeSettings('study', { script: newScript })}
        choices={[{ value: 'kanji', label: 'Kanji' }, { value: 'hiragana', label: 'Hiragana' }, { value: 'katakana', label: 'Katakana' }]}
      />
      <section className="hero">
        <button type="button" className="hero-character" lang="ja" aria-label={`Next up: ${nextSymbol}. Open its card`} onClick={() => openCharacter(nextSymbol)}>
          {nextSymbol}
        </button>
        <p>{describeWork(work, learner.activeProfile.source)}</p>
        <button type="button" className="button primary start-button" onClick={() => goTo('session')}>
          <Icon name="play" />
          Start learning
        </button>
        <button type="button" className="text-button" onClick={() => goTo('exercises')}>{learner.activeProfile.name}</button>
        {hasReachedLimit && <p className="hint-text">You have reached today’s limit of {questionsPerDay} questions. Resting now helps more than going on.</p>}
      </section>
      <section className="today">
        <ActivitySquares weekCount={18} />
        <p className="today-line">Today: {formatDuration(today.activeMilliseconds)} · {today.answerCount} answers · {today.learnedCount} learned</p>
      </section>
    </main>
  );
}
