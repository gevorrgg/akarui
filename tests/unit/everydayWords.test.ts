/** Common words written in kana: when they come, how they are asked and what is accepted. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { DAY } from '../../engine/core/dates.ts';
import { romajiToHiragana } from '../../engine/core/kana.ts';
import type { Learner } from '../../engine/core/Learner.ts';
import { completeWordProgress, type WordProgress } from '../../engine/core/learnerData.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { findExercise } from '../../engine/exercises/index.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { QuestionStep, SessionStep } from '../../engine/training/Session.ts';
import { ShownMaterial } from './ShownMaterial.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

let library: ContentLibrary;
let learner: Learner;
let steps: QuestionStep[];
let originalKana: ReturnType<typeof kanaProgress>;

/** A kanji session no longer silently grants the spelling prerequisites of kana-only words. */
function learnerWhoKnowsKana(): Learner {
  const student = createLearner({ script: 'kanji' });
  for (const card of [...library.getKana('hiragana'), ...library.getKana('katakana')]) {
    student.markMissingSkillsAsKnown(card.symbol, library.getSkills(card), START - DAY);
  }

  return student;
}

function kanaProgress(student: Learner) {
  return [...library.getKana('hiragana'), ...library.getKana('katakana')].map(card => student.getProgress(card.symbol));
}

beforeAll(async () => {
  library = await loadLibrary([5]);
  learner = learnerWhoKnowsKana();
  originalKana = structuredClone(kanaProgress(learner));
  steps = simulateLearner({ library, learner, dayCount: 25, sessionsPerDay: 2, getSuccessChance: () => 0.9 });
});

function listEverydaySteps(asked: QuestionStep[]): QuestionStep[] {
  return asked.filter(({ exercise }) => exercise.isAboutEverydayWords);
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
    const kanji = learner.introducedSymbols.filter(symbol => library.get(symbol).script === 'kanji');
    expect(shownCount).toBeLessThanOrEqual(kanji.length * 0.5 + 5);
    expect(new Set(listEverydaySteps(steps).map(({ exercise }) => exercise.id))).toEqual(new Set(['everyday-word-meaning', 'everyday-word-recall']));
  });

  test('are chosen first and recalled later, and leave the memory of the kana alone', () => {
    const [first, second] = listEverydaySteps(steps).filter(({ question }) => question.wordText === listEverydaySteps(steps)[0].question.wordText);

    expect(first.exercise.id).toBe('everyday-word-meaning');
    expect(second.question.wordText).toBe(first.question.wordText);
    expect(kanaProgress(learner)).toEqual(originalKana);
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
    expect(labels.every(options => options.length === 4 && new Set(options).size === 4)).toBe(true);
    expect(sentences.length).toBeGreaterThan(0);
    expect(sentences.every(segments => segments.some(({ isTarget, text }) => isTarget && text === '＿＿'))).toBe(true);
  });

  test('can be practised on their own, each shown before it is asked', () => {
    const beginner = learnerWhoKnowsKana();
    const shown = new ShownMaterial(library);
    // Seed the observer with exactly the same previously learned kana as the learner.
    for (const symbol of beginner.introducedSymbols) {
      shown.check({ kind: 'introduction', character: library.get(symbol) });
    }
    const onStep = (step: SessionStep) => shown.check(step);
    const profile = { exactQuestionCounts: { 'everyday-word-recall': 20 }, recallShare: 100 };
    const asked = simulateLearner({ library, learner: beginner, dayCount: 3, profile, includesExtraExercises: true, getSuccessChance: () => 0.8, onStep });

    expect(asked.length).toBeGreaterThan(10);
    expect(listEverydaySteps(asked)).toHaveLength(asked.length);
    expect(shown.violations).toEqual([]);
  });

  test('require the actual kana spelling even when the learner jumps directly to kanji', () => {
    const withoutKana = createLearner({ script: 'kanji' });
    const profile = { exactQuestionCounts: { 'everyday-word-recall': 20 }, recallShare: 100 };
    const asked = simulateLearner({ library, learner: withoutKana, profile, dayCount: 1, includesExtraExercises: true, getSuccessChance: () => 1 });

    expect(asked).toEqual([]);
    expect(withoutKana.shownWordTexts).toEqual([]);
  });

  test('stay out of standalone kana exercise blocks', () => {
    const kanaLearner = createLearner({ script: 'hiragana' });
    const kanaSteps = simulateLearner({ library, learner: kanaLearner, dayCount: 10, getSuccessChance: () => 0.9 });

    expect(listEverydaySteps(kanaSteps)).toEqual([]);
  });
});

describe('a word saved before meanings were remembered', () => {
  test('keeps what it had', () => {
    const saved = { text: '学校', shownAt: START, reading: null, unaidedDayCount: 1, lastUnaidedDay: '2026-01-05' };

    expect(completeWordProgress(saved as unknown as WordProgress)).toEqual({ ...saved, meaning: null });
  });
});
