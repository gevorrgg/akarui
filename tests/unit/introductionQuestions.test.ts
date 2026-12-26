import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { getKanaRows } from '../../engine/content/kanaRows.ts';
import type { Character } from '../../engine/content/types.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { createIntroductionCheck, createIntroductionMix } from '../../engine/training/introductionQuestions.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

function cards(symbols: string[]): Character[] {
  return symbols.map(symbol => library.get(symbol));
}

function checkCard(symbol: string, known: string[] = [], earlier: string[] = [], onlySymbols?: string[]) {
  const learner = createLearner();
  const introduced = cards([...earlier, symbol]);
  for (const shown of [...known, ...earlier, symbol]) {
    learner.introduce(shown, START);
  }

  const options = { library, learner, random: new RandomSource(42), onlySymbols };
  const question = createIntroductionCheck(options, library.get(symbol), introduced)?.question;

  if (question?.kind !== 'choice') {
    throw new Error(`Expected a choice for ${symbol}.`);
  }

  return question;
}

describe('the check just after a card', () => {
  test.each([['水', 'water'], ['あ', 'a'], ['キョ', 'kyo']])('checks %s even on the first card without revealing unseen symbols', (symbol, label) => {
    const question = checkCard(symbol);
    const alternatives = question.options.filter(option => option.value !== question.solution);

    expect(question.options).toHaveLength(4);
    expect(question.options).toContainEqual(expect.objectContaining({ value: symbol, label }));
    expect(question.opensWithSpeech).toBeFalsy();
    expect(evaluateAnswer(question, symbol).score).toBe(1);
    expect(alternatives).toHaveLength(3);
    for (const alternative of alternatives) {
      expect(alternative.label).not.toBe(label);
      expect(alternative.symbol).toBeUndefined();
      expect(alternative.explanation).toBeUndefined();
      expect(evaluateAnswer(question, alternative.value).score).toBe(0);
    }
  });

  test('supplies four distinct choices even if any kana or kanji is the first card', () => {
    const characters = [...library.getKana('hiragana'), ...library.getKana('katakana'), ...library.getLoadedKanji()];

    for (const { symbol } of characters) {
      const { options, solution } = checkCard(symbol);
      expect(options, symbol).toHaveLength(4);
      expect(new Set(options.map(option => option.value)).size, symbol).toBe(4);
      expect(new Set(options.map(option => option.label.toLowerCase())).size, symbol).toBe(4);
      expect(options.filter(option => option.value === solution), symbol).toHaveLength(1);
      expect(options.filter(option => option.symbol), symbol).toHaveLength(1);
    }
  });

  test('uses earlier cards and fills only the remaining choices with plain labels', () => {
    const second = checkCard('二', [], ['一']);
    expect(second.options.filter(option => option.symbol).map(option => option.symbol).sort()).toEqual(['一', '二'].sort());
    const third = checkCard('三', [], ['一', '二']);
    expect(third.options.filter(option => option.symbol).map(option => option.symbol).sort()).toEqual(['一', '二', '三'].sort());
  });

  test('keeps each check easy as a group grows from one to five cards', () => {
    for (const symbols of [[...'一二三四五'], [...'あいうえお'], [...'カキクケコ']]) {
      symbols.forEach((symbol, index) => {
        const shown = symbols.slice(0, index + 1);
        const question = checkCard(symbol, [], shown.slice(0, -1), symbols);

        expect(question.options).toHaveLength(4);
        expect(new Set(question.options.map(option => option.label)).size).toBe(question.options.length);
        expect(question.options.every(option => !option.symbol || shown.includes(option.symbol))).toBe(true);
        expect(question.solution).toBe(symbol);
      });
    }
  });

  test('prefers confirmed cards of this row or explicit lesson over unrelated material', () => {
    const kana = checkCard('きょ', ['す', 'ま', 'きゃ', 'きゅ', 'キャ']);
    expect(kana.options.map(option => option.label)).toEqual(expect.arrayContaining(['kya', 'kyo', 'kyu']));
    expect(kana.options.every(option => option.label.length === 3)).toBe(true);
    const kanji = checkCard('四', ['水', '山', '人', '一', '二', '三'], [], ['一', '二', '三', '四']);
    expect(kanji.options.map(option => option.symbol).sort()).toEqual([...'一二三四'].sort());
  });

  test('offers other vowels for a first vowel, and combined sounds for a first combined sound', () => {
    expect(checkCard('あ').options.every(option => 'aiueo'.includes(option.label))).toBe(true);
    const combined = library.getKana('katakana').filter(card => card.kanaGroup === 'combined').map(card => card.romaji);
    expect(checkCard('キャ', [...'アイウエオ']).options.every(option => combined.includes(option.label))).toBe(true);
  });

  test('also prefers an earlier part of the built-in kanji lesson in ordinary study', () => {
    const learner = createLearner();
    for (const symbol of '水山一二三四') {
      learner.introduce(symbol, START);
    }

    const options = { library, learner, random: new RandomSource(10), getKanjiLesson: () => [...'一二三四五'] };
    const check = createIntroductionCheck(options, library.get('四'), cards(['四']))?.question;

    expect(check?.kind === 'choice' && check.options.map(option => option.symbol).sort()).toEqual([...'一二三四'].sort());
  });

  test.each([['じ', 'ぢ'], ['ヅ', 'ズ'], ['を', 'お']])('never asks the learner to distinguish %s and %s by sound', (target, other) => {
    const question = checkCard(target, [other]);

    expect(question.options.some(option => option.symbol === other)).toBe(false);
    expect(question.options).toHaveLength(4);
    expect(question.options.filter(option => ['o', 'wo'].includes(option.label)).length).toBeLessThanOrEqual(1);
  });

  test('skips an unusable card instead of constructing a question without an answer', () => {
    const noMeaning = { ...library.get('水'), meanings: [] };
    const options = { library, learner: createLearner(), random: new RandomSource(1) };

    expect(createIntroductionCheck(options, noMeaning, [])).toBeNull();
  });
});

