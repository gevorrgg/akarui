import { useLearner } from '../app/AppContext.tsx';
import { goTo } from '../app/routes.ts';
import { ChipGroup, IconButton, Section, SelectRow, SettingRow, SliderRow, Switch, SwitchRow } from '../components/controls.tsx';
import { ALL_CATEGORIES, CATEGORY_NAMES, type Category } from '../core/categories.ts';
import { sum } from '../core/numbers.ts';
import { createProfile, isBuiltInProfile, type CharacterSource, type Difficulty, type ExerciseFrequency, type LearningOrder, type TrainingProfile } from '../core/profiles.ts';
import { ALL_SKILLS, SKILL_NAMES } from '../core/skills.ts';
import { listExercises } from '../exercises/index.ts';
import type { Exercise } from '../exercises/types.ts';

interface ProfileEditorProps {
  profile: TrainingProfile;
  onChange: (changes: Partial<TrainingProfile>) => void;
}

function ProfileChooser({ profile, onChange }: ProfileEditorProps) {
  const learner = useLearner();

  function createCopy() {
    const copy = createProfile({ ...profile, id: `profile-${Date.now().toString(36)}`, name: `${profile.name} copy`, description: 'Your own mix' });
    learner.saveProfile(copy);
    learner.activateProfile(copy.id);
  }

  function removeProfile() {
    if (window.confirm(`Delete the session “${profile.name}”?`)) {
      learner.deleteProfile(profile.id);
    }
  }

  return (
    <Section title="Session">
      <SelectRow
        title="Edit"
        value={profile.id}
        choices={learner.profiles.map(({ id, name }) => ({ value: id, label: name }))}
        onChange={id => learner.activateProfile(id)}
      />
      <SettingRow title="Name">
        <input key={profile.id} type="text" aria-label="Session name" defaultValue={profile.name} maxLength={40} onBlur={event => onChange({ name: event.target.value.trim() || profile.name })} />
      </SettingRow>
      <div className="button-row">
        <button type="button" className="button quiet" onClick={createCopy}>Make a copy</button>
        {!isBuiltInProfile(profile.id) && <button type="button" className="button quiet danger" onClick={removeProfile}>Delete</button>}
      </div>
    </Section>
  );
}

function CategoryMix({ profile, onChange }: ProfileEditorProps) {
  const total = sum(Object.values(profile.categoryShares));

  function changeShare(category: Category, share: number) {
    const categoryShares = { ...profile.categoryShares, [category]: share };

    if (sum(Object.values(categoryShares)) > 0) {
      onChange({ categoryShares });
    }
  }

  return (
    <Section title="Mix">
      <p className="hint-text">The numbers are relative. The percentage beside each is what a session will contain.</p>
      {ALL_CATEGORIES.map(category => {
        const share = profile.categoryShares[category];

        return (
          <SliderRow
            key={category}
            title={CATEGORY_NAMES[category]}
            value={share}
            minimum={0}
            maximum={100}
            step={5}
            formatValue={value => `${Math.round((value / total) * 100)}%`}
            onChange={value => changeShare(category, value)}
          />
        );
      })}
      <SwitchRow title="Lean toward weak skills" description="Moves these percentages toward what you forget" isOn={profile.adaptsToWeakSkills} onChange={adaptsToWeakSkills => onChange({ adaptsToWeakSkills })} />
    </Section>
  );
}

function CharacterChoice({ profile, onChange }: ProfileEditorProps) {
  return (
    <Section title="Characters">
      <SelectRow<CharacterSource>
        title="Take them from"
        value={profile.source}
        onChange={source => onChange({ source })}
        choices={[
          { value: 'new-and-known', label: 'My level, new and known' },
          { value: 'known', label: 'Known ones only' },
          { value: 'missed', label: 'Ones I miss' },
          { value: 'custom', label: 'My own list' },
        ]}
      />
      {profile.source === 'custom' && (
        <SettingRow title="My list" description="Type or paste kanji" isStacked>
          <textarea key={profile.id} rows={3} lang="ja" aria-label="Kanji in this list" defaultValue={profile.customSymbols} onBlur={event => onChange({ customSymbols: event.target.value.replace(/[^\u4e00-\u9fff]/g, '') })} />
        </SettingRow>
      )}
      <SelectRow<LearningOrder>
        title="Order of new ones"
        value={profile.order}
        onChange={order => onChange({ order })}
        choices={[
          { value: 'recommended', label: 'As taught in schools' },
          { value: 'frequency', label: 'Most used first' },
          { value: 'strokes', label: 'Fewest strokes first' },
        ]}
      />
      <SliderRow title="Most strokes" value={profile.maximumStrokes} minimum={0} maximum={24} formatValue={value => value === 0 ? 'No limit' : `${value} strokes`} onChange={maximumStrokes => onChange({ maximumStrokes })} />
      <SwitchRow title="Skip mastered ones" isOn={profile.skipsMastered} onChange={skipsMastered => onChange({ skipsMastered })} />
      <SettingRow title="Skills" isStacked>
        <ChipGroup label="Skills" selected={profile.enabledSkills} onChange={enabledSkills => onChange({ enabledSkills })} choices={ALL_SKILLS.map(skill => ({ value: skill, label: SKILL_NAMES[skill] }))} />
      </SettingRow>
    </Section>
  );
}

