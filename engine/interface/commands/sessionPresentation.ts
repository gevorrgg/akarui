/** How the steps of a session, the feedback after an answer and the summary at the end are shown. */
import { getDisplayedReadings } from '../../content/ContentLibrary.ts';
import { ALL_CATEGORIES, CATEGORY_NAMES } from '../../core/categories.ts';
import { withoutOkuriganaDot } from '../../core/kana.ts';
import type { Settings } from '../../core/settings.ts';
import { getWordSpeech } from '../../core/speech.ts';
import { chooseDrawingMode, getTolerance } from '../../questions/drawingJudge.ts';
import { isPassed } from '../../questions/evaluateAnswer.ts';
import type { DrawingQuestion, Evaluation, Question } from '../../questions/types.ts';
import type { QuestionStep, Session } from '../../training/Session.ts';
import type { EngineContext, JudgedAnswer, RunningSession } from '../EngineContext.ts';
import { getMainSoundOf, presentCardToStudy, presentWord } from '../presentation.ts';
import { collectQuestionResources } from '../questionResources.ts';
import { describeTrapAdvice, presentExercise } from '../wording.ts';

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
    // Whatever the card hides later, everything that will be asked must be seen here once.
    const card = { ...presentCardToStudy(context.library, learner, step.character), showsMeaning: true, showsReadings: true };

    return {
      kind: 'introduction',
      progress,
      label: `New ${step.character.script}`,
      title: 'Take a good look',
      card,
      speakNow: playsAutomatically ? card.mainSound : null,
    };
  }

  if (step.kind === 'word-introduction') {
    return {
      kind: 'word-introduction',
      progress,
      label: 'New word',
      title: 'Take a good look',
      word: presentWord(step.word),
      speakNow: playsAutomatically ? step.word.reading : null,
    };
  }

  return presentQuestionStep(context, step, progress);
}

function presentQuestionStep(context: EngineContext, step: QuestionStep, progress: unknown): unknown {
  const learner = context.requireLearner();
  const { exercise, question, isRetry } = step;
  const drawing = question.kind === 'drawing' ? describeQuestionDrawing(context, question) : null;

  return {
    kind: 'question',
    progress,
    title: question.instruction,
    exercise: presentExercise(exercise),
    question,
    isRetry,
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

/** A typed answer can be right in a way the engine does not know. Giving up cannot. */
export function canBeOverruled(question: Question, { evaluation, hasGivenUp }: JudgedAnswer): boolean {
  return question.kind === 'typing' && !isPassed(evaluation) && !hasGivenUp;
}

export function presentFeedback(context: EngineContext, session: Session, question: Question, judged: JudgedAnswer): unknown {
  const { sound } = context.requireLearner().settings;
  const { evaluation } = judged;
  const hasPassed = isPassed(evaluation);
  const correctAnswer = presentCorrectAnswer(context, question);

  return {
    score: evaluation.score,
    isPassed: hasPassed,
    correctAnswer,
    explanation: hasPassed ? '' : explainMiss(context, question, evaluation),
    canBeOverruled: canBeOverruled(question, judged),
    speakNow: sound.playsAutomatically ? correctAnswer.speech : null,
    soundEffect: chooseSoundEffect(sound.playsEffects, hasPassed),
    evaluation,
    progress: presentProgress(session, judged),
  };
}

/** The one line below the right answer: what went wrong, or else what helps to remember it. */
function explainMiss(context: EngineContext, question: Question, evaluation: Evaluation): string {
  return evaluation.note || describeConfusion(context, evaluation) || describeTrapAdvice(evaluation.traps) || question.note || '';
}

export interface CorrectAnswerPresentation {
  /** The word or the character the question was about. */
  text: string;
  reading: string;
  meaning: string;
  speech: string;
}

function presentCorrectAnswer(context: EngineContext, question: Question): CorrectAnswerPresentation {
  const learner = context.requireLearner();
  const { library } = context;
  const word = question.wordText === undefined ? undefined : library.findWord(question.wordText);

  if (word) {
    const reading = word.reading === word.text ? '' : word.reading;

    return { text: word.text, reading, meaning: word.meanings.slice(0, 2).join(', '), speech: question.speech ?? getWordSpeech(word) };
  }

  const character = library.get(question.symbol);
  const speech = question.speech ?? getMainSoundOf(library, learner, character);

  if (character.script !== 'kanji') {
    return { text: character.symbol, reading: '', meaning: character.romaji, speech };
  }

  if (question.kind === 'typing' && question.input === 'number') {
    return { text: character.symbol, reading: '', meaning: `${question.solution} strokes`, speech };
  }

  const { on, kun } = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol));
  const askedReading = { onyomi: on, kunyomi: kun }[question.skill as string] ?? null;
  const reading = askedReading ? withoutOkuriganaDot(askedReading) : '';

  return { text: character.symbol, reading, meaning: character.meanings.slice(0, 2).join(', '), speech };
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

export function presentSummary(context: EngineContext, session: Session): unknown {
  const learner = context.requireLearner();
  const { results, introducedCharacters, introducedWords } = session;
  const firstAttempts = results.filter(result => !result.isRetry);
  const correctCount = firstAttempts.filter(result => result.isCorrect).length;
  const missedResults = results.filter(result => !result.isCorrect);
  // The kana an everyday word begins with was not what was missed.
  const missedSymbols = [...new Set(missedResults.filter(({ exercise }) => !exercise.isAboutEverydayWords).map(result => result.symbol))];

  if (results.length === 0) {
    const wantsOnlyMissed = learner.activeProfile.source === 'missed';

    return {
      isEmpty: true,
      title: wantsOnlyMissed ? 'No weak spots right now' : 'Nothing to ask',
      text: wantsOnlyMissed ? 'You have answered everything well lately.' : 'These settings leave no question that fits. Try another session or more levels.',
      newSymbols: [],
      newWords: [],
      missedSymbols: [],
      categories: [],
    };
  }

  const hasMissedNothing = missedResults.length === 0;

  return {
    isEmpty: false,
    title: `${correctCount} of ${firstAttempts.length} right`,
    text: hasMissedNothing ? 'Nothing missed. Well done.' : 'What you missed will come back soon.',
    newSymbols: introducedCharacters.map(character => character.symbol),
    newWords: introducedWords.map(word => word.text),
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
