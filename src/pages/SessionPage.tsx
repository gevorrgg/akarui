import { useEffect, useEffectEvent, useRef, useState } from 'react';
import { useApp, useLearner, useVoice } from '../app/AppContext.tsx';
import { goTo } from '../app/routes.ts';
import { CharacterCard } from '../components/CharacterCard.tsx';
import { useMainSound } from '../components/CharacterSheet.tsx';
import { FeedbackSheet } from '../components/FeedbackSheet.tsx';
import { IconButton } from '../components/controls.tsx';
import { ALL_LEVELS } from '../content/ContentLibrary.ts';
import type { Character, KanjiLevel } from '../content/types.ts';
import type { Rating } from '../core/memory.ts';
import type { TrainingProfile } from '../core/profiles.ts';
import { RandomSource } from '../core/random.ts';
import { findExercise } from '../exercises/index.ts';
import type { Exercise } from '../exercises/types.ts';
import { evaluateAnswer, evaluateGivingUp, isPassed } from '../questions/evaluateAnswer.ts';
import type { Answer, Evaluation, Question } from '../questions/types.ts';
import { QuestionBody } from '../questions/views/QuestionBody.tsx';
import { playCorrectSound, playMissedSound } from '../services/soundEffects.ts';
import type { ChosenQuestion } from '../training/Scheduler.ts';
import { createTrial, Session, type QuestionStep, type SessionStep } from '../training/Session.ts';
import { SessionSummary } from './SessionSummary.tsx';

export interface JudgedAnswer {
  answer: Answer;
  evaluation: Evaluation;
  milliseconds: number;
  hasGivenUp: boolean;
}

function SessionBar({ share, label, onClose }: { share?: number; label: string; onClose: () => void }) {
  return (
    <header className="session-bar raised">
      <IconButton icon="close" label="End session" onClick={onClose} />
      {share === undefined ? <span className="session-spacer" /> : (
        <div className="session-progress" role="progressbar" aria-label="Session progress" aria-valuenow={Math.round(share * 100)}>
          <span style={{ transform: `scaleX(${share})` }} />
        </div>
      )}
      <span className="session-count">{label}</span>
    </header>
  );
}

interface IntroductionProps {
  character: Character;
  onContinue: () => void;
  onAlreadyKnown: () => void;
}

function Introduction({ character, onContinue, onAlreadyKnown }: IntroductionProps) {
  const { learner } = useApp();
  const voice = useVoice();
  const getSound = useMainSound();

  useEffect(() => {
    if (learner.settings.sound.playsAutomatically) {
      voice.say(getSound(character));
    }

    return voice.stop;
  }, [character]);

  return (
    <div className="question">
      <p className="question-kind">New {character.script === 'kanji' ? 'kanji' : character.script}</p>
      <h1>Take a good look</h1>
      <CharacterCard character={character} />
      <div className="answer-bar">
        <button type="button" className="button quiet" onClick={onAlreadyKnown}>I know this already</button>
        <button type="button" className="button primary" autoFocus onClick={onContinue}>Got it</button>
      </div>
    </div>
  );
}

interface QuestionStageProps {
  exercise: Exercise;
  question: Question;
  isRetry?: boolean;
  onJudged: (judged: JudgedAnswer) => void;
  judged: JudgedAnswer | null;
}

function QuestionStage({ exercise, question, isRetry = false, onJudged, judged }: QuestionStageProps) {
  const { learner } = useApp();
  const voice = useVoice();
  const startedAt = useRef(performance.now());
  const { sound } = learner.settings;

  useEffect(() => {
    const isListeningQuestion = 'prompt' in question && question.prompt.kind === 'audio';

    if (isListeningQuestion) {
      voice.say(question.speech!);
    } else if (question.opensWithSpeech && question.speech && sound.playsAutomatically) {
      voice.say(question.speech);
    }

    return voice.stop;
  }, [question]);

  function finish(answer: Answer, evaluation: Evaluation, hasGivenUp: boolean) {
    const wasHeldBack = question.speech !== undefined && !question.opensWithSpeech;

    if (wasHeldBack && sound.playsAutomatically) {
      voice.say(question.speech!);
    }

    if (sound.playsEffects) {
      const playEffect = isPassed(evaluation) ? playCorrectSound : playMissedSound;
      playEffect();
    }

    onJudged({ answer, evaluation, hasGivenUp, milliseconds: performance.now() - startedAt.current });
  }

  return (
    <div className="question">
      <p className="question-kind">{exercise.name}{isRetry && ' · once more, another way'}</p>
      <h1>{question.instruction}</h1>
      <QuestionBody
        question={question}
        givenAnswer={judged?.answer}
        isPassed={judged !== null && isPassed(judged.evaluation)}
        onAnswer={answer => finish(answer, evaluateAnswer(question, answer), false)}
      />
      {!judged && (
        <div className="answer-bar">
          <button type="button" className="button quiet" onClick={() => finish(null, evaluateGivingUp(), true)}>I don’t know</button>
        </div>
      )}
    </div>
  );
}

