/** Common words written in kana, and how many right answers it takes to learn a word. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { DAY } from '../../engine/core/dates.ts';
import { romajiToHiragana } from '../../engine/core/kana.ts';
import { LONGEST_WAIT_OF_UNLEARNED_WORD, type Learner } from '../../engine/core/Learner.ts';
import { isWordLearned } from '../../engine/core/LearnedWords.ts';
import { completeWordProgress, type WordProgress } from '../../engine/core/learnerData.ts';
import { getNextReviewTime } from '../../engine/core/memory.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { findExercise } from '../../engine/exercises/index.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { QuestionStep, SessionStep } from '../../engine/training/Session.ts';
import { ShownMaterial } from './ShownMaterial.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

let library: ContentLibrary;
let learner: Learner;
let steps: QuestionStep[];

beforeAll(async () => {
  library = await loadLibrary([5]);
  learner = createLearner();
  steps = simulateLearner({ library, learner, dayCount: 25, sessionsPerDay: 2, getSuccessChance: () => 0.9 });
});

function listEverydaySteps(asked: QuestionStep[]): QuestionStep[] {
  return asked.filter(({ exercise }) => exercise.isAboutEverydayWords);
}

function createWord(changes: Partial<WordProgress>): WordProgress {
  return { text: '学校', shownAt: START, reading: null, meaning: null, rightAnswerCount: 0, unaidedDayCount: 0, lastUnaidedDay: '', ...changes };
}

describe('everyday words', () => {
  test('are common, written in kana, and most have a sentence', () => {
    expect(library.everydayWords.length).toBe(300);
    expect(library.everydayWords.every(({ text, meanings }) => /^[ぁ-ヿ]+$/.test(text) && meanings.length > 0)).toBe(true);
    expect(library.everydayWords.filter(({ sentences }) => sentences.length > 0).length).toBeGreaterThan(280);
    expect(['これ', 'とても', 'もう', 'ここ', 'する'].every(text => library.isEverydayWord(text))).toBe(true);
  });

  test('come into ordinary kanji sessions beside the characters', () => {
    const shownCount = library.everydayWords.filter(({ text }) => learner.isWordShown(text)).length;

    expect(shownCount).toBeGreaterThan(10);
    expect(shownCount).toBeLessThanOrEqual(learner.introducedSymbols.length * 0.5 + 5);
    expect(new Set(listEverydaySteps(steps).map(({ exercise }) => exercise.id))).toEqual(new Set(['everyday-word-meaning', 'everyday-word-recall']));
  });

  test('are chosen first and recalled later, and leave the memory of the kana alone', () => {
    const [first, second] = listEverydaySteps(steps).filter(({ question }) => question.wordText === listEverydaySteps(steps)[0].question.wordText);

    expect(first.exercise.id).toBe('everyday-word-meaning');
    expect(second.question.wordText).toBe(first.question.wordText);
    expect(learner.introducedSymbols.every(symbol => library.get(symbol).script === 'kanji')).toBe(true);
  });

  test('accept loanwords as people type them', () => {
    const recall = findExercise('everyday-word-recall')!;
    const askFor = (text: string) => recall.generate({
      library, random: new RandomSource(1), knownSymbols: new Set(), levels: [5], confusions: {}, traps: {}, recentWordTexts: new Set(),
      shownWordTexts: new Set([text]), onlyWordText: text, preferredReadings: {},
    }, library.get('あ'), { skill: 'vocabulary', difficulty: 0.1 })!;

    for (const [text, typed] of [['コーヒー', 'koohii'], ['コーヒー', 'こーひー'], ['パーティー', 'ぱーちー'], ['パーティー', romajiToHiragana('pa-thi-', { isFinished: true })]]) {
      expect(evaluateAnswer(askFor(text), typed).score, `${typed} for ${text}`).toBe(1);
    }

    expect(evaluateAnswer(askFor('コーヒー'), 'こひ').score).toBe(0);
  });

  test('accept the right answer to every question', () => {
    for (const { question } of listEverydaySteps(steps)) {
      expect(evaluateAnswer(question, getPerfectAnswer(question)).score).toBe(1);
    }
  });

  test('are asked with options that cannot be mixed up, and with sentences that hide the word', () => {
    const questions = listEverydaySteps(steps).map(({ question }) => question);
    const labels = questions.flatMap(question => question.kind === 'choice' ? [question.options.map(({ label }) => label)] : []);
    const sentences = questions.flatMap(question => 'prompt' in question && question.prompt.kind === 'sentence' ? [question.prompt.segments] : []);

    expect(labels.length).toBeGreaterThan(0);
    expect(labels.every(options => new Set(options).size === options.length)).toBe(true);
    expect(sentences.length).toBeGreaterThan(0);
    expect(sentences.every(segments => segments.some(({ isTarget, text }) => isTarget && text === '＿＿'))).toBe(true);
  });

  test('can be practised on their own, each shown before it is asked', () => {
    const beginner = createLearner();
    const shown = new ShownMaterial(library);
    const onStep = (step: SessionStep) => shown.check(step);
    const profile = { exactQuestionCounts: { 'everyday-word-recall': 20 }, recallShare: 100 };
    const asked = simulateLearner({ library, learner: beginner, dayCount: 3, profile, includesExtraExercises: true, getSuccessChance: () => 0.8, onStep });

    expect(asked.length).toBeGreaterThan(10);
    expect(listEverydaySteps(asked)).toHaveLength(asked.length);
    expect(shown.violations).toEqual([]);
  });

  test('stay out of kana study', () => {
    const kanaLearner = createLearner({ script: 'hiragana' });
    const kanaSteps = simulateLearner({ library, learner: kanaLearner, dayCount: 10, getSuccessChance: () => 0.9 });

    expect(listEverydaySteps(kanaSteps)).toEqual([]);
  });
});

describe('a word', () => {
  test('is learned after 20 right answers, or up to 30 when it was missed', () => {
    const missedOften = { ...learner.shownWordTexts.map(text => learner.getWordProgress(text)!.reading).find(reading => reading !== null)!, lapseCount: 15 };

    expect(isWordLearned(createWord({ rightAnswerCount: 19 }))).toBe(false);
    expect(isWordLearned(createWord({ rightAnswerCount: 20 }))).toBe(true);
    expect(isWordLearned(createWord({ rightAnswerCount: 29, reading: missedOften }))).toBe(false);
    expect(isWordLearned(createWord({ rightAnswerCount: 30, reading: missedOften }))).toBe(true);
  });

  test('comes back at least once a week until then, and later only when it is due', () => {
    const reading = { stability: 60, difficulty: 5, lastReviewedAt: START, reviewCount: 8, lapseCount: 0, unaidedSuccessCount: 8, wasLastAnswerCorrect: true, lastExerciseId: 'type-word', rightDayCount: 8 };
    const getWait = (word: WordProgress) => (getNextReviewTime(reading, learner.getWordReviewPolicy(word)) - START) / DAY;

    expect(getWait(createWord({ reading, rightAnswerCount: 8 }))).toBe(LONGEST_WAIT_OF_UNLEARNED_WORD);
    expect(getWait(createWord({ reading, rightAnswerCount: 20 }))).toBeGreaterThan(50);
  });

  test('counts right answers of every kind', () => {
    const counts = new Map<string, number>();
    steps.forEach(({ question }) => question.wordText && counts.set(question.wordText, (counts.get(question.wordText) ?? 0) + 1));
    const words = learner.shownWordTexts.map(text => learner.getWordProgress(text)!);

    expect(words.some(({ rightAnswerCount, reading }) => rightAnswerCount > (reading?.reviewCount ?? 0) && reading !== null)).toBe(true);
    expect(words.every(({ text, rightAnswerCount }) => rightAnswerCount <= (counts.get(text) ?? 0))).toBe(true);
  });

  test('saved before answers were counted keeps its right readings, and one known from the start stays learned', () => {
    const reading = { stability: 9, difficulty: 5, lastReviewedAt: START, reviewCount: 7, lapseCount: 2, unaidedSuccessCount: 3, wasLastAnswerCorrect: true, lastExerciseId: 'type-word' };
    const { meaning, rightAnswerCount, ...savedEarlier } = createWord({ reading });
    const upgrade = (saved: object) => completeWordProgress(saved as WordProgress);

    expect(upgrade(savedEarlier)).toMatchObject({ meaning: null, rightAnswerCount: 5 });
    expect(isWordLearned(upgrade({ ...savedEarlier, reading: { ...reading, lapseCount: 0, lastExerciseId: '' } }))).toBe(true);
  });
});
