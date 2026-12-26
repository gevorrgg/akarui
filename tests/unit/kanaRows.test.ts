import { beforeAll, describe, expect, it } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { findKanaRow, getKanaFamilies, getKanaRows, getNextKanaRow, getStudyKanaRows, isDerivedKana } from '../../engine/content/kanaRows.ts';
import type { KanaGroup } from '../../engine/content/types.ts';
import { DAY } from '../../engine/core/dates.ts';
import { toKatakana } from '../../engine/core/kana.ts';
import type { Learner } from '../../engine/core/Learner.ts';
import { createProfile, type TrainingProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { getTodaysWork } from '../../engine/training/progress.ts';
import { Session, type SessionStep } from '../../engine/training/Session.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;
const ALL_GROUPS: KanaGroup[] = ['basic', 'voiced', 'combined'];
const SCRIPTS = ['hiragana', 'katakana'] as const;

beforeAll(async () => {
  library = await loadLibrary([5]);
});

function start(learner: Learner, now = START, changes: Partial<TrainingProfile> = {}, onlySymbols?: string[]): Session {
  return new Session({ library, learner, profile: createProfile(changes), onlySymbols, random: new RandomSource(2), hasAudio: true, getNow: () => now });
}

function nextStepAfterChecks(session: Session): SessionStep {
  let step = session.getNextStep();
  while (step.kind === 'question' && step.introductionCheck) {
    session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
    step = session.getNextStep();
  }
  return step;
}

/** Go past the opening cards. A previously introduced character shown for a reminder is not new. */
function confirmCards(session: Session): string[] {
  let step = nextStepAfterChecks(session);
  while (step.kind === 'introduction' || step.kind === 'word-introduction') {
    step = nextStepAfterChecks(session);
  }

  return session.introducedCharacters.map(character => character.symbol);
}

function newOnHome(learner: Learner, now = START): string[] {
  return getTodaysWork(library, learner, now, true).newSymbols;
}

describe('the kana chart', () => {
  it.each(SCRIPTS)('covers each %s sound exactly once and matches the packaged content', script => {
    const rows = getKanaRows(script);
    const expectedStarts = [...'あかさたなはまやらわがざだばぱ', 'きゃ', 'しゃ', 'ちゃ', 'にゃ', 'ひゃ', 'みゃ', 'りゃ', 'ぎゃ', 'じゃ', 'びゃ', 'ぴゃ'];
    const symbols = rows.flatMap(row => row.symbols);

    expect(rows.map(row => row.symbols[0])).toEqual(script === 'hiragana' ? expectedStarts : expectedStarts.map(toKatakana));
    expect(rows[9].symbols).toEqual([...(script === 'hiragana' ? 'わをん' : 'ワヲン')]);
    expect(new Set(symbols).size).toBe(104);
    expect(symbols).toEqual(library.getKana(script).map(character => character.symbol));

    for (const row of rows) {
      for (const symbol of row.symbols) {
        expect(library.get(symbol).kanaGroup).toBe(row.group);
        expect(findKanaRow(symbol)).toBe(row);
      }
    }
  });

  it.each(SCRIPTS)('uses exactly one %s row at a time, even if all groups are ticked in reverse', script => {
    const learner = createLearner({ script, kanaGroups: ALL_GROUPS.toReversed(), newPerDay: 50 });
    const rows = getStudyKanaRows(script);
    const expectedStarts = [...'あかがさざただなはばぱまやらわ', 'きゃ', 'ぎゃ', 'しゃ', 'じゃ', 'ちゃ', 'にゃ', 'ひゃ', 'びゃ', 'ぴゃ', 'みゃ', 'りゃ'];
    expect(rows.map(row => row.symbols[0])).toEqual(script === 'hiragana' ? expectedStarts : expectedStarts.map(toKatakana));

    const families = getKanaFamilies(script);
    expect(families).toHaveLength(17);
    expect(families.flatMap(family => family.symbols).sort()).toEqual(library.getKana(script).map(card => card.symbol).sort());
    for (const family of families) {
      expect(family.rows[0].symbols.some(isDerivedKana)).toBe(false);
      expect(family.rows.slice(1).flatMap(row => row.symbols).every(isDerivedKana)).toBe(true);
    }

    for (const [day, row] of rows.entries()) {
      const now = START + day * DAY;
      // Concentrate on recognition so sessions about new words do not intervene.
      const session = start(learner, now, { questionCount: 200, order: 'strokes', exactQuestionCounts: { 'kana-romaji': 200 } });
      expect(newOnHome(learner, now)).toEqual(row.symbols);
      expect(confirmCards(session)).toEqual(row.symbols);
    }

    expect(getNextKanaRow(script, ALL_GROUPS, symbol => learner.isIntroduced(symbol))).toBeUndefined();
    expect(newOnHome(learner, START + rows.length * DAY)).toEqual([]);
  });
});

describe('introducing a kana row', () => {
  it.each([...'ぢづをヂヅヲ'])('can learn %s without dictation, but still allows a listening exercise', symbol => {
    const learner = createLearner();
    // づ has a word goal: let it practise つくづく as well as the sound and writing.
    if (symbol === 'づ') {
      for (const letter of 'つく') {
        learner.markAsKnown(letter, library.getSkills(library.get(letter)), START);
      }
    }

    for (let day = 0; day < 5; day++) {
      const session = start(learner, START + day * DAY, learner.activeProfile, [symbol]);
      for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
        if (step.kind === 'question') {
          session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
        }
      }
    }

    expect(learner.getProgress(symbol)!.learnedAt).not.toBeNull();
    expect(learner.getMemory(symbol, 'listening')).toBeUndefined();
    const listening = start(learner, START + 5 * DAY, { questionCount: 1, exactQuestionCounts: { 'listen-kana': 1 } }, [symbol]);
    expect(listening.getNextStep()).toMatchObject({ kind: 'question', exercise: { id: 'listen-kana' }, question: { symbol, skill: 'listening' } });
  });

  it.each([1, 5, 20, 200])('keeps あ and its look-alike お together with %i question(s)', questionCount => {
    const learner = createLearner({ script: 'hiragana', newPerDay: 50 });
    expect(library.get('あ').similar).toContain('お');
    expect(confirmCards(start(learner, START, { questionCount }))).toEqual([...'あいうえお']);
  });

  it('returns to an unconfirmed card and finishes the row before the next, even with spare quota', () => {
    const learner = createLearner({ script: 'hiragana', newPerDay: 3 });
    const interrupted = start(learner);
    expect(interrupted.getNextStep()).toMatchObject({ kind: 'introduction', character: { symbol: 'あ' } });
    expect(nextStepAfterChecks(interrupted)).toMatchObject({ kind: 'introduction', character: { symbol: 'い' } });
    expect(newOnHome(learner)).toEqual(['い', 'う']);
    expect(confirmCards(start(learner))).toEqual(['い', 'う']);
    expect(newOnHome(learner)).toEqual([]);
    expect(confirmCards(start(learner))).toEqual([]);
    expect(newOnHome(learner, START + DAY)).toEqual(['え', 'お']);
    expect(confirmCards(start(learner, START + DAY))).toEqual(['え', 'お']);
  });

  it('holds the entire next row for a cross-row look-alike, without skipping to a later one', () => {
    const learner = createLearner({ script: 'hiragana', newPerDay: 50 });
    expect(library.get('い').similar).toContain('こ');
    confirmCards(start(learner));
    expect(newOnHome(learner)).toEqual([]);
    expect(confirmCards(start(learner))).toEqual([]);
    expect(newOnHome(learner, START + DAY)).toEqual([...'かきくけこ']);
    expect(confirmCards(start(learner, START + DAY))).toEqual([...'かきくけこ']);
  });

  it('respects enabled groups and already known symbols, without sorting by stroke count', () => {
    const learner = createLearner({ script: 'katakana', kanaGroups: ['combined', 'voiced'] });
    learner.introduce('ギ', START - DAY);
    learner.introduce('ザ', START - DAY);
    expect(newOnHome(learner)).toEqual([...'ガグゲゴ']);
    expect(confirmCards(start(learner, START, { order: 'strokes' }))).toEqual([...'ガグゲゴ']);
    learner.changeSettings('study', { kanaGroups: ['combined'] });
    expect(newOnHome(learner)).toEqual(['キャ', 'キュ', 'キョ']);
    expect(confirmCards(start(learner))).toEqual(['キャ', 'キュ', 'キョ']);
  });

  it('postpones the row when review work fills a short session and honours review-only profiles', () => {
    const learner = createLearner({ script: 'hiragana' });
    learner.introduce('あ', START - DAY);
    expect(confirmCards(start(learner, START, { questionCount: 1 }))).toEqual([]);
    expect(confirmCards(start(learner, START, { source: 'known' }))).toEqual([]);
    expect(confirmCards(start(learner))).toEqual([...'いうえお']);
  });

  it('can continue the row in a one-question session after the old question is answered', () => {
    const learner = createLearner({ script: 'hiragana' });
    learner.introduce('あ', START - DAY);
    const profile: Partial<TrainingProfile> = { questionCount: 1, enabledSkills: ['recognition'], recallShare: 0 };
    const review = start(learner, START, profile);

    for (let step = review.getNextStep(); step.kind !== 'end'; step = review.getNextStep()) {
      if (step.kind === 'question') {
        review.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
      }
    }

    expect(review.introducedCharacters).toEqual([]);
    expect(review.results).toHaveLength(1);
    expect(confirmCards(start(learner, START, profile))).toEqual([...'いうえお']);
  });

  it('starts a selected katakana lesson as complete sounds even while studying kanji', () => {
    const learner = createLearner({ script: 'kanji', newPerDay: 3, kanaGroups: ['basic'] });
    const symbols = ['シャ', 'シュ', 'ショ'];
    const session = start(learner, START, { source: 'known' }, symbols);
    expect(session.exercises.map(exercise => exercise.id)).toContain('kana-romaji');
    expect(confirmCards(session)).toEqual(symbols);
    expect(learner.settings.study.script).toBe('kanji');
    expect(learner.introducedSymbols).toEqual(symbols);
  });

  it('introduces only enabled rows even when the next family also contains voiced kana', () => {
    const learner = createLearner({ script: 'hiragana', kanaGroups: ['basic'], newPerDay: 10 });
    for (const symbol of 'あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほ') {
      learner.introduce(symbol, START - DAY);
    }

    expect(newOnHome(learner)).toEqual([...'まみむめも']);
    learner.changeSettings('study', { kanaGroups: ['basic', 'voiced'] });
    expect(newOnHome(learner)).toEqual([...'がぎぐげご']);
    learner.changeSettings('study', { kanaGroups: ['combined'] });
    expect(newOnHome(learner)).toEqual(['きゃ', 'きゅ', 'きょ']);
  });

  it.each(SCRIPTS)('resumes a chosen %s family one row at a time within the daily allowance', script => {
    const learner = createLearner({ script: 'kanji', newPerDay: 7, kanaGroups: ['basic'] });
    const symbols = script === 'hiragana' ? [...'はひふへほばびぶべぼぱぴぷぺぽ'] : [...'ハヒフヘホバビブベボパピプペポ'];
    const choose = (day: number) => confirmCards(start(learner, START + day * DAY, {}, symbols));

    expect(choose(0)).toEqual(symbols.slice(0, 5));
    expect(choose(0)).toEqual(symbols.slice(5, 7));
    expect(choose(0)).toEqual([]);
    expect(choose(1)).toEqual(symbols.slice(7, 10));
    expect(choose(1)).toEqual(symbols.slice(10, 14));
    expect(choose(2)).toEqual(symbols.slice(14));
    expect(choose(2)).toEqual([]);
    expect(learner.introducedSymbols).toEqual(symbols);
    expect(learner.settings.study.script).toBe('kanji');
  });
});
