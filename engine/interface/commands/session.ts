/** A study session: starting it, moving through its steps, answering and ending it. */
import type { KanjiLevel, Script } from '../../content/types.ts';
import { ALL_CATEGORIES } from '../../core/categories.ts';
import type { TrainingProfile } from '../../core/profiles.ts';
import { RandomSource } from '../../core/random.ts';
import { ALL_SKILLS } from '../../core/skills.ts';
import { ALL_EXERCISES } from '../../exercises/index.ts';
import { evaluateAnswer, evaluateGivingUp } from '../../questions/evaluateAnswer.ts';
import type { Answer } from '../../questions/types.ts';
import { suggestRating } from '../../training/answerReviews.ts';
import { focusedExercises } from '../../training/focusedExercises.ts';
import { DifficultPractice } from '../../training/DifficultPractice.ts';
import { Exam } from '../../training/Exam.ts';
import { createAutomaticSession, extraPractice } from '../../training/automaticCourse.ts';
import { dictionaryText } from './wordBrowser.ts';
import { lessonPractice } from './wordLessons.ts';
import { WordPractice } from '../../training/WordPractice.ts';
import { resolvePractice } from './quickPractice.ts';
import { examOptions, startExam } from './exams.ts';
import { Session, type QuestionStep } from '../../training/Session.ts';
import { questionTargets } from '../../training/questionTargets.ts';
import { advanceStudyRoute } from '../../training/studyRoute.ts';
import type { CommandTable, EngineContext, JudgedAnswer, RunningSession } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalNumber, readOptionalStrings, readOptionalText } from '../requests.ts';
import { getKanjiLesson } from './decks.ts';
import { canBeOverruled, presentFeedback, presentStep, presentSummary } from './sessionPresentation.ts';

const MINIMUM_PRACTICE_QUESTIONS = 6;
const QUESTIONS_PER_CHOSEN_SYMBOL = 3;

export function createSessionCommands(context: EngineContext): CommandTable {
  return {
    'exam.options': request => examOptions(context, request),
    'session.start': request => startSession(context, request),
    'session.continue': request => continueSession(context, request),
    'session.mark-known': () => markCurrentTargetAsKnown(context),
    'session.answer': request => answerQuestion(context, request),
    'session.close': () => closeSession(context),
  };
}

function startSession(context: EngineContext, original: EngineRequest): unknown {
  const learner = context.requireLearner();
  const seed = readOptionalNumber(original, 'seed');
  const request = resolvePractice(context, original);
  const wordId = readOptionalText(request, 'wordId');
  const wordDeckId = readOptionalText(request, 'wordDeckId');
  if (wordId) request.words = [dictionaryText(context, wordId)];
  if (wordDeckId) request.words = lessonPractice(context, wordDeckId, request.difficultOnly === true);
  if (request.examMistakes && context.lastExam?.missedWords?.length) request.words = context.lastExam.missedWords;
  const isExam = Boolean(request.exam || request.retake);
  const session = isExam ? startExam(context, request, seed) : startPractice(context, request, seed);
  context.lastMissedWords.clear();
  const learnedBefore = new Set(learner.introducedSymbols.filter(symbol => learner.getProgress(symbol)?.learnedAt != null));
  const automatic = !isExam && !request.extraPractice && !request.quickId && !request.symbols && !request.words && !request.compare
    && !request.examMistakes && !request.category && !request.exerciseId && request.level === undefined;

  context.drawing = null;
  context.running = {
    emptyText: readOptionalText(request, 'emptyText'),
    session, step: session.getNextStep(), completedUngradedSteps: 0, markedKnownCount: 0, judged: null, startedAt: context.now, learnedBefore, automatic,
    isQuick: Boolean(request.extraPractice || request.quickId || request.words || request.compare || request.examMistakes),
  };
  return presentStep(context, context.running);
}

