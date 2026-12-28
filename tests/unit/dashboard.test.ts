import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { createDay } from '../../engine/core/learnerData.ts';
import { describeStreak } from '../../engine/interface/activity.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

function open() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function finishPractice(app: HarnessApp, request: Record<string, unknown>) {
  let step = app.call('session.start', { ...request, seed: 2 });
  const questions = [];
  for (let attempts = 0; step.kind !== 'summary' && attempts < 100; attempts++) {
    if (step.question) {
      questions.push(step.question);
      app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 2500 });
    }
    app.now += 2500;
    step = app.call('session.continue');
  }
  expect(step.kind).toBe('summary');
  return { questions, summary: step.summary };
}

describe('Practice and the main course', () => {
  test('replace, reorder, restore and restart never replace the profile or votes', () => {
    const app = open();
    const pins = () => app.call('home').quickPractice.map((pin: any) => pin.id);
    const defaults = ['characters', 'words', 'handwriting', 'listening'];
    expect(pins()).toEqual(defaults);
    const original = structuredClone(app.saved.general!.settings);
    const ids = ['difficult-characters', 'words', 'kana-romaji', 'characters'];
    expect(app.call('quick.list').defaults.map((choice: { id: string }) => choice.id)).toEqual(defaults);
    app.call('quick.save', { ids });
    expect(app.send('quick.save', { ids: ['words', 'words'] }).ok).toBe(false);
    expect(app.send('quick.save', { ids: ['unavailable'] }).ok).toBe(false);
    app.open(false);
    expect(pins()).toEqual(ids);
    expect(app.saved.general!.settings).toEqual(original);
    expect(app.call('quick.list').choices.find((pin: any) => pin.id === 'listening').available).toBe(false);
    app.call('quick.save', { ids: [] });
    expect(pins()).toEqual(defaults);
    const reordered = [...ids].reverse();
    app.call('quick.save', { ids: reordered });
    app.open();
    expect(pins()).toEqual(reordered);
    app.call('quick.save', { reset: true });
    expect(pins()).toEqual(defaults);
  });

  test.each([
    { saved: [], expected: ['characters', 'words', 'handwriting', 'listening'] },
    { saved: ['words', 'difficult'], expected: ['words', 'difficult-characters', 'characters', 'handwriting'] },
    { saved: ['retired', 'listening'], expected: ['listening', 'characters', 'words', 'handwriting'] },
    { saved: ['words', 'listening', 'kana-romaji', 'characters', 'difficult'], expected: ['words', 'listening', 'kana-romaji', 'characters'] },
  ])('projects old pins $saved into four unique slots without rewriting the backup', ({ saved, expected }) => {
    const app = open();
    const backup = JSON.parse(app.call('backup.export').text);
    backup.general.practicePins = saved;
    app.call('backup.import', { text: JSON.stringify(backup) });
    const home = app.open();
    const menu = app.call('quick.list');
    expect(menu.pinned).toEqual(home.quickPractice);
    expect(menu.pinned.map((choice: { id: string }) => choice.id)).toEqual(expected);
    expect(JSON.parse(app.call('backup.export').text).general.practicePins).toEqual(saved);
  });

  test('returning to the course uses the saved custom profile, not the last quick exercise', () => {
    const app = open();
    expect(app.call('home').profile.id).toBe('smart');
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    const custom = app.call('profile.copy', { id: 'writer' }).profile;
    app.call('profile.save', { profile: { ...custom, source: 'custom', customSymbols: '水' } });
    app.call('profile.activate', { id: custom.id });
    app.call('character.mark-known', { symbol: '日' });
    app.call('session.start', { quickId: 'characters' });
    app.call('session.close');
    expect(app.open().profile.id).toBe(custom.id);
    expect(app.call('session.start', { seed: 3 }).card.symbol).toBe('水');
  });

  test('a manual lesson, library browsing and a named exercise never select another course', () => {
    const app = open();
    const home = app.call('home');
    expect(home).toMatchObject({ hasStarted: false, nextSymbol: 'あ', lessonProgress: 0, lessonPreview: 'あ い う え お' });
    app.call('browse', { script: 'katakana' });
    const lesson = app.call('deck', { id: 'kana-katakana-ka' });
    expect(lesson).toMatchObject({ state: 'new', actionLabel: 'Start Lesson', count: 10 });
    const first = app.call('session.start', { symbols: ['カ', 'キ'] });
    expect(first.card.symbol).toBe('カ');
    app.call('session.continue');
    app.call('session.close');
    expect(app.call('deck', { id: 'kana-katakana-ka' }).actionLabel).toBe('Continue Lesson');
    expect(app.open()).toMatchObject({ script: 'hiragana', nextSymbol: 'あ' });
    for (const symbol of 'あいうえお') app.call('character.mark-known', { symbol });
    const step = app.call('session.start', { quickId: 'kana-romaji' });
    expect(step.exercise.id).toBe('kana-romaji');
    expect(step.question.options).toHaveLength(4);
    expect(app.call('home').script).toBe('hiragana');
    app.call('session.close');
    expect(app.call('deck', { id: 'kana-hiragana-a' }).actionLabel).toBe('Review Lesson');
  });

  test('practice on familiar signs launches the selected skill without a setup screen or unrelated introductions', () => {
    const app = open();
    for (const symbol of 'あいうえおかきくけこ') app.call('character.mark-known', { symbol });
    for (const [quickId, category] of Object.entries({ handwriting: 'writing', listening: 'listening', characters: 'recognition' })) {
      const step = app.call('session.start', { quickId, seed: 6 });
      expect(step.kind).toBe('question');
      expect(step.exercise.category).toBe(category);
      expect(step.progress.totalCount).toBeGreaterThan(0);
      app.call('session.close');
    }
  });

  test('pinned recognition removes the timer, and kanji listening can introduce its first word', () => {
    const app = open();
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    for (const symbol of '一二三四五日本') app.call('character.mark-known', { symbol });
    const step = app.call('session.start', { quickId: 'true-false' });
    expect(step.question.kind).toBe('choice');
    expect(step.question.timeLimitSeconds).toBeUndefined();
    expect(step.title).toBe('Choose the meaning.');
    app.call('session.close');
    const listening = app.call('session.start', { quickId: 'listening' });
    expect(listening.kind).toBe('word-introduction');
    let next = app.call('session.continue');
    expect(next).toMatchObject({ introductionCheck: 'single', question: { wordText: listening.word.text } });
    let graded = 0;
    while (next.kind !== 'summary') {
      if (next.kind === 'question') {
        if (!next.introductionCheck) {
          expect(next.question).toMatchObject({ wordSkill: 'listening', prompt: { kind: 'audio' } });
          expect(next.question.timeLimitSeconds).toBeUndefined();
          graded++;
        }
        app.call('session.answer', { answer: getPerfectAnswer(next.question) });
      }
      next = app.call('session.continue');
    }
    expect(graded).toBeGreaterThan(0);
  });

  test('recent reciprocal misses suggest a contrast, not a one-off mistake or an old pair', () => {
    const app = open();
    for (const symbol of 'シツソン') app.call('character.mark-known', { symbol });
    const exam = { script: 'katakana', filter: 'studying', mode: 'matching', questionCount: 1 };
    for (let round = 1; round <= 3; round++) {
      const step = app.call('session.start', { exam });
      expect(step.isExam).toBe(true);
      const answers = { mistakenIds: ['シ'], mistakenAnswers: { シ: 'tsu' } };
      app.call('session.answer', { answer: answers });
      app.call('session.continue');
      expect(app.call('repeats').confused).toHaveLength(round === 3 ? 1 : 0);
      app.now += 10000;
    }
    const pair = app.call('repeats').confused[0];
    expect(pair.count).toBe(3);
    const { questions, summary } = finishPractice(app, { compare: pair.symbols });
    expect(questions.length).toBeGreaterThanOrEqual(2);
    for (const question of questions) {
      expect(pair.symbols).toContain(question.symbol);
      expect(question.options).toHaveLength(4);
      expect(question.options.map((choice: any) => choice.label)).toEqual(expect.arrayContaining(['shi', 'tsu']));
    }
    expect(summary).toMatchObject({ isQuick: true, accuracyText: '100%' });
    app.now += 46 * DAY;
    expect(app.call('repeats').confused).toEqual([]);
    expect(app.send('session.start', { compare: ['シ', 'つ'] }).ok).toBe(false);
  });

  test('all difficult cards uses separate script rounds without changing the learner’s route', () => {
    const app = open();
    expect(app.call('session.start', { quickId: 'difficult' }).summary.isEmpty).toBe(true);
    const symbols = ['か', 'ケ', '学'];
    for (const symbol of symbols) {
      app.call('character.mark-known', { symbol });
      app.call('character.repeat-often', { symbol, isRepeated: true });
    }
    const { questions } = finishPractice(app, { quickId: 'difficult' });
    expect(new Set(questions.map(question => question.symbol))).toEqual(new Set(symbols));
    expect(app.call('home').script).toBe('hiragana');
  });

  test('local calendar days spanning a year and a gap retain best and active days', () => {
    const active = { ...createDay(), answerCount: 1 };
    const days = { '2024-12-30': active, '2024-12-31': active, '2025-01-01': active,
      '2025-01-02': createDay(), '2025-01-03': active, '2025-01-04': active };
    expect(describeStreak(days, new Date(2025, 0, 5, 1).getTime())).toBe('2 in a row · Best: 3 · 5 active days');
    expect(describeStreak(days, new Date(2025, 0, 6, 22).getTime())).toBe('0 in a row · Best: 3 · 5 active days');
  });
});

