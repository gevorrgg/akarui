/** Public protocol checks: page boundaries, typed identities, lessons, backup and two offline devices. */
import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';
import { WORD_TOPICS } from '../../engine/content/wordTopics.ts';
import { mergeWordCourse } from '../../engine/core/wordCourse.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { meaningsOverlap, scoreMeaning } from '../../engine/questions/meanings.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

function open() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function know(app: HarnessApp, symbols: string) {
  for (const symbol of symbols) app.call('character.mark-known', { symbol });
}

const words = { script: 'words' };
const save = { field: 'saved', value: true };

describe('one catalogue, four categories', () => {
  test('imports a real 3.4.0 export and cannot resurrect an old alias after removing its flag', () => {
    // Produced by 79d5fd1 on a disposable learner after a graded build-word exercise.
    const text = readFileSync(new URL('../fixtures/words-3.4.0.json', import.meta.url), 'utf8');
    const original = JSON.parse(text);
    const app = new HarnessApp(Date.UTC(2026, 10, 6));
    app.open();
    app.call('backup.import', { text });
    app.open();
    expect(app.saved.characters.size).toBe(6);
    expect(app.saved.general?.practicePins).toEqual(original.general.practicePins);
    expect(app.call('deck', { id: 'deck-hiragana-mw3dkcps' }).name).toBe('My A');
    expect(app.saved.words.get('あい')?.meaning).toEqual(original.words[0].meaning);
    const id = 'word:愛';
    expect(app.call('word.detail', { id })).toMatchObject({
      isIntroduced: false, mark: { saved: true, difficult: true },
    });
    app.call('marks.set', { id, field: 'difficult', value: false });
    app.call('sync.merge', { texts: [text] });
    expect(app.call('sync.merge', { texts: [text] }).hasChanges).toBe(false);
    app.open();
    expect(app.call('word.detail', { id }).mark).toMatchObject({ saved: true, difficult: false });
    expect(app.saved.words.has('愛')).toBe(false);
  });

  test('searches spelling, constituent, both readings, Hepburn and meaning without leaking levels', () => {
    const app = open();
    expect(app.call('home').scripts.map((choice: any) => choice.value)).toEqual(['kanji', 'hiragana', 'katakana', 'words']);
    const page = app.call('browse', { ...words, limit: 2 });
    expect(page.matchedCount).toBeGreaterThan(10000);
    expect(page.entries).toHaveLength(2);
    expect(page.levels).toEqual([]);
    expect(page.filters.map((filter: any) => filter.label)).toEqual(['All', 'Learning', 'Strong', 'Not started']);
    expect(app.call('browse', { ...words, offset: 1, limit: 1 }).entries[0]).toEqual(page.entries[1]);
    for (const search of ['美しい', '美', 'うつくしい', 'ウツクシイ', 'Utsukushii', 'beautiful']) {
      const result = app.call('browse', { ...words, search, limit: 200 });
      expect(result.entries.map((entry: any) => entry.text)).toContain('美しい');
    }
    const detail = app.call('word.detail', { id: 'word:美しい' });
    expect(detail).toMatchObject({ text: '美しい', reading: 'うつくしい', kanji: [{ symbol: '美' }], isIntroduced: false });
    expect(detail.skills.map((skill: any) => skill.name)).toEqual(['Meaning', 'Reading', 'Listening', 'Recall', 'Writing']);
    expect(app.saved.words.size).toBe(0);
  });

  test('Saved intersects search, strength, script and JLPT without adding Difficult or changing the learner', () => {
    const app = open();
    const scope = { ...words, savedOnly: true, search: 'Japan' };
    expect(app.call('browse', scope)).toMatchObject({ entries: [], matchedCount: 0, emptyText: expect.any(String) });
    for (const id of ['word:日本', 'word:美しい', 'character:日', 'character:きゃ', 'character:ア']) app.call('marks.set', { id, ...save });
    app.call('marks.set', { field: 'difficult', id: 'word:日本人', value: true });
    expect(app.call('browse', { ...scope, filter: 'unseen' }).entries).toMatchObject([{ text: '日本' }]);
    expect(app.call('browse', { ...scope, filter: 'studying' }).matchedCount).toBe(0);
    const filters = { script: 'kanji', savedOnly: true, search: '日' };
    expect(app.call('browse', { ...filters, level: 4 }).matchedCount).toBe(0);
    expect(app.call('browse', { ...filters, level: 5 }).tiles).toMatchObject([{ symbol: '日' }]);
    for (const [script, symbol] of [['hiragana', 'きゃ'], ['katakana', 'ア']]) {
      expect(app.call('browse', { script, savedOnly: true }).tiles).toMatchObject([{ symbol }]);
    }
    expect(app.saved.characters.size + app.saved.words.size).toBe(0);
    expect(app.saved.general!.settings.study.script).toBe('hiragana');
  });

  test('keeps historical alias memory but never grants spelling credit or merges homophones', () => {
    const app = open();
    const old = JSON.parse(app.call('backup.export').text);
    old.general.savedMarks = { 'word:あい': { isMarked: true, changedAt: START } };
    old.words = [{ text: 'あい', reading: null, meaning: null, unaidedDayCount: 0, lastUnaidedDay: '', shownAt: START }];
    app.call('backup.import', { text: JSON.stringify(old) });
    expect(app.call('word.detail', { id: 'word:愛' })).toMatchObject({ isIntroduced: false, mark: { saved: true } });
    expect(app.saved.words.has('あい')).toBe(true);
    expect(app.saved.words.has('愛')).toBe(false);
    for (const text of ['あい', 'いえ', 'うえ', 'あお']) expect(app.call('marks.get', { id: 'word:' + text })).toEqual({});
    expect(app.call('word.detail', { id: 'word:ありがとう' }).reading).toBe('ありがとう');
  });
});

