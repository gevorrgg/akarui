/**
 * A scripted learner for the engine: it studies a few sessions, answers most questions right, gives
 * up on some, and draws with the model strokes. The same script records the shared test vectors and
 * drives the engine tests.
 */
import { getPerfectAnswer } from '../engine/questions/evaluateAnswer.ts';
import type { Question } from '../engine/questions/types.ts';
import type { HarnessApp } from './engineHarness.ts';

export interface ScenarioOptions {
  seed: number;
  /** At most this many steps are taken in each session. */
  stepLimit: number;
  /** Every n-th question is answered with "I don’t know". 0 means never. */
  givesUpEvery: number;
  /** Every n-th new character is marked as already known. 0 means never. */
  marksKnownEvery: number;
  millisecondsPerAnswer: number;
}

interface Point {
  x: number;
  y: number;
}

/** Draws a drawing question with the model strokes, through the engine's own judge. */
function drawWithModelStrokes(app: HarnessApp, position?: number): unknown {
  const drawing = app.call('drawing.start', position === undefined ? {} : { position });
  const modelStrokes: Point[][] = drawing.strokes.points;

  if (drawing.mode === 'when-finished') {
    const inkStrokes = drawing.strokesToDraw.map((strokeIndex: number) => modelStrokes[strokeIndex]);
    const checked = app.call('drawing.check', { strokes: inkStrokes });

    return checked.drawing;
  }

  let finishedDrawing: unknown = null;

  for (const strokeIndex of drawing.strokesToDraw as number[]) {
    const verdict = app.call('drawing.stroke', { points: modelStrokes[strokeIndex] });
    finishedDrawing = verdict.finishedDrawing ?? finishedDrawing;
  }

  return finishedDrawing;
}

function createAnswer(app: HarnessApp, question: Question): unknown {
  if (question.kind === 'drawing') {
    return drawWithModelStrokes(app);
  }

  if (question.kind === 'word-drawing') {
    const drawnParts = question.parts.filter(part => part.isDrawn);

    return { drawings: drawnParts.map((_, position) => drawWithModelStrokes(app, position)), hasSeenReading: false };
  }

  return getPerfectAnswer(question);
}

/** Studies one session. Returns how many questions were answered. */
export function studyOneSession(app: HarnessApp, options: ScenarioOptions): number {
  let step = app.call('session.start', { seed: options.seed });
  let questionCount = 0;
  let introductionCount = 0;

  for (let stepNumber = 0; stepNumber < options.stepLimit; stepNumber++) {
    app.now += 4000;

    if (step.kind === 'summary') {
      return questionCount;
    }

    if (step.kind === 'introduction') {
      introductionCount += 1;
      const marksKnown = options.marksKnownEvery > 0 && introductionCount % options.marksKnownEvery === 0;
      step = app.call(marksKnown ? 'session.mark-known' : 'session.continue');
      continue;
    }

    if (step.kind === 'word-introduction') {
      step = app.call('session.continue');
      continue;
    }

    questionCount += 1;
    const givesUp = options.givesUpEvery > 0 && questionCount % options.givesUpEvery === 0;
    const answer = givesUp ? null : createAnswer(app, step.question);
    app.now += options.millisecondsPerAnswer;

    app.call('session.answer', { answer, hasGivenUp: givesUp, milliseconds: options.millisecondsPerAnswer });
    step = app.call('session.continue');
  }

  app.call('session.close');

  return questionCount;
}

export const SCENARIO_START = Date.UTC(2026, 0, 5, 9);
export const DAY = 24 * 60 * 60 * 1000;

/** Five days of study, with a look at the progress screens in between. */
export function runStandardScenario(app: HarnessApp): void {
  const options: ScenarioOptions = { seed: 7, stepLimit: 60, givesUpEvery: 4, marksKnownEvery: 5, millisecondsPerAnswer: 6000 };

  app.call('engine.describe');
  app.open(true);
  app.call('settings');
  // A new learner gets hiragana. Choosing kanji skips both alphabets without marking them known.
  app.call('session.start', { seed: options.seed });
  app.call('session.close');
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });

  for (let day = 0; day < 5; day++) {
    app.now = SCENARIO_START + day * DAY;
    app.call('home');
    studyOneSession(app, { ...options, seed: options.seed + day });
  }

  app.call('statistics', { metric: 'answers', range: 'week' });
  app.call('reading.suggest', { studied: ['一'], excerpts: ['一、二、三。', '月。'], kanjiShares: [1, 0] });
  app.call('browse', { script: 'kanji', level: 5, filter: 'all' });
  // Changing shelves in the library must work before changing the daily study script.
  app.call('browse', { script: 'hiragana', filter: 'all' });
  app.call('decks', { script: 'hiragana' });
  // Exercise both read-only lesson projections without embedding the entire route in the fixture.
  app.call('decks', { script: 'path', search: 'Count 1 to 5' });
  app.call('decks', { script: 'words', search: 'utsukushii' });
  app.call('decks', { script: 'katakana', search: 'kya' });
  app.call('character', { symbol: '日' });
  app.call('settings.change', { group: 'card', key: 'readingOrder', value: 'kun-first' });
  app.call('character', { symbol: '日' });
  app.call('character.repeat-often', { symbol: '日', isRepeated: true });
  app.call('repeats');
  app.call('widget.snapshot');
  app.send('settings.change', { group: 'card', key: 'readingOrder', value: 'sideways' });
  app.send('session.answer', { answer: null });
  app.call('text.to-kana', { text: 'shinbun', isFinished: false });
  app.call('text.to-kana', { text: 'Kyou no shinn', isFinished: true });
  editSessionTypes(app, options);
  app.call('backup.export');

  // Exercise the native runtimes' date parsing and settings validation without duplicating the
  // whole five-day export in the vectors. Old files have neither words nor sync metadata.
  const earlierBackup = {
    app: 'fude', version: 2, exportedAt: new Date(app.now).toISOString(), characters: [],
    general: { version: 2, days: app.saved.general!.days, settings: {}, profiles: [{ id: 'smart' }] },
  };
  app.call('backup.inspect', { text: JSON.stringify(earlierBackup) });
  app.send('backup.import', { text: JSON.stringify({ ...earlierBackup, reviews: [null] }) });
  studyKanaRow(app);
  markOneWord(app);
  studyVocabulary(app);
  // The same persisted identity, independent of the current session type, on every native host.
  app.call('identity.get');
  app.call('identity.save', { name: 'Aki', avatarId: 'tanuki' });
}

