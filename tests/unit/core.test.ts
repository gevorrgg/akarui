import { placeStrokeNumbers } from '../../engine/core/strokeNumbers.ts';
import { LEADING_ON_READINGS, PRIMARY_KUN_READINGS } from '../../tools/data/curated.ts';
import { beforeAll, describe, expect, test } from 'vitest';
import { getMainPronunciation, type ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { getReading, getText, parseFurigana } from '../../engine/content/furiganaMarkup.ts';
import { DAY, toDayKey } from '../../engine/core/dates.ts';
import { getNearMisses, identifyReadingTrap, normalizeReading, romajiToHiragana, toRomaji } from '../../engine/core/kana.ts';
import type { Palette } from '../../engine/core/settings.ts';
import { completeGeneralData, createGeneralData, isVersionOneData, upgradeFromVersionOne, type VersionOneData } from '../../engine/core/learnerData.ts';
import { completeRightDayCount, getNextReviewTime, getRecallChance, getStrength, updateMemory, type Memory, type Rating, type ReviewPolicy } from '../../engine/core/memory.ts';
import { divideProportionally } from '../../engine/core/numbers.ts';
import { DEFAULT_SETTINGS } from '../../engine/core/settings.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { compareDrawing, compareStroke } from '../../engine/core/strokeMatching.ts';
import { getPathPoints, type Point } from '../../engine/core/strokePath.ts';
import { scoreMeaning } from '../../engine/questions/meanings.ts';
import { parseBackup } from '../../engine/core/backup.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

describe('kana', () => {
  test.each([
    ['taberu', 'たべる'], ['gakkou', 'がっこう'], ['konna', 'こんな'], ["kin'en", 'きんえん'], ['shashin', 'しゃしん'],
    ['jyuu', 'じゅう'], ['TOKYO', 'ときょ'], ['hon', 'ほん'], ['matcha', 'まっちゃ'],
  ])('%s becomes %s', (romaji, kana) => {
    expect(romajiToHiragana(romaji, { isFinished: true })).toBe(kana);
  });

  test('typing is not converted too early', () => {
    expect(romajiToHiragana('kon', { isFinished: false })).toBe('こn');
  });

  test.each(['たべる', 'がっこう', 'しゃしん', 'きんえん', 'びょういん', 'おおきい'])('%s survives a round trip', kana => {
    expect(normalizeReading(toRomaji(kana))).toBe(kana);
  });

  test('typical mistakes are recognised', () => {
    expect(identifyReadingTrap('がっこう', 'がこう')).toBe('double-consonant');
    expect(identifyReadingTrap('がっこう', 'がっこ')).toBe('long-vowel');
    expect(identifyReadingTrap('がっこう', 'かっこう')).toBe('voicing');
    expect(getNearMisses('がっこう').has('がっこう')).toBe(false);
  });
});

describe('memory', () => {
  const policy: ReviewPolicy = { desiredRetention: 0.9, relearningMinutes: 0, longestIntervalDays: 365 };

  function review(memory: Memory | undefined, rating: Rating, day: number, evidence = 1): Memory {
    return updateMemory(memory, { rating, reviewedAt: START + day * DAY, evidence, isUnaided: true, exerciseId: 'x' });
  }

  /** The memory as FSRS alone schedules it, without the shorter first waits. */
  function withoutRightDays(memory: Memory): Memory {
    return { ...memory, rightDayCount: undefined };
  }

  test('intervals grow with success and shrink after forgetting', () => {
    let memory = withoutRightDays(review(undefined, 'good', 0));
    let day = 0;
    const intervals: number[] = [];

    for (let count = 0; count < 5; count++) {
      const interval = (getNextReviewTime(memory, policy) - memory.lastReviewedAt) / DAY;
      intervals.push(interval);
      day += interval;
      memory = review(memory, 'good', day);
    }

    expect(intervals).toEqual(intervals.toSorted((first, second) => first - second));
    expect(intervals[0]).toBeCloseTo(3.173, 2);
    expect(review(memory, 'again', day + 30).stability).toBeLessThan(memory.stability / 2);
  });

  test('recall falls to the desired retention exactly at the next review', () => {
    const memory = withoutRightDays(review(undefined, 'good', 0));

    for (const desiredRetention of [0.8, 0.9, 0.95]) {
      const nextReview = getNextReviewTime(memory, { ...policy, desiredRetention });
      expect(getRecallChance(memory, nextReview)).toBeCloseTo(desiredRetention, 5);
    }
  });

  test('easier ratings mean longer intervals', () => {
    const memory = review(undefined, 'good', 0);
    const stabilities = (['again', 'hard', 'good', 'easy'] as const).map(rating => review(memory, rating, 3).stability);

    expect(stabilities).toEqual(stabilities.toSorted((first, second) => first - second));
  });

  test('policy limits apply', () => {
    const missed = review(undefined, 'again', 0);
    const strong = withoutRightDays(review(review(undefined, 'easy', 0), 'easy', 30));

    expect(getNextReviewTime(missed, { ...policy, relearningMinutes: 10 }) - missed.lastReviewedAt).toBe(600_000);
    expect(getNextReviewTime(strong, { ...policy, longestIntervalDays: 7 }) - strong.lastReviewedAt).toBe(7 * DAY);
  });

  function getDaysUntilReview(memory: Memory): number {
    const reviewDay = new Date(getNextReviewTime(memory, policy)).setHours(0, 0, 0, 0);

    return Math.round((reviewDay - new Date(memory.lastReviewedAt).setHours(0, 0, 0, 0)) / DAY);
  }

  test('any number of right answers on one day is asked again the next morning', () => {
    let memory = review(undefined, 'good', 0);

    for (let count = 1; count < 5; count++) {
      memory = review(memory, 'good', count / 100);
    }

    const nextMorning = new Date(START + DAY).setHours(0, 0, 0, 0);
    expect(getNextReviewTime(memory, policy)).toBe(nextMorning);
    expect(getNextReviewTime(withoutRightDays(memory), policy)).toBeGreaterThan(START + 10 * DAY);
  });

  test('the first waits are a day, two days and a week, and a miss starts them again', () => {
    let memory = review(undefined, 'good', 0);
    const waits = [getDaysUntilReview(memory)];

    for (const day of [1, 3, 10]) {
      memory = review(memory, 'good', day);
      waits.push(getDaysUntilReview(memory));
    }

    expect(waits.slice(0, 3)).toEqual([1, 2, 7]);
    expect(waits[3]).toBeGreaterThan(7);

    const missed = review(memory, 'again', 40);
    expect(getDaysUntilReview(review(missed, 'good', 40.01))).toBe(1);
  });

  test('a memory saved before days were counted gets its count only where it is certain', () => {
    const { rightDayCount, ...saved } = review(undefined, 'good', 0);

    expect(completeRightDayCount(saved, START).rightDayCount).toBe(1);
    expect(completeRightDayCount(saved, START - 5 * DAY)).toEqual(saved);
    expect(completeRightDayCount({ ...saved, lastExerciseId: '' }, START).rightDayCount).toBeUndefined();
  });

  test('what the learner knew already does not come back the next day', () => {
    const learner = createLearner();
    learner.markAsKnown('日', ['meaning'], START);

    expect(getDaysUntilReview(learner.getMemory('日', 'meaning')!)).toBeGreaterThan(7);
  });

  test('marking a card as known returns its introduction slot only once', () => {
    const learner = createLearner();
    learner.introduce('か', START);
    learner.introduce('き', START);
    learner.markAsKnown('か', ['recognition'], START);
    learner.markAsKnown('か', ['recognition'], START + 1);

    expect(learner.getDay(START)).toMatchObject({ introducedCount: 1, learnedCount: 1 });
    expect(learner.getProgress('か')?.learnedAt).toBe(START);
  });

  test('a negative introduction count saved by an older version gives no extra slots', () => {
    const learner = createLearner();
    learner.days[toDayKey(START)] = { ...learner.getDay(START), introducedCount: -1 };
    expect(learner.getDay(START).introducedCount).toBe(0);
    learner.introduce('か', START);
    expect(learner.getDay(START).introducedCount).toBe(1);
  });

  test('a guessed answer counts for less, and mastery needs unaided recall', () => {
    const memory = review(undefined, 'good', 0);
    expect(review(memory, 'good', 3, 0.4).stability).toBeLessThan(review(memory, 'good', 3).stability);

    const guessed = { ...memory, stability: 400, unaidedSuccessCount: 0 };
    expect(getStrength(guessed, 'writing', memory.lastReviewedAt)).toBeLessThanOrEqual(0.55);
    expect(getStrength({ ...guessed, unaidedSuccessCount: 1 }, 'writing', memory.lastReviewedAt)).toBeGreaterThan(0.9);
  });
});

describe('handwriting', () => {
  const tolerance = 18;

  function wobble(points: Point[], random: RandomSource): Point[] {
    return points.map(({ x, y }) => ({ x: x + (random.next() - 0.5) * 6 + 2, y: y + (random.next() - 0.5) * 6 - 2 }));
  }

  function getReferences(symbol: string): Point[][] {
    return library.getStrokes(symbol).map(getPathPoints);
  }

  test('accepts slightly unsteady strokes of every N5 kanji and kana', () => {
    const random = new RandomSource(1);
    const characters = [...library.getKanjiOfLevel(5), ...library.getKana('hiragana'), ...library.getKana('katakana')];

    for (const { symbol } of characters) {
      const references = getReferences(symbol);

      if (references.length === 0) {
        continue;
      }

      const drawing = references.map(reference => wobble(reference, random));
      const comparison = compareDrawing(drawing, references, tolerance);
      expect(comparison.score, symbol).toBeGreaterThan(0.95);
      expect(comparison.reversedCount, symbol).toBe(0);
    }
  });

  test('notices order, direction and missing strokes', () => {
    const references = getReferences('木');
    const [first, second, ...rest] = references;

    expect(compareDrawing([second, first, ...rest], references, tolerance).outOfOrderCount).toBeGreaterThan(0);
    expect(compareStroke(first.toReversed(), first, tolerance).isReversed).toBe(true);
    expect(compareDrawing(references.slice(0, 3), references, tolerance).missingCount).toBe(1);
    expect(compareDrawing(getReferences('口'), getReferences('木'), tolerance).score).toBeLessThan(0.5);
  });
});

test('stroke numbers of N5 and N4 kanji never cover each other', () => {
  for (const symbol of [...library.getSymbolsOfLevel(5), ...library.getSymbolsOfLevel(4)]) {
    const numbers = placeStrokeNumbers(library.getStrokes(symbol));

    numbers.forEach((number, index) => {
      const laterNumbers = numbers.slice(index + 1);
      const distances = laterNumbers.map(other => Math.hypot(number.x - other.x, number.y - other.y));
      expect(Math.min(...distances), `${symbol}, stroke ${index + 1}`).toBeGreaterThan(5);
    });
  }
});

describe('content', () => {
  test('holds the promised amount, complete and consistent', () => {
    const kanji = library.getLoadedKanji();
    expect(kanji.length).toBe(5000);
    expect(library.getAllWords().length).toBeGreaterThan(9500);

    for (const { symbol, meanings, onReadings, kunReadings, rareOnReadings, rareKunReadings, strokeCount, level } of kanji) {
      const readingCount = onReadings.length + kunReadings.length + rareOnReadings.length + rareKunReadings.length;
      expect(meanings.length, symbol).toBeGreaterThan(0);
      expect(readingCount, symbol).toBeGreaterThan(0);
      expect(library.getStrokes(symbol).length, symbol).toBe(strokeCount);
      expect(library.getLevel(symbol), symbol).toBe(level);
    }
  });

  test('furigana in every word matches its spelling and reading', () => {
    for (const word of library.getAllWords()) {
      const segments = parseFurigana(word.markup);
      expect(getText(segments)).toBe(word.text);
      expect(getReading(segments)).toBe(word.reading);
    }
  });

  test('the readings chosen by hand exist in the dictionary data', () => {
    for (const [symbol, reading] of [...PRIMARY_KUN_READINGS, ...LEADING_ON_READINGS]) {
      const { onReadings, kunReadings } = library.get(symbol);
      expect([onReadings[0], kunReadings[0]], symbol).toContain(reading);
    }
  });

  test.each([
    ['人', 'ひと'], ['食', 'たべる'], ['本', 'ほん'], ['日', 'ひ'], ['大', 'おおきい'], ['一', 'イチ'], ['四', 'よん'], ['七', 'なな'], ['青', 'あお'], ['会', 'あう'], ['水', 'みず'], ['見', 'みる'], ['山', 'やま'],
    ['三', 'さん'], ['先', 'さき'], ['駅', 'えき'], ['上', 'うえ'], ['気', 'き'], ['電', 'でん'], ['学', 'まなぶ'], ['校', 'こう'], ['風', 'かぜ'], ['頭', 'あたま'], ['午', 'ゴ'], ['図', 'ズ'], ['あ', 'あ'],
  ])('%s is introduced as %s', (symbol, expected) => {
    const sound = getMainPronunciation(library, library.get(symbol));
    expect(normalizeReading(sound)).toBe(normalizeReading(expected));
  });
});

describe('saved data', () => {
  const oldData: VersionOneData = {
    v: 1,
    mem: {
      人: {
        recognition: { s: 5, d: 4, t: START, n: 3, x: 1, p: 1, ok: true, by: 'flash' },
        meaning: { s: 5, d: 4, t: START, n: 3, x: 0, p: 1, ok: true, by: 'flash' },
        writing: { s: 5, d: 4, t: START, n: 3, x: 0, p: 1, ok: true, by: 'trace' },
      },
      日: {},
    },
    types: { flash: { n: 4, ok: 3, ms: 9000, liftN: 1, lift: 0.1 } },
    traps: { voicing: 2 },
    confused: { 人: { 入: 2 } },
    days: { '2026-01-05': { n: 9, ok: 8, ms: 60000, fresh: 2 } },
    tips: { 人: 'two legs' },
    log: [[START - DAY, '人', 'recognition', 'flash', 1]],
    profiles: null,
    active: 'smart',
  };

  test('the former default colours become blue, a chosen palette stays', () => {
    const { settings } = createGeneralData();
    const withPalette = (palette: Palette) => ({ ...settings, appearance: { ...settings.appearance, palette } });
    const getPalette = (version: number, palette: Palette) => completeGeneralData({ version, settings: withPalette(palette) }).settings.appearance.palette;

    expect(getPalette(2, 'persimmon')).toBe('blue');
    expect(getPalette(2, 'matcha')).toBe('matcha');
    expect(getPalette(3, 'persimmon')).toBe('persimmon');
  });

  test('progress from the first version is carried over', () => {
    expect(isVersionOneData(oldData)).toBe(true);
    const { characters, general, reviews } = upgradeFromVersionOne(oldData);
    const person = characters.find(({ symbol }) => symbol === '人')!;

    expect(characters).toHaveLength(2);
    expect(person.memories.writing).toMatchObject({ stability: 5, reviewCount: 3, wasLastAnswerCorrect: true });
    expect(person).toMatchObject({ introducedAt: START - DAY, learnedAt: START });
    expect(general.days['2026-01-05']).toMatchObject({ answerCount: 9, activeMilliseconds: 60000 });
    expect(general.notes.人).toBe('two legs');
    expect(reviews).toHaveLength(1);
  });

  test('a first-version backup passes the same validation as a current export', () => {
    const app = new HarnessApp(START);
    app.open();
    const text = JSON.stringify(oldData);
    expect(app.call('backup.inspect', { text })).toMatchObject({ characterCount: 2, reviewCount: 1 });
    app.call('backup.import', { text });
    expect(app.saved.general!.notes.人).toBe('two legs');
    expect(app.saved.characters.get('人')!.memories.writing?.reviewCount).toBe(3);
  });

  test('a backup can be exported, parsed and imported again', async () => {
    const learner = createLearner();
    learner.introduce('人', START);
    learner.markAsKnown('水', ['recognition', 'meaning'], START);
    learner.changeSettings('sound', { speed: 0.7 });
    const file = parseBackup(JSON.stringify(await learner.exportEverything(START)));

    const otherLearner = createLearner();
    await otherLearner.importEverything(file);
    expect(otherLearner.introducedSymbols).toEqual(['人', '水']);
    expect(otherLearner.settings.sound.speed).toBe(0.7);
    expect(otherLearner.getMemory('水', 'meaning')).toEqual(learner.getMemory('水', 'meaning'));
  });

  test('other files are refused', () => {
    expect(() => parseBackup('{"a":1}')).toThrow();
    expect(() => parseBackup('hello')).toThrow();
  });

  test('settings missing from older data get their defaults', () => {
    const completed = completeGeneralData({ settings: { sound: { speed: 0.5 } } } as never);
    expect(completed.settings.sound).toEqual({ ...DEFAULT_SETTINGS.sound, speed: 0.5 });
    expect(completed.settings.drawing).toEqual(DEFAULT_SETTINGS.drawing);
  });

  test('the natural voice saved by earlier versions becomes the female voice', () => {
    const earlier = completeGeneralData({ settings: { sound: { voiceName: '' } } } as never);
    const deviceVoice = completeGeneralData({ settings: { sound: { voiceName: 'Kyoko' } } } as never);
    expect(earlier.settings.sound.voiceName).toBe('female');
    expect(deviceVoice.settings.sound.voiceName).toBe('Kyoko');
  });

  test('time in the app adds up per day', () => {
    const learner = createLearner();
    learner.addActiveTime(5000, START);
    learner.addActiveTime(5000, START);
    learner.addActiveTime(5000, START + DAY);
    expect(learner.getDay(START).activeMilliseconds).toBe(10000);
  });
});

test('shares add up exactly', () => {
  expect(divideProportionally(7, [1, 1, 1])).toEqual([3, 2, 2]);
  expect(divideProportionally(100, [30, 25, 20, 15, 10])).toEqual([30, 25, 20, 15, 10]);
});

test.each([
  ['eat', ['to eat'], 1], ['the water', ['water'], 1], ['watr', ['water'], 0.9], ['fire', ['water'], 0], ['', ['water'], 0], ['trees', ['tree'], 1],
])('the meaning "%s" for %s scores %d', (given, accepted, score) => {
  expect(scoreMeaning(given, accepted)).toBe(score);
});
