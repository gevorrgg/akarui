/** The native protocol must persist the route, not infer it from the last page visited. */
import { describe, expect, test } from 'vitest';
import { getStudyKanaRows, type KanaScript } from '../../engine/content/kanaRows.ts';
import { createGeneralData } from '../../engine/core/learnerData.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { DAY, SCENARIO_START } from '../../tools/studyScenario.ts';

function openApp(previous?: HarnessApp): HarnessApp {
  const app = new HarnessApp(previous?.now ?? SCENARIO_START);
  if (previous) {
    Object.assign(app.saved, structuredClone(previous.saved));
  }
  app.open();

  return app;
}

function selectScript(app: HarnessApp, script: string) {
  return app.call('settings.change', { group: 'study', key: 'script', value: script });
}

/** Fast-forward through all but the final row with the same saved progress as a real user. */
function leaveLastRow(app: HarnessApp, script: KanaScript): HarnessApp {
  const rows = getStudyKanaRows(script);
  const last = rows.at(-1)!;
  const finished = openApp();
  finished.call('kana.mark-known', { script });
  for (const [symbol, progress] of finished.saved.characters) {
    if (!last.symbols.includes(symbol)) {
      app.saved.characters.set(symbol, progress);
    }
  }

  app.now += DAY;
  return openApp(app);
}

