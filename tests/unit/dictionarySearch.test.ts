import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';
import type { DictionaryRow } from '../../engine/content/types.ts';
import { Engine } from '../../engine/interface/Engine.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

const words = { script: 'words' };
const today = { text: '本日', reading: 'ほんじつ' };
const todayId = 'word:本日';

function open() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

describe('dictionary words beyond the course', () => {
  test('the supplement is disjoint from the course and contains one complete card per spelling', () => {
    const course: string[][] = JSON.parse(readFileSync('public/content/word-index.json', 'utf8'));
    const supplement: DictionaryRow[] = JSON.parse(readFileSync('public/content/dictionary.json', 'utf8'));
    const spellings = [...course, ...supplement].map(row => row[0]);
    expect(new Set(spellings).size).toBe(spellings.length);
    expect(supplement.filter(([text, reading, romaji, meanings, , markup]) =>
      !text || !reading || !romaji || !meanings[0] || !markup)).toEqual([]);
  });

  test.each([true, false])('loads the optional dictionary only once on demand (present: %s)', present => {
    const reads: string[] = [];
    const engine = new Engine({
      readContent(file) {
        reads.push(file);
        const content = readFileSync('public/content/' + file, 'utf8');
        if (present || file !== 'index.json') return content;
        const index = JSON.parse(content);
        delete index.dictionaryFile;
        return JSON.stringify(index);
      },
      readReviews: () => '[]',
    });
    const call = (command: string, options = {}) => {
      const response = JSON.parse(engine.handle(JSON.stringify({ command, now: START, ...options })));
      expect(response.ok).toBe(true);
      return response.result;
    };
    call('open');
    call('home');
    call('decks', { script: 'path' });
    call('browse', words);
    expect(reads).not.toContain('dictionary.json');
    expect(call('browse', { ...words, search: 'honjitsu' }).matchedCount).toBe(present ? 1 : 0);
    expect(call('browse', { ...words, search: '日本' }).entries[0].text).toBe('日本');
    expect(reads.filter(file => file === 'dictionary.json')).toHaveLength(present ? 1 : 0);
  });

  test('finds the same card by spelling, kana, romaji and gloss without changing Learn or My Path', () => {
    const app = open();
    const home = app.call('home');
    const path = { script: 'path' };
    const overall = app.call('decks', path).overall;
    const firstPage = app.call('browse', words);
    const beforeSearch = app.exchanges.length;
    for (const search of ['honjitsu', 'ホンジツ', 'ほんじつ', '本日', 'hon-jitsu', ' HON JITSU ', 'ﾎﾝｼﾞﾂ', 'today']) {
      const { entries } = app.call('browse', { ...words, search });
      expect(entries, search).toContainEqual(expect.objectContaining({
        ...today, mark: expect.objectContaining({ id: todayId }),
      }));
    }
    expect(app.call('word.detail', { id: todayId })).toMatchObject({
      ...today, meaning: expect.stringMatching(/today/i), isIntroduced: false,
    });
    expect(app.call('browse', words)).toEqual(firstPage);
    expect(app.call('home')).toEqual(home);
    expect(app.call('decks', path).overall).toEqual(overall);
    expect(app.exchanges.slice(beforeSearch).flatMap(exchange => exchange.response.changes)).toEqual([]);
  });

  test('keeps homophones searchable and ranks an exact spelling before compounds even on page one', () => {
    const app = open();
    for (const search of ['きょう', 'kyō', '今日', 'konnichi']) {
      const { entries } = app.call('browse', { ...words, search });
      expect(entries, search).toContainEqual(expect.objectContaining({ text: '今日', reading: 'きょう' }));
    }
    expect(app.call('browse', { ...words, search: '明日' }).entries[0].text).toBe('明日');
    expect(app.call('browse', { ...words, search: 'myōnichi' }).entries[0].text).toBe('明日');
    expect(app.call('browse', { ...words, search: 'nippon' }).entries[0].text).toBe('日本');
    expect(app.call('browse', { ...words, search: 'kōhī' }).entries[0].text).toBe('コーヒー');
    expect(app.call('browse', { ...words, search: '日', limit: 1 }).entries[0].text).toBe('日');
  });

  test('a saved word and an edited lesson still resolve on a fresh engine without a prior search', () => {
    const app = open();
    const { id } = app.call('deck.create', { ...words, name: 'Dates', wordIds: ['word:日本'] });
    const wordIds = [todayId, 'word:日本'];
    app.call('deck.save', { id, wordIds });
    app.call('marks.set', { id: todayId, field: 'saved', value: true });
    const restored = open();
    restored.call('backup.import', { text: app.call('backup.export').text });
    restored.open();
    expect(restored.call('browse', { ...words, savedOnly: true }).entries).toMatchObject([
      { ...today, mark: { id: todayId, saved: true }, isIntroduced: false },
    ]);
    expect(restored.call('deck', { id })).toMatchObject({ wordIds, words: [today, { text: '日本' }] });
    expect(restored.call('decks', { ...words, search: 'honjitsu' }).results)
      .toContainEqual(expect.objectContaining({ id }));
    expect(restored.call('session.start', { wordId: todayId, seed: 3 }))
      .toMatchObject({ kind: 'word-introduction', word: today });
    expect(restored.call('session.continue').question.wordText).toBe(today.text);
  });
});
