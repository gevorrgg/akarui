/** The simpler parts of a kanji, shown where it is learned. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { presentCard, presentCardToStudy } from '../../engine/interface/presentation.ts';
import { KANJI_STORIES } from '../../tools/data/kanjiStories.ts';
import { createLearner, loadLibrary } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

const listBreakdowns = () => library.getLoadedKanji().flatMap(({ symbol }) => {
  const breakdown = library.getBreakdown(symbol);

  return breakdown ? [{ symbol, ...breakdown }] : [];
});

describe('breakdowns', () => {
  test('exist for most kanji, and never list the kanji as a part of itself', () => {
    const breakdowns = listBreakdowns();

    expect(breakdowns.length).toBeGreaterThan(4000);
    breakdowns.forEach(({ symbol, parts }) => expect(parts.map(part => part.symbol)).not.toContain(symbol));
  });

  test('name every part and say how the parts join, where they were written by hand', () => {
    for (const [symbol, { sentence }] of KANJI_STORIES) {
      const { parts, explanation } = library.getBreakdown(symbol)!;
      const pictureHint = library.getPicture(symbol)?.hint ?? '';

      expect(parts.every(({ name }) => name !== ''), symbol).toBe(true);
      expect(explanation, symbol).toContain(sentence);
      expect(sentence + pictureHint, symbol).toMatch(/[.!?"]$/);
    }
  });

  test('claim a shared reading only when both kanji have it', () => {
    const claims = listBreakdowns().flatMap(({ symbol, explanation }) => {
      const match = explanation.match(/(.) is read (\S+) too\.$/u);

      return match ? [{ symbol, part: match[1], reading: match[2] }] : [];
    });

    expect(claims.length).toBeGreaterThan(1000);

    for (const { symbol, part, reading } of claims) {
      expect(library.get(symbol).onReadings).toContain(reading);
      expect(library.get(part).onReadings).toContain(reading);
    }
  });

  test('are on the card to study, and never with a question', () => {
    const learner = createLearner();
    const red = library.get('赤');

    expect(presentCardToStudy(library, learner, red).breakdown?.parts).toEqual([{ symbol: '土', name: 'earth' }, { symbol: '火', name: 'fire' }]);
    expect(presentCard(library, learner, red).breakdown).toBeNull();
    expect(presentCardToStudy(library, learner, library.get('日')).breakdown).toBeNull();
  });
});