describe('the first Start Learning', () => {
  test('enables both alphabets in family order without making browsing a study choice', () => {
    const app = openApp();
    expect(app.saved.general!.settings.study).toMatchObject({
      script: 'hiragana', followsKanaCourse: true, kanaGroups: ['basic', 'voiced', 'combined'],
    });
    expect(app.call('home')).toMatchObject({
      nextSymbol: 'あ', newCount: 5, automaticRoute: { description: 'Automatic: Hiragana → Katakana → Kanji' },
    });
    expect(app.send('browse', { script: 'kanji' }).changes).toEqual([]);
    expect(app.send('decks', { script: 'katakana' }).changes).toEqual([]);
    expect(app.send('deck', { id: 'kana-katakana-ka' }).changes).toEqual([]);

    for (const first of ['あ', 'か', 'が', 'さ', 'ざ']) {
      let lesson = app.call('session.start', { seed: 7 });
      // Vocabulary can be interleaved, but cannot change the order of character families.
      if (lesson.kind === 'word-introduction') {
        while (lesson.kind === 'word-introduction') lesson = app.call('session.mark-known');
        if (lesson.kind !== 'summary') app.call('session.close');
        lesson = app.call('session.start', { seed: 7 });
      }
      expect(lesson).toMatchObject({ kind: 'introduction', card: { script: 'hiragana', symbol: first } });
      let step = lesson;
      while (step.kind === 'introduction') {
        step = app.call('session.mark-known');
      }
      app.call('session.close');
      app.now += DAY;
    }
  });

  test.each(['hiragana', 'katakana'] as const)('advances only after actual practice finishes %s, not the final card', script => {
    const beginner = openApp();
    if (script === 'katakana') {
      beginner.call('kana.mark-known', { script: 'hiragana' });
    }
    const app = leaveLastRow(beginner, script);
    const next = script === 'hiragana' ? 'katakana' : 'kanji';
    const first = next === 'katakana' ? 'ア' : '一';
    const lastRow = getStudyKanaRows(script).at(-1)!.symbols;
    let sawLastCheck = false;
    // One session per day, not a loop that silently clears the vocabulary queue
    // before going to bed. The final row must get a turn after the first cohort.
    for (let day = 0; day < 8 && app.saved.general!.settings.study.script === script; day++) {
      let step = app.call('session.start', { seed: day + 5 });
      if (day === 1) {
        expect(step).toMatchObject({ kind: 'introduction', card: { script, symbol: lastRow[0] } });
      }
      while (step.kind !== 'summary') {
        expect(app.saved.general!.settings.study.script).toBe(script);
        if (step.kind === 'question') {
          if (step.introductionCheck === 'mix' && !step.question.wordText) {
            sawLastCheck = true;
            for (const symbol of lastRow) {
              expect(app.saved.characters.get(symbol)?.learnedAt).toBeNull();
            }
          }
          app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
        }
        step = app.call('session.continue');
      }
      app.now += DAY;
    }
    expect(sawLastCheck).toBe(true);
    expect(lastRow.every(symbol => app.saved.characters.get(symbol)?.learnedAt != null)).toBe(true);
    expect(app.saved.general!.settings.study.script).toBe(next);
    const restarted = openApp(app);
    expect(restarted.call('home')).toMatchObject({ script: next, nextSymbol: first });
    expect(restarted.call('session.start', { seed: 4 })).toMatchObject({ card: { script: next, symbol: first } });
  });

  test('respects enabled groups and advances past an already known second alphabet', () => {
    const app = openApp();
    app.call('kana.mark-known', { script: 'katakana' });
    for (const row of getStudyKanaRows('hiragana', ['voiced'])) {
      for (const symbol of row.symbols) app.call('character.mark-known', { symbol });
    }
    expect(app.call('home').script).toBe('hiragana');
    const changed = app.call('settings.change', { group: 'study', key: 'kanaGroups', value: ['voiced'] });
    expect(changed.values.study).toMatchObject({ script: 'kanji', followsKanaCourse: false });
    expect(app.saved.characters.has('あ')).toBe(false);
    expect(openApp(app).call('home').automaticRoute).toBeNull();
  });

  test('selecting Kanji directly is a persisted manual choice, not knowledge or an erase', () => {
    const app = openApp();
    const before = structuredClone(app.saved);
    selectScript(app, 'kanji');
    expect(app.saved.characters).toEqual(before.characters);
    expect(app.saved.general!.days).toEqual({});
    expect(app.saved.reviews).toEqual([]);
    expect(openApp(app).call('session.start', { seed: 7 })).toMatchObject({ card: { script: 'kanji', symbol: '一' } });

    const partial = openApp();
    partial.call('character.mark-known', { symbol: 'あ' });
    const progress = structuredClone(partial.saved.characters);
    selectScript(partial, 'kanji');
    expect(openApp(partial).saved.characters).toEqual(progress);
    expect(partial.call('home')).toMatchObject({ script: 'kanji', automaticRoute: null, kanaToConfirm: null });
  });

  test.each(['hiragana', 'katakana'] as const)('an explicit %s selection stays manual, including across a restore', script => {
    const app = openApp();
    selectScript(app, script);
    expect(app.call('home')).toMatchObject({ script, automaticRoute: null });
    const restored = openApp();
    restored.call('backup.import', { text: app.call('backup.export').text });
    expect(openApp(restored).call('home')).toMatchObject({ script, automaticRoute: null });
  });

  test.each([true, false])('confirming each alphabet advances even on a manual plan (automatic: %s)', automatic => {
    const app = openApp();
    if (!automatic) selectScript(app, 'hiragana');
    expect(app.call('home').automaticRoute ?? {}).not.toHaveProperty('skipLabel');
    expect(app.call('kana.mark-known', { script: 'hiragana' })).toMatchObject({
      script: 'katakana', nextSymbol: 'ア', kanaToConfirm: { buttonLabel: 'I already know katakana' },
    });
    const reopened = openApp(app);
    expect(reopened.call('home').script).toBe('katakana');
    expect(reopened.saved.characters.size).toBe(104);
    expect(reopened.call('kana.mark-known', { script: 'katakana' })).toMatchObject({
      script: 'kanji', nextSymbol: '一', automaticRoute: null, kanaToConfirm: null,
    });
    expect(openApp(reopened).call('home').script).toBe('kanji');
    expect(reopened.saved.characters.size).toBe(208);
  });

  test('a saved script from before the course is manual, even with no cards', () => {
    const app = new HarnessApp(SCENARIO_START);
    app.saved.general = createGeneralData();
    expect(app.open()).toMatchObject({ script: 'kanji', automaticRoute: null });
    app.saved.general.settings.study.script = 'katakana';
    expect(app.open().script).toBe('katakana');
    app.call('kana.mark-known', { script: 'hiragana' });
    expect(openApp(app).call('home')).toMatchObject({ script: 'katakana', automaticRoute: null });
    expect(app.saved.characters.size).toBe(104);
  });

  test('even partial saved progress without settings is not a fresh install', () => {
    const app = new HarnessApp(SCENARIO_START);
    app.saved.characters.set('水', { symbol: '水', introducedAt: app.now, learnedAt: null, memories: {} });
    expect(app.open()).toMatchObject({ script: 'kanji', automaticRoute: null, hasStarted: true });
    expect(app.saved.characters.size).toBe(1);
  });

  test('erasing progress after reaching kanji restarts Learn, My Path and the first session together', () => {
    const app = openApp();
    const firstLesson = app.call('home').lessonId;
    app.call('kana.mark-known', { script: 'hiragana' });
    app.call('kana.mark-known', { script: 'katakana' });
    expect(app.call('home')).toMatchObject({ script: 'kanji', automaticRoute: null });

    const beginning = {
      script: 'hiragana', nextSymbol: 'あ', lessonId: firstLesson, hasStarted: false,
      automaticRoute: { description: 'Automatic: Hiragana → Katakana → Kanji' },
    };
    expect(app.call('progress.erase')).toMatchObject(beginning);
    expect(app.saved.characters.size).toBe(0);
    const restarted = openApp(app);
    expect(restarted.call('home')).toMatchObject(beginning);
    const path = restarted.call<{ levels: { decks: { id: string; isCurrent: boolean }[] }[] }>('decks', { script: 'path' });
    const current = path.levels.flatMap(section => section.decks).filter(lesson => lesson.isCurrent);
    expect(current.map(lesson => lesson.id)).toEqual([firstLesson]);
    expect(restarted.call('session.start', { seed: 7 })).toMatchObject({
      kind: 'introduction', card: { script: 'hiragana', symbol: 'あ' },
    });
    restarted.call('session.close');
    expect(restarted.call('kana.mark-known', { script: 'hiragana' }).script).toBe('katakana');
    expect(restarted.call('kana.mark-known', { script: 'katakana' }).script).toBe('kanji');
  });

  test('erasing progress restarts automatic and manual plans without losing the group filter', () => {
    const app = openApp();
    app.call('settings.change', { group: 'study', key: 'kanaGroups', value: ['combined'] });
    app.call('kana.mark-known', { script: 'hiragana' });
    expect(app.call('home').script).toBe('katakana');
    expect(app.call('progress.erase')).toMatchObject({ script: 'hiragana', nextSymbol: 'きゃ', hasStarted: false });
    for (const script of ['katakana', 'kanji']) {
      selectScript(app, script);
      const previous = structuredClone(app.saved.general!.settings);
      expect(app.call('progress.erase')).toMatchObject({ script: 'hiragana', nextSymbol: 'きゃ' });
      expect(app.saved.general!.settings).toEqual({
        ...previous, study: { ...previous.study, script: 'hiragana', followsKanaCourse: true },
      });
    }
  });

  test('changing script cannot change existing memories, review history, or daily counts', () => {
    const app = openApp();
    let step = app.call('session.start', { seed: 9 });
    while (step.kind !== 'summary') {
      if (step.kind === 'question') {
        app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
      }
      step = app.call('session.continue');
    }
    const history = structuredClone(app.saved);
    expect(history.reviews.length).toBeGreaterThan(0);
    const skip = app.send('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    expect(skip.changes.map(change => change.kind)).toEqual(['save-general']);
    const restarted = openApp(app);
    expect(restarted.saved.reviews).toEqual(history.reviews);
    expect(restarted.saved.characters).toEqual(history.characters);
    expect(restarted.saved.general!.days).toEqual(history.general!.days);
    expect(restarted.call('home')).toMatchObject({ script: 'kanji', automaticRoute: null });
  });

  test('sync advances the local course but never opts a manual learner into it', () => {
    const device = openApp();
    const other = openApp();
    other.call('kana.mark-known', { script: 'hiragana' });
    const texts = [other.call('backup.export').text];
    const merged = device.call('sync.merge', { texts });
    expect(merged.home).toMatchObject({ script: 'katakana', automaticRoute: { description: 'Automatic: Katakana → Kanji' } });
    expect(JSON.parse(merged.deviceFileText).general.settings.study.script).toBe('katakana');
    expect(openApp(device).call('home').script).toBe('katakana');
    const manual = openApp();
    selectScript(manual, 'kanji');
    manual.call('sync.merge', { texts });
    expect(openApp(manual).call('home')).toMatchObject({ script: 'kanji', automaticRoute: null });
  });
});
