/** Cross-page behaviour through the same JSON interface used by all six native platforms. */
import { describe, expect, test } from 'vitest';
import { TOPIC_SECTIONS, WORD_TOPICS } from '../../engine/content/wordTopics.ts';
import { mergeWordCourse } from '../../engine/core/wordCourse.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

interface Summary {
  id: string;
  name: string;
  script: string;
  isCurrent: boolean;
  isNext: boolean;
  learnedCount: number;
  learningCount: number;
}

interface Section {
  level: number;
  name: string;
  decks: Summary[];
  learnedCount: number;
  totalCount: number;
  isCurrent: boolean;
}

function beginner() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function chapters(app: HarnessApp, script = 'path') {
  const response = app.call<{ levels: Section[] }>('decks', { script });
  expect(app.exchanges.at(-1)!.response.changes).toEqual([]);
  return response.levels;
}

function search(app: HarnessApp, script: string, term: string): string[] {
  const result = app.call<{ results: Summary[] }>('decks', { script, search: term });
  expect(app.exchanges.at(-1)!.response.changes).toEqual([]);
  return result.results.map(lesson => lesson.id);
}

function know(app: HarnessApp, symbols: string) {
  for (const symbol of symbols) app.call('character.mark-known', { symbol });
}

/** Current is a single engine identity, not a guess based on a title, shelf, or the first unlearned row. */
function current(app: HarnessApp) {
  const home = app.call('home');
  const route = chapters(app);
  const matching = route.flatMap(section => section.decks).filter(deck => deck.isCurrent);
  expect(matching).toHaveLength(1);
  expect(matching[0].id).toBe(home.lessonId);
  expect(home.lessonName.endsWith(' · ' + matching[0].name)).toBe(true);
  expect(route.filter(section => section.isCurrent)).toHaveLength(1);
  expect(route.find(section => section.isCurrent)?.decks).toContain(matching[0]);
  return matching[0];
}

