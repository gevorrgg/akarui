/** How the steps of a session, the feedback after an answer and the summary at the end are shown. */
import { ALL_CATEGORIES, CATEGORY_NAMES } from '../../core/categories.ts';
import { formatInterval } from '../../core/dates.ts';
import type { Settings } from '../../core/settings.ts';
import { chooseDrawingMode, getTolerance } from '../../questions/drawingJudge.ts';
import { isPassed } from '../../questions/evaluateAnswer.ts';
import type { DrawingQuestion, Evaluation, Question } from '../../questions/types.ts';
import type { QuestionStep, Session } from '../../training/Session.ts';
import type { EngineContext, JudgedAnswer, RunningSession } from '../EngineContext.ts';
import { collectQuestionResources, presentCard, presentReading, type ReadingPresentation } from '../presentation.ts';
import { ALL_RATINGS } from '../requests.ts';
import { describeHeadline, describeTone, describeTrapAdvice, presentExercise, RATING_LABELS } from '../wording.ts';

export function presentProgress(session: Session, judged: JudgedAnswer | null): unknown {
  const { answeredCount, totalCount } = session.progress;
  const shownCount = answeredCount + (judged ? 1 : 0);
  const share = shownCount / Math.max(1, totalCount);

  return { answeredCount: shownCount, totalCount, share, label: `${shownCount} / ${totalCount}` };
}

export function presentStep(context: EngineContext, running: RunningSession): unknown {
  const { session, step } = running;
  const progress = presentProgress(session, running.judged);
  const learner = context.requireLearner();
  const { playsAutomatically } = learner.settings.sound;

  if (step.kind === 'end') {
    context.running = null;

    return { kind: 'summary', summary: presentSummary(context, session) };
  }

  if (step.kind === 'introduction') {
    const card = presentCard(context.library, learner, step.character);

    return {
      kind: 'introduction',
      progress,
      label: `New ${step.character.script}`,
      title: 'Take a good look',
      card,
      speakNow: playsAutomatically ? card.mainSound : null,
    };
  }

  return presentQuestionStep(context, step, progress);
}

function presentQuestionStep(context: EngineContext, step: QuestionStep, progress: unknown): unknown {
  const learner = context.requireLearner();
  const { exercise, question, isRetry, reason } = step;
  const label = isRetry ? `${exercise.name} · once more, another way` : exercise.name;
  const drawing = question.kind === 'drawing' ? describeQuestionDrawing(context, question) : null;

  return {
    kind: 'question',
    progress,
    label,
    title: question.instruction,
    exercise: presentExercise(exercise),
    question,
    isRetry,
    reason,
    resources: collectQuestionResources(context.library, learner, question),
    drawing,
    speakNow: chooseOpeningSpeech(question, learner.settings),
  };
}

function describeQuestionDrawing(context: EngineContext, question: DrawingQuestion): unknown {
  const { drawing } = context.requireLearner().settings;
  const mode = chooseDrawingMode(question, drawing.judging);
  const tolerance = getTolerance(drawing.strictness, question.difficulty);

  return { mode, tolerance, isTraced: question.guidance === 'trace' };
}

/** A listening question is spoken at once; otherwise only sound that gives nothing away, and only if wanted. */
function chooseOpeningSpeech(question: Question, settings: Settings): string | null {
  const isListeningQuestion = 'prompt' in question && question.prompt.kind === 'audio';

  if (isListeningQuestion) {
    return question.speech ?? null;
  }

  const canSpeakAtOnce = question.opensWithSpeech === true && question.speech !== undefined;

  if (canSpeakAtOnce && settings.sound.playsAutomatically) {
    return question.speech!;
  }

  return null;
}

export function presentFeedback(context: EngineContext, session: Session, step: QuestionStep, judged: JudgedAnswer): unknown {
  const learner = context.requireLearner();
  const { question } = step;
  const { evaluation, hasGivenUp, milliseconds } = judged;
  const hasPassed = isPassed(evaluation);
  const { sound } = learner.settings;
  const suggestedRating = session.suggestRating(step, evaluation, milliseconds);
  const isOverrulableTyping = question.kind === 'typing' && question.canBeOverruled;
  const canBeOverruled = isOverrulableTyping && !hasPassed && !hasGivenUp;
  const ratings = hasPassed ? presentRatings(session, step) : [];

  const wasSpeechHeldBack = question.speech !== undefined && !question.opensWithSpeech;
  const speaksAfterAnswer = wasSpeechHeldBack && sound.playsAutomatically;

  return {
    score: evaluation.score,
    isPassed: hasPassed,
    tone: describeTone(evaluation),
    headline: describeHeadline(evaluation, hasGivenUp),
    note: evaluation.note || question.note || '',
    confusionText: hasPassed ? '' : describeConfusion(context, evaluation),
    trapAdvice: hasPassed ? '' : describeTrapAdvice(evaluation.traps),
    characterLine: presentCharacterLine(context, question.symbol),
    ratings,
    suggestedRating,
    canBeOverruled,
    reason: step.reason,
    speakNow: speaksAfterAnswer ? question.speech! : null,
    soundEffect: chooseSoundEffect(sound.playsEffects, hasPassed),
    evaluation,
    progress: presentProgress(session, judged),
  };
}

