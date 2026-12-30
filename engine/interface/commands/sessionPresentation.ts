/** How the steps of a session, the feedback after an answer and the summary at the end are shown. */
import { getDisplayedReadings } from '../../content/ContentLibrary.ts';
import { ALL_CATEGORIES, CATEGORY_NAMES } from '../../core/categories.ts';
import { normalizeReading, withoutOkuriganaDot } from '../../core/kana.ts';
import type { Settings } from '../../core/settings.ts';
import { getAllReadings } from '../../exercises/readings.ts';
import { isPassed } from '../../questions/evaluateAnswer.ts';
import type { Evaluation, Question } from '../../questions/types.ts';
import type { QuestionStep, Session } from '../../training/Session.ts';
import { describeKanaContrast, recentKanaContrast } from '../../training/kanaContrast.ts';
import { DifficultPractice } from '../../training/DifficultPractice.ts';
import { WordPractice } from '../../training/WordPractice.ts';
import { Exam } from '../../training/Exam.ts';
import { finishExam, elapsedTime } from './exams.ts';
import { countNewlyReadable } from './statistics.ts';
import type { EngineContext, JudgedAnswer, RunningSession, PracticeFlow } from '../EngineContext.ts';
import { getMainSoundOf, presentCardToStudy, presentKanaWord, presentWord } from '../presentation.ts';
import { markState, questionMarks } from '../markPresentation.ts';
import { collectQuestionResources } from '../questionResources.ts';
import { describeTrapAdvice, presentExercise } from '../wording.ts';
import { describeQuestionDrawing } from './drawing.ts';
import { courseFocus } from './homePreview.ts';

/** Count visible steps, not just graded reviews. Feedback previews the just-completed
 * step; Continue commits it once. An introduction never changes the daily goal. */
function presentProgress({ session, step, judged, completedUngradedSteps }: RunningSession) {
  const graded = session.progress;
  const pending = session instanceof Exam ? 0 : session.pendingIntroductions;
  const currentCheck = step.kind === 'question' && step.introductionCheck ? 1 : 0;
  const totalCount = graded.totalCount + completedUngradedSteps + pending + currentCheck;
  const answeredCount = graded.answeredCount + completedUngradedSteps + (judged ? 1 : 0);
  const share = answeredCount / Math.max(1, totalCount);

  return { answeredCount, totalCount, share, label: `${answeredCount} / ${totalCount}` };
}

/** The host starts this delay on first display, never while the engine is still working. */
function introductionSpeech(enabled: boolean, speech: string | null) {
  return enabled && speech ? { speakNow: speech, speakAfterMs: 500 } : { speakNow: null };
}

export function presentStep(context: EngineContext, running: RunningSession): unknown {
  const { session, step } = running;
  const progress = presentProgress(running);
  const learner = context.requireLearner();
  const { playsAutomatically } = learner.settings.sound;

  if (step.kind === 'end') {
    context.running = null;

    const summary = session instanceof Exam ? finishExam(context, session, running.startedAt) : presentSummary(context, session, running);
    return { kind: 'summary', summary };
  }

  if (step.kind === 'introduction') {
    // Whatever the card hides later, everything that will be asked must be seen here once.
    const card = { ...presentCardToStudy(context.library, learner, step.character), showsMeaning: true, showsReadings: true };
    const contrast = running.automatic ? recentKanaContrast(context.library, learner, step.character, context.now) : undefined;

    return {
      kind: 'introduction',
      mark: markState(learner, 'character', step.character.symbol),
      progress,
      label: `New ${step.character.script}`,
      title: contrast ? describeKanaContrast(step.character, contrast) : 'Take a good look',
      card,
      ...introductionSpeech(playsAutomatically && !step.repeatsCheck, card.mainSound),
    };
  }

  if (step.kind === 'word-introduction') {
    const word = !(session instanceof Exam) && session.script === 'kanji' ? presentWord(step.word) : presentKanaWord(step.word);
    const kanji = [...new Set(step.word.text)].flatMap(symbol => {
      const card = context.library.find(symbol);
      return card?.script === 'kanji' && card.meanings.length ? [{ symbol, meaning: card.meanings[0] }] : [];
    });
    return {
      kind: 'word-introduction',
      mark: markState(learner, 'word', step.word.text),
      progress,
      label: 'New word',
      title: 'Take a good look',
      word: kanji.length ? { ...word, kanji } : word,
      ...introductionSpeech(playsAutomatically && !step.repeatsCheck, step.word.reading),
    };
  }

  return presentQuestionStep(context, step, progress);
}

