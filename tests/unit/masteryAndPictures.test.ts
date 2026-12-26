/** The stars of a character, and the pictures that help to remember simple kanji. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { getPathPoints } from '../../engine/core/strokePath.ts';
import { presentCard, presentCardToStudy } from '../../engine/interface/presentation.ts';
import { describeKanjiStars, getMastery, KANJI_STAR_NAMES } from '../../engine/training/mastery.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';
import { KANJI_PICTURES } from '../../tools/data/pictures.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

describe('stars', () => {
  test('start at none and say what comes first', () => {
    expect(getMastery(createLearner(), library, library.get('日'))).toEqual({ starCount: 0, mostStars: 4, description: 'Next: recall its meaning.' });
    expect(getMastery(createLearner(), library, library.get('あ'))).toMatchObject({ starCount: 0, mostStars: 3, description: 'Next: recall its sound.' });
  });

  test('are explained on a lesson page, one name for each star of a kanji', () => {
    const app = new HarnessApp(SCENARIO_START);
    app.open(true);
    const firstLesson = app.call('decks', { script: 'kanji' }).levels[0].decks[0];
    const lesson = app.call('deck', { id: firstLesson.id });

    expect(lesson.starsExplanation).toBe(describeKanjiStars());
    expect(lesson.starsExplanation).toBe('One star each for meaning, reading, writing and words.');
    expect(KANJI_STAR_NAMES).toHaveLength(lesson.kanji[0].mostStars);
  });

  test('are all reached with practice, and nothing is left to do then', () => {
    const learner = createLearner({ levels: [5] });
    simulateLearner({ library, learner, dayCount: 25, sessionsPerDay: 3, getSuccessChance: () => 1 });

    const complete = learner.introducedSymbols.map(symbol => getMastery(learner, library, library.get(symbol))).filter(({ starCount, mostStars }) => starCount === mostStars);

    expect(complete.length).toBeGreaterThan(5);
    expect(complete[0].description).toBe('Known: meaning, reading, writing, words.');
  });

  test('are lost with a miss and come back with a right answer', () => {
    const learner = createLearner();
    learner.markAsKnown('日', library.getSkills(library.get('日')), START);
    const answer = (rating: 'again' | 'good') => learner.recordAnswer({
      exerciseId: 'type-meaning', isCorrect: rating === 'good', milliseconds: 1000, traps: [], confusions: [], answeredAt: START,
      reviews: [{ symbol: '日', skill: 'meaning', score: rating === 'good' ? 1 : 0, rating, evidence: 1, isUnaided: true, isSupporting: false }],
    }, () => 1);
    const countStars = () => getMastery(learner, library, library.get('日')).starCount;

    expect(countStars()).toBe(3);
    answer('again');
    expect(countStars()).toBe(2);
    answer('good');
    expect(countStars()).toBe(3);
  });
});

describe('pictures', () => {
  test('are part of the content as they were drawn', () => {
    for (const [symbol, picture] of Object.entries(KANJI_PICTURES)) {
      expect(library.getPicture(symbol)).toEqual(picture);
    }
  });

  test('belong to kanji with strokes, and stay inside their box', () => {
    for (const [symbol, { hint, shapes }] of Object.entries(KANJI_PICTURES)) {
      const points = shapes.flatMap(({ path }) => path.replaceAll('Z', '').split(/(?=M)/)).flatMap(getPathPoints);

      expect(library.getStrokes(symbol).length).toBeGreaterThan(0);
      expect(hint).toMatch(/\.$|!$/);
      expect(points.every(({ x, y }) => x >= 0 && x <= 109 && y >= 0 && y <= 109), symbol).toBe(true);
    }
  });

  test('are on the card to study, and never with a question', () => {
    const learner = createLearner();
    const mountain = library.get('山');

    expect(presentCardToStudy(library, learner, mountain).picture?.strokes).toEqual(library.getStrokes('山'));
    expect(presentCard(library, learner, mountain).picture).toBeNull();
    expect(presentCardToStudy(library, learner, library.get('私')).picture).toBeNull();
  });
});
