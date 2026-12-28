import { describe, expect, test } from 'vitest';
import { mergeWordCourse } from '../../engine/core/wordCourse.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

function course() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function familiarKanji(signs: string) {
  const app = course();
  for (const script of ['hiragana', 'katakana']) app.call('kana.mark-known', { script });
  for (const symbol of signs) app.call('character.mark-known', { symbol });
  return app;
}

interface Stage {
  name: string;
  progressText: string;
  decks: { id: string; isCurrent?: boolean; isMarkedKnown?: boolean; count: number }[];
}

describe('One lesson address in both libraries', () => {
  test.each([
    ['一二三四五', 'JLPT N5', 'topic-words-counting', '一つ', 5],
    ['学生', 'JLPT N5', 'topic-words-school', '学生', 1],
  ] as const)('uses ready entries for %s, without admitting the rest', (signs, section, id, first, count) => {
    const app = familiarKanji(signs);
    const initial = app.call('backup.export').text;
    const home = app.call('home');
    expect(home.lessonId).toBe(id);
    expect(home.nextSymbol).toBe(first);
    const path = app.call<{levels: Stage[]}>('decks', { script: 'path' });
    const chapter = path.levels.find(stage => stage.name === section)!;
    expect(chapter.progressText).toBe(Math.floor(signs.length * 100 / 79) + '%');
    expect(chapter.decks.find(deck => deck.isCurrent)?.id).toBe(id);
    expect(app.call('deck', { id }).wordIds).toHaveLength(5);
    expect(app.call('backup.export').text).toBe(initial);
    expect(app.call('session.start').word.text).toBe(first);
    expect(app.saved.general?.wordCourse?.[0].texts).toHaveLength(count);
    app.call('session.continue');
    app.call('session.close');
    expect(app.call('deck', { id }).learningCount).toBe(1);
    expect(app.saved.words.has('学校')).toBe(false);
    app.open();
    // An interrupted introduction resumes at the unanswered question, not a second card.
    expect(app.call('home').nextSymbol).toBe(first);
    expect(app.call('session.start')).toMatchObject({ kind: 'question', question: { wordText: first } });
    expect(app.saved.words.size).toBe(1);
  });

  test('bulk confirmation after a partial row retains real work, including on repeated sync', () => {
    const app = course();
    app.call('decks', { script: 'hiragana' });
    app.call('decks', { script: 'path' });
    app.call('session.start');
    app.call('session.continue');
    app.call('session.close');
    const old = JSON.parse(app.call('backup.export').text);
    expect(old.characters.length).toBeGreaterThan(0);
    const days = old.general.days;
    const previous = old.characters[0];
    app.now += 10000;
    app.call('kana.mark-known', { script: 'hiragana' });
    expect(app.saved.general?.days).toEqual(days);
    expect(app.saved.characters.get(previous.symbol)?.introducedAt).toBe(previous.introducedAt);
    expect(app.saved.characters.get(previous.symbol)?.memories).toMatchObject(previous.memories);
    expect(app.saved.reviews).toHaveLength(old.reviews.length);
    expect(app.saved.words.size).toBe(0);
    const exported = app.call('backup.export').text;
    const second = course();
    second.call('backup.import', { text: JSON.stringify(old) });
    for (const profile of [app, second]) {
      profile.open();
      profile.call('sync.merge', { texts: [exported, JSON.stringify(old)] });
      profile.open();
      expect(profile.call('sync.merge', { texts: [exported, JSON.stringify(old)] }).hasChanges).toBe(false);
      const kana = profile.call('decks', { script: 'hiragana' });
      expect(kana.progress.label).toBe('104 / 104');
      expect(kana.levels).toMatchObject([{ learnedCount: 71, totalCount: 71 }, { learnedCount: 33, totalCount: 33 }]);
      const path = profile.call('decks', { script: 'path' });
      expect(path.levels[0]).toMatchObject({ learnedCount: 104, totalCount: 104 });
      expect(path.levels[0].decks[0].isMarkedKnown).toBe(true);
      expect(path.progress.label).toBe('Katakana · 0/104');
    }
    const legacy = JSON.parse(exported);
    for (const sign of legacy.characters) delete sign.markedKnown;
    app.call('backup.import', { text: JSON.stringify(legacy) });
    app.open();
    expect(app.call('decks', { script: 'path' }).levels[0].decks[0].isMarkedKnown).toBeUndefined();
  });

  test('the stage follows the selected plan rather than a manually opened lesson', () => {
    const app = familiarKanji('');
    const status = () => app.call('decks', { script: 'path' }).progress;
    expect(status().label).toBe('JLPT N5 · 0%');
    app.call('character.mark-known', { symbol: '鬱' });
    expect(status().label).toBe('JLPT N5 · 0%');
    app.call('settings.change', { group: 'study', key: 'levels', value: [0] });
    expect(status().label).toMatch(/^Advanced · /);
    expect(status().explanation).toContain('not an estimate');
    const copy = app.call('profile.copy', { id: 'writer' }).profile;
    app.call('profile.save', { profile: { ...copy, name: 'Rivers', source: 'custom', customSymbols: '川水' } });
    app.call('profile.activate', { id: copy.id });
    expect(status().label).toBe('Rivers · 0/2');
    app.call('character.mark-known', { symbol: '水' });
    expect(status().label).toBe('Rivers · 1/2');
    app.open();
    expect(status().label).toBe('Rivers · 1/2');
  });

  test('the same admission from an older and newer device has one stable address in either order', () => {
    const old = { id: 'course-学生', texts: ['学生'], createdAt: START };
    const linked = { ...old, topicId: 'topic-words-school', afterSymbol: '生' };
    expect(mergeWordCourse([old], [linked])).toEqual([linked]);
    expect(mergeWordCourse([linked], [old])).toEqual([linked]);
  });

  test('the editor is ready in the same response as Learn, without editing the stored defaults', () => {
    const app = course();
    const before = app.call('backup.export').text;
    expect(app.call('home').quickPracticeLibrary).toEqual(app.call('quick.list'));
    expect(app.call('backup.export').text).toBe(before);
    const ids = ['words', 'listening', 'handwriting', 'difficult-words'];
    app.call('quick.save', { ids });
    app.open();
    const home = app.call('home');
    expect(home.quickPracticeLibrary.pinned).toEqual(home.quickPractice);
    expect(home.quickPractice.map((pin: {id:string}) => pin.id)).toEqual(ids);
  });
});