function presentQuestionStep(context: EngineContext, step: QuestionStep, progress: unknown): unknown {
  const learner = context.requireLearner();
  const { exercise, question, isRetry } = step;
  const drawing = question.kind === 'drawing'
    ? describeQuestionDrawing(learner.settings.drawing, question, step)
    : null;

  const presented = context.running?.isQuick && 'timeLimitSeconds' in question
    ? { ...question, timeLimitSeconds: undefined, instruction: question.kind === 'choice' ? 'Choose the meaning.' : question.instruction }
    : question;

  return {
    kind: 'question',
    ...questionMarks(context, step, false),
    progress,
    title: presented.instruction,
    exercise: presentExercise(exercise),
    question: presented,
    isRetry,
    ...(step.isExam ? { isExam: true } : {}),
    introductionCheck: step.introductionCheck,
    resources: collectQuestionResources(context.library, learner, question),
    drawing,
    speakNow: step.introductionCheck ? null : chooseOpeningSpeech(question, learner.settings),
  };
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

export function presentFeedback(context: EngineContext, running: RunningSession, step: QuestionStep, judged: JudgedAnswer): unknown {
  const { question } = step;
  const { sound } = context.requireLearner().settings;
  const { evaluation } = judged;
  const hasPassed = isPassed(evaluation);
  const correctAnswer = presentCorrectAnswer(context, question, judged);
  // Dictation has already played its prompt. Keep speech available for manual replay only.
  const isDictation = question.kind === 'drawing' && question.prompt.kind === 'audio';
  const pronouncesAnswer = !isDictation && (!step.introductionCheck || (step.introductionCheck === 'independent' && hasPassed));

  return {
    ...questionMarks(context, step, true),
    score: evaluation.score,
    isPassed: hasPassed,
    correctAnswer,
    explanation: hasPassed ? '' : explainMiss(context, question, evaluation),
    canBeOverruled: !step.isExam && !step.introductionCheck && canBeOverruled(question, judged),
    speakNow: sound.playsAutomatically && pronouncesAnswer ? correctAnswer.speech : null,
    soundEffect: chooseSoundEffect(sound.playsEffects, hasPassed),
    evaluation,
    progress: presentProgress(running),
  };
}

/** The one line below the right answer: what went wrong, or else what helps to remember it. */
function explainMiss(context: EngineContext, question: Question, evaluation: Evaluation): string {
  const [confusion] = evaluation.confusions;
  if (context.running?.automatic && confusion && question.kind === 'choice' && !question.wordText) {
    const target = context.library.find(confusion.expected);
    const contrast = target && recentKanaContrast(context.library, context.requireLearner(), target, context.now);
    if (target && contrast?.symbol === confusion.given) return describeKanaContrast(target, contrast);
  }

  return evaluation.note || describeConfusion(context, evaluation) || describeTrapAdvice(evaluation.traps) || question.note || '';
}

export interface CorrectAnswerPresentation {
  /** The word or the character the question was about. */
  text: string;
  reading: string;
  meaning: string;
  speech: string;
}

/** Prefer the accepted pronunciation (e.g. よん for 四), never arbitrary typed text.
 * For an equivalent spelling, keep the original dictionary speech and its phonetic hints. */
function alternativeReading(context: EngineContext, question: Question, { answer, evaluation }: JudgedAnswer): string | undefined {
  if (question.kind !== 'typing' || question.input !== 'kana' || typeof answer !== 'string' || !isPassed(evaluation)) {
    return undefined;
  }
  const reading = normalizeReading(answer);
  if (reading === normalizeReading(question.solution) || !/^[ぁ-ゖー]+$/u.test(reading)) return undefined;

  if (question.alsoAccepted.some(option => normalizeReading(option) === reading)) return reading;

  // Translation also accepts synonyms. Don't attach a different word's pronunciation
  // to this spelling, even though the translation earned credit.
  if (question.wordText === question.symbol && getAllReadings(context.library.get(question.symbol)).has(reading)) {
    return reading;
  }
  return undefined;
}

function presentCorrectAnswer(context: EngineContext, question: Question, judged: JudgedAnswer): CorrectAnswerPresentation {
  const learner = context.requireLearner();
  const { library } = context;
  const word = question.wordText === undefined ? undefined : library.findWord(question.wordText);
  const accepted = alternativeReading(context, question, judged);

  if (word) {
    const reading = accepted ?? (word.reading === word.text ? '' : word.reading);

    return { text: word.text, reading, meaning: word.meanings.slice(0, 2).join(', '), speech: accepted ?? question.speech ?? word.reading };
  }

  const character = library.get(question.symbol);
  const speech = accepted ?? question.speech ?? getMainSoundOf(library, learner, character);

  if (character.script !== 'kanji') {
    return { text: character.symbol, reading: '', meaning: character.romaji, speech };
  }

  if (question.kind === 'typing' && question.input === 'number') {
    return { text: character.symbol, reading: '', meaning: `${question.solution} strokes`, speech };
  }

  const { on, kun } = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol));
  const askedReading = { onyomi: on, kunyomi: kun }[question.skill as string] ?? null;
  const reading = accepted ?? (askedReading ? withoutOkuriganaDot(askedReading) : '');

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