function startPractice(context: EngineContext, request: EngineRequest, seed?: number) {
  const learner = context.requireLearner();
  const compare = readOptionalStrings(request, 'compare');
  const words = readOptionalStrings(request, 'words');
  if (words) context.ensureSymbolsLoaded(words.flatMap(word => [...word]));
  const symbols = request.examMistakes && !words ? context.lastExam?.missed : compare ?? readOptionalStrings(request, 'symbols');
  if (request.examMistakes && !words?.length && !symbols?.length) throw new EngineFailure('invalid-request', 'No mistakes to practise.');
  if (compare) {
    const [first, second] = compare.map(symbol => context.findCharacter(symbol));
    if (compare.length !== 2 || first === second || first.script !== second.script) {
      throw new EngineFailure('invalid-request', 'Compare two different symbols in one script.');
    }
    request = { ...request, exerciseId: first.script === 'kanji' ? 'kanji-meaning' : 'kana-romaji' };
  }
  const profile = focusProfile(context, request);
  const { study } = learner.settings;
  const onlyLevel = readOnlyLevel(request);
  const scope = onlyLevel === undefined ? { script: study.script, levels: study.levels } : { script: 'kanji' as const, levels: [onlyLevel] };

  const levelsToLoad = listLevelsForSession(context, profile, scope.script, scope.levels, symbols);
  context.ensureStudyLevelsLoaded(levelsToLoad);

  const remainingToday = study.questionsPerDay - learner.getDay(context.now).answerCount;
  const direct = request.quickId || request.exerciseId || request.category || words;
  const questionCount = direct ? profile.questionCount : getQuestionCount(profile, remainingToday, symbols);
  const options = {
    library: context.library,
    learner,
    profile: request.quickId && request.category
      ? focusedExercises(profile, String(request.quickId), scope.script, questionCount, context.hasAudio) : profile,
    random: new RandomSource(seed),
    hasAudio: context.hasAudio,
    onlySymbols: symbols,
    contrastPair: compare,
    getKanjiLesson: (symbol: string) => getKanjiLesson(context, symbol),
    onlyLevel,
    includesExtraExercises: request.category !== undefined || request.exerciseId !== undefined,
    getNow: () => context.now,
  };
  if (request.quickId === 'words' || words) {
    if (words && (request.wordDeckId || request.wordId || request.examMistakes)) {
      const length = Math.min(questionCount, words.length === 1 ? 1 : words.length * 3);
      return new WordPractice(options, length, words, 'lesson');
    }
    const correction = words?.length && words.every(text => context.lastMissedWords.has(text));
    const collection = words && (request.quickId || correction);
    return new WordPractice(options, questionCount, words, collection ? 'collection' : 'general');
  }

  // Kanji have several pronunciations. Introduce a readable word before asking for its sound,
  // even when there are no scheduled word reviews or previously introduced words.
  if (request.quickId === 'listening' && scope.script === 'kanji') {
    const listening = new WordPractice(options, questionCount, undefined, 'listening');
    if (listening.progress.totalCount) return listening;
  }

  if ((request.quickId && symbols) || request.examMistakes) {
    return new DifficultPractice(options, questionCount);
  }
  if (!direct && !symbols && onlyLevel === undefined) {
    return request.extraPractice === true ? extraPractice(options) : createAutomaticSession(options, questionCount);
  }
  return new Session(options, compare ? 6 : questionCount);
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
  const selected = profileId ? learner.profiles.find(profile => profile.id === profileId) : learner.activeProfile;

  if (!selected) {
    throw new EngineFailure('invalid-request', `There is no session type "${profileId}".`);
  }

  const useFamiliar = request.quickId && learner.introducedSymbols.some(symbol =>
    context.library.find(symbol)?.script === learner.settings.study.script);
  const base = request.quickId || request.compare || request.examMistakes
    ? { ...selected, source: useFamiliar ? 'known' as const : 'new-and-known' as const, skipsMastered: false, enabledSkills: [...ALL_SKILLS],
        customSymbols: '', exactQuestionCounts: {}, questionCount: request.compare ? 6 : selected.questionCount }
    : selected;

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
    if (request.quickId === 'characters' && learner.settings.study.script === 'kanji') {
      shares.recognition = 55;
      shares.reading = 45;
    }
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
  if (running.step.kind !== 'question' || running.step.introductionCheck || !running.judged) {
    running.completedUngradedSteps += 1;
  }
  context.drawing = null;
  running.judged = null;
  running.step = running.session.getNextStep();

  if (running.step.kind === 'end' && running.automatic) {
    advanceStudyRoute(context.requireLearner());
  }

  return presentStep(context, running);
}

