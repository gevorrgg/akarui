/** A study session: starting it, moving through its steps, answering, rating and ending it. */
import type { KanjiLevel, Script } from '../../content/types.ts';
import { ALL_CATEGORIES } from '../../core/categories.ts';
import type { TrainingProfile } from '../../core/profiles.ts';
import { RandomSource } from '../../core/random.ts';
import { ALL_SKILLS } from '../../core/skills.ts';
import { ALL_EXERCISES } from '../../exercises/index.ts';
import { evaluateAnswer, evaluateGivingUp } from '../../questions/evaluateAnswer.ts';
import type { Answer } from '../../questions/types.ts';
import { Session } from '../../training/Session.ts';
import type { CommandTable, EngineContext, RunningSession } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalNumber, readOptionalStrings, readOptionalText, readRating } from '../requests.ts';
import { presentFeedback, presentStep, presentSummary } from './sessionPresentation.ts';

const MINIMUM_PRACTICE_QUESTIONS = 6;
const QUESTIONS_PER_CHOSEN_SYMBOL = 3;

export function createSessionCommands(context: EngineContext): CommandTable {
  return {
    'session.start': request => startSession(context, request),
    'session.continue': () => continueAfterIntroduction(context),
    'session.mark-known': () => markIntroducedAsKnown(context),
    'session.answer': request => answerQuestion(context, request),
    'session.rate': request => rateAnswer(context, request),
    'session.close': () => closeSession(context),
  };
}

function startSession(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const symbols = readOptionalStrings(request, 'symbols');
  const seed = readOptionalNumber(request, 'seed');
  const profile = focusProfile(context, request);
  const { study } = learner.settings;
  const onlyLevel = readOnlyLevel(request);
  const scope = onlyLevel === undefined ? { script: study.script, levels: study.levels } : { script: 'kanji' as const, levels: [onlyLevel] };

  const levelsToLoad = listLevelsForSession(context, profile, scope.script, scope.levels, symbols);
  context.ensureLevelsLoaded(levelsToLoad);

  const remainingToday = study.questionsPerDay - learner.getDay(context.now).answerCount;
  const questionCount = getQuestionCount(profile, remainingToday, symbols);
  const session = new Session({
    library: context.library,
    learner,
    profile,
    random: new RandomSource(seed),
    hasAudio: context.hasAudio,
    onlySymbols: symbols,
    onlyLevel,
    getNow: () => context.now,
  }, questionCount);

  context.drawing = null;
  context.running = { session, step: session.getNextStep(), judged: null };

  return presentStep(context, context.running);
}

/** A JLPT level (5 to 1) or 0 for kanji beyond it, when the session is about that level only. */
function readOnlyLevel(request: EngineRequest): KanjiLevel | undefined {
  if (request.level === undefined) {
    return undefined;
  }

  if (![5, 4, 3, 2, 1, 0].includes(request.level as number)) {
    throw new EngineFailure('invalid-request', 'A level is 5 to 1 for JLPT N5 to N1, or 0.');
  }

  return request.level as KanjiLevel;
}

/**
 * The session type to follow: the one in use, or another named by profileId, narrowed to one
 * category or one exercise when the learner started that directly.
 */
function focusProfile(context: EngineContext, request: EngineRequest): TrainingProfile {
  const learner = context.requireLearner();
  const profileId = readOptionalText(request, 'profileId');
  const category = readOptionalText(request, 'category');
  const exerciseId = readOptionalText(request, 'exerciseId');
  const base = profileId ? learner.profiles.find(profile => profile.id === profileId) : learner.activeProfile;

  if (!base) {
    throw new EngineFailure('invalid-request', `There is no session type "${profileId}".`);
  }

  if (request.level !== undefined) {
    // New and known kanji of the level, in the session type's mix; its own list or source does not apply.
    return { ...base, source: 'new-and-known', customSymbols: '' };
  }

  if (exerciseId) {
    const exercise = ALL_EXERCISES.find(candidate => candidate.id === exerciseId);

    if (!exercise) {
      throw new EngineFailure('invalid-request', `There is no exercise "${exerciseId}".`);
    }

    // Started by name, so the exercise runs even if it is switched off for automatic sessions.
    return {
      ...base,
      disabledExerciseIds: base.disabledExerciseIds.filter(id => id !== exerciseId),
      enabledSkills: [...ALL_SKILLS],
      recallShare: exercise.answerMode === 'recall' ? 100 : 0,
      exactQuestionCounts: { [exerciseId]: base.questionCount },
    };
  }

  if (category) {
    if (!(ALL_CATEGORIES as string[]).includes(category)) {
      throw new EngineFailure('invalid-request', `There is no kind of exercise "${category}".`);
    }

    const shares = Object.fromEntries(ALL_CATEGORIES.map(other => [other, other === category ? 100 : 0])) as TrainingProfile['categoryShares'];
    const inCategory = ALL_EXERCISES.filter(exercise => exercise.category === category).map(exercise => exercise.id);
    const allSwitchedOff = inCategory.every(id => base.disabledExerciseIds.includes(id));
    // Recall in a category of its own asks only from memory; elsewhere the session type's mix stays.
    const recallShare = category === 'recall' ? 100 : base.recallShare;

    return {
      ...base,
      categoryShares: shares,
      recallShare,
      exactQuestionCounts: {},
      disabledExerciseIds: allSwitchedOff ? base.disabledExerciseIds.filter(id => !inCategory.includes(id)) : base.disabledExerciseIds,
    };
  }

  return base;
}

