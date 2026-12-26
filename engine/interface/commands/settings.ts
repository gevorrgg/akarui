/** The learner's settings and session types (profiles), and the exercises a session may use. */
import { ALL_CATEGORIES, CATEGORY_DESCRIPTIONS, CATEGORY_NAMES } from '../../core/categories.ts';
import { createBuiltInProfiles, createProfile, isBuiltInProfile, type TrainingProfile } from '../../core/profiles.ts';
import { ALL_SKILLS } from '../../core/skills.ts';
import type { Settings } from '../../core/settings.ts';
import { SKILL_NAMES } from '../../core/skills.ts';
import { ALL_EXERCISES } from '../../exercises/index.ts';
import { isCoreExercise } from '../../training/learningPlan.ts';
import { advanceStudyRoute } from '../../training/studyRoute.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readString } from '../requests.ts';
import { describeSettings, validateSettingChange, type SettingGroup } from '../settingsSchema.ts';
import { presentExercise } from '../wording.ts';

const MINIMUM_QUESTION_COUNT = 1;
const MAXIMUM_QUESTION_COUNT = 200;
const MAXIMUM_NAME_LENGTH = 40;
const MAXIMUM_SHARE = 100;
const MAXIMUM_STROKES = 24;
const MAXIMUM_EXACT_COUNT = 50;
/** The choices of a session type, as every app shows them. */
const PROFILE_CHOICES = {
  difficulty: [
    { value: 'adaptive', label: 'Adapts to you' }, { value: 'easy', label: 'Easy' }, { value: 'normal', label: 'Normal' }, { value: 'hard', label: 'Hard' },
  ],
  source: [
    { value: 'new-and-known', label: 'My level, new and known' }, { value: 'known', label: 'Known ones only' },
    { value: 'missed', label: 'Ones I miss' }, { value: 'custom', label: 'My own list' },
  ],
  order: [
    { value: 'recommended', label: 'As taught in schools' }, { value: 'frequency', label: 'Most used first' }, { value: 'strokes', label: 'Fewest strokes first' },
  ],
  frequency: [{ value: 'rarely', label: 'Rarely' }, { value: 'normal', label: 'Normally' }, { value: 'often', label: 'Often' }],
};
const DIFFICULTIES = PROFILE_CHOICES.difficulty.map(choice => choice.value);
const SOURCES = PROFILE_CHOICES.source.map(choice => choice.value);
const ORDERS = PROFILE_CHOICES.order.map(choice => choice.value);
const FREQUENCIES = PROFILE_CHOICES.frequency.map(choice => choice.value);
const KANJI = /[\u4e00-\u9fff]/gu;

