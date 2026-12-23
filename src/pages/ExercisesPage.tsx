import { useState } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { goTo } from '../app/routes.ts';
import { Section, Switch } from '../components/controls.tsx';
import { Icon } from '../components/Icon.tsx';
import { ALL_CATEGORIES, CATEGORY_DESCRIPTIONS, CATEGORY_NAMES, type Category } from '../core/categories.ts';
import type { TrainingProfile } from '../core/profiles.ts';
import { listExercises } from '../exercises/index.ts';

const SHARE_WHEN_TURNED_ON = 15;

function SessionRow({ profile }: { profile: TrainingProfile }) {
  const learner = useLearner();
  const isUsual = profile.id === learner.activeProfile.id;

  function start() {
    learner.activateProfile(profile.id);
    goTo('session');
  }

  return (
    <li>
      <button type="button" className="session-row" onClick={start}>
        <span className="row-text">
          <strong>{profile.name}{isUsual && <em>Current</em>}</strong>
          <small>{profile.description}</small>
        </span>
        <span className="round-play"><Icon name="play" /></span>
      </button>
    </li>
  );
}

function CategoryRow({ category }: { category: Category }) {
  const learner = useLearner();
  const { speech } = useApp();
  const [isOpen, setIsOpen] = useState(false);
  const profile = learner.activeProfile;
  const exercises = listExercises(learner.settings.study.script, category);
  const isOn = profile.categoryShares[category] > 0;

  function turn(shouldBeOn: boolean) {
    const share = shouldBeOn ? SHARE_WHEN_TURNED_ON : 0;
    const categoryShares = { ...profile.categoryShares, [category]: share };
    const hasAnyLeft = Object.values(categoryShares).some(value => value > 0);

    if (hasAnyLeft) {
      learner.saveProfile({ ...profile, categoryShares });
    }
  }

  return (
    <li>
      <div className="category-row">
        <button type="button" className="row-text" aria-expanded={isOpen} onClick={() => setIsOpen(!isOpen)}>
          <strong>{CATEGORY_NAMES[category]}</strong>
          <small>{CATEGORY_DESCRIPTIONS[category]}</small>
        </button>
        <Switch label={`Include ${CATEGORY_NAMES[category]}`} isOn={isOn} onChange={turn} />
      </div>
      {isOpen && (
        <ul className="exercise-list">
          {exercises.map(exercise => (
            <li key={exercise.id}>
              <span className="row-text">
                <strong>{exercise.name}</strong>
                <small>{exercise.description}</small>
                {exercise.needsAudio && !speech.isAvailable && <small>Needs a Japanese voice on this device.</small>}
              </span>
              <button type="button" className="button quiet small" aria-label={`Try ${exercise.name}`} onClick={() => goTo(`trial/${exercise.id}`)}>Try</button>
            </li>
          ))}
        </ul>
      )}
    </li>
  );
}

export function ExercisesPage() {
  const learner = useLearner();
  const { script } = learner.settings.study;
  const usableCategories = ALL_CATEGORIES.filter(category => listExercises(script, category).length > 0);

  return (
    <main className="page">
      <header className="page-header"><h1>Exercises</h1></header>
      <Section title="Start a session">
        <ul className="rows">{learner.profiles.map(profile => <SessionRow key={profile.id} profile={profile} />)}</ul>
      </Section>
      <Section title={`In “${learner.activeProfile.name}”`}>
        <ul className="rows">{usableCategories.map(category => <CategoryRow key={category} category={category} />)}</ul>
      </Section>
      <button type="button" className="link-row" onClick={() => goTo('advanced')}>
        <span className="row-text"><strong>Advanced</strong><small>Exact percentages, difficulty, single exercises, your own sessions</small></span>
        <Icon name="forward" />
      </button>
    </main>
  );
}
