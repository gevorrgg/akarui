/** The Learn preview, automatic launch and the counters seen through the native protocol. */
import { describe, expect, it } from 'vitest';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';

function startKatakana(questionCount: number) {
  const app = new HarnessApp(new Date(2026, 0, 5, 9).getTime());
  app.open(true);
  app.call('kana.mark-known', { script: 'hiragana' });
  app.call('profile.save', { profile: { id: 'smart', questionCount } });
  return app;
}

function finish(app: HarnessApp, seed: number, options: Record<string, unknown> = {},
  behaviour: { skipFirst?: boolean; missAt?: number } = {}) {
  let step = app.call('session.start', { seed, ...options });
  const first = step;
  let visible = 0;
  let graded = 0;
  let retries = 0;
  const tested: string[] = [];
  let last;
  while (step.kind !== 'summary' && visible < 160) {
    expect(step.progress.answeredCount).toBe(visible);
    visible++;
    expect(step.progress.totalCount).toBeGreaterThanOrEqual(visible);
    if (behaviour.skipFirst && visible === 1) {
      step = app.call('session.mark-known');
      continue;
    }
    if (step.kind === 'question') {
      if (!step.introductionCheck) {
        graded++;
        tested.push(step.question.wordText ?? step.question.symbol);
      }
      if (step.isRetry) retries++;
      const miss = !step.introductionCheck && graded === behaviour.missAt;
      const response = miss ? { hasGivenUp: true } : { answer: getPerfectAnswer(step.question) };
      const feedback = app.call('session.answer', { ...response, milliseconds: 3000 });
      expect(feedback.isPassed).toBe(!miss);
      last = feedback.progress;
      expect(last.answeredCount).toBe(visible);
    }
    app.now += 3000;
    step = app.call('session.continue');
  }
  expect(step.kind).toBe('summary');
  if (last) expect(last.totalCount).toBe(visible);
  return { first, last, visible, graded, tested, retries, summary: step.summary };
}