export function createSettingsCommands(context: EngineContext): CommandTable {
  return {
    settings: () => describeSettingsState(context),
    'settings.change': request => changeSetting(context, request),
    profiles: () => describeProfiles(context),
    'profile.activate': request => activateProfile(context, request),
    'profile.get': request => getProfile(context, request),
    'profile.save': request => saveProfile(context, request),
    'profile.delete': request => deleteProfile(context, request),
    'profile.copy': request => copyProfile(context, request),
    exercises: () => describeExercises(context),
    'exercise.prefer': request => preferExercise(context, request),
    'exercises.preferences': request => changeExercisePreferences(context, request),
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

  // A deliberate choice on Learn ends automatic progression without granting any credit.
  // Library selection is a separate, read-only request and never comes through here.
  const choosesScript = group === 'study' && key === 'script';
  const changes = choosesScript ? { script: value, followsKanaCourse: false } : { [key]: value };
  learner.changeSettings(group, changes as Partial<Settings[typeof group]>);
  if (group === 'study' && key === 'kanaGroups') {
    advanceStudyRoute(learner);
  }

  const affectsLoadedContent = group === 'study' && key === 'levels';

  if (affectsLoadedContent) {
    context.ensureStudyLevelsLoaded();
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
  // Built-in types can be edited. Custom types have no fixed preset, so use the balanced starting mix.
  const original = createBuiltInProfiles().find(preset => preset.id === profile.id);
  const { recallShare, categoryShares } = original ?? createProfile({});

  return {
    profile,
    isBuiltIn: original !== undefined,
    recommended: { recallShare, categoryShares },
    categories: ALL_CATEGORIES.map(category => ({ value: category, label: CATEGORY_NAMES[category], description: CATEGORY_DESCRIPTIONS[category] })),
    skills: Object.entries(SKILL_NAMES).map(([value, label]) => ({ value, label })),
    choices: PROFILE_CHOICES,
  };
}

/** Changes a session type that exists; new ones are made with profile.copy. */
function saveProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const changes = (request.profile ?? {}) as Partial<TrainingProfile>;
  const existing = findProfile(context, typeof changes.id === 'string' ? changes.id : '');
  const profile = createProfile({ ...existing, ...changes });
  const problem = findProfileProblem(profile);

  if (problem) {
    throw new EngineFailure('invalid-request', problem);
  }

  profile.name = profile.name.trim();
  profile.customSymbols = (profile.customSymbols.match(KANJI) ?? []).join('');
  learner.saveProfile(profile, context.now);

  return { profile };
}

/** A new session type like an existing one, which becomes the one in use. */
function copyProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const original = findProfile(context, readString(request, 'id'));
  const takenIds = new Set(learner.profiles.map(profile => profile.id));
  let id = `profile-${context.now.toString(36)}`;

  for (let suffix = 2; takenIds.has(id); suffix += 1) {
    id = `profile-${context.now.toString(36)}-${suffix}`;
  }

  const name = `${original.name} copy`.slice(0, MAXIMUM_NAME_LENGTH);
  const copy = createProfile({ ...original, id, name, description: 'Your own mix' });
  learner.saveProfile(copy, context.now);
  learner.activateProfile(copy.id);

  return { ...(describeProfiles(context) as object), profile: copy };
}

function isWholeNumberIn(value: unknown, minimum: number, maximum: number): boolean {
  return typeof value === 'number' && Number.isInteger(value) && value >= minimum && value <= maximum;
}

/** Rejects a session type no session could follow, so a bug in an app cannot store one. */
export function findProfileProblem(profile: TrainingProfile, allowRetiredExercises = false): string | null {
  const exerciseIds = new Set(ALL_EXERCISES.map(exercise => exercise.id));
  const acceptsExercise = (id: string) => typeof id === 'string' && (allowRetiredExercises || exerciseIds.has(id));
  const shares = ALL_CATEGORIES.map(category => profile.categoryShares?.[category]);
  const hasKnownCategories = Object.keys(profile.categoryShares ?? {}).every(category => (ALL_CATEGORIES as string[]).includes(category));

  if (typeof profile.name !== 'string' || profile.name.trim() === '' || profile.name.trim().length > MAXIMUM_NAME_LENGTH) {
    return `A session type needs a name of 1 to ${MAXIMUM_NAME_LENGTH} characters.`;
  }

  if (!isWholeNumberIn(profile.questionCount, MINIMUM_QUESTION_COUNT, MAXIMUM_QUESTION_COUNT)) {
    return `A session has ${MINIMUM_QUESTION_COUNT} to ${MAXIMUM_QUESTION_COUNT} questions.`;
  }

  if (!hasKnownCategories || !shares.every(share => isWholeNumberIn(share, 0, MAXIMUM_SHARE))) {
    return `Each kind of exercise has a share from 0 to ${MAXIMUM_SHARE}.`;
  }

  if (shares.every(share => share === 0)) {
    return 'At least one kind of exercise must be part of the session.';
  }

  if (!isWholeNumberIn(profile.recallShare, 0, 100)) {
    return 'Recall from memory is a share from 0 to 100.';
  }

  if (!DIFFICULTIES.includes(profile.difficulty) || !SOURCES.includes(profile.source) || !ORDERS.includes(profile.order)) {
    return 'The difficulty, the characters or their order is not one the engine knows.';
  }

  if (!isWholeNumberIn(profile.maximumStrokes, 0, MAXIMUM_STROKES)) {
    return `The most strokes is 0 (no limit) to ${MAXIMUM_STROKES}.`;
  }

  if (typeof profile.adaptsToWeakSkills !== 'boolean' || typeof profile.skipsMastered !== 'boolean' || typeof profile.customSymbols !== 'string') {
    return 'A session type has a value of the wrong kind.';
  }

  const skills = profile.enabledSkills;

  if (!Array.isArray(skills) || skills.length === 0 || !skills.every(skill => ALL_SKILLS.includes(skill))) {
    return 'Choose at least one skill.';
  }

  const disabledIds = profile.disabledExerciseIds;

  if (!Array.isArray(disabledIds) || !disabledIds.every(acceptsExercise)) {
    return 'Some exercises are not ones the engine knows.';
  }

  const frequencies = Object.entries(profile.exerciseFrequencies ?? {});

  if (!frequencies.every(([id, frequency]) => acceptsExercise(id) && FREQUENCIES.includes(frequency))) {
    return 'An exercise comes rarely, normally or often.';
  }

  const exactCounts = Object.entries(profile.exactQuestionCounts ?? {});

  if (!exactCounts.every(([id, count]) => acceptsExercise(id) && isWholeNumberIn(count, 0, MAXIMUM_EXACT_COUNT))) {
    return `An exercise can always be included 0 to ${MAXIMUM_EXACT_COUNT} times.`;
  }

  return null;
}