function listLevelsForSession(
  context: EngineContext, profile: TrainingProfile, script: Script, levels: KanjiLevel[], symbols: string[] | undefined,
): KanjiLevel[] {
  const isPractisingChosenSymbols = symbols !== undefined;
  const isStudyingKanji = script === 'kanji';

  if (!isStudyingKanji && !isPractisingChosenSymbols) {
    return [];
  }

  const chosenSymbols = [...(symbols ?? []), ...profile.customSymbols];
  const levelsOfChosenSymbols = chosenSymbols.flatMap(symbol => context.library.getLevel(symbol) ?? []);

  return [...new Set([...levels, ...levelsOfChosenSymbols])];
}

/** How many questions to ask: a short round for chosen characters, otherwise what today allows. */
function getQuestionCount(profile: TrainingProfile, remainingToday: number, symbols?: string[]): number {
  if (symbols) {
    const questionsForChosenSymbols = Math.max(MINIMUM_PRACTICE_QUESTIONS, symbols.length * QUESTIONS_PER_CHOSEN_SYMBOL);

    return Math.min(profile.questionCount, questionsForChosenSymbols);
  }

  const isLimitReached = remainingToday <= 0;

  if (isLimitReached) {
    return profile.questionCount;
  }

  return Math.min(profile.questionCount, remainingToday);
}

function moveToNextStep(context: EngineContext, running: RunningSession): unknown {
  context.drawing = null;
  running.judged = null;
  running.step = running.session.getNextStep();

  return presentStep(context, running);
}

function continueAfterIntroduction(context: EngineContext): unknown {
  const running = context.requireSession();

  if (running.step.kind !== 'introduction') {
    throw new EngineFailure('invalid-request', 'Only an introduction can be continued. Answer the question instead.');
  }

  return moveToNextStep(context, running);
}

function markIntroducedAsKnown(context: EngineContext): unknown {
  const running = context.requireSession();
  const { step } = running;

  if (step.kind !== 'introduction') {
    throw new EngineFailure('invalid-request', 'Only a newly introduced character can be marked as known.');
  }

  running.session.markAsKnown(step.character);

  return moveToNextStep(context, running);
}

function answerQuestion(context: EngineContext, request: EngineRequest): unknown {
  const running = context.requireSession();
  const step = context.requireQuestionStep(running);

  if (running.judged) {
    throw new EngineFailure('invalid-request', 'This question has already been answered.');
  }

  const hasGivenUp = request.hasGivenUp === true;
  const milliseconds = Math.max(0, readOptionalNumber(request, 'milliseconds') ?? 0);
  const answer = (request.answer ?? null) as Answer;
  const evaluation = hasGivenUp ? evaluateGivingUp() : evaluateAnswer(step.question, answer);

  running.judged = { answer, evaluation, milliseconds, hasGivenUp };

  return presentFeedback(context, running.session, step, running.judged);
}

function rateAnswer(context: EngineContext, request: EngineRequest): unknown {
  const running = context.requireSession();
  const step = context.requireQuestionStep(running);
  const rating = readRating(request);
  const { judged } = running;

  if (!judged) {
    throw new EngineFailure('invalid-request', 'Answer the question before rating it.');
  }

  running.session.recordAnswer(step, judged.evaluation, rating, judged.milliseconds);

  return moveToNextStep(context, running);
}

/** Ends the session early. An answered question still counts, with the suggested rating. */
function closeSession(context: EngineContext): unknown {
  const { running } = context;

  if (!running) {
    return { kind: 'closed' };
  }

  const { session, step, judged } = running;
  const isQuestionJudged = step.kind === 'question' && judged !== null;

  if (isQuestionJudged) {
    const rating = session.suggestRating(step, judged.evaluation, judged.milliseconds);
    session.recordAnswer(step, judged.evaluation, rating, judged.milliseconds);
  }

  context.stopEverythingRunning();
  const hasAnswers = session.results.length > 0;
  const hasAlreadyEnded = step.kind === 'end';

  if (hasAnswers && !hasAlreadyEnded) {
    return { kind: 'summary', summary: presentSummary(context, session) };
  }

  return { kind: 'closed' };
}