function getLevelsToLoad(profile: TrainingProfile, levels: KanjiLevel[], symbols: string[], getLevel: (symbol: string) => KanjiLevel | undefined): KanjiLevel[] {
  const chosenSymbols = [...symbols, ...profile.customSymbols];
  const levelsOfSymbols = chosenSymbols.flatMap(symbol => getLevel(symbol) ?? []);

  return [...new Set([...levels, ...levelsOfSymbols])];
}

function getQuestionCount(profile: TrainingProfile, remainingToday: number, symbols?: string[]): number {
  if (symbols) {
    return Math.min(profile.questionCount, Math.max(6, symbols.length * 3));
  }

  const isLimitReached = remainingToday <= 0;

  return isLimitReached ? profile.questionCount : Math.min(profile.questionCount, remainingToday);
}

export function SessionPage({ symbols }: { symbols?: string[] }) {
  const { library, learner, speech } = useApp();
  const [session, setSession] = useState<Session | null>(null);
  const [step, setStep] = useState<SessionStep | null>(null);
  const [stepNumber, setStepNumber] = useState(0);
  const [judged, setJudged] = useState<JudgedAnswer | null>(null);
  const [loadingError, setLoadingError] = useState<string | null>(null);

  async function startSession() {
    setLoadingError(null);
    const { activeProfile: profile, settings } = learner;
    const { study } = settings;
    const levels = study.script === 'kanji' || symbols
      ? getLevelsToLoad(profile, study.levels, symbols ?? [], symbol => library.getLevel(symbol))
      : [];

    try {
      await library.loadLevels(levels);
    } catch {
      setLoadingError('The study material could not be loaded. Check your connection and try again.');
      return;
    }

    const remainingToday = study.questionsPerDay - learner.getDay(Date.now()).answerCount;
    const questionCount = getQuestionCount(profile, remainingToday, symbols);
    const options = { library, learner, profile, random: new RandomSource(), hasAudio: speech.isAvailable, onlySymbols: symbols };
    const newSession = new Session(options, questionCount);
    setSession(newSession);
    showNextStep(newSession);
  }

  const hasStarted = useRef(false);

  useEffect(() => {
    if (!hasStarted.current) {
      hasStarted.current = true;
      void startSession();
    }
  }, []);

  function showNextStep(currentSession: Session) {
    setJudged(null);
    setStep(currentSession.getNextStep());
    setStepNumber(number => number + 1);
    window.scrollTo(0, 0);
  }

  function continueAfterQuestion(questionStep: QuestionStep, rating: Rating) {
    session!.recordAnswer(questionStep, judged!.evaluation, rating, judged!.milliseconds);
    showNextStep(session!);
  }

  function close() {
    const isQuestionJudged = step?.kind === 'question' && judged !== null;

    if (session && isQuestionJudged) {
      const rating = session.suggestRating(step, judged.evaluation, judged.milliseconds);
      session.recordAnswer(step, judged.evaluation, rating, judged.milliseconds);
    }

    const hasAnswers = session !== null && session.results.length > 0;

    if (hasAnswers && step?.kind !== 'end') {
      setStep({ kind: 'end' });
    } else {
      goTo('learn');
    }
  }

  if (loadingError) {
    return (
      <div className="empty-state">
        <p role="alert">{loadingError}</p>
        <button type="button" className="button primary" onClick={startSession}>Try again</button>
      </div>
    );
  }

  if (!session || !step) {
    return <div className="empty-state" aria-busy="true"><p>Getting ready…</p></div>;
  }

  if (step.kind === 'end') {
    return <SessionSummary session={session} onContinue={startSession} />;
  }

  const { answeredCount, totalCount } = session.progress;
  const shownCount = answeredCount + (judged ? 1 : 0);

  return (
    <div className="session">
      <SessionBar share={shownCount / Math.max(1, totalCount)} label={`${shownCount} / ${totalCount}`} onClose={close} />
      {step.kind === 'introduction' ? (
        <Introduction
          key={stepNumber}
          character={step.character}
          onContinue={() => showNextStep(session)}
          onAlreadyKnown={() => {
            session.markAsKnown(step.character);
            showNextStep(session);
          }}
        />
      ) : (
        <QuestionStage key={stepNumber} exercise={step.exercise} question={step.question} isRetry={step.isRetry} judged={judged} onJudged={setJudged} />
      )}
      {step.kind === 'question' && judged && (
        <FeedbackSheet
          question={step.question}
          judged={judged}
          reason={step.reason}
          suggestedRating={session.suggestRating(step, judged.evaluation, judged.milliseconds)}
          predictInterval={rating => session.predictNextInterval(step, rating)}
          onContinue={rating => continueAfterQuestion(step, rating)}
        />
      )}
    </div>
  );
}

