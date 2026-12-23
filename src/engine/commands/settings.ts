/** The learner's settings and session types (profiles), and the exercises a session may use. */
import { ALL_CATEGORIES, CATEGORY_NAMES } from '../../core/categories.ts';
import { createProfile, isBuiltInProfile, type TrainingProfile } from '../../core/profiles.ts';
import type { Settings } from '../../core/settings.ts';
import { SKILL_NAMES } from '../../core/skills.ts';
import { ALL_EXERCISES } from '../../exercises/index.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readString } from '../requests.ts';
import { describeSettings, validateSettingChange, type SettingGroup } from '../settingsSchema.ts';
import { presentExercise } from '../wording.ts';

const MINIMUM_QUESTION_COUNT = 1;
const MAXIMUM_QUESTION_COUNT = 200;

export function createSettingsCommands(context: EngineContext): CommandTable {
  return {
    settings: () => describeSettingsState(context),
    'settings.change': request => changeSetting(context, request),
    profiles: () => describeProfiles(context),
    'profile.activate': request => activateProfile(context, request),
    'profile.get': request => getProfile(context, request),
    'profile.save': request => saveProfile(context, request),
    'profile.delete': request => deleteProfile(context, request),
    exercises: () => describeExercises(context),
  };
}

function describeSettingsState(context: EngineContext): unknown {
  const learner = context.requireLearner();

  return { values: learner.settings, sections: describeSettings() };
}

function changeSetting(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const group = readString(request, 'group') as SettingGroup;
  const key = readString(request, 'key');
  const { value } = request;
  const problem = validateSettingChange(group, key, value);

  if (problem) {
    throw new EngineFailure('invalid-request', problem);
  }

  learner.changeSettings(group, { [key]: value } as Partial<Settings[typeof group]>);
  const affectsLoadedContent = group === 'study' && key === 'levels';

  if (affectsLoadedContent) {
    context.ensureLevelsLoaded(learner.settings.study.levels);
  }

  return { values: learner.settings };
}

function describeProfiles(context: EngineContext): unknown {
  const learner = context.requireLearner();

  const profiles = learner.profiles.map(profile => {
    return { id: profile.id, name: profile.name, description: profile.description, isBuiltIn: isBuiltInProfile(profile.id) };
  });

  return { activeProfileId: learner.activeProfile.id, profiles };
}

function findProfile(context: EngineContext, id: string): TrainingProfile {
  const learner = context.requireLearner();
  const profile = learner.profiles.find(candidate => candidate.id === id);

  if (!profile) {
    throw new EngineFailure('invalid-request', `There is no session type "${id}".`);
  }

  return profile;
}

function activateProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const profile = findProfile(context, readString(request, 'id'));
  learner.activateProfile(profile.id);

  return describeProfiles(context);
}

function getProfile(context: EngineContext, request: EngineRequest): unknown {
  const profile = findProfile(context, readString(request, 'id'));

  return {
    profile,
    isBuiltIn: isBuiltInProfile(profile.id),
    categories: ALL_CATEGORIES.map(category => ({ value: category, label: CATEGORY_NAMES[category] })),
    skills: Object.entries(SKILL_NAMES).map(([value, label]) => ({ value, label })),
  };
}

function saveProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const changes = (request.profile ?? {}) as Partial<TrainingProfile>;
  const existing = learner.profiles.find(profile => profile.id === changes.id);
  const profile = createProfile({ ...existing, ...changes });
  const hasAllowedLength = profile.questionCount >= MINIMUM_QUESTION_COUNT && profile.questionCount <= MAXIMUM_QUESTION_COUNT;

  if (!hasAllowedLength) {
    throw new EngineFailure('invalid-request', `A session has ${MINIMUM_QUESTION_COUNT} to ${MAXIMUM_QUESTION_COUNT} questions.`);
  }

  learner.saveProfile(profile);

  return { profile };
}

function deleteProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const id = readString(request, 'id');

  if (isBuiltInProfile(id)) {
    throw new EngineFailure('invalid-request', 'Built-in session types cannot be deleted.');
  }

  learner.deleteProfile(id);
  const isDeletedProfileActive = learner.activeProfile.id === id;

  if (isDeletedProfileActive) {
    learner.activateProfile(learner.profiles[0].id);
  }

  return describeProfiles(context);
}

function describeExercises(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const { script } = learner.settings.study;

  return ALL_EXERCISES.map(exercise => {
    const suitsScript = exercise.scripts.includes(script);
    const canBeHeard = context.hasAudio || !exercise.needsAudio;

    return { ...presentExercise(exercise), isAvailable: suitsScript && canBeHeard };
  });
}