describe('the mixed check', () => {
  test('covers every symbol of each kana row, including combined kana, on one shuffled board', () => {
    for (const row of [...getKanaRows('hiragana'), ...getKanaRows('katakana')]) {
      const characters = cards(row.symbols);
      const question = createIntroductionMix(characters, new RandomSource(7))?.question;

      if (question?.kind !== 'pairing') {
        throw new Error(`Expected pairs for ${row.symbols.join(', ')}.`);
      }

      expect(question.pairs.map(pair => pair.left)).toEqual(row.symbols);
      expect(question.pairs.map(pair => pair.right)).toEqual(characters.map(character => character.romaji));
      expect(question.leftOrder.toSorted()).toEqual(row.symbols.toSorted());
      expect(question.rightOrder.toSorted()).toEqual(row.symbols.toSorted());
      expect(question.leftOrder).not.toEqual(question.rightOrder);
      expect(evaluateAnswer(question, getPerfectAnswer(question)).score).toBe(1);
    }
  });

  test('uses alternate meanings shown on the cards to keep both pairs, but never a fourth hidden meaning', () => {
    const characters = [
      { ...library.get('日'), meanings: ['day', 'sun'] },
      { ...library.get('月'), meanings: ['day'] },
      { ...library.get('水'), meanings: ['sun', 'day', 'sun', 'water'] },
    ];
    const question = createIntroductionMix(characters, new RandomSource(1))?.question;

    expect(question).toMatchObject({ kind: 'pairing', pairs: [{ left: '日', right: 'sun' }, { left: '月', right: 'day' }] });
  });

  test('prefers unshared glosses and does not make interchangeable matches', () => {
    const day = { ...library.get('日'), meanings: ['light', 'sun'] };
    const moon = { ...library.get('月'), meanings: ['light', 'moon'] };
    const random = new RandomSource(1);
    const question = createIntroductionMix([day, moon], random)?.question;

    expect(question).toMatchObject({ pairs: [{ left: '日', right: 'sun' }, { left: '月', right: 'moon' }] });
    expect(createIntroductionMix([day, { ...moon, meanings: ['sun', 'light'] }], random)).toBeNull();
  });

  test('keeps the whole lesson, not just the first five cards', () => {
    const characters = cards([...'一二三四五六七八九十水山']);
    const question = createIntroductionMix(characters, new RandomSource(1))?.question;

    expect(question?.kind === 'pairing' && question.pairs.map(pair => pair.symbol)).toEqual(characters.map(card => card.symbol));
  });

  test('omits indistinguishable pairs, repeated symbols and boards with no choice', () => {
    const random = new RandomSource(1);
    expect(createIntroductionMix([], random)).toBeNull();
    expect(createIntroductionMix(cards(['じ']), random)).toBeNull();
    expect(createIntroductionMix(cards(['じ', 'ぢ']), random)).toBeNull();
    const question = createIntroductionMix(cards(['じ', 'ぢ', 'あ', 'あ']), random)?.question;
    expect(question).toMatchObject({ pairs: [{ left: 'じ', right: 'ji' }, { left: 'あ', right: 'a' }] });
  });
});
