/** The complete card/check loop, including exactly what native clients save and display. */
import { describe, expect, it } from 'vitest';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { DAY, SCENARIO_START } from '../../tools/studyScenario.ts';

function openApp(): HarnessApp {
  const app = new HarnessApp(SCENARIO_START);
  app.open(true);

  return app;
}

function answerCorrectly(app: HarnessApp, step: any): any {
  const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 5000 });
  expect(feedback.isPassed).toBe(true);

  return feedback;
}

/** Exercise the same gesture-level protocol as the native pads, including overrides to local preferences. */
function writeBothWays(app: HarnessApp, symbol: string): void {
  const guided = app.call('session.continue');
  expect(guided).toMatchObject({
    introductionCheck: 'guided', question: { kind: 'drawing', symbol, guidance: 'trace' },
    drawing: { mode: 'each-stroke', isTraced: true }, speakNow: null,
  });
  const { answeredCount, totalCount } = guided.progress;
  expect(guided.progress.label).toBe(`${answeredCount} / ${totalCount}`);
  const before = structuredClone(app.saved);
  const model = app.call('drawing.start');
  expect(model).toMatchObject({ symbol, mode: 'each-stroke', isTraced: true });
  expect(model.strokes.points.length).toBeGreaterThan(0);
  let completed;

  for (const points of model.strokes.points) {
    const verdict = app.call('drawing.stroke', { points });
    expect(verdict.isAccepted).toBe(true);
    completed = verdict.finishedDrawing;
  }

  expect(app.call('session.answer', { answer: completed, milliseconds: 12000 })).toMatchObject({
    isPassed: true, speakNow: null, progress: { answeredCount: answeredCount + 1, totalCount },
  });
  const independent = app.call('session.continue');
  expect(independent).toMatchObject({
    introductionCheck: 'independent', question: { kind: 'drawing', symbol, guidance: 'none' },
    drawing: { mode: 'when-finished', isTraced: false }, speakNow: null,
    progress: { answeredCount: answeredCount + 1, totalCount },
  });
  expect(app.call('drawing.start')).toMatchObject({
    symbol, mode: 'when-finished', isTraced: false, showsGrid: true, showsDirection: false,
  });
  expect(app.call('drawing.hint', { freehandStrokeCount: 0 }).hintStrokeIndex).toBe(0);
  app.call('drawing.restart');
  expect(app.send('drawing.stroke', { points: model.strokes.points[0] }).ok).toBe(false);
  const { drawing } = app.call('drawing.check', { strokes: model.strokes.points });
  const feedback = app.call('session.answer', { answer: drawing, milliseconds: 14000 });
  expect(feedback).toMatchObject({
    isPassed: true, speakNow: independent.question.speech, progress: { answeredCount: answeredCount + 2, totalCount },
  });
  expect(structuredClone(app.saved)).toEqual(before);
}

