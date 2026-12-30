import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { createAutomaticSession, nextWordLesson, vocabularyTurn } from '../../engine/training/automaticCourse.ts';
import { ExerciseSelection } from '../../engine/training/ExerciseSelection.ts';
import { SessionScope } from '../../engine/training/SessionScope.ts';
import type { TrainingOptions } from '../../engine/training/trainingOptions.ts';
import { WordPractice } from '../../engine/training/WordPractice.ts';
import { listSpellingSymbols } from '../../engine/training/wordSymbols.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;
beforeAll(async () => { library = await loadLibrary([5, 4, 3, 2, 1, 0]); });

function course(script: 'hiragana' | 'katakana' | 'kanji', signs: string[]): TrainingOptions {
  const learner = createLearner({ script, levels: [5, 4, 3], newPerDay: 10 });
  for (const sign of signs) learner.markAsKnown(sign, library.getSkills(library.get(sign)), START);
  return { library, learner, profile: learner.activeProfile, random: new RandomSource(17),
    getNow: () => START + 1000, hasAudio: true };
}

describe('Smart vocabulary turns', () => {
  test('reviews a previous alphabet without changing the pace of the current one', () => {
    const options = course('katakana', [...'あいうえお']);
    const { learner } = options;
    learner.showWord('いいえ', START);
    const review = new WordPractice(options, 1, ['いいえ'], 'course');
    const step = review.getNextStep();
    if (step.kind !== 'question' || step.introductionCheck) throw Error('Expected a scheduled word review.');
    expect(review.script).toBe('hiragana');
    review.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 3000);
    expect(learner.getDay(START).answerCount).toBe(1);
    expect(learner.coursePractice).toBeUndefined();
  });

  test('reserves voluntary character checks for skills that can advance the next cohort', () => {
    const options = course('kanji', []);
    options.learner.introduce('日', START);
    const practice = { ...options, practiceTargets: new Set(['日']) };
    const scope = new SessionScope(practice);
    const selection = new ExerciseSelection(practice, scope.script);
    expect(scope.includesEverydayWords).toBe(false);
    expect(selection.allCandidates.length).toBeGreaterThan(0);
    expect(selection.allCandidates.some(exercise => exercise.needsWords || exercise.isAboutEverydayWords || exercise.id === 'trace')).toBe(false);
    expect(new ExerciseSelection(options, 'kanji').canPlan('trace')).toBe(true);
  });

  test('takes a useful early word, not a made-up kana spelling of a kanji', () => {
    expect(nextWordLesson(course('hiragana', []))).toBeUndefined();
    const options = course('hiragana', [...'あいうえお']);
    const next = vocabularyTurn(options, 20)!;
    expect(next.texts[0]).toBe('いいえ');
    for (const text of next.texts) {
      expect(['あい', 'いえ', 'うえ', 'あお']).not.toContain(text);
      expect([...text].every(symbol => 'あいうえお'.includes(symbol))).toBe(true);
    }
    expect(options.learner.wordCourse).toHaveLength(0);
  });

  test('a contraction is one prerequisite; small tsu, vowel length and okurigana are not silently dropped', () => {
    expect(listSpellingSymbols(library, 'キャット')).toEqual(['キャ', 'ツ', 'ト']);
    expect(listSpellingSymbols(library, 'コーヒー')).toEqual(['コ', 'オ', 'ヒ', 'イ']);
    expect(listSpellingSymbols(library, 'ジュース')).toEqual(['ジュ', 'ウ', 'ス']);
    expect(listSpellingSymbols(library, 'ニュース')).toEqual(['ニュ', 'ウ', 'ス']);
    expect(listSpellingSymbols(library, 'にゃー')).toEqual(['にゃ', 'あ']);
    expect(listSpellingSymbols(library, 'ティー')).toEqual(['テ', 'イ']);
    expect(listSpellingSymbols(library, '美しい')).toEqual(['美', 'し', 'い']);
    expect(nextWordLesson(course('katakana', [...'コヒ']))?.texts ?? []).not.toContain('コーヒー');
    const lesson = nextWordLesson(course('katakana', [...'カメラ']))!;
    expect(lesson.texts).toContain('カメラ');
    expect(lesson.texts.every(text => /^[ァ-ヺー]+$/u.test(text))).toBe(true);
    expect(nextWordLesson(course('kanji', ['美']))?.texts ?? []).not.toContain('美しい');
    expect(nextWordLesson(course('kanji', [...'美しい']))!.texts).toContain('美しい');
  });

  test('50 manual kanji unlock a short lesson, not 50 exposures or a new phase', () => {
    const known = [...new Set([...'日本人大学', ...library.getSymbolsOfLevel(5)])].slice(0, 50);
    const options = course('kanji', known);
    const learner = options.learner;
    const next = vocabularyTurn(options, 20)!;
    expect(next.texts).toContain('日本');
    expect(next.texts.length).toBeLessThanOrEqual(5);
    expect(next.texts.filter(text => text.length > 1).length).toBeGreaterThanOrEqual(3);
    for (const text of next.texts) expect(listSpellingSymbols(library, text).every(sign => known.includes(sign))).toBe(true);
    expect(learner.shownWordTexts).toEqual([]);
    const session = createAutomaticSession(options, 20);
    expect(learner.wordCourse).toHaveLength(1);
    expect(learner.settings.study.script).toBe('kanji');
    let cards = 0, checks = 0, boards = 0;
    for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
      if (step.kind === 'word-introduction') {
        expect(step.word.text).toBe(next.texts[cards++]);
        continue;
      }
      if (step.kind !== 'question') throw Error('A word session introduced a character.');
      if (!step.introductionCheck) break;
      if (step.introductionCheck === 'single') checks++;
      if (step.introductionCheck === 'mix') boards++;
      session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 1000);
      expect(session.results).toHaveLength(0);
      expect(learner.getDay(START).answerCount).toBe(0);
    }
    expect({ cards, checks, boards }).toEqual({ cards: next.newCount, checks: next.newCount, boards: 1 });
    expect(learner.shownWordTexts.every(text => !learner.getWordProgress(text)?.reading)).toBe(true);
  });
});