function describeEffect(effectiveness: number, followUpCount: number): string | null {
  const hasEnoughData = followUpCount >= 8;

  if (!hasEnoughData || Math.abs(effectiveness) < 0.02) {
    return null;
  }

  const percentage = Math.round(Math.abs(effectiveness) * 100);

  return effectiveness > 0 ? `You remember ${percentage}% better after this one` : `You remember ${percentage}% worse after this one`;
}

function ExerciseEditor({ exercise, profile, onChange }: ProfileEditorProps & { exercise: Exercise }) {
  const learner = useLearner();
  const isEnabled = !profile.disabledExerciseIds.includes(exercise.id);
  const frequency = profile.exerciseFrequencies[exercise.id] ?? 'normal';
  const exactCount = profile.exactQuestionCounts[exercise.id] ?? 0;
  const { followUpCount } = learner.getExerciseStatistics(exercise.id);
  const effect = describeEffect(learner.getEffectiveness(exercise.id), followUpCount);

  function setEnabled(shouldBeEnabled: boolean) {
    const otherIds = profile.disabledExerciseIds.filter(id => id !== exercise.id);
    onChange({ disabledExerciseIds: shouldBeEnabled ? otherIds : [...otherIds, exercise.id] });
  }

  return (
    <li className="exercise-editor">
      <div className="setting-row">
        <div className="setting-text"><span>{exercise.name}</span><small>{exercise.trains}</small>{effect && <small className="effect">{effect}</small>}</div>
        <Switch label={`Use ${exercise.name}`} isOn={isEnabled} onChange={setEnabled} />
      </div>
      {isEnabled && (
        <div className="exercise-options">
          <select aria-label={`How often: ${exercise.name}`} value={frequency} onChange={event => onChange({ exerciseFrequencies: { ...profile.exerciseFrequencies, [exercise.id]: event.target.value as ExerciseFrequency } })}>
            <option value="rarely">Rarely</option>
            <option value="normal">Normally</option>
            <option value="often">Often</option>
          </select>
          <label>
            Always include
            <input type="number" min={0} max={50} value={exactCount} onChange={event => onChange({ exactQuestionCounts: { ...profile.exactQuestionCounts, [exercise.id]: Math.max(0, Number(event.target.value)) } })} />
          </label>
        </div>
      )}
    </li>
  );
}

export function AdvancedPage() {
  const learner = useLearner();
  const profile = learner.activeProfile;
  const { script } = learner.settings.study;
  const editorProps: ProfileEditorProps = {
    profile,
    onChange: changes => learner.saveProfile({ ...profile, ...changes }),
  };

  return (
    <main className="page">
      <header className="page-header with-back">
        <IconButton icon="back" label="Back to Exercises" onClick={() => goTo('exercises')} />
        <h1>Advanced</h1>
      </header>
      <ProfileChooser {...editorProps} />
      <Section title="Length and difficulty">
        <SliderRow title="Questions" value={profile.questionCount} minimum={5} maximum={100} step={5} onChange={questionCount => editorProps.onChange({ questionCount })} />
        <SelectRow<Difficulty>
          title="Difficulty"
          value={profile.difficulty}
          onChange={difficulty => editorProps.onChange({ difficulty })}
          choices={[{ value: 'adaptive', label: 'Adapts to you' }, { value: 'easy', label: 'Easy' }, { value: 'normal', label: 'Normal' }, { value: 'hard', label: 'Hard' }]}
        />
        <SliderRow title="Recall from memory" description="Low: mostly choosing from options. High: mostly answering unaided." value={profile.recallShare} minimum={0} maximum={100} step={10} formatValue={value => `${value}%`} onChange={recallShare => editorProps.onChange({ recallShare })} />
      </Section>
      <CategoryMix {...editorProps} />
      <CharacterChoice {...editorProps} />
      {ALL_CATEGORIES.map(category => {
        const exercises = listExercises(script, category);

        if (exercises.length === 0) {
          return null;
        }

        return (
          <details key={category} className="section">
            <summary><h2>{CATEGORY_NAMES[category]} exercises</h2></summary>
            <ul className="rows">{exercises.map(exercise => <ExerciseEditor key={`${profile.id}-${exercise.id}`} exercise={exercise} {...editorProps} />)}</ul>
          </details>
        );
      })}
    </main>
  );
}
