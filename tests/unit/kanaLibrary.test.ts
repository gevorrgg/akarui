/** Browsing Cards and Lessons does not change the script used for daily practice. */
import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

interface KanaCards {
  tiles: { symbol: string }[];
  kanaRows: { name: string; groupName: string; symbols: string[] }[];
  learnedCount: number;
  totalCount: number;
}

function openApp(): HarnessApp {
  const app = new HarnessApp(SCENARIO_START);
  app.open();

  return app;
}

describe('choosing a script on Lessons', () => {
  test.each([
    ['hiragana', 'きゃ', 2], ['katakana', 'ギャ', 3],
  ] as const)('normal %s practice teaches %s through graded writing as well as its sound', (script, symbol, mostStars) => {
    const app = openApp();
    const id = `kana-${script}-kya`;
    const lesson = () => app.call<{ kanji: { symbol: string; state: string }[]; learnedCount: number }>('deck', { id });
    const symbols = lesson().kanji.map(card => card.symbol);

    for (let day = 0; day < 5; day++) {
      let step = app.call('session.start', { symbols, seed: 7 + day });
      while (step.kind !== 'summary') {
        if (step.kind === 'question') {
          app.call('session.answer', { answer: getPerfectAnswer(step.question) });
        }
        step = app.call('session.continue');
      }
      app.now += DAY;
    }

    const progress = app.saved.characters.get(symbol)!;
    expect(progress.learnedAt).not.toBeNull();
    expect(progress.memories.writing!.unaidedSuccessCount).toBeGreaterThan(0);
    expect(progress.memories.listening?.wasLastAnswerCorrect).toBe(true);
    expect(lesson().kanji.find(card => card.symbol === symbol)).toMatchObject({ state: 'learned', starCount: 2, mostStars });
    expect(app.call<KanaCards>('browse', { script }).learnedCount).toBe(lesson().learnedCount);
    if (mostStars === 2) {
      expect(app.call('character', { symbol }).mastery.description).toBe('Known: sound, writing.');
    }
  });

  test('lists, searches and opens each kana script with its own Up next while studying kanji', () => {
    const app = openApp();
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    app.call('settings.change', { group: 'study', key: 'kanaGroups', value: ['combined'] });

    for (const symbol of ['きゃ', 'きゅ', 'きょ', 'ぎゃ', 'ぎゅ', 'ぎょ']) {
      app.call('character.mark-known', { symbol });
    }

    const before = app.call('settings').values.study;
    const hiragana = app.call('decks', { script: 'hiragana' });
    const katakana = app.call('decks', { script: 'katakana' });
    expect(hiragana.levels[0].decks[0].isNext).toBe(false);
    expect(hiragana.levels[1].decks[0]).toMatchObject({ isNext: false, learnedCount: 6 });
    expect(hiragana.levels[1].decks[1]).toMatchObject({ isNext: true, description: 'しゃ しゅ しょ · じゃ じゅ じょ' });
    const next = katakana.levels[1].decks[0];
    expect(next).toMatchObject({ isNext: true, description: 'キャ キュ キョ · ギャ ギュ ギョ', learnedCount: 0 });
    expect(app.call('deck', { id: next.id })).toMatchObject({ isNext: true, name: 'Kya + Gya' });
    expect(app.call('decks', { script: 'katakana', search: ' KYO ' }).results).toEqual([next]);
    expect(app.call('decks', { script: 'katakana', search: 'きょ' }).results).toEqual([]);
    expect(app.call('decks').levels[0].level).toBe(5);
    expect(app.call('settings').values.study).toEqual(before);
  });

  test('previews My list and custom kanji lessons while studying hiragana', () => {
    const app = openApp();
    app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
    const custom = app.call('deck.create', { name: 'Days', symbols: '日' });
    app.call('character.toggle-list', { symbol: '魚' });

    const lessons = app.call('decks', { script: 'kanji' });
    expect(lessons.custom).toMatchObject([{ id: custom.id }]);
    const [match] = app.call('decks', { script: 'kanji', search: '魚' }).results;
    expect(match).toMatchObject({ matches: '魚', isNext: true, studyCount: 1 });
    expect(app.call('deck', { id: match.id })).toMatchObject({ isNext: true, studyCount: 1 });
    expect(app.call('decks').levels[0].decks[0]).toMatchObject({ description: 'あ い う え お', isNext: true });
    expect(app.call('settings').values.study.script).toBe('hiragana');
  });
});

