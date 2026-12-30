import { readFileSync } from 'node:fs';
import { beforeAll, describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { createProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { createHomeCommands } from '../../engine/interface/commands/home.ts';
import { presentFeedback, presentStep } from '../../engine/interface/commands/sessionPresentation.ts';
import { EngineContext, type RunningSession } from '../../engine/interface/EngineContext.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { createKanaContrastCheck, describeKanaContrast, recentKanaContrast } from '../../engine/training/kanaContrast.ts';
import { Session } from '../../engine/training/Session.ts';
import type { TrainingOptions } from '../../engine/training/trainingOptions.ts';
import { createLearner, START } from './helpers.ts';

const context = new EngineContext({
  readContent: file => readFileSync('public/content/' + file, 'utf8'),
  readReviews: () => '[]',
});
const { library } = context;

beforeAll(() => {
  context.now = START;
  createHomeCommands(context).open({ command: 'open', now: START, characters: [], words: [] });
});

function afterCards(symbols: string): TrainingOptions {
  const learner = createLearner({ script: 'katakana', newPerDay: 10 });
  for (const symbol of symbols) learner.introduce(symbol, START);
  return { learner, library, profile: createProfile({}), random: new RandomSource(7), automatic: true, hasAudio: false, getNow: () => START };
}

describe('similar kana across rows met on the same day', () => {
  test.each([['ク', 'ウ', 'ku'], ['コ', 'エ', 'ko']])('contrasts %s with %s in a grid of confirmed kana', (target, peer, sound) => {
    const options = afterCards('アイウエオ');
    const character = library.get(target);
    expect(recentKanaContrast(library, options.learner, character, START)?.symbol).toBe(peer);
    expect(createKanaContrastCheck(options, character)).toBeNull();
    options.learner.introduce(target, START);
    const check = createKanaContrastCheck(options, character);
    expect(check?.exercise.id).toBe('spot-kana');
    const question = check?.question;
    if (question?.kind !== 'choice') throw new Error('Expected a choice of kana.');
    expect(question.prompt).toEqual({ kind: 'text', text: sound });
    expect(question.layout).toBe('grid');
    expect(question.options).toHaveLength(4);
    expect(new Set(question.options.map(option => option.label)).size).toBe(4);
    expect(question.options.every(option => options.learner.isIntroduced(option.value))).toBe(true);
    expect(evaluateAnswer(question, peer).confusions).toEqual([{ expected: target, given: peer }]);
    expect(evaluateAnswer(question, target).score).toBe(1);
    expect(describeKanaContrast(character, library.get(peer))).toBe(describeKanaContrast(library.get(peer), character));
  });

  test('does not contrast across scripts, within a row, with a marked alphabet or after midnight', () => {
    const { learner } = afterCards('うケ');
    const character = library.get('ク');
    expect(recentKanaContrast(library, learner, character, START)).toBeUndefined();
    learner.introduce('ウ', START);
    expect(recentKanaContrast(library, learner, character, START + DAY)).toBeUndefined();
    learner.markAsKnown('ウ', ['recognition'], START);
    expect(recentKanaContrast(library, learner, character, START)).toBeUndefined();
  });

  test('uses sounds when there are not four known shapes and respects the selected exercise mix', () => {
    const options = afterCards('ウク');
    const target = library.get('ク');
    const check = createKanaContrastCheck(options, target);
    expect(check?.exercise.id).toBe('kana-romaji');
    const question = check?.question;
    if (question?.kind !== 'choice') throw new Error('Expected a choice of sounds.');
    expect(question.options.flatMap(option => option.symbol ?? []).sort()).toEqual(['ウ', 'ク']);
    for (const symbol of 'アイエオ') options.learner.introduce(symbol, START);
    expect(createKanaContrastCheck({ ...options, automatic: false }, target)).toBeNull();
    options.profile.disabledExerciseIds = ['spot-kana'];
    expect(createKanaContrastCheck(options, target)?.exercise.id).toBe('kana-romaji');
    options.profile.recallShare = 100;
    expect(createKanaContrastCheck(options, target)).toBeNull();
  });

  test('shows the cue on the card and after confusion without recording a review or adding a second check', () => {
    const options = afterCards('アイウエオ');
    const session = new Session({ ...options, onlySymbols: ['ク'] });
    const running: RunningSession = {
      session, step: session.getNextStep(), automatic: true, isQuick: false, judged: null, learnedBefore: new Set(),
      completedUngradedSteps: 0, markedKnownCount: 0, startedAt: START,
    };
    context.learner = options.learner;
    context.running = running;
    const cue = describeKanaContrast(library.get('ク'), library.get('ウ'));
    expect(presentStep(context, running)).toMatchObject({ kind: 'introduction', title: cue });
    expect(presentStep(context, { ...running, automatic: false })).toMatchObject({ title: 'Take a good look' });
    let step = session.getNextStep();
    while (step.kind === 'question' && step.question.kind === 'drawing') {
      session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 3000);
      step = session.getNextStep();
    }
    if (step.kind !== 'question') throw new Error('Expected the single introduction check.');
    expect(step).toMatchObject({ introductionCheck: 'single', exercise: { id: 'spot-kana' } });
    running.step = step;
    const evaluation = evaluateAnswer(step.question, 'ウ');
    const judged = { evaluation, answer: 'ウ', hasGivenUp: false, milliseconds: 3000 };
    expect(presentFeedback(context, running, step, judged)).toMatchObject({ explanation: cue });
    session.recordAnswer(step, evaluation, 'again', 3000);
    expect(session.getNextStep()).toMatchObject({ kind: 'introduction', repeatsCheck: true, character: { symbol: 'ク' } });
    expect(options.learner.getDay(START).answerCount).toBe(0);
    expect(options.learner.getMemory('ク', 'recognition')).toBeUndefined();
  });

  test('later ordinary recognition still includes the recent peer even with many older look-alikes', () => {
    const options = afterCards('ウク');
    for (const symbol of 'ワフケタヌ') options.learner.introduce(symbol, START - DAY);
    const profile = createProfile({ source: 'known', exactQuestionCounts: { 'kana-romaji': 1 }, questionCount: 1 });
    for (const seed of [3, 4, 5]) {
      const session = new Session({ ...options, onlySymbols: ['ク'], random: new RandomSource(seed), profile });
      let step = session.getNextStep();
      while (step.kind === 'introduction') step = session.getNextStep();
      if (step.kind !== 'question' || step.question.kind !== 'choice') throw new Error('Expected an ordinary recognition question.');
      expect(step.introductionCheck).toBeUndefined();
      expect(step.exercise.id).toBe('kana-romaji');
      expect(step.question.options.map(option => option.symbol)).toContain('ウ');
    }
  });
});