describe('after-study reading suggestions from the local pack', () => {
  test('uses recent terms, whole sounds, excerpt coverage and the entire text’s kanji share', () => {
    const app = open();
    for (const symbol of ['きゃ', 'く', 'あ']) app.call('character.mark-known', { symbol });
    const studied = ['きゃ', 'く', 'く', ''];
    const excerpts = ['きゃく', 'ああ', 'キャク', 'きゃくの', 'きゃ。', 'きゃく！', 'きゃく'];
    const response = app.send('reading.suggest', { studied, excerpts, kanjiShares: [0.84, 1, 1, 1, 1, 0.85, 1] });
    expect(response).toMatchObject({ ok: true, result: { index: 5, matches: ['きゃ', 'く'] }, changes: [] });
    expect(app.call('reading.suggest', { studied, excerpts: ['くは', 'あ'], kanjiShares: [1, 1] }))
      .toEqual({ index: -1, matches: [] });
  });

  test('a malformed or oversized local shortlist cannot accidentally select an unrelated text', () => {
    const app = open();
    for (const shares of [[], [-1], [1.1], ['1']]) {
      expect(app.send('reading.suggest', { studied: ['水'], excerpts: ['水'], kanjiShares: shares }))
        .toMatchObject({ ok: false, error: { code: 'invalid-request' }, changes: [] });
    }
    expect(app.send('reading.suggest', { studied: ['水'], excerpts: Array(61).fill('水'), kanjiShares: Array(61).fill(1) }))
      .toMatchObject({ ok: false, error: { code: 'invalid-request' } });
  });
});
