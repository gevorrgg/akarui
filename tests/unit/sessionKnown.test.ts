/** Exercise-level "I know this already" uses the same protocol as the native buttons. */
import { describe, expect, it } from 'vitest';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { Question } from '../../engine/questions/types.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';

function openApp(known = '') {
  const app = new HarnessApp(new Date(2026, 0, 5, 9).getTime());
  app.open(true);
  for (const symbol of known) app.call('character.mark-known', { symbol });
  return app;
}

function answerCorrectly(app: HarnessApp, step: { question: Question }) {
  app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
  return app.call('session.continue');
}

const complete = { kind: 'summary', summary: { isEmpty: false, title: 'Session complete', accuracyText: '', categories: [] } };

describe('I know this already', () => {
  it('finishes the first automatic session after marking the first guided check and the other four vowels', () => {
    const app = openApp();
    app.call('session.start', { seed: 1 });
    expect(app.call('session.continue')).toMatchObject({ introductionCheck: 'guided', canMarkKnown: true, question: { symbol: 'あ' } });
    for (const symbol of 'いうえお') {
      expect(app.call('session.mark-known')).toMatchObject({ kind: 'introduction', card: { symbol } });
    }
    expect(app.call('session.mark-known')).toMatchObject(complete);
    expect(app.saved.reviews).toEqual([]);
    expect(app.saved.characters.size).toBe(5);
  });

  it.each(['日月', 'あい'])('finishes %s without invented questions, reviews or an empty-state error', symbols => {
    const app = openApp();
    let step = app.call('session.start', { symbols: [...symbols], seed: 3 });
    for (const symbol of symbols) {
      expect(step).toMatchObject({ kind: 'introduction', card: { symbol } });
      step = app.call('session.mark-known');
    }
    expect(step).toMatchObject(complete);
    expect(app.saved.reviews).toEqual([]);
    expect(app.call('home').today.answerCount).toBe(0);
    app.open(true);
    for (const symbol of symbols) expect(app.saved.characters.get(symbol)?.markedKnown).toBe(true);
  });

  it('drops the rest of a guided check and excludes that kanji from the mix and graded practice', () => {
    const app = openApp();
    app.call('session.start', { symbols: [...'日月火'], seed: 1 });
    const check = app.call('session.continue');
    expect(check).toMatchObject({ introductionCheck: 'guided', question: { symbol: '日' }, canMarkKnown: true });
    let step = app.call('session.mark-known');
    expect(step).toMatchObject({ kind: 'introduction', card: { symbol: '月' }, progress: { answeredCount: 2 } });
    let sawMix = false;
    while (step.kind !== 'summary') {
      if (step.kind === 'question') {
        expect(step.question.symbol).not.toBe('日');
        if (step.introductionCheck === 'mix') {
          sawMix = true;
          expect(step.canMarkKnown).toBeUndefined();
          expect(app.send('session.mark-known').ok).toBe(false);
          expect(step.question.pairs.map((pair: { symbol: string }) => pair.symbol).sort()).toEqual(['月', '火'].sort());
        }
        step = answerCorrectly(app, step);
      } else step = app.call('session.continue');
    }
    expect(sawMix).toBe(true);
    expect(app.saved.characters.get('日')?.memories.writing?.lastExerciseId).toBe('');
  });

  it('retires previously studied targets in a named exercise without overwriting earlier reviews', () => {
    const app = openApp('日月火');
    const options = { symbols: [...'日月火'], exerciseId: 'kanji-meaning', seed: 3 };
    const first = app.call('session.start', options);
    expect(first).toMatchObject({ kind: 'question', canMarkKnown: true });
    app.call('session.answer', { hasGivenUp: true });
    expect(app.send('session.mark-known').ok).toBe(false);
    let step = app.call('session.continue');
    const before = structuredClone(app.saved.characters.get(first.question.symbol)?.memories);
    const marked = new Set<string>();
    while (step.kind !== 'summary') {
      expect(step.canMarkKnown).toBe(true);
      expect(marked.has(step.question.symbol)).toBe(false);
      expect(step.progress.answeredCount).toBe(marked.size + 1);
      marked.add(step.question.symbol);
      step = app.call('session.mark-known');
    }
    expect(marked.size).toBe(3);
    expect(app.saved.characters.get(first.question.symbol)?.memories).toEqual(before);
    expect(app.call('home').today.answerCount).toBe(1);
    expect(app.call('session.start', options).kind).toBe('question');
  });

  it('marks a word during its check, not its characters, and finishes a word-only round normally', () => {
    const app = openApp('いえ');
    const before = structuredClone(app.saved.characters);
    app.call('session.start', { words: ['いいえ'], seed: 9 });
    expect(app.call('session.continue')).toMatchObject({ introductionCheck: 'single', canMarkKnown: true });
    expect(app.call('session.mark-known')).toMatchObject(complete);
    expect(app.saved.characters).toEqual(before);
    expect(app.saved.words.get('いいえ')?.reading).not.toBeNull();
    expect(app.call('session.start', { words: ['いいえ'], seed: 9 })).toMatchObject({ kind: 'question', canMarkKnown: true });
    expect(app.call('session.mark-known')).toMatchObject(complete);
    expect(app.saved.reviews).toEqual([]);
  });

  it('retires every reference to a word in a Quick Practice collection', () => {
    const app = openApp('いえ');
    const first = app.call('session.start', { quickId: 'words', words: ['いいえ', 'いいえ'], seed: 3 });
    expect(first.kind).toBe('word-introduction');
    expect(app.call('session.mark-known')).toMatchObject(complete);
    expect(app.saved.reviews).toEqual([]);
  });

  it('removes a word from retries and matching boards but retains the original miss', () => {
    const app = openApp('いえ');
    let step = app.call('session.start', { words: ['いいえ', 'いい', 'ええ'], seed: 11 });
    while (step.kind === 'word-introduction' || step.introductionCheck) {
      step = step.kind === 'word-introduction' ? app.call('session.continue') : answerCorrectly(app, step);
    }
    const text = step.question.wordText;
    app.call('session.answer', { hasGivenUp: true });
    step = app.call('session.continue');
    while (step.kind !== 'summary' && (!step.canMarkKnown || step.question.wordText !== text)) step = answerCorrectly(app, step);
    expect(step.kind).toBe('question');
    const before = structuredClone(app.saved.words.get(text));
    step = app.call('session.mark-known');
    while (step.kind !== 'summary') {
      expect(step.question.wordText).not.toBe(text);
      expect(step.question.pairs?.some((pair: { id: string }) => pair.id === text)).not.toBe(true);
      step = answerCorrectly(app, step);
    }
    expect(app.saved.words.get(text)).toMatchObject({ meaning: before!.meaning });
    expect(step.summary.missedWords).toContain(text);
  });

  it('retains the actual empty state and rejects an exam shortcut', () => {
    const app = openApp();
    expect(app.call('session.start', { quickId: 'words' })).toMatchObject({ kind: 'summary', summary: { isEmpty: true } });
    const exam = { script: 'hiragana', level: 5, filter: 'all', search: '', mode: 'recognition', questionCount: 1 };
    const step = app.call('session.start', { exam, seed: 1 });
    expect(step.isExam).toBe(true);
    expect(step.canMarkKnown).toBeUndefined();
    expect(app.send('session.mark-known').ok).toBe(false);
    expect(app.saved.characters.size).toBe(0);
  });
});