describe('My Path is the Learn projection', () => {
  test('eight stages link every real lesson once in character-course order', () => {
    const app = beginner();
    const home = app.call('home');
    expect(home.scripts.map((choice: {value: string}) => choice.value)).toEqual(['kanji', 'hiragana', 'katakana', 'words']);
    const route = chapters(app);
    expect(route.map(section => section.name)).toEqual([
      'Hiragana', 'Katakana', 'JLPT N5', 'JLPT N4', 'JLPT N3', 'JLPT N2', 'JLPT N1', 'Advanced',
    ]);
    expect(route.map(section => section.level)).toEqual([11, 12, 5, 4, 3, 2, 1, 0]);
    expect(new Set(route.map(section => section.level)).size).toBe(route.length);
    expect(route.reduce((sum, section) => sum + section.totalCount, 0)).toBe(5208);
    expect(current(app)).toMatchObject({ name: 'A', script: 'hiragana', isNext: false });
    expect(route.flatMap(section => section.decks).filter(deck => deck.isNext)).toMatchObject([{ name: 'Ka + Ga' }]);
    const rows = route.flatMap(section => section.decks);
    expect(new Set(rows.map(row => row.id)).size).toBe(rows.length);
    expect(rows.filter(deck => deck.script === 'words').length).toBe(WORD_TOPICS.length);
    for (const [position, script] of ['hiragana', 'katakana'].entries()) {
      const shelf = chapters(app, script);
      expect(shelf.map(section => section.name)).toEqual(['Basic', 'Combined']);
      expect(shelf.flatMap(section => section.decks.map(deck => deck.id))).toEqual(route[position].decks.filter(deck => deck.script === script).map(deck => deck.id));
    }
    expect(chapters(app, 'kanji').map(section => section.level)).toEqual([5, 4, 3, 2, 1, 0]);
    expect(app.saved.words.size + app.saved.characters.size + app.saved.reviews.length).toBe(0);
  });

  test('search, preview and starting an advanced lesson do not select a new study script', () => {
    const app = beginner();
    const original = current(app);
    const future = chapters(app, 'kanji').at(-1)!.decks[0];
    expect(search(app, 'path', future.name)).toContain(future.id);
    expect(search(app, 'path', 'Count 1 to 5')).toContain('lesson-5-1');
    expect(search(app, 'path', 'キャ')).toContain('kana-katakana-kya');
    const symbols = app.call('deck', { id: future.id }).kanji.map((card: {symbol: string}) => card.symbol);
    const start = app.call('session.start', { symbols });
    expect(symbols).toContain(start.card.symbol);
    app.call('session.mark-known');
    app.call('session.close');
    expect(current(app).id).toBe(original.id);
    expect(chapters(app).flatMap(stage => stage.decks).find(deck => deck.id === future.id)?.learnedCount).toBe(1);
    expect(chapters(app, 'kanji').at(-1)?.decks[0].learnedCount).toBe(1);
    expect(app.saved.general?.settings.study.script).toBe('hiragana');
  });

  test('a paused introduction budget stays on N5 after out-of-order study, regardless of storage order', () => {
    const app = beginner();
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    const future = chapters(app, 'kanji').at(-1)!.decks[0];
    const sign = app.call('deck', { id: future.id }).kanji[0].symbol;
    know(app, sign + '一二三四五');
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 0 });
    expect(app.call('home')).toMatchObject({ dueCount: 0, newCount: 0, nextSymbol: '六' });
    expect(current(app).id).toBe('lesson-5-2');
    app.saved.characters = new Map([...app.saved.characters].reverse());
    app.open();
    expect(current(app).id).toBe('lesson-5-2');
  });

  test('empty custom practice keeps the course preview without offering a session', () => {
    const app = beginner();
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    know(app, '一二三四五');
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 0 });
    app.call('profile.save', { profile: { id: 'smart', source: 'custom', customSymbols: '' } });
    expect(app.call('home')).toMatchObject({
      nextSymbol: '六', lessonId: 'lesson-5-2', newCount: 0, canStartSession: false, practiceOnly: false,
    });
    expect(current(app).id).toBe('lesson-5-2');
    app.call('profile.save', { profile: { id: 'smart', source: 'custom', customSymbols: '仙' } });
    expect(app.call('home')).toMatchObject({ nextSymbol: '仙' });
  });

  test('whole alphabets and known kanji update section and lesson counts without granting vocabulary credit', () => {
    const app = beginner();
    app.call('kana.mark-known', { script: 'hiragana' });
    expect(current(app).id).toBe('kana-katakana-a');
    app.call('kana.mark-known', { script: 'katakana' });
    expect(current(app).id).toBe('lesson-5-1');
    know(app, '一二三四五');
    const route = chapters(app);
    expect(route.slice(0, 3).map(section => section.learnedCount)).toEqual([104, 104, 5]);
    expect(route[2].decks[0]).toMatchObject({ learnedCount: 5, state: 'complete' });
    expect(route[2].decks[1]).toMatchObject({ script: 'words', isCurrent: true, learnedCount: 0 });
    expect(current(app).id).toBe(route[2].decks[1].id);
    expect(app.saved.words.size).toBe(0);
    expect(app.saved.general?.wordCourse).toBeUndefined();
  });

  test('the long vowels of コーヒー must be available, but the last prerequisite in course order anchors it', () => {
    const app = beginner();
    app.call('kana.mark-known', { script: 'hiragana' });
    know(app, 'コヒオ');
    expect(current(app).script).toBe('katakana');
    expect(search(app, 'path', 'コーヒー')).toContain('topic-words-drinks');
    know(app, 'イ');
    const offer = current(app);
    expect(offer.script).toBe('words');
    const katakana = chapters(app)[1];
    const position = katakana.decks.findIndex(lesson => lesson.id === offer.id);
    expect(katakana.decks[position - 1].id).toBe('kana-katakana-ha');
    expect(app.call('session.start').word.text).toBe('コーヒー');
    expect(app.saved.general?.wordCourse).toEqual([expect.objectContaining({ afterSymbol: 'ヒ', id: offer.id })]);
  });

  test('fifty familiar kanji unlock one short offer without turning Saved or a search into curriculum edits', () => {
    const app = beginner();
    app.call('kana.mark-known', { script: 'hiragana' });
    app.call('kana.mark-known', { script: 'katakana' });
    const symbols = chapters(app, 'kanji')[0].decks.flatMap(({ id }) =>
      app.call<{ kanji: { symbol: string }[] }>('deck', { id }).kanji.map(card => card.symbol));
    know(app, symbols.slice(0, 50).join(''));
    const lesson = current(app);
    expect(lesson.script).toBe('words');
    const before = chapters(app);
    expect(before.slice(2).reduce((sum, stage) => sum + stage.learnedCount, 0)).toBe(50);
    expect(before.flatMap(section => section.decks.filter(deck => deck.isCurrent))).toEqual([lesson]);
    const { wordIds } = app.call('deck', { id: lesson.id });
    expect(wordIds).toContain('word:日本');
    expect(app.call('home').newCount).toBeLessThanOrEqual(5);
    app.call('marks.set', { id: 'word:日本', field: 'saved', value: true });
    expect(search(app, 'path', 'nihon')).toContain(lesson.id);
    expect(chapters(app)).toEqual(before);
    expect(app.saved.general?.wordCourse).toBeUndefined();
    expect(app.saved.words.size).toBe(0);
    expect(app.saved.reviews).toHaveLength(0);
  });

  test('browsing an offered lesson is read-only; starting it anchors it and preserves the first unseen word', () => {
    const app = beginner();
    know(app, 'あいうえお');
    const before = app.call('backup.export').text;
    const offer = current(app);
    expect(offer.name).toBe('First words');
    expect(chapters(app)[0].decks.slice(0, 3).map(deck => deck.name)).toEqual(['A', 'First words', 'Ka + Ga']);
    expect(search(app, 'path', 'iie')).toContain(offer.id);
    expect(search(app, 'words', 'iie')).not.toContain(offer.id);
    const detail = app.call('deck', { id: offer.id });
    expect(detail.wordIds[0]).toBe('word:いいえ');
    expect(app.call('backup.export').text).toBe(before);
    expect(app.call('session.start', { wordDeckId: offer.id }).word.text).toBe('いいえ');
    app.call('session.continue');
    app.call('session.close');
    const cohort = app.saved.general?.wordCourse?.[0];
    expect(cohort).toMatchObject({ afterSymbol: 'え', id: offer.id });
    know(app, 'かきくけこ');
    app.open();
    const path = chapters(app)[0];
    expect(path.totalCount).toBe(104);
    expect(path.decks[1]).toMatchObject({ id: offer.id, learningCount: 1 });
    expect(path.decks.filter(deck => deck.id === offer.id)).toHaveLength(1);
    expect(app.call('deck', { id: offer.id }).wordIds).toEqual(detail.wordIds);
    expect(app.call('session.start', { wordDeckId: offer.id }).word.text).not.toBe('いいえ');
  });

  test('topic and course read the same word memory, not a new copy or a character review', () => {
    const app = beginner();
    know(app, 'あいうえお');
    const course = current(app);
    app.call('session.start');
    app.call('session.continue');
    app.call('session.close');
    const topic = search(app, 'words', 'いいえ')[0];
    expect(app.call('deck', { id: topic }).learningCount).toBe(1);
    expect(app.call('deck', { id: course.id }).learningCount).toBe(1);
    expect(app.saved.characters.size).toBe(5);
    expect(app.saved.reviews).toHaveLength(0);
    expect(app.call('session.start', { wordDeckId: topic }).word.text).not.toBe('いいえ');
  });

  test('manual script selection, old unanchored cohorts and repeat sync preserve the same lesson links', () => {
    const app = beginner();
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    know(app, '日本人');
    const id = current(app).id;
    app.call('session.start');
    app.call('session.close');
    const original = JSON.parse(app.call('backup.export').text);
    const legacy = structuredClone(original);
    delete legacy.general.wordCourse[0].afterSymbol;
    const tablet = beginner();
    tablet.call('backup.import', { text: JSON.stringify(legacy) });
    expect(current(tablet).id).toBe(id);
    const texts = [JSON.stringify(original), JSON.stringify(legacy)];
    tablet.call('sync.merge', { texts });
    tablet.open();
    expect(tablet.call('sync.merge', { texts }).hasChanges).toBe(false);
    expect(tablet.saved.general?.wordCourse).toEqual(original.general.wordCourse);
    expect(chapters(tablet).flatMap(stage => stage.decks).filter(deck => deck.id === id)).toHaveLength(1);
    expect(chapters(tablet)[0].learnedCount).toBe(0);
    expect(tablet.saved.general?.settings.study.script).toBe('kanji');
    expect(mergeWordCourse(original.general.wordCourse, legacy.general.wordCourse)).toEqual(original.general.wordCourse);
  });
});

