/** Difficult is an editable, recoverable flag; Saved and all acquired memories are independent. */
import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { afterPractice, mergeRecovery } from '../../engine/core/flagRecovery.ts';
import type { Learner } from '../../engine/core/Learner.ts';
import type { WordReview } from '../../engine/core/LearnedWords.ts';
import type { RepeatMark } from '../../engine/core/learnerData.ts';
import { updateMemory } from '../../engine/core/memory.ts';
import type { WidgetSnapshot } from '../../engine/content/widgetCards.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createLearner, START } from './helpers.ts';

const text = '美しい';
const symbol = '美';
const day = (index: number) => START + index * DAY;

function flagBoth(learner: Learner) {
  learner.setMark('wordRepeatMarks', text, true, START);
  learner.repeatMoreOften(symbol, true, START);
  learner.setMark('savedMarks', 'word:' + text, true, START);
  learner.setMark('savedMarks', 'character:' + symbol, true, START);
}

function practiceWord(learner: Learner, answeredAt: number, tested: WordReview['tested'] = 'reading', correct = true) {
  const review: WordReview = { text, tested, isUnaided: true, evidence: 1, rating: correct ? 'easy' : 'again' };
  learner.recordAnswer({
    answeredAt, exerciseId: tested === 'reading' ? 'type-word' : 'word-meaning', isCorrect: correct,
    reviews: [], wordReview: review, milliseconds: 3000, traps: [], confusions: [],
  }, () => 1);
}

function practiceCharacter(learner: Learner, answeredAt: number, mode: 'independent' | 'trace' | 'supporting' | 'hint') {
  learner.recordAnswer({
    answeredAt, exerciseId: mode === 'trace' ? 'trace' : 'write', isCorrect: true, usedHint: mode === 'hint',
    reviews: [{ symbol, skill: 'writing', rating: 'easy', score: 1, evidence: 1,
      isSupporting: mode === 'supporting', isUnaided: mode === 'independent' }],
    milliseconds: 4000, traps: [], confusions: [],
  }, () => 1);
}

describe('Difficult recovery in the actual review path', () => {
  test('only separate post-flag days count, and a new flag starts over without resetting FSRS', () => {
    const learner = createLearner({ desiredRetention: 0.9 });
    learner.showWord(text, day(-4));
    for (const index of [-3, -2, -1]) practiceWord(learner, day(index));
    flagBoth(learner);
    expect(learner.getReviewPolicy([], text).desiredRetention).toBe(0.95);
    for (const time of [START, day(1), day(1) + 1000, day(1) + 2000, day(2)]) {
      practiceWord(learner, time);
      expect(learner.isDifficultWord(text)).toBe(true);
    }

    practiceWord(learner, day(3));
    expect(learner.isDifficultWord(text)).toBe(false);
    expect(learner.getReviewPolicy([], text).desiredRetention).toBe(0.9);
    expect(learner.getWordProgress(text)?.reading?.reviewCount).toBe(9);
    expect(learner.isRepeatedMoreOften(symbol)).toBe(true);
    expect(learner.isSaved('word:' + text)).toBe(true);
    learner.setMark('wordRepeatMarks', text, true, day(3));
    practiceWord(learner, day(4));
    expect(learner.isDifficultWord(text)).toBe(true);
    expect(learner.getWordProgress(text)?.reading?.reviewCount).toBe(10);
  });

  test('tracing, hints and supporting evidence cannot retire a character or its related word', () => {
    const learner = createLearner();
    flagBoth(learner);
    expect(learner.getProgress(symbol)).toBeUndefined();
    expect(learner.getWordProgress(text)).toBeUndefined();
    learner.introduce(symbol, START);
    for (const index of [1, 2, 3]) {
      practiceCharacter(learner, day(index), 'trace');
      practiceCharacter(learner, day(index) + 1000, 'supporting');
      practiceCharacter(learner, day(index) + 2000, 'hint');
    }
    for (const index of [4, 5, 6]) {
      practiceCharacter(learner, day(index), 'independent');
      expect(learner.isRepeatedMoreOften(symbol)).toBe(index < 6);
    }
    expect(learner.getMemory(symbol, 'writing')?.reviewCount).toBe(12);
    expect(learner.isSaved('character:' + symbol)).toBe(true);
    expect(learner.isDifficultWord(text)).toBe(true);
    expect(learner.getWordProgress(text)).toBeUndefined();
  });

  test('a recent lapse cancels earlier evidence; an unrelated strong skill cannot clear the weak one', () => {
    const learner = createLearner();
    flagBoth(learner);
    learner.showWord(text, START);
    practiceWord(learner, day(1));
    practiceWord(learner, day(2));
    practiceWord(learner, day(3), 'reading', false);
    for (const index of [4, 5, 6]) practiceWord(learner, day(index), 'meaning');
    expect(learner.isDifficultWord(text)).toBe(true);
    for (const index of [7, 8, 9]) {
      practiceWord(learner, day(index));
      expect(learner.isDifficultWord(text)).toBe(index < 9);
    }
    expect(learner.getWordProgress(text)?.reading?.lapseCount).toBe(1);
    expect(learner.isSaved('word:' + text)).toBe(true);
  });

  test('three days alone are insufficient when the skill remains fragile', () => {
    const fragile = updateMemory(undefined, {
      rating: 'hard', reviewedAt: day(3), evidence: 1, isUnaided: true, exerciseId: 'type-word',
    });
    let flag: RepeatMark = { isMarked: true, changedAt: START };
    for (const index of [1, 2, 3]) {
      flag = afterPractice(flag, 'reading', { reading: fragile }, day(index), true);
    }
    expect(flag.isMarked).toBe(true);
    expect(flag.recovery?.successes.reading).toEqual([day(1), day(2), day(3)]);
  });
});