/** Replay the same saved search as an exam, then reuse the entry in a personal word lesson. */
function studyVocabulary(app: HarnessApp): void {
  app.call('session.close');
  const scope = { script: 'words', search: 'utsukushii', savedOnly: true };
  const wordId = 'word:美しい';
  app.call('marks.set', { id: wordId, field: 'saved', value: true });
  app.call('browse', scope);
  app.call('exam.options', scope);
  const exam = { ...scope, mode: 'reading', questionCount: 0 };
  const step = app.call('session.start', { exam, seed: 37 });
  app.call('session.answer', { answer: createAnswer(app, step.question), milliseconds: 3000 });
  app.call('session.continue');
  app.call('browse', scope);
  const { id } = app.call('deck.create', { script: 'words', name: 'Vocabulary', wordIds: [wordId] });
  app.call('deck.add-word', { id, wordId: 'word:日本' });
  app.call('session.start', { wordDeckId: id, seed: 38 });
  app.call('session.continue');
  app.call('session.close');
  app.call('deck.delete', { id });
}

/** Replay a word and its independent bookmark in JavaScriptCore, QuickJS and Jint.
 * A mark between question and feedback must not replace the pending step.
 */
function markOneWord(app: HarnessApp): void {
  const { mark } = app.call('marks.get', { kind: 'word', text: '美しい', reading: 'うつくしい' });
  app.call('marks.set', { id: mark.id, field: 'saved', value: true });
  const collection = app.call('collections', { kind: 'word', filter: 'saved' });
  let step = app.call('session.start', { quickId: collection.quickId, seed: 15 });
  if (step.kind === 'word-introduction') step = app.call('session.continue');
  app.call('marks.set', { id: step.mark.id, field: 'difficult', value: true });
  app.call('session.answer', { answer: createAnswer(app, step.question), milliseconds: 3000 });
  app.call('marks.set', { id: mark.id, field: 'saved', value: false });
  app.call('session.continue');
  app.call('word.detail', { id: mark.id });
  app.call('collections', { kind: 'word', filter: 'marked' });
}

/** Replay a compound kana lesson, including one failed check, on each native JavaScript runtime. */
function studyKanaRow(app: HarnessApp): void {
  app.now += DAY;
  app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
  const library = app.call('decks');
  const combined = library.levels.find((group: { level: number }) => group.level === 8);
  const lesson = app.call('deck', { id: combined.decks[0].id });
  const symbols = lesson.kanji.map(({ symbol }: { symbol: string }) => symbol);
  let step = app.call('session.start', { symbols, seed: 7 });
  let shouldMiss = true;

  while (step.kind === 'introduction' || step.introductionCheck) {
    if (step.introductionCheck) {
      const missesChoice = shouldMiss && step.introductionCheck === 'single';
      const answer = missesChoice
        ? step.question.options.find((option: { value: string }) => option.value !== step.question.solution).value
        : createAnswer(app, step.question);
      app.call('session.answer', { answer, milliseconds: 3000 });
      if (missesChoice) {
        shouldMiss = false;
      }
    }

    step = app.call('session.continue');
  }

  app.call('session.close');
  app.call('deck', { id: lesson.id });
  // The same lesson now starts its voiced row, without introducing the base row again.
  app.call('session.start', { symbols, seed: 8 });
  app.call('session.close');
  app.call('deck', { id: 'kana-katakana-kya' });
}

/** The Exercises section: copy a session type, change it, study with it, refuse a broken one, delete it. */
function editSessionTypes(app: HarnessApp, options: ScenarioOptions): void {
  app.call('profiles');
  const exercises = app.call('exercises');
  const copied = app.call('profile.copy', { id: 'writer' });
  const { profile } = app.call('profile.get', { id: copied.profile.id });
  const firstWritingExercise = exercises.find((exercise: { category: string }) => exercise.category === 'writing');

  app.call('profile.save', {
    profile: {
      ...profile,
      name: 'Short writing',
      questionCount: 8,
      difficulty: 'easy',
      disabledExerciseIds: [firstWritingExercise.id],
      exerciseFrequencies: { [exercises[0].id]: 'often' },
    },
  });
  app.send('profile.save', { profile: { ...profile, questionCount: 0 } });
  studyOneSession(app, { ...options, seed: 21, stepLimit: 20 });
  app.call('profile.activate', { id: 'smart' });
  app.call('profile.delete', { id: copied.profile.id });
  app.send('profile.delete', { id: 'smart' });
}