describe('Vocabulary lessons', () => {
  test('the つ series counts items in search, details, lessons and practice, not bare digits', () => {
    const app = open();
    const labels = ['one item', 'two items', 'three items', 'four items', 'five items', 'six items', 'seven items', 'eight items', 'nine items'];
    for (const [index, numeral] of [...'一二三四五六七八九'].entries()) {
      const text = numeral + 'つ';
      const meaning = labels[index];
      expect(app.call('word.detail', { id: 'word:' + text })).toMatchObject({ text, meaning });
      expect(app.call('browse', { ...words, search: meaning }).entries).toContainEqual(expect.objectContaining({ text, meaning }));
      expect(app.call('word.detail', { id: 'word:' + numeral }).meanings).not.toContain(meaning);
    }
    const id = 'topic-words-counting';
    expect(app.call('deck', { id }).words.map((word: { meaning: string }) => word.meaning)).toEqual(labels.slice(0, 5));
    expect(app.call('session.start', { wordDeckId: id, seed: 3 }).word).toMatchObject({
      text: '一つ', reading: 'ひとつ', meaning: 'one item', kanji: [{ symbol: '一', meaning: 'one' }],
    });
    expect(app.call('session.continue').question.prompt.text).toBe('one item');
  });

  test('different counts remain valid alternatives and cannot be mistaken for typos', () => {
    expect(meaningsOverlap(['two items'], ['three items'])).toBe(false);
    expect(meaningsOverlap(['two items'], ['two'])).toBe(true);
    for (const answer of ['two items', 'two things', '2 items', 'two']) expect(scoreMeaning(answer, ['two items'])).toBe(1);
    expect(scoreMeaning('nine items', ['five items'])).toBe(0);
  });

  test('one real word and its gloss identify a topic, a path row and custom search results without editing notes', () => {
    const app = open();
    const title = 'Basic greetings';
    for (const script of ['path', 'words']) {
      const row = app.call('decks', { script, search: title }).results[0];
      expect(row).toMatchObject({ id: 'topic-words-greetings', preview: 'おはよう' });
      expect(row.description).toContain('good morning');
    }
    const wordIds = ['word:ありがとう', 'word:学校', 'word:美しい'];
    const description = 'My own annotation';
    const { id } = app.call('deck.create', { ...words, name: 'My vocabulary', description, wordIds });
    for (const search of [description, 'utsukushii', 'school']) {
      const results = app.call('decks', { ...words, search }).results;
      const row = results.find((lesson: {id: string}) => lesson.id === id);
      expect(row.preview).toBe('学校');
      expect(row.description).toBe('school, thank you, beautiful');
    }
    expect(app.call('deck', { id })).toMatchObject({
      description, wordIds,
      words: [
        { text: 'ありがとう', reading: 'ありがとう', meaning: expect.stringContaining('thank you') },
        { text: '学校', reading: 'がっこう', meaning: expect.stringContaining('school') },
        { text: '美しい', reading: 'うつくしい', meaning: expect.stringContaining('beautiful') },
      ],
    });
  });

  test('all topics use actual entries, while personal edits, widget sources and deletion merge once', () => {
    const app = open();
    const topics = app.call('decks', words).levels.flatMap((level: any) => level.decks);
    expect(topics).toHaveLength(WORD_TOPICS.length);
    for (const topic of WORD_TOPICS) {
      expect(topic.texts.length).toBeGreaterThanOrEqual(5);
      expect(topic.texts.length).toBeLessThanOrEqual(10);
      expect(app.call('deck', { id: topic.id }).words.map((entry: any) => entry.text)).toEqual(topic.texts);
    }
    const draft = { ...words, name: 'Row of favourites', wordIds: ['word:日本', 'word:日本', 'word:食べる'] };
    const { id } = app.call('deck.create', draft);
    expect(app.send('deck.create', { ...draft, wordIds: ['word:not-real'] }).ok).toBe(false);
    for (const attempt of [1, 2]) {
      app.now += attempt;
      expect(app.call('deck.add-word', { id, wordId: 'word:美しい' }).count).toBe(3);
    }
    const source = app.call('widget.snapshot').sources.find((entry: any) => entry.id === 'lesson:' + id);
    expect(source).toMatchObject({ words: true, symbols: ['日本', '食べる', '美しい'] });
    const backup = app.call('backup.export').text;
    const phone = open();
    phone.call('backup.import', { text: backup });
    phone.now += 100;
    const wordIds = ['word:美しい', 'word:日本'];
    phone.call('deck.save', { id, wordIds });
    const texts = [phone.call('backup.export').text];
    expect(app.call('sync.merge', { texts }).hasChanges).toBe(true);
    expect(app.call('sync.merge', { texts }).hasChanges).toBe(false);
    expect(app.call('deck', { id })).toMatchObject({ name: draft.name, wordIds });
    expect(app.call('session.start', { wordDeckId: id }).word.text).toBe('美しい');
    app.call('session.close');
    app.now += 200;
    app.call('deck.delete', { id });
    app.call('sync.merge', { texts: [backup, ...texts] });
    expect(app.call('decks', words).custom).toEqual([]);
    expect(app.saved.general!.settings.study.script).toBe('hiragana');
  });

  test('a launched cohort survives newly unlocked words, cancellation and restart', () => {
    const app = open();
    know(app, 'あいうえお');
    const offer = app.call('home');
    expect(offer.nextWordId).toBe('word:いいえ');
    const first = app.call('decks', { script: 'path' }).levels[0].decks.find((row: any) => row.isCurrent);
    expect(first.id).toBe(offer.lessonId);
    expect(first).toMatchObject({ preview: 'いいえ', description: expect.stringContaining('no') });
    expect(app.saved.general?.wordCourse).toBeUndefined();
    const lesson = app.call('deck', { id: first.id });
    expect(lesson.wordIds).toContain('word:いいえ');
    app.call('session.start', { wordDeckId: first.id });
    app.call('session.close');
    know(app, 'かきくけこ');
    app.open();
    const start = app.call('session.start');
    expect(start.word.text).toBe(offer.nextSymbol);
    const check = app.call('session.continue');
    expect(check).toMatchObject({ introductionCheck: 'single', speakNow: null });
    const progress = structuredClone(app.saved.words.get(start.word.text));
    app.call('session.answer', { hasGivenUp: true });
    const reminder = app.call('session.continue');
    expect(reminder).toMatchObject({ kind: 'word-introduction', word: { text: start.word.text }, speakNow: null });
    const retry = app.call('session.continue');
    app.call('session.answer', { answer: getPerfectAnswer(retry.question) });
    app.call('session.continue');
    expect(app.saved.words.get(start.word.text)).toEqual(progress);
    expect(app.saved.reviews).toEqual([]);
    app.call('session.close');
    app.open();
    expect(app.call('deck', { id: first.id }).wordIds).toEqual(lesson.wordIds);
    expect(app.call('session.start', { wordDeckId: first.id }).word.text).toBe(lesson.words[1].text);
  });

  test('intersecting offline cohorts converge without multiplying references', () => {
    const first = [{ id: 'course-a', createdAt: 1, texts: ['日本', '日本人'] }];
    const second = [{ id: 'course-b', createdAt: 1, texts: ['日本', '大学'] }];
    const merged = mergeWordCourse(first, second);
    expect(merged).toEqual(mergeWordCourse(second, first));
    expect(merged.flatMap(lesson => lesson.texts)).toEqual(['日本', '日本人', '大学']);
    expect(mergeWordCourse(merged, second)).toEqual(merged);
  });
});