export function presentSummary(context: EngineContext, session: PracticeFlow, running: RunningSession): unknown {
  const learner = context.requireLearner();
  const { results, introducedCharacters, introducedWords } = session;
  const firstAttempts = results.filter(result => !result.isRetry);
  const correctCount = firstAttempts.filter(result => result.isCorrect).length;
  const missedResults = results.filter(result => !result.isCorrect);
  // The kana an everyday word begins with was not what was missed.
  const missedSymbols = [...new Set(missedResults.filter(result => !result.wordText && !result.exercise.isAboutEverydayWords).map(result => result.symbol))];
  const missedWords = [...new Set(missedResults.flatMap(result => result.missedWordTexts ?? result.wordText ?? []))];
  context.lastMissedWords = new Set(missedWords);
  const details = {
    // Even a manual or extra session offers the ordinary Learn route as its next action.
    ...(!courseFocus(context).plan.questionCount && { canContinue: false }),
    isQuick: running.isQuick,
    accuracyText: firstAttempts.length ? Math.round(100 * correctCount / firstAttempts.length) + '%' : '',
    durationText: elapsedTime(context.now - running.startedAt),
    readableWordCount: countNewlyReadable(context, running.learnedBefore),
    missedWords, exam: null,
  };

  if (results.length === 0) {
    if (running.markedKnownCount) {
      const count = running.markedKnownCount;
      return {
        ...details, isEmpty: false, title: 'Session complete',
        text: `${count} ${count === 1 ? 'item' : 'items'} marked as known.`,
        newSymbols: [], newWords: [], missedSymbols: [], categories: [],
      };
    }
    if (running.emptyText) {
      return { ...details, isEmpty: true, title: 'No cards', text: running.emptyText, emptyText: running.emptyText,
        newSymbols: [], newWords: [], missedSymbols: [], categories: [] };
    }
    if (session.isKanaLessonBlockedByLimit) {
      const disabled = learner.settings.study.newPerDay === 0;

      return {
        ...details, isEmpty: true,
        title: disabled ? 'New characters are paused' : 'Daily introduction limit reached',
        text: disabled
          ? 'Increase “New characters a day” in Settings to start this lesson.'
          : 'Come back tomorrow for new kana, or practise a lesson you have already started.',
        newSymbols: [],
        newWords: [],
        missedSymbols: [],
        categories: [],
      };
    }

    if (session instanceof WordPractice) {
      return { ...details, isEmpty: true, title: 'Words', text: 'Learn a few more characters in this script to practise words.',
        newSymbols: [], newWords: [], missedSymbols: [], categories: [] };
    }
    if (session instanceof DifficultPractice) {
      return { ...details, isEmpty: true, title: 'No difficult cards yet',
        text: 'Mark cards to repeat more often, or come back after a few sessions.',
        newSymbols: [], newWords: [], missedSymbols: [], categories: [] };
    }
    const wantsOnlyMissed = learner.activeProfile.source === 'missed';
    if (running.automatic && !wantsOnlyMissed && learner.activeProfile.source === 'new-and-known') {
      const { pause } = courseFocus(context);
      return { ...details, isEmpty: true, title: 'All caught up', text: pause || 'No new material or reviews right now.',
        newSymbols: [], newWords: [], missedSymbols: [], categories: [] };
    }

    return {
      ...details, isEmpty: true,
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
    ...details, isEmpty: false,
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