describe('kana rows on Cards', () => {
  test.each(['hiragana', 'katakana'])('keeps %s chart rows separate, in tile order, with the same learned totals as lessons', script => {
    const app = openApp();
    const isHiragana = script === 'hiragana';
    app.call('character.mark-known', { symbol: isHiragana ? 'きゃ' : 'キャ' });
    const cards = app.call<KanaCards>('browse', { script });
    const { levels } = app.call('decks', { script });

    expect(cards.kanaRows).toHaveLength(26);
    expect(cards.kanaRows[0]).toEqual({ name: 'A', groupName: 'Basic', symbols: [...(isHiragana ? 'あいうえお' : 'アイウエオ')] });
    expect(cards.kanaRows[10].groupName).toBe('Voiced');
    expect(cards.kanaRows[15]).toEqual({
      name: 'Kya', groupName: 'Combined', symbols: isHiragana ? ['きゃ', 'きゅ', 'きょ'] : ['キャ', 'キュ', 'キョ'],
    });
    expect(cards.kanaRows.flatMap(row => row.symbols)).toEqual(cards.tiles.map(tile => tile.symbol));
    expect(cards.totalCount).toBe(104);
    expect(cards.learnedCount).toBe(1);
    expect(levels[1].learnedCount).toBe(cards.learnedCount);
    expect(levels[1].decks[0].name).toBe('Kya + Gya');
  });

  test.each(['hiragana', 'katakana'])('only built-in %s row names are abbreviated', script => {
    const app = openApp();
    app.call('settings.change', { group: 'study', key: 'script', value: script });
    const title = 'My Ka row + other Rows';
    const { id } = app.call('deck.create', { name: title, script, symbols: 'あア' });
    const { levels } = app.call('decks', { script });
    const families = levels.flatMap((level: { decks: { name: string }[] }) => level.decks);
    expect(families.map((lesson: { name: string }) => lesson.name)).toEqual([
      'A', 'Ka + Ga', 'Sa + Za', 'Ta + Da', 'Na', 'Ha + Ba + Pa', 'Ma', 'Ya', 'Ra', 'Wa',
      'Kya + Gya', 'Sha + Ja', 'Cha', 'Nya', 'Hya + Bya + Pya', 'Mya', 'Rya',
    ]);
    expect(app.call<KanaCards>('browse', { script }).kanaRows.every(row => !/\brows?\b/i.test(row.name))).toBe(true);
    expect(app.call('home').lessonName).toMatch(/ · A$/);
    app.open();
    expect(app.call('deck', { id }).name).toBe(title);
    expect(app.call('deck', { id: `kana-${script}-ga` })).toMatchObject({ id: `kana-${script}-ka`, name: 'Ka + Ga' });
  });

  test('keeps the original row name after filtering and drops empty rows', () => {
    const app = openApp();
    app.call('kana.mark-known', { script: 'hiragana' });
    const unseen = () => app.call<KanaCards>('browse', { script: 'hiragana', filter: 'unseen' });
    expect(unseen()).toMatchObject({ tiles: [], kanaRows: [], learnedCount: 104 });

    for (const symbol of ['い', 'きゅ', 'きょ']) {
      app.call('character.forget', { symbol });
    }

    const cards = unseen();
    expect(cards.kanaRows).toEqual([
      { name: 'A', groupName: 'Basic', symbols: ['い'] },
      { name: 'Kya', groupName: 'Combined', symbols: ['きゅ', 'きょ'] },
    ]);
    expect(cards.tiles.map(tile => tile.symbol)).toEqual(['い', 'きゅ', 'きょ']);
    expect(cards.learnedCount).toBe(101);
    expect(cards.totalCount).toBe(104);
  });

  test('keeps kanji and search results flat', () => {
    const app = openApp();
    expect(app.call('browse', { script: 'kanji' })).not.toHaveProperty('kanaRows');
    expect(app.call('browse', { script: 'hiragana', search: 'kyo' })).not.toHaveProperty('kanaRows');
  });
});
