/** Exercise the Lessons commands and start a family exactly as the native clients do. */
import { describe, expect, test } from 'vitest';
import { DAY, toDayKey } from '../../engine/core/dates.ts';
import type { WordPresentation } from '../../engine/interface/presentation.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function openHiragana(): HarnessApp {
  const app = new HarnessApp(SCENARIO_START);
  app.open();
  app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });

  return app;
}

describe('kana on the Lessons page', () => {
  test('groups related rows and counts complete sounds rather than code points', () => {
    const app = openHiragana();
    const { isKana, custom, levels } = app.call('decks');
    const [basic, combined] = levels;

    expect(isKana).toBe(true);
    expect(custom).toEqual([]);
    expect(levels).toMatchObject([
      { level: 6, name: 'Basic', totalCount: 71, learnedCount: 0 },
      { level: 8, name: 'Combined', totalCount: 33, learnedCount: 0 },
    ]);
    expect(basic.decks).toHaveLength(10);
    expect(combined.decks).toHaveLength(7);
    expect(basic.decks[0]).toMatchObject({ isNext: true, description: 'あ い う え お', countText: '5 kana' });
    expect(basic.decks[1]).toMatchObject({ name: 'Ka + Ga', description: 'か き く け こ · が ぎ ぐ げ ご', count: 10 });
    expect(basic.decks[5]).toMatchObject({ name: 'Ha + Ba + Pa', count: 15 });
    expect(basic.decks[7]).toMatchObject({ name: 'Ya', description: 'や ゆ よ', count: 3 });
    expect(basic.decks[9]).toMatchObject({ name: 'Wa', description: 'わ を ん', count: 3 });
    expect(combined.decks[0]).toMatchObject({
      isKana: true, isNext: false, count: 6, learnedCount: 0, countText: '6 kana', preview: 'きゃ', description: 'きゃ きゅ きょ · ぎゃ ぎゅ ぎょ',
    });
    expect(combined.decks[4]).toMatchObject({ name: 'Hya + Bya + Pya', count: 9 });
    expect(app.call('deck', { id: 'kana-hiragana-pa' })).toMatchObject({ id: basic.decks[5].id, kanaRowLengths: [5, 5, 5] });
    expect(app.call('deck', { id: combined.decks[4].id }).kanaRowLengths).toEqual([3, 3, 3]);
  });

  test('opens and practises a disabled row without changing the study plan or My list', () => {
    const app = openHiragana();
    const { results } = app.call('decks', { search: 'KYO' });
    expect(results).toHaveLength(1);
    expect(app.call('decks', { search: 'きゅ' })).toMatchObject({ isKana: true, results });
    expect(app.call('decks', { search: 'GYO' }).results).toEqual(results);
    expect(app.call('decks', { search: 'Kya + Gya rows' }).results).toEqual(results);
    const { id } = results[0];
    const lesson = app.call('deck', { id });

    expect(lesson).toMatchObject({
      isKana: true, levelName: 'Hiragana · Combined', name: 'Kya + Gya', count: 6, countText: '6 kana', kanaRowLengths: [3, 3],
      starsExplanation: 'One star each for sound and writing, plus one for words if available.',
      kanji: [
        { symbol: 'きゃ', meaning: 'kya', mostStars: 2 },
        { symbol: 'きゅ', meaning: 'kyu', mostStars: 3 },
        { symbol: 'きょ', meaning: 'kyo', mostStars: 2 },
        { symbol: 'ぎゃ', meaning: 'gya', mostStars: 2 },
        { symbol: 'ぎゅ', meaning: 'gyu', mostStars: 3 },
        { symbol: 'ぎょ', meaning: 'gyo', mostStars: 3 },
      ],
    });
    expect(lesson.words).toContainEqual(expect.objectContaining({ text: 'きゅうり' }));
    expect(app.send('deck.study', { id })).toMatchObject({ ok: false, error: { code: 'invalid-request' }, changes: [] });

    const symbols = lesson.kanji.map(({ symbol }: { symbol: string }) => symbol);
    let step = app.call('session.start', { symbols, seed: 7 });

    for (const symbol of symbols.slice(0, 3)) {
      expect(step).toMatchObject({ kind: 'introduction', card: { symbol } });
      for (const introductionCheck of ['guided', 'independent', 'single']) {
        const question = app.call('session.continue');
        expect(question).toMatchObject({ introductionCheck, question: { symbol } });
        app.call('session.answer', { answer: getPerfectAnswer(question.question) });
      }
      step = app.call('session.continue');
    }

    expect(step.introductionCheck).toBe('mix');
    app.call('session.answer', { answer: getPerfectAnswer(step.question) });
    app.call('session.continue');
    expect([...app.saved.characters.keys()]).toEqual(symbols.slice(0, 3));
    expect(app.call('deck', { id })).toMatchObject({ learningCount: 3, learnedCount: 0, studyCount: 0 });
    expect(app.call('decks').levels[0].decks[0].isNext).toBe(true);
    app.call('session.close');
    expect(app.call('session.start', { symbols, seed: 7 })).toMatchObject({ kind: 'introduction', card: { symbol: 'ぎゃ' } });
  });

  test('moves Up next within the enabled groups and keeps partial progress on the same row', () => {
    const app = openHiragana();
    app.call('settings.change', { group: 'study', key: 'kanaGroups', value: ['combined'] });
    app.call('character.mark-known', { symbol: 'きゃ' });
    const [basic, combined] = app.call('decks').levels;

    expect(basic.decks[0].isNext).toBe(false);
    expect(combined.learnedCount).toBe(1);
    expect(combined.decks[0]).toMatchObject({ isNext: true, learnedCount: 1, learningCount: 0 });
    expect(app.call('deck', { id: combined.decks[0].id }).kanji[0].state).toBe('learned');

    app.call('character.mark-known', { symbol: 'きゅ' });
    app.call('character.mark-known', { symbol: 'きょ' });
    expect(app.call('decks').levels[1].decks[0]).toMatchObject({ isNext: true, learnedCount: 3 });
    for (const symbol of ['ぎゃ', 'ぎゅ', 'ぎょ']) {
      app.call('character.mark-known', { symbol });
    }
    const next = app.call('decks').levels[1].decks;
    expect(next[0]).toMatchObject({ isNext: false, learnedCount: 6 });
    expect(next[1]).toMatchObject({ isNext: true, description: 'しゃ しゅ しょ · じゃ じゅ じょ' });
  });

  test('counts a known alphabet and reopens just the forgotten sound', () => {
    const app = openHiragana();
    app.call('kana.mark-known', { script: 'hiragana' });
    app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
    expect(app.call('decks').levels).toMatchObject([{ learnedCount: 71 }, { learnedCount: 33 }]);

    app.call('character.forget', { symbol: 'ん' });
    const basic = app.call('decks').levels[0];
    expect(basic.learnedCount).toBe(70);
    expect(basic.decks[9]).toMatchObject({ learnedCount: 2, learningCount: 0, count: 3, isNext: true });
  });

  test('explains the daily limit for a new family, keeps reviews available and resumes after midnight', () => {
    const app = openHiragana();
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 1 });
    const kaFamily = { symbols: [...'かきくけこがぎぐげご'], seed: 4 };
    const saFamily = { symbols: [...'さしすせそざじずぜぞ'], seed: 4 };
    expect(app.call('session.start', kaFamily)).toMatchObject({ kind: 'introduction', card: { symbol: 'か' } });
    app.call('session.continue');
    app.call('session.close');
    expect(app.call('session.start', saFamily)).toMatchObject({
      kind: 'summary', summary: { isEmpty: true, title: 'Daily introduction limit reached', text: expect.stringContaining('tomorrow') },
    });

    const review = app.call('session.start', kaFamily);
    expect(review.kind).not.toBe('summary');
    expect(review.card?.symbol ?? review.question.symbol).toBe('か');
    app.call('session.close');
    expect([...app.saved.characters.keys()]).toEqual(['か']);
    app.now += DAY;
    expect(app.call('session.start', kaFamily)).toMatchObject({ kind: 'introduction', card: { symbol: 'き' } });
    app.call('session.close');
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 0 });
    expect(app.call('session.start', saFamily)).toMatchObject({
      kind: 'summary', summary: { isEmpty: true, title: 'New characters are paused', text: expect.stringContaining('Settings') },
    });
  });

  test.each([0, 1])('marking yesterday’s reminder as known does not extend a daily limit of %i', newPerDay => {
    const app = openHiragana();
    const reminder = { symbols: ['が'], seed: 4 };
    expect(app.call('session.start', reminder)).toMatchObject({ kind: 'introduction', card: { symbol: 'が' } });
    app.call('session.continue');
    app.call('session.close');

    app.now += DAY;
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: newPerDay });
    if (newPerDay > 0) {
      app.call('session.start', { symbols: ['さ'], seed: 4 });
      app.call('session.continue');
      app.call('session.close');
    }

    expect(app.call('session.start', reminder)).toMatchObject({ kind: 'introduction', card: { symbol: 'が' } });
    app.call('session.mark-known');
    app.call('session.close');
    expect(app.saved.general!.days[toDayKey(app.now)]).toMatchObject({ introducedCount: newPerDay, learnedCount: 1 });
    expect(app.call('session.start', { symbols: ['な'], seed: 4 })).toMatchObject({ kind: 'summary', summary: { isEmpty: true } });
  });

  test.each(['hiragana', 'katakana'])('keeps all %s families, their words and progress separate from the other alphabet', script => {
    const app = openHiragana();
    const otherScript = script === 'hiragana' ? 'katakana' : 'hiragana';
    const ownKana = script === 'hiragana' ? /^[ぁ-ゖー]+$/u : /^[ァ-ヶー]+$/u;
    const otherKana = script === 'hiragana' ? /[ァ-ヶ]/u : /[ぁ-ゖ]/u;
    app.call('kana.mark-known', { script: otherScript });
    const { levels } = app.call('decks', { script });
    const allSymbols: string[] = [];
    let wordCount = 0;

    for (const level of levels) {
      expect(level.learnedCount).toBe(0);
      for (const { id, count } of level.decks) {
        const detail = app.call<{ kanji: { symbol: string; state: string }[]; words: WordPresentation[]; kanaRowLengths: number[] }>('deck', { id });
        expect(detail.kanaRowLengths.reduce((sum, length) => sum + length, 0)).toBe(count);
        for (const card of detail.kanji) {
          expect(card.state).toBe('new');
          expect(card.symbol).toMatch(ownKana);
          allSymbols.push(card.symbol);
        }
        for (const word of detail.words) {
          expect(word.text).toMatch(ownKana);
          expect(word.reading).toMatch(ownKana);
          expect(word.example?.segments.map(segment => segment.text).join('') ?? '').not.toMatch(otherKana);
          wordCount++;
        }
      }
    }

    expect(new Set(allSymbols).size).toBe(104);
    expect(allSymbols).toHaveLength(104);
    expect(wordCount).toBeGreaterThan(50);
    expect(app.call('browse', { script }).learnedCount).toBe(0);
    expect(app.call('browse', { script: otherScript }).learnedCount).toBe(104);
  });

  test('a mixed explicit list uses only the first kana script for new cards and reviews', () => {
    const app = openHiragana();
    for (const symbol of ['カ', '日']) {
      app.call('character.mark-known', { symbol });
    }

    let step = app.call('session.start', { symbols: ['か', 'カ', '日', 'キ', 'き'], seed: 2 });
    const shown = [];
    while (step.kind !== 'summary') {
      if (step.kind === 'introduction') {
        expect(step.card.script).toBe('hiragana');
        shown.push(step.card.symbol);
      } else {
        expect(step.kind).toBe('question');
        expect(['か', 'き']).toContain(step.question.symbol);
        app.call('session.answer', { answer: getPerfectAnswer(step.question) });
      }
      step = app.call('session.continue');
    }

    expect(shown).toEqual(['か', 'き']);
    expect(app.saved.characters.has('キ')).toBe(false);
  });

  test('switches scripts without mixing their lesson identities, progress or custom kanji lessons', () => {
    const app = openHiragana();
    const hiragana = app.call('decks').levels[1].decks[0];
    app.call('character.mark-known', { symbol: 'きゃ' });
    app.call('settings.change', { group: 'study', key: 'script', value: 'katakana' });
    const katakana = app.call('decks').levels[1].decks[0];

    expect(katakana.id).not.toBe(hiragana.id);
    expect(katakana).toMatchObject({ description: 'キャ キュ キョ · ギャ ギュ ギョ', levelName: 'Katakana · Combined', learnedCount: 0 });
    expect(app.call('deck', { id: hiragana.id })).toMatchObject({ learnedCount: 1, description: 'きゃ きゅ きょ · ぎゃ ぎゅ ぎょ' });
    expect(app.call('decks', { search: 'きゃ' }).results).toEqual([]);
    expect(app.call('decks', { search: 'ka' }).results).toMatchObject([{ description: 'カ キ ク ケ コ · ガ ギ グ ゲ ゴ' }]);

    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    const { id } = app.call('deck.create', { name: 'Day', symbols: '日' });
    app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
    expect(app.call('decks').custom).toEqual([]);
    app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
    expect(app.call('decks').custom).toMatchObject([{ id, name: 'Day', count: 1 }]);
    expect(app.call('decks').levels[0].level).toBe(5);
  });
});