/** Each rating with when the character would come back after it. */
function presentRatings(session: Session, step: QuestionStep): unknown[] {
  return ALL_RATINGS.map(rating => {
    const intervalMilliseconds = session.predictNextInterval(step, rating);

    return { rating, label: RATING_LABELS[rating], intervalMilliseconds, intervalText: formatInterval(intervalMilliseconds) };
  });
}

function chooseSoundEffect(playsEffects: boolean, hasPassed: boolean): string | null {
  if (!playsEffects) {
    return null;
  }

  return hasPassed ? 'correct' : 'missed';
}

function describeConfusion(context: EngineContext, evaluation: Evaluation): string {
  const [firstConfusion] = evaluation.confusions;

  if (!firstConfusion) {
    return '';
  }

  const given = context.library.find(firstConfusion.given);

  if (!given) {
    return '';
  }

  const description = given.script === 'kanji' ? given.meanings[0] : given.romaji;

  return `You chose ${firstConfusion.given}: ${description}.`;
}

/** The character after an answer, with its meaning and the readings the learner chose to see. */
function presentCharacterLine(context: EngineContext, symbol: string): unknown {
  const learner = context.requireLearner();
  const character = context.library.get(symbol);
  const isKanji = character.script === 'kanji';
  const meaning = isKanji ? character.meanings.slice(0, 2).join(', ') : character.romaji;
  const preferred = learner.getPreferredReadings(symbol);
  const readings: ReadingPresentation[] = [];
  const onReading = preferred.on ?? character.onReadings[0];
  const kunReading = preferred.kun ?? character.kunReadings[0];

  if (isKanji && onReading) {
    readings.push(presentReading(onReading, 'on', false));
  }

  if (isKanji && kunReading) {
    readings.push(presentReading(kunReading, 'kun', false));
  }

  return { symbol, meaning, readings };
}

export function presentSummary(context: EngineContext, session: Session): unknown {
  const learner = context.requireLearner();
  const { results, introducedCharacters } = session;
  const firstAttempts = results.filter(result => !result.isRetry);
  const correctCount = firstAttempts.filter(result => result.isCorrect).length;
  const missedResults = results.filter(result => !result.isCorrect);
  const missedSymbols = [...new Set(missedResults.map(result => result.symbol))];

  if (results.length === 0) {
    const wantsOnlyMissed = learner.activeProfile.source === 'missed';

    return {
      isEmpty: true,
      title: wantsOnlyMissed ? 'No weak spots right now' : 'Nothing to ask',
      text: wantsOnlyMissed ? 'You have answered everything well lately.' : 'These settings leave no question that fits. Try another session or more levels.',
      newSymbols: [],
      missedSymbols: [],
      categories: [],
    };
  }

  const hasMissedNothing = missedSymbols.length === 0;

  return {
    isEmpty: false,
    title: `${correctCount} of ${firstAttempts.length} right`,
    text: hasMissedNothing ? 'Nothing missed. Well done.' : 'What you missed will come back soon.',
    newSymbols: introducedCharacters.map(character => character.symbol),
    missedSymbols,
    categories: summarizeCategories(firstAttempts),
  };
}

/** How each kind of question went, for the kinds that were asked. */
function summarizeCategories(firstAttempts: Session['results']): unknown[] {
  const practisedCategories = ALL_CATEGORIES.filter(category => {
    return firstAttempts.some(result => result.exercise.category === category);
  });

  return practisedCategories.map(category => {
    const answers = firstAttempts.filter(result => result.exercise.category === category);
    const rightCount = answers.filter(result => result.isCorrect).length;

    return { category, name: CATEGORY_NAMES[category], rightCount, answerCount: answers.length };
  });
}