/** One kind of exercise, to see what it is like. Nothing is recorded. */
export function TrialPage({ exerciseId }: { exerciseId: string }) {
  const { library, speech } = useApp();
  const learner = useLearner();
  const exercise = findExercise(exerciseId);
  const [chosen, setChosen] = useState<ChosenQuestion | null | undefined>(undefined);
  const [questionNumber, setQuestionNumber] = useState(0);
  const [judged, setJudged] = useState<JudgedAnswer | null>(null);

  const chooseNextRef = useRef<() => ChosenQuestion | null>(() => null);

  function createChooser() {
    if (!exercise) {
      return () => null;
    }

    const { activeProfile: profile } = learner;
    const options = { library, learner, profile, random: new RandomSource(), hasAudio: speech.isAvailable };

    return createTrial(options, exercise);
  }

  function show(question: ChosenQuestion | null) {
    setJudged(null);
    setChosen(question);
    setQuestionNumber(number => number + 1);
    window.scrollTo(0, 0);
  }

  const loadAndShow = useEffectEvent(async (isCurrent: () => boolean) => {
    // Some exercises need families of kanji that the easiest levels do not have, so go on to harder ones.
    const levelsInOrder = [...learner.settings.study.levels, ...ALL_LEVELS];
    let question: ChosenQuestion | null = null;

    for (const level of levelsInOrder) {
      await library.loadLevels([level]);
      chooseNextRef.current = createChooser();
      question = chooseNextRef.current();

      if (question || !isCurrent()) {
        break;
      }
    }

    if (isCurrent()) {
      show(question);
    }
  });

  useEffect(() => {
    let isShown = true;
    loadAndShow(() => isShown).catch(() => isShown && setChosen(null));

    return () => { isShown = false; };
  }, [exerciseId]);

  if (!exercise || chosen === null) {
    return (
      <div className="empty-state">
        <p>No question of this kind could be made from your current characters.</p>
        <button type="button" className="button primary" onClick={() => goTo('exercises')}>Back to Exercises</button>
      </div>
    );
  }

  if (chosen === undefined) {
    return <div className="empty-state" aria-busy="true"><p>Getting ready…</p></div>;
  }

  const needsMissingVoice = exercise.needsAudio && !speech.isAvailable;

  return (
    <div className="session">
      <SessionBar label="Trying out" onClose={() => goTo('exercises')} />
      {needsMissingVoice && <p className="notice" role="alert">This exercise needs a Japanese voice, and this device has none installed.</p>}
      <QuestionStage key={questionNumber} exercise={exercise} question={chosen.question} judged={judged} onJudged={setJudged} />
      {judged && <FeedbackSheet question={chosen.question} judged={judged} onContinue={() => show(chooseNextRef.current())} />}
    </div>
  );
}
