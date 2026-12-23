import { useApp } from '../app/AppContext.tsx';
import { goTo } from '../app/routes.ts';
import { CharacterTiles } from '../components/CharacterTiles.tsx';
import { Section } from '../components/controls.tsx';
import { ALL_CATEGORIES, CATEGORY_NAMES } from '../core/categories.ts';
import type { Session } from '../training/Session.ts';

interface SessionSummaryProps {
  session: Session;
  onContinue: () => void;
}

function EmptySession() {
  const { learner } = useApp();
  const wantsOnlyMissed = learner.activeProfile.source === 'missed';

  return (
    <div className="empty-state">
      <h1>{wantsOnlyMissed ? 'No weak spots right now' : 'Nothing to ask'}</h1>
      <p>{wantsOnlyMissed ? 'You have answered everything well lately.' : 'These settings leave no question that fits. Try another session or more levels.'}</p>
      <button type="button" className="button primary" onClick={() => goTo('exercises')}>Choose another session</button>
    </div>
  );
}

export function SessionSummary({ session, onContinue }: SessionSummaryProps) {
  const { results, introducedCharacters } = session;

  if (results.length === 0) {
    return <EmptySession />;
  }

  const firstAttempts = results.filter(result => !result.isRetry);
  const correctCount = firstAttempts.filter(result => result.isCorrect).length;
  const missedSymbols = [...new Set(results.filter(result => !result.isCorrect).map(result => result.symbol))];
  const practisedCategories = ALL_CATEGORIES.filter(category => {
    return firstAttempts.some(result => result.exercise.category === category);
  });

  return (
    <main className="page">
      <header className="page-header">
        <h1>{correctCount} of {firstAttempts.length} right</h1>
        <p>{missedSymbols.length === 0 ? 'Nothing missed. Well done.' : 'What you missed will come back soon.'}</p>
      </header>
      {introducedCharacters.length > 0 && (
        <Section title="New"><CharacterTiles symbols={introducedCharacters.map(({ symbol }) => symbol)} /></Section>
      )}
      {missedSymbols.length > 0 && <Section title="Worth another look"><CharacterTiles symbols={missedSymbols} /></Section>}
      <Section title="By kind of practice">
        <ul className="meters">
          {practisedCategories.map(category => {
            const answers = firstAttempts.filter(result => result.exercise.category === category);
            const rightAnswers = answers.filter(result => result.isCorrect);

            return (
              <li key={category}>
                <span>{CATEGORY_NAMES[category]}</span>
                <meter min={0} max={answers.length} value={rightAnswers.length} />
                <small>{rightAnswers.length} of {answers.length}</small>
              </li>
            );
          })}
        </ul>
      </Section>
      <div className="button-row">
        <button type="button" className="button primary" onClick={onContinue}>Keep going</button>
        <button type="button" className="button quiet" onClick={() => goTo('learn')}>Done</button>
      </div>
    </main>
  );
}
