/** Native entry points use the same lesson identity, but not the same admission policy. */
import { readFileSync } from 'node:fs';
import { getKanaFamilies } from '../../engine/content/kanaRows.ts';
import { beforeAll, describe, expect, test } from 'vitest';
import { WORD_TOPICS } from '../../engine/content/wordTopics.ts';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { listSpellingSymbols } from '../../engine/training/wordSymbols.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START, loadLibrary } from './helpers.ts';

interface Row {
  id: string;
  name: string;
  script: string;
  isCurrent: boolean;
  pathTurnId?: string;
  topicHeading?: string;
  preview: string;
  count: number;
}

interface Stage {
  name: string;
  level: number;
  progressText: string;
  decks: Row[];
}

function afterKana(kanji = '') {
  const app = new HarnessApp(START);
  app.open();
  for (const script of ['hiragana', 'katakana']) app.call('kana.mark-known', { script });
  for (const symbol of kanji) app.call('character.mark-known', { symbol });
  return app;
}

function path(app: HarnessApp) {
  return app.call<{levels: Stage[]; overall: {total: number; completed: number}}>('decks', { script: 'path' });
}

let library: ContentLibrary;
beforeAll(async () => { library = await loadLibrary([5, 4, 3, 2, 1, 0]); });

describe('The path follows spelling dependencies, not the first sign in a subject', () => {
  test('N5 starts with the two number families and their useful counters, then changes subject', () => {
    const app = afterKana();
    const before = app.call('backup.export').text;
    const { levels, overall } = path(app);
    const first = levels[2];
    expect(first.decks.slice(0, 6).map(row => row.name)).toEqual([
      'Count 1 to 5', 'Counting things', 'Count 6 to 10', 'Counting more things', 'Sun, Moon and Land', 'The Elements',
    ]);
    expect(first.decks.slice(0, 6).map(row => row.topicHeading)).toEqual([
      'Numbers & Counters', undefined, undefined, undefined, 'Nature', undefined,
    ]);
    expect(first.decks[0]).toMatchObject({ id: app.call('home').lessonId, isCurrent: true });
    expect(first.progressText).toBe('0%');
    const later = levels.find(stage => stage.decks.some(row => row.name === 'Numbers and quantities · 数'))!;
    expect(later.name).toBe('JLPT N2');
    expect(later.decks.some(row => row.topicHeading === 'Numbers & Counters')).toBe(true);
    const matches: Row[] = app.call('decks', { script: 'path', search: 'Numbers & Counters' }).results;
    expect(matches.map(row => row.name)).toEqual(expect.arrayContaining(['Count 1 to 5', 'Numbers and quantities · 数']));
    expect(matches.every(row => !row.topicHeading)).toBe(true);
    expect(path(app).overall).toEqual(overall);
    expect(app.call('backup.export').text).toBe(before);
    expect(app.call('session.start').card.symbol).toBe('一');
  });

  test('every complete topic follows all its signs, preserving every stage and every library ID', () => {
    const app = afterKana();
    const { levels, overall } = path(app);
    const words = new Map(WORD_TOPICS.map(lesson => [lesson.id, lesson]));
    const catalogue = JSON.parse(readFileSync('public/content/decks.json', 'utf8')) as { lessons: { id: string; symbols: string }[] };
    const families = new Map(catalogue.lessons.map(lesson => [lesson.id, [...lesson.symbols]]));
    for (const script of ['hiragana', 'katakana'] as const) {
      for (const family of getKanaFamilies(script)) {
        families.set('kana-' + script + '-' + library.get(family.symbols[0]).romaji, family.symbols);
      }
    }
    const signs = new Set<string>();
    const visited = new Set<string>();
    for (const stage of levels) {
      expect(stage.decks[0].topicHeading).toBeTruthy();
      const sequence: string[] = [];
      for (const row of stage.decks) {
        expect(visited.has(row.id)).toBe(false);
        visited.add(row.id);
        if (row.script !== 'words') {
          const symbols = families.get(row.id)!;
          sequence.push(row.id);
          for (const symbol of symbols) signs.add(symbol);
        } else {
          const topic = words.get(row.id)!;
          for (const text of topic.texts) {
            const missing = listSpellingSymbols(library, text).filter(sign => !signs.has(sign));
            expect(missing, stage.name + ': ' + text).toEqual([]);
          }
          words.delete(row.id);
        }
      }
      if (stage.level <= 5) {
        const reference = app.call('decks', { script: 'kanji' }).levels.find((s: Stage) => s.level === stage.level);
        expect(sequence).toEqual(reference.decks.map((row: Row) => row.id));
      }
    }
    expect(words.size).toBe(0);
    expect(visited.size).toBe(overall.total);
    expect(signs.size).toBe(5208);
  });

  test.each([
    ['一二三', 'topic-words-counting', ['一つ', '二つ', '三つ']],
    ['学生', 'topic-words-school', ['学生']],
    ['日本人', 'topic-words-people', ['日本', '日本人']],
  ] as const)('current %s uses a safe slice for preview, details and actual practice', (known, id, expected) => {
    const app = afterKana(known);
    const backup = app.call('backup.export').text;
    const home = app.call('home');
    const { levels, overall } = path(app);
    const rows = levels.flatMap(stage => stage.decks);
    const current = rows.find(row => row.isCurrent)!;
    expect(rows.filter(row => row.id === id)).toHaveLength(1);
    expect(current).toMatchObject({ id, preview: home.nextSymbol, count: expected.length });
    expect(home.lessonId).toBe(id);
    const detail = app.call('deck', { id: current.pathTurnId });
    expect(detail.wordIds).toEqual(expected.map(text => 'word:' + text));
    expect(app.call('deck', { id }).wordIds.length).toBeGreaterThan(expected.length);
    expect(app.call('decks', { script: 'words', search: current.name }).results.find((row: Row) => row.id === id))
      .not.toHaveProperty('pathTurnId');
    expect(app.call('backup.export').text).toBe(backup);
    const introductions: string[] = [];
    let step = app.call('session.start', { wordDeckId: detail.id, seed: 7 });
    while (step.kind !== 'summary') {
      if (step.kind === 'word-introduction') introductions.push(step.word.text);
      else app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 4200 });
      step = app.call('session.continue');
    }
    app.call('session.close');
    expect(introductions).toEqual(expected);
    expect([...app.saved.words.keys()]).toEqual(expected);
    expect(app.saved.general?.wordCourse?.[0].topicId).toBe(id);
    const exported = app.call('backup.export').text;
    const reopened = afterKana();
    reopened.call('backup.import', { text: exported });
    reopened.open();
    expect(path(reopened).overall).toEqual(overall);
    expect(reopened.call('sync.merge', { texts: [exported, backup] }).hasChanges).toBe(false);
    expect(path(reopened).levels.flatMap(stage => stage.decks).filter(row => row.id === id)).toHaveLength(1);
    expect(reopened.saved.words.size).toBe(expected.length);
  });

  test('an automatically selected subset never advertises an unavailable lead spelling', () => {
    const app = afterKana('日月山川');
    const home = app.call('home');
    const current = path(app).levels.flatMap(stage => stage.decks).find(row => row.isCurrent)!;
    expect(home.nextSymbol).toBe('山川');
    expect(home.lessonName).toBe('Words · ' + current.name);
    expect(current.name).not.toContain('大山');
    expect(app.call('deck', { id: current.pathTurnId }).wordIds).toEqual(['word:山川']);
  });

  test('search results describe what the selected row will actually open', () => {
    const app = afterKana('学生');
    const matches = (script: string, search: string) => app.call('decks', { script, search }).results
      .find((row: Row) => row.id === 'topic-words-school');
    expect(matches('path', '学生').pathTurnId).toBe('course-学生');
    expect(matches('path', '学校')).toBeUndefined();
    expect(matches('words', '学校').pathTurnId).toBeUndefined();
  });

  test('a real one-sign dictionary entry stays available for reading without repeating the sign lesson', () => {
    const app = afterKana('水');
    expect(app.call('home').nextSymbol).not.toBe('水');
    expect(app.saved.words.has('水')).toBe(false);
    expect(app.call('session.start', { wordId: 'word:水', seed: 12 }).word.text).toBe('水');
    const check = app.call('session.continue');
    expect(check.question.wordSkill).toBe('reading');
    app.call('session.answer', { answer: getPerfectAnswer(check.question), milliseconds: 4200 });
    expect(app.call('session.continue').question.wordSkill).toBe('reading');
  });

  test('a future technical lesson stays deliberately available without moving the course', () => {
    const app = afterKana('一二三');
    const initial = app.call('home');
    const manual = app.call('decks', { script: 'words', search: '数値' }).results
      .find((row: Row) => row.name === 'Numbers and quantities · 数');
    expect(app.call('deck', { id: manual.id }).wordIds).toEqual(['word:数', 'word:数値', 'word:指数', 'word:量', 'word:数量']);
    expect(app.call('session.start', { wordDeckId: manual.id }).word.text).toBe('数');
    app.call('session.close');
    expect(app.call('home').lessonId).toBe(initial.lessonId);
    expect(app.call('session.start').word.text).toBe('一つ');
    expect(app.saved.general?.wordCourse?.[0].texts).toEqual(['一つ', '二つ', '三つ']);
  });
});
