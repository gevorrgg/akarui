/** The home-screen widget reads a projection of the course. It never runs a training session. */
import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';
import { getKanaFamilies, getKanaRows } from '../../engine/content/kanaRows.ts';
import type { WidgetCatalog, WidgetSnapshot } from '../../engine/content/widgetCards.ts';
import { DAY } from '../../engine/core/dates.ts';
import { createGeneralData } from '../../engine/core/learnerData.ts';
import { Engine } from '../../engine/interface/Engine.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createWidgetCatalog, widgetReadings } from '../../tools/data/widgetCards.ts';
import { loadLibrary, START } from './helpers.ts';

const catalog = JSON.parse(readFileSync('public/content/widget-cards.json', 'utf8')) as WidgetCatalog;

function openApp() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function sources(app: HarnessApp) {
  return app.call<WidgetSnapshot>('widget.snapshot').sources;
}

function symbolsOf(app: HarnessApp, id: string) {
  return sources(app).find(source => source.id === id)?.symbols;
}

describe('widget course catalog', () => {
  test('ships the generated answer table and level order, not words, strokes or a copy per source', async () => {
    const library = await loadLibrary();
    const { levels } = JSON.parse(readFileSync('public/content/decks.json', 'utf8'));
    expect(catalog).toEqual(createWidgetCatalog(library, levels));
    expect(new Set(catalog.sources.map(source => source.id)).size).toBe(catalog.sources.length);
    const symbols = new Set(catalog.sources.flatMap(source => source.symbols));
    expect(new Set(Object.keys(catalog.cards))).toEqual(symbols);
    expect(catalog.cards['きゃ']).toEqual({ reading: 'kya', meaning: '' });
    expect(catalog.cards['キャ']).toEqual(catalog.cards['きゃ']);
    expect(catalog.cards['食']).toMatchObject({ reading: 'たべる', meaning: 'eat', kun: expect.arrayContaining(['たべる']) });
    expect(catalog.cards['日']).toMatchObject({ on: ['ニチ', 'ジツ'], kun: ['ひ'] });
    expect(catalog.cards['山']).toMatchObject({ on: expect.arrayContaining(['サン']), kun: expect.arrayContaining(['やま']) });
    expect(widgetReadings([], [])).toEqual([]);
    expect(widgetReadings([], ['-な.い', 'い'])).toEqual(['ない']);
    expect(widgetReadings(['あ.う', 'あう'], ['あい'])).toEqual(['あう']);
    expect(Object.values(catalog.cards).some(card => card.on && !card.kun)).toBe(true);
    expect(Object.values(catalog.cards).some(card => !card.on && card.kun)).toBe(true);
    const levelsInCatalog = catalog.sources.filter(source => source.id.startsWith('jlpt:'));
    expect(levelsInCatalog.map(source => source.id)).toEqual(['jlpt:5', 'jlpt:4', 'jlpt:3', 'jlpt:2', 'jlpt:1', 'jlpt:0']);
    for (const source of levelsInCatalog) {
      const level = library.getLevel(source.symbols[0])!;
      expect(source.symbols).toEqual(library.getSymbolsOfLevel(level));
    }
  });

  test.each(['hiragana', 'katakana'] as const)('keeps %s sounds whole and families separate', script => {
    const chart = catalog.sources.find(source => source.id === script);
    expect(chart?.symbols).toEqual(getKanaRows(script).flatMap(row => row.symbols));
    const lessons = catalog.sources.filter(source => source.id.startsWith(`kana-${script}-`));
    expect(lessons.map(source => source.symbols)).toEqual(getKanaFamilies(script).map(family => family.symbols));
  });
});

