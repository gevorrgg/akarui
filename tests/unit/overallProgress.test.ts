import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';
import { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { getKanaFamilies } from '../../engine/content/kanaRows.ts';
import type { Lesson } from '../../engine/content/types.ts';
import { WORD_TOPICS } from '../../engine/content/wordTopics.ts';
import { DAY, toDayKey } from '../../engine/core/dates.ts';
import { Learner } from '../../engine/core/Learner.ts';
import { createGeneralData, type LearnerData, type WordProgress } from '../../engine/core/learnerData.ts';
import { updateMemory } from '../../engine/core/memory.ts';
import { EngineContext } from '../../engine/interface/EngineContext.ts';
import { describeCompletion, overallProgress } from '../../engine/interface/commands/overallProgress.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { MemoryStorage, START } from './helpers.ts';

const kanji: Lesson[] = JSON.parse(readFileSync('public/content/decks.json', 'utf8')).lessons;
const hiragana = getKanaFamilies('hiragana');
const katakana = getKanaFamilies('katakana');
const total = kanji.length + hiragana.length + katakana.length + WORD_TOPICS.length;

function recalledWord(text: string, missedLater = false): WordProgress {
  const success = { rating: 'good', evidence: 1, isUnaided: true, exerciseId: 'type-word' } as const;
  const first = updateMemory(undefined, { ...success, reviewedAt: START - DAY });
  const second = updateMemory(first, { ...success, reviewedAt: START });
  const reading = missedLater ? updateMemory(second, { ...success, rating: 'again', reviewedAt: START + DAY }) : second;
  return { text, shownAt: START - DAY, reading, meaning: null, unaidedDayCount: 2, lastUnaidedDay: toDayKey(START) };
}

describe('overall course progress', () => {
  test('the compact boundaries reconstruct the ordered membership of every kanji lesson', async () => {
    const library = new ContentLibrary(async name => JSON.parse(readFileSync('public/content/' + name, 'utf8')));
    await library.loadBasics();
    expect(library.indexedKanjiLessons()).toEqual(kanji.map(lesson => [...lesson.symbols]));
  });

  test('counts each built-in lesson once, regardless of shelf, search, active plan or custom copies', () => {
    const app = new HarnessApp(START);
    app.open();
    const path = app.call('decks', { script: 'path' });
    expect(path.overall).toEqual(describeCompletion(0, total));
    const rows = path.levels.flatMap((section: { decks: { id: string }[] }) => section.decks);
    expect(new Set(rows.map((row: { id: string }) => row.id)).size).toBe(total);
    for (const symbol of 'あいうえ') app.call('character.mark-known', { symbol });
    expect(app.call('decks', { script: 'hiragana' }).overall.completed).toBe(0);
    app.call('character.mark-known', { symbol: 'お' });
    expect(app.call('decks', { script: 'katakana' }).overall).toEqual(describeCompletion(1, total));
    app.call('kana.mark-known', { script: 'hiragana' });
    for (const symbol of '一二三四五') app.call('character.mark-known', { symbol });
    app.call('deck.create', { script: 'kanji', name: 'Already in the course', symbols: '一二三四五' });
    app.call('settings.change', { group: 'study', key: 'levels', value: [0] });
    const before = app.call('backup.export').text;
    for (const script of ['path', 'kanji', 'hiragana', 'katakana', 'words']) {
      for (const search of ['', 'no-results-at-all']) {
        expect(app.call('decks', { script, search }).overall).toEqual(describeCompletion(hiragana.length + 1, total));
      }
    }
    expect(app.call('backup.export').text).toBe(before);
    expect(app.saved.words.size).toBe(0);
    expect(app.saved.reviews).toHaveLength(0);
  });

  test('a later mistake affects practice, never the credit for a completed word lesson, even after sync', () => {
    const app = new HarnessApp(START + DAY * 60);
    const greetings = WORD_TOPICS.find(lesson => lesson.id === 'topic-words-greetings')!;
    for (const text of greetings.texts) app.saved.words.set(text, recalledWord(text));
    app.open();
    expect(app.call('decks', { script: 'words' }).overall.completed).toBe(1);
    expect(app.call('deck', { id: greetings.id }).state).toBe('review');
    const learned = app.call('backup.export').text;
    const first = greetings.texts[0];
    app.saved.words.set(first, recalledWord(first, true));
    app.open();
    expect(app.call('deck', { id: greetings.id }).learnedCount).toBe(greetings.texts.length - 1);
    const afterMistake = app.call('backup.export').text;
    const second = new HarnessApp(START + DAY * 61);
    second.open();
    expect(second.call('decks', { script: 'words' }).overall.completed).toBe(0);
    second.call('backup.import', { text: afterMistake });
    expect(second.call('decks', { script: 'words' }).overall.completed).toBe(1);
    second.call('sync.merge', { texts: [learned, afterMistake] });
    second.open();
    expect(second.call('decks', { script: 'words', search: first }).overall).toEqual(describeCompletion(1, total));
    expect(second.saved.characters.size).toBe(0);
  });

  test('an earlier content package without indexed lesson sizes reaches 100% only at the last word', () => {
    const context = new EngineContext({
      readContent: file => readFileSync('public/content/' + file, 'utf8'),
      readReviews: () => '[]',
    });
    const profile: LearnerData = { general: createGeneralData(), characters: new Map(), words: new Map() };
    for (const lesson of [...hiragana, ...katakana, ...kanji]) {
      for (const symbol of lesson.symbols) {
        profile.characters.set(symbol, { symbol, introducedAt: START, learnedAt: START, memories: {} });
      }
    }
    const finalWord = WORD_TOPICS[0].texts[0];
    for (const lesson of WORD_TOPICS) {
      for (const text of lesson.texts) if (text !== finalWord) profile.words.set(text, recalledWord(text));
    }
    context.learner = new Learner(new MemoryStorage(), profile);
    expect(overallProgress(context).label).not.toBe('100%');
    profile.words.set(finalWord, recalledWord(finalWord));
    context.learner = new Learner(new MemoryStorage(), profile);
    expect(overallProgress(context)).toMatchObject({ total, completed: total, label: '100%', percent: 100 });
  });

  test('the caption reserves the two endpoints while the ring keeps its exact value', () => {
    expect(describeCompletion(0, total).label).toBe('0%');
    expect(describeCompletion(1, total)).toMatchObject({ percent: 100 / total, detail: '1 of ' + total + ' lessons completed' });
    expect(describeCompletion(1, total).label).not.toBe('0%');
    expect(describeCompletion(1, 100_000).label).toBe('<0.01%');
    expect(describeCompletion(99_999, 100_000).label).toBe('>99.99%');
    expect(describeCompletion(124, 1000).label).toBe('12.4%');
  });
});