describe('Automatic course availability', () => {
  it.each([28, 20])('consolidates, then teaches Ka + Ga on the same day (budget %i)', questionCount => {
    const app = startKatakana(questionCount);
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 5 });
    app.call('settings.change', { group: 'study', key: 'questionsPerDay', value: 20 });
    const vowels = finish(app, 3);
    const words = finish(app, 4);
    expect(vowels.summary.newSymbols).toEqual([...'アイウエオ']);
    expect(words.summary.newWords.length).toBeGreaterThan(0);
    expect(words.summary.canContinue).not.toBe(false);
    expect(app.open(true)).toMatchObject({ practiceOnly: false, canStartSession: true, newCount: 0 });
    const mixed = finish(app, 5);
    expect(mixed.graded).toBeGreaterThan(0);
    expect(mixed.summary.newSymbols).toEqual([]);
    expect(mixed.summary.canContinue).not.toBe(false);

    const home = app.call('home');
    expect(home).toMatchObject({ lessonName: 'Katakana · Ka + Ga', newCount: 5, nextSymbol: 'カ',
      lessonPreview: 'カ キ ク ケ コ', hasReachedLimit: true, limitText: 'Daily goal reached!', canStartSession: true });
    expect(home.sessionText).not.toMatch(/tomorrow|extra practice/i);
    const path = app.call('decks', { script: 'path', search: 'Ka + Ga' });
    expect(path.results).toContainEqual(expect.objectContaining({ id: home.lessonId, isCurrent: true }));
    expect(app.open(true)).toMatchObject({ nextSymbol: 'カ', sessionText: home.sessionText });
    const nextRow = finish(app, 6);
    expect(nextRow.first).toMatchObject({ kind: 'introduction', card: { symbol: 'カ' } });
    expect(nextRow.summary.newSymbols).toEqual([...'カキクケコ']);
    expect(nextRow.first.progress.totalCount).toBe(nextRow.visible);
    expect(app.saved.general!.settings.study).toMatchObject({ newPerDay: 5, questionsPerDay: 20 });
    expect(app.saved.general!.days['2026-01-05'].introducedCount).toBe(10);
    app.now = new Date(2026, 0, 6, 9).getTime();
    expect(app.open(true)).toMatchObject({ hasReachedLimit: false, canStartSession: true });
  });

  it('keeps the legacy familiar-only request separate from a deliberate early lesson launch', () => {
    const app = startKatakana(28);
    finish(app, 3);
    finish(app, 4);
    const practice = finish(app, 5, { extraPractice: true });
    expect(practice.first.progress.totalCount).toBe(practice.visible);
    expect(practice.summary.canContinue).not.toBe(false);
    expect(new Set(practice.tested)).toEqual(new Set([...'アイウエオ']));
    expect(app.call('home')).toMatchObject({ practiceOnly: false, canStartSession: true, profile: { id: 'smart' } });
    expect(app.call('session.start', { symbols: [...'カキクケコ'] })).toMatchObject({ kind: 'introduction', card: { symbol: 'カ' } });
  });

  it('resumes a partial row on the next local day, but never promises tomorrow for a disabled limit', () => {
    const app = startKatakana(28);
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 0 });
    expect(app.call('home')).toMatchObject({ canStartSession: false, sessionText: 'New characters are paused in Settings.' });
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 2 });
    expect(finish(app, 3).summary.newSymbols).toEqual(['ア', 'イ']);
    finish(app, 4);
    expect(app.open(true)).toMatchObject({ practiceOnly: false, newCount: 0, sessionText: expect.stringMatching(/practice/i) });
    app.now = new Date(2026, 0, 6).getTime();
    expect(app.call('home')).toMatchObject({ newCount: 2, practiceOnly: false, nextSymbol: 'ウ', lessonPreview: 'ウ エ' });
    expect(finish(app, 6).summary.newSymbols).toEqual(['ウ', 'エ']);
  });

  it('gives the outstanding miss priority over both new words and the next row', () => {
    const app = startKatakana(28);
    const vowels = finish(app, 3, {}, { missAt: 15 });
    expect(app.call('home')).toMatchObject({ practiceOnly: false, newCount: 0, sessionText: expect.stringMatching(/1 review/i) });
    const review = finish(app, 4);
    expect(review.tested).toEqual([vowels.tested.at(-1)]);
    expect(review.first.progress.totalCount).toBe(1);
    expect(finish(app, 5).summary.newWords.length).toBeGreaterThan(0);
  });

  it('counts a retry and removes known character and word checks without fake reviews', () => {
    const app = startKatakana(28);
    const vowels = finish(app, 3, {}, { skipFirst: true, missAt: 3 });
    expect(vowels.retries).toBeGreaterThan(0);
    expect(vowels.tested).not.toContain('ア');
    const words = finish(app, 4, {}, { skipFirst: true });
    expect(words.tested).not.toContain(words.first.word.text);
    expect(app.call('home').today.answerCount).toBe(vowels.graded + words.graded);
  });

  it('does not finish the denominator on manual interruption', () => {
    const app = startKatakana(28);
    let step = app.call('session.start', { seed: 3 });
    while (step.kind !== 'question' || step.introductionCheck) {
      if (step.kind === 'question') app.call('session.answer', { answer: getPerfectAnswer(step.question) });
      step = app.call('session.continue');
    }
    const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
    expect(feedback.progress.answeredCount).toBeLessThan(feedback.progress.totalCount);
    expect(app.call('session.close').kind).toBe('summary');
    expect(app.call('home').today.answerCount).toBe(1);
  });

  it('counts only eligible targets in a small, explicitly requested exercise', () => {
    const app = startKatakana(28);
    const result = finish(app, 3, { symbols: [...'アイウエオ'], exerciseId: 'missing-strokes' });
    expect(result.first.progress.totalCount).toBe(result.visible);
    expect(result.graded).toBeGreaterThan(0);
    expect(result.tested).not.toContain('イ');
  });

  it.each(['reader', 'writer', 'listener', 'five-way'])('provides consolidation and continued progress without changing the %s profile', id => {
    const app = startKatakana(28);
    app.call('profile.save', { profile: { id, questionCount: 28 } });
    app.call('profile.activate', { id });
    const session = finish(app, 3);
    expect(session.first.progress.totalCount).toBe(session.visible);
    expect(app.call('home')).toMatchObject({ practiceOnly: false, canStartSession: true, profile: { id } });
    for (let seed = 4; seed < 10 && app.call('home').nextSymbol !== 'カ'; seed++) {
      expect(finish(app, seed).summary.isEmpty).not.toBe(true);
    }
    expect(app.call('home')).toMatchObject({ profile: { id }, nextSymbol: 'カ' });
    expect(finish(app, 10).summary.newSymbols).toContain('カ');
  });

  it.each([28, 20])('plans only real visible steps for a new row (budget %i)', questionCount => {
    const app = startKatakana(questionCount);
    const vowels = finish(app, 3);
    expect(vowels.last.totalCount).toBe(vowels.visible);
    expect(vowels.first.progress.totalCount).toBe(vowels.visible);
    expect(app.call('home').today.answerCount).toBe(vowels.graded);
  });
});