/** After a card, or after an answer. The engine rates the answer; "wasRight" says that a typed one was right after all. */
function continueSession(context: EngineContext, request: EngineRequest): unknown {
  const running = context.requireSession();
  const { step, judged } = running;

  if (step.kind === 'question') {
    if (!judged) {
      throw new EngineFailure('invalid-request', 'Answer the question before going on.');
    }

    recordAnswer(context, running, step, judged, request.wasRight === true);
  }

  return moveToNextStep(context, running);
}

function recordAnswer(context: EngineContext, { session }: RunningSession, step: QuestionStep, judged: JudgedAnswer, wasRight: boolean): void {
  if (session instanceof Exam) {
    session.score(step, judged);
    return;
  }
  const { evaluation, milliseconds } = judged;

  if (wasRight && (step.introductionCheck || !canBeOverruled(step.question, judged))) {
    throw new EngineFailure('invalid-request', 'Only a typed answer can be right after all.');
  }

  const rating = suggestRating(context.requireLearner(), step.exercise, evaluation, milliseconds, wasRight);
  session.recordAnswer(step, evaluation, rating, milliseconds, judged.hasGivenUp);
}

/** Do not accept a client-supplied identity, change a graded answer or skip an exam question. */
function markCurrentTargetAsKnown(context: EngineContext): unknown {
  const running = context.requireSession();
  const { step, session } = running;

  if (session instanceof Exam || running.judged) {
    throw new EngineFailure('invalid-request', 'Only unanswered practice items can be marked as known.');
  }
  if (step.kind === 'introduction') {
    session.markAsKnown(step.character);
  } else if (step.kind === 'word-introduction') {
    session.markWordAsKnown(step.word);
  } else if (step.kind === 'question') {
    const target = questionTargets(step.question, step.exercise.id);
    if ('texts' in target) throw new EngineFailure('invalid-request', 'Choose a single character or word.');
    if (target.kind === 'word') {
      const word = context.library.findWord(target.text);
      if (!word) throw new EngineFailure('invalid-request', 'No word to mark as known.');
      if (!step.introductionCheck) session.dismissGradedQuestion();
      session.markWordAsKnown(word);
    } else {
      const character = context.findCharacter(target.text);
      if (!step.introductionCheck) session.dismissGradedQuestion();
      session.markAsKnown(character);
    }
  } else {
    throw new EngineFailure('invalid-request', 'The session has ended.');
  }

  running.markedKnownCount++;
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

  if (step.isExam && step.question.kind === 'pairing' && evaluation.score < 1) evaluation.score = 0;
  running.judged = { answer, evaluation, milliseconds, hasGivenUp };

  return presentFeedback(context, running, step, running.judged);
}

/** Ends the session early. An answered question still counts. */
function closeSession(context: EngineContext): unknown {
  const { running } = context;

  if (!running) {
    return { kind: 'closed' };
  }

  const { session, step, judged } = running;

  if (step.kind === 'question' && judged) {
    recordAnswer(context, running, step, judged, false);
  }

  context.running = null;
  context.drawing = null;
  if (session instanceof Exam) return { kind: 'closed' };
  if (running.automatic) advanceStudyRoute(context.requireLearner());
  const hasAnswers = session.results.length > 0;
  const hasAlreadyEnded = step.kind === 'end';

  if (hasAnswers && !hasAlreadyEnded) {
    return { kind: 'summary', summary: presentSummary(context, session, running) };
  }

  return { kind: 'closed' };
}