describe('refreshing the library and exam scope', () => {
  test('a changed Saved set with the same size and a changed voice cannot reuse stale eligibility', () => {
    const app = open();
    const scope = { script: 'words', savedOnly: true };
    app.call('audio.set', { hasAudio: true });
    app.call('marks.set', { id: 'word:日本', ...save });
    const options = () => app.call('exam.options', scope);
    expect(options().modes.some((mode: any) => mode.value === 'listening')).toBe(true);
    app.call('audio.set', { hasAudio: false });
    expect(options().modes.some((mode: any) => mode.value === 'listening')).toBe(false);
    app.call('marks.set', { id: 'word:日本', ...save, value: false });
    app.call('marks.set', { id: 'word:美しい', ...save });
    const exam = { ...scope, mode: 'reading', questionCount: 0 };
    expect(app.call('session.start', { exam }).question.wordText).toBe('美しい');
    app.call('session.close');
    app.call('marks.set', { id: 'word:美しい', ...save, value: false });
    expect(app.send('session.start', { exam }).ok).toBe(false);
    expect(app.saved.words.size).toBe(0);
  });

  test('independent new words on two devices survive re-import with one shared lesson', () => {
    const laptop = open();
    know(laptop, 'あいうえお');
    const id = laptop.call('home').lessonId;
    laptop.call('session.start');
    laptop.call('session.close');
    const tablet = open();
    tablet.call('backup.import', { text: laptop.call('backup.export').text });
    tablet.open();
    for (const [app, text] of [[laptop, '美しい'], [tablet, '日本']] as const) {
      app.now += 60_000;
      let step = app.call('session.start', { wordId: 'word:' + text, seed: 89 });
      while (step.kind !== 'summary') {
        if (step.question) app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
        step = app.call('session.continue');
      }
    }
    const texts = [laptop, tablet].map(app => app.call('backup.export').text);
    for (const app of [tablet, laptop]) {
      app.call('sync.merge', { texts });
      app.open();
      expect(app.call('sync.merge', { texts }).hasChanges).toBe(false);
      expect([...app.saved.words.keys()].sort()).toEqual(['日本', '美しい']);
      expect(app.saved.general!.wordCourse?.map(lesson => lesson.id)).toEqual([id]);
      expect(app.saved.characters.has('美')).toBe(false);
    }
  });
});