describe('The optional library has no path switch inside Words', () => {
  test('an absolute beginner can study every topic and return to Learn without phantom character cards', { timeout: 120_000 }, () => {
    const app = beginner();
    for (const lesson of WORD_TOPICS) {
      // A lesson can have more words than the admission limit for one practice.
      const unseen = new Set(lesson.texts);
      for (let round = 0; unseen.size && round < lesson.texts.length; round++) {
        const before = unseen.size;
        let step = app.call('session.start', { wordDeckId: lesson.id, seed: 1234 + round });
        for (let index = 0; step.kind !== 'summary' && index < 66; index++) {
          app.now += 5000;
          if (step.kind === 'word-introduction') {
            expect(unseen.delete(step.word.text)).toBe(true);
          } else {
            const question = step.question;
            if (question.kind === 'choice') {
              expect(question.options).toHaveLength(4);
              expect(new Set(question.options.map((option: { label: string }) => option.label)).size).toBe(4);
            }
            if (question.wordText) expect(lesson.texts).toContain(question.wordText);
            app.call('session.answer', { answer: getPerfectAnswer(question), milliseconds: 5000 });
          }
          step = app.call('session.continue');
        }
        expect(step.kind).toBe('summary');
        app.call('session.close');
        expect(unseen.size).toBeLessThan(before);
        expect(app.call('home').script).toBe('hiragana');
        app.exchanges.length = 0;
      }
      expect(unseen.size).toBe(0);
    }
    app.open();
    expect(current(app).id).toBe('kana-hiragana-a');
    expect(app.saved.characters.size).toBe(0);
    expect(app.saved.general?.wordCourse).toBeUndefined();
  });

  test('only sections of real lesson IDs, searchable at once across topics, dictionary and personal entries', () => {
    const app = beginner();
    const topics = chapters(app, 'words');
    expect(topics.map(topic => topic.name)).toEqual(TOPIC_SECTIONS.map(topic => topic.name));
    expect(topics.map(topic => topic.name)).not.toContain('Topics');
    const ids = topics.flatMap(topic => topic.decks.map(deck => deck.id));
    expect(new Set(ids).size).toBe(WORD_TOPICS.length);
    expect(search(app, 'words', 'Greetings')).toEqual(expect.arrayContaining(['topic-words-greetings', 'topic-words-polite']));
    expect(search(app, 'words', 'At the station')).toContain('topic-words-rail');
    const personal = app.call('deck.create', { script: 'words', name: 'My flowers', wordIds: ['word:美しい'] });
    for (const term of ['美', '美しい', 'うつくしい', 'ウツクシイ', 'utsukushii', 'beautiful']) {
      expect(search(app, 'words', term)).toEqual(expect.arrayContaining(['topic-words-adjectives', personal.id]));
    }
    expect(search(app, 'path', 'My flowers')).not.toContain(personal.id);
    expect(search(app, 'hiragana', 'My flowers')).toEqual([]);
    expect(app.call('decks', { script: 'path' }).custom).toEqual([]);
    expect(chapters(app).flatMap(section => section.decks).filter(lesson => ids.includes(lesson.id))).toHaveLength(ids.length);
    expect(app.saved.general?.wordCourse).toBeUndefined();
  });
});