describe('the ungraded introduction round', () => {
  it('does not pronounce a failed independent drawing, even if the model is available', () => {
    const app = openApp();
    app.call('session.start', { symbols: ['四'] });
    answerCorrectly(app, app.call('session.continue'));
    const independent = app.call('session.continue');
    expect(independent.introductionCheck).toBe('independent');
    const miss = app.call('session.answer', { hasGivenUp: true });
    expect(miss).toMatchObject({ isPassed: false, speakNow: null, progress: { answeredCount: 3 } });
    expect(app.call('session.continue')).toMatchObject({ introductionCheck: 'single', speakNow: null });
  });

  it('respects hidden grid and muted pronunciation on a successful independent attempt', () => {
    const app = openApp();
    app.call('settings.change', { group: 'sound', key: 'playsAutomatically', value: false });
    app.call('settings.change', { group: 'drawing', key: 'showsGrid', value: false });
    expect(app.call('session.start', { symbols: ['あ'] }).speakNow).toBeNull();
    answerCorrectly(app, app.call('session.continue'));
    const independent = app.call('session.continue');
    expect(app.call('drawing.start')).toMatchObject({ showsGrid: false, isTraced: false });
    expect(answerCorrectly(app, independent).speakNow).toBeNull();
  });

  it.each([
    { script: 'hiragana', symbols: [...'あいうえお'], exercise: 'kana-romaji' },
    { script: 'katakana', symbols: ['キャ', 'キュ', 'キョ'], exercise: 'kana-romaji' },
    { script: 'kanji', symbols: ['日', '月', '火'], exercise: 'kanji-meaning' },
  ])('checks each $script card, mixes all of them once and carries the counter into practice', ({ symbols, exercise }) => {
    const app = openApp();
    app.call('settings.change', { group: 'drawing', key: 'judging', value: 'each-stroke' });
    let step = app.call('session.start', { symbols, seed: 12 });
    const { totalCount } = step.progress;
    const progress = (answeredCount: number) => ({
      answeredCount, totalCount, label: `${answeredCount} / ${totalCount}`, share: answeredCount / totalCount,
    });
    const shown: string[] = [];

    for (const symbol of symbols) {
      const completed = shown.length * 4;
      expect(step).toMatchObject({ kind: 'introduction', card: { symbol }, progress: progress(completed) });
      expect(step.speakNow).toBe(step.card.mainSound);
      expect(app.saved.characters.has(symbol)).toBe(false);
      shown.push(symbol);
      writeBothWays(app, symbol);
      const check = app.call('session.continue');
      expect(check).toMatchObject({
        kind: 'question', introductionCheck: 'single', exercise: { id: exercise }, progress: progress(completed + 3), speakNow: null,
        question: { kind: 'choice', symbol, solution: symbol },
      });
      const labels = check.question.options.map((option: { symbol?: string }) => option.symbol);
      expect(labels).toHaveLength(4);
      expect(new Set(check.question.options.map((option: { label: string }) => option.label)).size).toBe(4);
      expect(labels.filter(Boolean).every((candidate: string) => shown.includes(candidate))).toBe(true);
      const before = structuredClone(app.saved);
      expect(answerCorrectly(app, check)).toMatchObject({ speakNow: null, progress: progress(completed + 4) });
      step = app.call('session.continue');
      expect(structuredClone(app.saved)).toEqual(before);
    }

    const beforeMix = shown.length * 4;
    expect(step).toMatchObject({ kind: 'question', introductionCheck: 'mix', question: { kind: 'pairing' }, progress: progress(beforeMix) });
    expect(step.question.pairs.map((pair: { symbol: string }) => pair.symbol)).toEqual(shown);
    expect(answerCorrectly(app, step)).toMatchObject({ speakNow: null, progress: progress(beforeMix + 1) });
    const ordinary = app.call('session.continue');
    expect(ordinary).toMatchObject({ kind: 'question', progress: progress(beforeMix + 1) });
    expect(ordinary.introductionCheck).toBeUndefined();
    expect(app.saved.reviews).toEqual([]);
    expect(app.call('home').today.answerCount).toBe(0);
    for (const character of app.saved.characters.values()) {
      expect(character.memories).toEqual({});
      expect(character.learnedAt).toBeNull();
    }

    expect(answerCorrectly(app, ordinary).progress.answeredCount).toBe(beforeMix + 2);
    expect(app.call('session.close').kind).toBe('summary');
    expect(app.call('home').today.answerCount).toBe(1);
    expect(app.saved.reviews.length).toBeGreaterThan(0);
  });

  it('repeats a missed card then its choice without another introduction, review or scheduled retry', () => {
    const app = openApp();
    app.call('session.start', { symbols: ['あ', 'い'], seed: 1 });
    writeBothWays(app, 'あ');
    let check = app.call('session.continue');
    const before = structuredClone(app.saved);

    for (let miss = 0; miss < 2; miss++) {
      const wrong = check.question.options.find((option: { value: string }) => option.value !== check.question.solution);
      const feedback = app.call('session.answer', { answer: wrong.value, milliseconds: 2000 });
      expect(feedback).toMatchObject({ isPassed: false, speakNow: null, progress: { answeredCount: check.progress.answeredCount + 1 } });
      expect(app.call('session.continue')).toMatchObject({ kind: 'introduction', card: { symbol: 'あ' }, speakNow: null });
      const retry = app.call('session.continue');
      expect(retry).toMatchObject({ introductionCheck: 'single', isRetry: false, question: { symbol: 'あ' }, progress: { answeredCount: check.progress.answeredCount + 2, totalCount: check.progress.totalCount + 2 } });
      check = retry;
      expect(structuredClone(app.saved)).toEqual(before);
    }

    answerCorrectly(app, check);
    expect(app.call('session.continue')).toMatchObject({ kind: 'introduction', card: { symbol: 'い' } });
    expect(structuredClone(app.saved)).toEqual(before);
  });

  it('allows a second deliberate skip, and never grades the matching board even on a miss', () => {
    const app = openApp();
    app.call('session.start', { symbols: ['あ', 'い'] });
    writeBothWays(app, 'あ');

    for (const next of ['あ', 'い']) {
      expect(app.call('session.continue')).toMatchObject({ introductionCheck: 'single', question: { symbol: 'あ' } });
      app.call('session.answer', { hasGivenUp: true });
      expect(app.call('session.continue')).toMatchObject({ kind: 'introduction', card: { symbol: next } });
    }

    writeBothWays(app, 'い');
    answerCorrectly(app, app.call('session.continue'));
    expect(app.call('session.continue').introductionCheck).toBe('mix');
    app.call('session.answer', { hasGivenUp: true });
    expect(app.call('session.continue').introductionCheck).toBeUndefined();
    expect(app.call('session.close')).toEqual({ kind: 'closed' });
    expect(app.saved.reviews).toEqual([]);
    expect(app.call('home').today.answerCount).toBe(0);
  });

  it('leaves already-known cards out of the round and omits a one-pair board', () => {
    const app = openApp();
    const first = app.call('session.start', { symbols: ['日', '月'] });
    const second = app.call('session.mark-known');
    expect(second.kind).toBe('introduction');
    expect(second.card.symbol).not.toBe(first.card.symbol);
    writeBothWays(app, second.card.symbol);
    const check = app.call('session.continue');
    expect(check.question.symbol).toBe(second.card.symbol);
    answerCorrectly(app, check);
    const regular = app.call('session.continue');
    expect(regular.kind).toBe('question');
    expect(regular.introductionCheck).toBeUndefined();
  });

  it('still shows a single reminder before an ordinary question after closing on a check', () => {
    const app = openApp();
    const request = { symbols: ['水'], exerciseId: 'type-meaning', seed: 4 };
    app.call('session.start', request);
    writeBothWays(app, '水');
    const check = app.call('session.continue');
    answerCorrectly(app, check);
    expect(app.call('session.close').kind).toBe('closed');
    expect(app.saved.characters.get('水')?.memories).toEqual({});
    expect(app.saved.reviews).toEqual([]);

    app.now += DAY;
    expect(app.call('session.start', request)).toMatchObject({ kind: 'introduction', card: { symbol: '水' } });
    const question = app.call('session.continue');
    expect(question).toMatchObject({ kind: 'question', exercise: { id: 'type-meaning' }, question: { symbol: '水' } });
    expect(question.introductionCheck).toBeUndefined();
  });
});
