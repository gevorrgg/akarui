/** One alphabet per lesson even on a profile that already knows the opposite alphabet. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { toKatakana } from '../../engine/core/kana.ts';
import { createProfile, type TrainingProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { ExerciseSelection } from '../../engine/training/ExerciseSelection.ts';
import { Session } from '../../engine/training/Session.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5]);
});

/** TTS pronounces single hiragana in katakana so は and へ do not sound like particles.
 * Those phonetic strings are not text, answer choices or cards on the screen. */
function visibleText(response: unknown): string {
  const audio = ['mainSound', 'speakNow', 'speech'];

  return JSON.stringify(response, (key, value) => audio.includes(key) ? undefined : value);
}

describe.each(['hiragana', 'katakana'] as const)('%s family practice', script => {
  const otherScript = script === 'hiragana' ? 'katakana' : 'hiragana';
  const foreignKana = script === 'hiragana' ? /[ァ-ヺ]/u : /[ぁ-ゖ]/u;
  const inScript = (symbol: string) => script === 'hiragana' ? symbol : toKatakana(symbol);

  test('reserves the cross-script exercise for explicit comparison outside a family', () => {
    const options = {
      library, learner: createLearner({ script }), random: new RandomSource(7), hasAudio: true,
      profile: createProfile({ exactQuestionCounts: { 'kana-pairs': 2 } }),
    };
    const lesson = new ExerciseSelection({ ...options, onlySymbols: [...'かきくけこがぎぐげご'].map(inScript) }, script);
    const comparison = new ExerciseSelection(options, script);
    expect(lesson.exactCounts).toHaveLength(0);
    expect(comparison.exactCounts[0].exercise.id).toBe('kana-pairs');
  });

  test('keeps the cards, choices, mixed board, practice, feedback and explanations in one script', () => {
    const app = new HarnessApp(START);
    app.open();
    app.call('kana.mark-known', { script: otherScript });
    const lesson = app.call('deck', { id: `kana-${script}-kya` });
    const symbols = lesson.kanji.map(({ symbol }: { symbol: string }) => symbol);

    for (const row of [symbols.slice(0, 3), symbols.slice(3)]) {
      const steps: string[] = [];
      let step = app.call('session.start', { symbols, seed: 7 });
      while (step.kind !== 'summary') {
        expect(visibleText(step)).not.toMatch(foreignKana);
        if (step.kind === 'introduction') {
          steps.push(step.card.symbol);
        } else if (step.kind === 'question') {
          if (step.introductionCheck) {
            steps.push(step.introductionCheck);
          }
          if (step.introductionCheck === 'mix') {
            expect(step.question.pairs.map((pair: { left: string }) => pair.left)).toEqual(row);
          }
          const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question) });
          expect(visibleText(feedback)).not.toMatch(foreignKana);
        }
        step = app.call('session.continue');
      }
      expect(steps).toEqual([...row.flatMap((symbol: string) => [symbol, 'guided', 'independent', 'single']), 'mix']);
      expect(step.summary.newSymbols).toEqual(row);
      app.call('session.close');
    }

    for (const exerciseId of ['romaji-kana', 'spot-kana', 'listen-kana']) {
      const step = app.call('session.start', { symbols, seed: 17, exerciseId });
      expect(step.question.options).toHaveLength(4);
      expect(visibleText(step)).not.toMatch(foreignKana);
      app.call('session.close');
    }
  });

  function practise(row: string[], options: Partial<TrainingProfile> = {}, missFirstSound = false) {
    const learner = createLearner({ script });
    const session = new Session({
      library, learner, onlySymbols: row.map(inScript), profile: createProfile(options),
      random: new RandomSource(2), hasAudio: true, getNow: () => START,
    });
    const checks: string[] = [];
    let missed: string | undefined;
    for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
      if (step.kind !== 'question') {
        continue;
      }
      if (step.introductionCheck) {
        checks.push(step.introductionCheck);
      }
      if (missFirstSound && !missed && !step.introductionCheck && step.question.skill === 'recognition') {
        missed = step.question.symbol;
        session.recordAnswer(step, evaluateGivingUp(), 'again', 5000, true);
      } else {
        session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
      }
    }

    return { checks, results: session.results, missed, learner };
  }

  test('shortens only graded practice on marked rows, including half-voiced and combined sounds', () => {
    for (const [base, derived] of [
      [[...'かきくけこ'], [...'がぎぐげご']], [[...'はひふへほ'], [...'ぱぴぷぺぽ']],
      [['ひゃ', 'ひゅ', 'ひょ'], ['びゃ', 'びゅ', 'びょ']], [['ひゃ', 'ひゅ', 'ひょ'], ['ぴゃ', 'ぴゅ', 'ぴょ']],
    ]) {
      const plain = practise(base);
      const marked = practise(derived);
      expect(marked.checks).toEqual(plain.checks);
      expect(marked.results).toHaveLength(plain.results.length - derived.length);
      expect(marked.results.filter(result => result.exercise.id === 'type-romaji')).toHaveLength(derived.length);
    }
  });

  test('keeps retries, explicit choice counts and choice-only profiles', () => {
    const row = [...'がぎぐげご'];
    const { missed, results, learner } = practise(row, {}, true);
    expect(missed).toBeDefined();
    expect(results.some(result => result.isRetry && result.symbol === missed && result.skill === 'recognition')).toBe(true);
    expect(learner.getMemory(missed!, 'recognition')?.lapseCount).toBe(1);
    const choiceOnly = practise(row, { recallShare: 0 });
    expect(choiceOnly.results.some(result => result.exercise.id === 'kana-romaji')).toBe(true);
    const exact = practise(row, { exactQuestionCounts: { 'kana-romaji': 7 }, questionCount: 7 });
    expect(exact.results).toHaveLength(7);
    expect(exact.results.every(result => result.exercise.id === 'kana-romaji')).toBe(true);
  });
});