function deleteProfile(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const id = readString(request, 'id');

  if (isBuiltInProfile(id)) {
    throw new EngineFailure('invalid-request', 'Built-in session types cannot be deleted.');
  }

  learner.deleteProfile(id, context.now);

  return describeProfiles(context);
}

function describeExercises(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const { script } = learner.settings.study;

  return ALL_EXERCISES.map(exercise => {
    const suitsScript = exercise.scripts.includes(script);
    const canBeHeard = context.hasAudio || !exercise.needsAudio;

    const isCore = isCoreExercise(exercise.id, script);

    return { ...presentExercise(exercise), isCore, isAvailable: suitsScript && canBeHeard, suitsScript, canBeHeard, preference: getPreference(learner.settings, exercise.id) };
  });
}

function getPreference(settings: Settings, id: string): 'like' | 'dislike' | 'neutral' {
  if (settings.exercises.liked.includes(id)) {
    return 'like';
  }

  return settings.exercises.disliked.includes(id) ? 'dislike' : 'neutral';
}

/** Likes, dislikes or neither; one exercise cannot be both. Answers with the exercises. */
function preferExercise(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const id = readString(request, 'id');
  const preference = readString(request, 'preference');

  if (!ALL_EXERCISES.some(exercise => exercise.id === id)) {
    throw new EngineFailure('invalid-request', `There is no exercise "${id}".`);
  }

  if (!['like', 'dislike', 'neutral'].includes(preference)) {
    throw new EngineFailure('invalid-request', 'An exercise is liked, disliked or neutral.');
  }

  const { liked, disliked } = learner.settings.exercises;
  learner.changeSettings('exercises', {
    liked: [...liked.filter(other => other !== id), ...(preference === 'like' ? [id] : [])],
    disliked: [...disliked.filter(other => other !== id), ...(preference === 'dislike' ? [id] : [])],
  });

  return describeExercises(context);
}

/** How likes and dislikes shape automatic sessions. Answers with all settings values. */
function changeExercisePreferences(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const changes: Partial<Settings['exercises']> = {};

  if (request.dislikedHandling !== undefined) {
    if (request.dislikedHandling !== 'less' && request.dislikedHandling !== 'exclude') {
      throw new EngineFailure('invalid-request', 'Disliked exercises come less often or not at all.');
    }

    changes.dislikedHandling = request.dislikedHandling;
  }

  if (request.favorsLiked !== undefined) {
    if (typeof request.favorsLiked !== 'boolean') {
      throw new EngineFailure('invalid-request', 'favorsLiked is true or false.');
    }

    changes.favorsLiked = request.favorsLiked;
  }

  learner.changeSettings('exercises', changes);

  return { values: learner.settings };
}