describe('widget.snapshot', () => {
  test('requires open and never substitutes material for an empty source', () => {
    const app = new HarnessApp(START);
    expect(app.send('widget.snapshot')).toMatchObject({ ok: false, error: { code: 'not-open' }, changes: [] });
    app.open();
    expect(app.send('widget.snapshot')).toEqual({
      ok: true, changes: [], result: {
        version: 1, wordCards: {},
        sources: [
          { id: 'difficult', name: 'Difficult Characters', symbols: [] },
          { id: 'difficult-words', name: 'Difficult Words', symbols: [], words: true },
          { id: 'saved-characters', name: 'Saved Characters', symbols: [] },
          { id: 'saved-words', name: 'Saved Words', symbols: [], words: true },
          { id: 'my-list', name: 'My List', symbols: [] },
          { id: 'confused', name: 'Often Confused', symbols: [] },
          { id: 'recent', name: 'Recently Learned', symbols: [] },
        ],
      },
    });
  });

  test('tracks edits, renames, duplicates, empty lessons and deletion by ID across reopen and restore', () => {
    const app = openApp();
    const create = (script: string, symbols: string) => app.call('deck.create', {
      name: 'Morning', description: 'Private notes', script, symbols,
    }).id;
    const kanji = create('kanji', '日きゃ月日');
    const kana = create('hiragana', 'きゃキャ き きゅきゃ');
    const other = create('katakana', 'きゃキャ');
    const duplicate = create('katakana', '');
    const expected = [
      { id: `lesson:${kanji}`, name: 'Morning · Kanji', symbols: ['日', '月'] },
      { id: `lesson:${kana}`, name: 'Morning · Hiragana', symbols: ['きゃ', 'き', 'きゅ'] },
      { id: `lesson:${other}`, name: 'Morning · Katakana', symbols: ['キャ'] },
      { id: `lesson:${duplicate}`, name: 'Morning · Katakana (2)', symbols: [] },
    ];
    expect(sources(app).slice(0, 4)).toEqual(expected);
    const backup = JSON.parse(app.call('backup.export').text);
    delete backup.general.decks[0].script;
    const restored = openApp();
    restored.call('backup.import', { text: JSON.stringify(backup) });
    expect(sources(restored).slice(0, 4)).toEqual(expected);
    restored.call('deck.save', { id: kana, name: 'Evening', symbols: 'ぎゃ' });
    restored.call('deck.save', { id: other, symbols: '' });
    restored.call('deck.delete', { id: duplicate });
    restored.open();
    expect(sources(restored).slice(0, 3)).toEqual([
      expected[0],
      { id: `lesson:${kana}`, name: 'Evening · Hiragana', symbols: ['ぎゃ'] },
      { id: `lesson:${other}`, name: 'Morning · Katakana', symbols: [] },
    ]);
    expect(symbolsOf(restored, `lesson:${duplicate}`)).toBeUndefined();
  });

  test('follows live Difficult Cards, recent mistakes and My List without duplicate symbols', () => {
    const app = openApp();
    app.call('character.toggle-list', { symbol: '学' });
    app.call('character.toggle-list', { symbol: '日' });
    app.call('character.mark-known', { symbol: 'ぬ' });
    app.call('character.repeat-often', { symbol: 'ぬ', isRepeated: true });
    expect(symbolsOf(app, 'my-list')).toEqual(['学', '日']);
    expect(symbolsOf(app, 'difficult')).toEqual(['ぬ']);
    app.saved.general!.confusions = { ぬ: { め: 3, ヌ: 4 }, め: { ぬ: 1 }, シ: { ツ: 1 } };
    app.saved.general!.confusedAt = { 'ぬ|め': START };
    app.open();
    expect(symbolsOf(app, 'confused')).toEqual(['ぬ', 'め']);
    expect(symbolsOf(app, 'difficult')).toEqual(['ぬ', 'め']);
    expect(symbolsOf(app, 'difficult')).toEqual(app.call('repeats').practiceSymbols);
    app.now += 46 * DAY;
    expect(symbolsOf(app, 'confused')).toEqual([]);
    app.call('character.repeat-often', { symbol: 'ぬ', isRepeated: false });
    app.call('character.toggle-list', { symbol: '学' });
    expect(symbolsOf(app, 'difficult')).toEqual([]);
    expect(symbolsOf(app, 'my-list')).toEqual(['日']);
  });

  test('recent cards need a learning date, newest first, and disappear when forgotten', () => {
    const app = openApp();
    const learned = getKanaRows('hiragana').flatMap(row => row.symbols).slice(-22);
    for (const symbol of learned) {
      app.now++;
      app.call('character.mark-known', { symbol });
    }
    app.saved.characters.set('あ', { symbol: 'あ', introducedAt: app.now, learnedAt: null, memories: {} });
    app.open();
    expect(symbolsOf(app, 'recent')).toEqual(learned.toReversed().slice(0, 20));
    app.call('character.forget', { symbol: learned.at(-1) });
    expect(symbolsOf(app, 'recent')).toEqual(learned.toReversed().slice(1, 21));
  });

  test('reopening the same batch in a different storage order keeps the same recent cards', () => {
    const app = openApp();
    app.call('kana.mark-known', { script: 'hiragana' });
    const before = symbolsOf(app, 'recent');
    app.saved.characters = new Map([...app.saved.characters].reverse());
    app.open();
    expect(symbolsOf(app, 'recent')).toEqual(before);
  });

  test('no writes, altered memories, leaked notes or interrupted drawing while refreshing', () => {
    const app = openApp();
    app.call('character.mark-known', { symbol: '日' });
    app.call('character.note', { symbol: '日', text: 'Not for the widget' });
    app.call('session.start', { symbols: ['きゃ'], seed: 1 });
    const step = app.call('session.continue');
    expect(step.introductionCheck).toBe('guided');
    const drawing = app.call('drawing.start');
    const before = app.call('backup.export').text;
    const first = app.send('widget.snapshot');
    expect(first).toMatchObject({ ok: true, changes: [] });
    expect(JSON.stringify(first)).not.toContain('Not for the widget');
    expect(app.send('widget.snapshot')).toEqual(first);
    expect(app.call('backup.export').text).toEqual(before);
    expect(app.call('drawing.stroke', { points: drawing.strokes.points[0] }).isAccepted).toBe(true);
  });

  test('unloaded advanced kanji in a lesson or confused pair need no dictionary or review reads', () => {
    const reads: string[] = [];
    const engine = new Engine({
      readContent(name) {
        reads.push(name);
        return readFileSync('public/content/' + name, 'utf8');
      },
      readReviews() {
        reads.push('reviews');
        return '[]';
      },
    });
    const [first, second] = catalog.sources.find(source => source.id === 'jlpt:0')!.symbols;
    const general = createGeneralData();
    general.decks = [{ name: 'Advanced cards', description: '', id: 'my-lesson', symbols: first + second }];
    general.confusions = { [first]: { [second]: 3 } };
    const call = (command: string, args = {}) => JSON.parse(engine.handle(JSON.stringify({ command, now: START, ...args })));
    expect(call('open', { general })).toMatchObject({ ok: true });
    expect(reads).not.toContain('kanji-level-0.json');
    reads.length = 0;
    const snapshot = call('widget.snapshot');
    expect(snapshot).toMatchObject({ ok: true, changes: [] });
    expect(snapshot.result.sources[0].symbols).toEqual([first, second]);
    expect(snapshot.result.sources[1].symbols).toEqual([first, second].sort());
    expect(reads).toEqual([]);
  });
});