describe('Recovery on disk and across devices', () => {
  test('merge counts the same local day once, keeps the latest lapse and is order-independent', () => {
    const first = { resetAt: START, successes: { reading: [day(1), day(3), day(4)], writing: [day(1)] } };
    const second = { resetAt: day(2), successes: { reading: [day(3) + 1000, day(5)] } };
    const merged = mergeRecovery(first, second);
    expect(merged.successes.reading).toEqual([day(3) + 1000, day(4), day(5)]);
    expect(merged.successes.writing ?? []).toEqual([]);
    expect(mergeRecovery(second, first)).toEqual(merged);
    expect(mergeRecovery(merged, first)).toEqual(merged);
  });

  test('legacy flags, partial evidence, automatic removals and bookmarks survive restart, sync and widget refresh', async () => {
    const learner = createLearner();
    flagBoth(learner);
    learner.introduce(symbol, START);
    learner.showWord(text, START);
    // The old representation contains just isMarked and changedAt, with no recovery fields.
    const legacy = JSON.stringify(await learner.exportEverything(START));
    const phone = new HarnessApp(day(4));
    phone.open();
    phone.call('backup.import', { text: legacy });
    const source = (id: string) =>
      phone.call<WidgetSnapshot>('widget.snapshot').sources.find(entry => entry.id === id)?.symbols;
    expect(source('difficult-words')).toContain(text);
    expect(source('difficult')).toContain(symbol);
    expect(phone.saved.reviews).toHaveLength(0);
    expect(phone.saved.general?.wordRepeatMarks?.[text].recovery).toBeUndefined();

    for (const index of [1, 2]) {
      practiceWord(learner, day(index));
      practiceCharacter(learner, day(index), 'independent');
    }
    const partial = JSON.stringify(await learner.exportEverything(day(2)));
    phone.call('sync.merge', { texts: [partial] });
    phone.open();
    expect(phone.saved.general?.wordRepeatMarks?.[text].recovery?.successes.reading).toEqual([day(1), day(2)]);
    expect(source('difficult-words')).toContain(text);

    practiceWord(learner, day(3));
    practiceCharacter(learner, day(3), 'independent');
    const recovered = JSON.stringify(await learner.exportEverything(day(3)));
    phone.call('sync.merge', { texts: [recovered, legacy, partial] });
    phone.open();
    expect(source('difficult-words')).not.toContain(text);
    expect(source('difficult')).not.toContain(symbol);
    expect(source('saved-words')).toContain(text);
    expect(source('saved-characters')).toContain(symbol);
    expect(phone.saved.words.get(text)?.reading?.reviewCount).toBe(3);
    expect(phone.saved.reviews).toHaveLength(3);
    expect(phone.call('sync.merge', { texts: [partial, recovered, legacy] }).hasChanges).toBe(false);
    expect(phone.call('marks.get', { id: 'word:' + text }).mark).toMatchObject({ difficult: false, saved: true });
  });
});
