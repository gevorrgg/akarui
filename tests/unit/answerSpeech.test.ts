/** Spoken feedback should agree with the accepted spelling, not just the first dictionary entry. */
import { describe, expect, it } from 'vitest';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function askForFour() {
  const app = new HarnessApp(SCENARIO_START);
  app.open(true);
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
  app.call('character.mark-known', { symbol: '四' });
  const first = app.call('session.start', { words: ['四'], seed: 2 });
  expect(first).toMatchObject({ kind: 'word-introduction', word: { text: '四' } });
  const check = app.call('session.continue');
  expect(check.introductionCheck).toBe('single');
  expect(app.call('session.answer', { answer: 'yon' })).toMatchObject({
    isPassed: true, speakNow: null, correctAnswer: { reading: 'よん' },
  });
  let step = app.call('session.continue');
  expect(app.saved.reviews).toHaveLength(0);
  while (step.kind === 'question' && step.question.wordSkill !== 'reading') {
    app.call('session.answer', { answer: getPerfectAnswer(step.question) });
    step = app.call('session.continue');
  }
  expect(step.introductionCheck).toBeUndefined();
  expect(step.question).toMatchObject({ kind: 'typing', solution: 'し', alsoAccepted: expect.arrayContaining(['よん']) });
  return app;
}

describe('pronouncing the accepted reading', () => {
  it.each(['yon', 'よん', 'ヨン'])('shows and says よん when 四 was answered as %s', answer => {
    const feedback = askForFour().call('session.answer', { answer });
    expect(feedback).toMatchObject({
      isPassed: true, speakNow: 'よん', correctAnswer: { text: '四', reading: 'よん', speech: 'よん' },
    });
  });

  it('gives the dictionary answer on a miss, not the incorrect input', () => {
    const feedback = askForFour().call('session.answer', { answer: 'san' });
    expect(feedback).toMatchObject({ isPassed: false, speakNow: 'し', correctAnswer: { reading: 'し' } });
  });
});

it('shares 日本 across both JMdict readings, but dictation accepts only what was played', () => {
  const app = new HarnessApp(SCENARIO_START);
  app.open(true);
  const entry = app.call('browse', { script: 'words', search: 'nippon' });
  expect(entry.entries.some((row: { text: string }) => row.text === '日本')).toBe(true);
  const id = 'word:日本';
  expect(app.call('marks.get', { kind: 'word', text: '日本', reading: 'にっぽん' }).mark.id).toBe(id);
  app.call('marks.set', { id, field: 'saved', value: true });
  const scope = { script: 'words', savedOnly: true, questionCount: 1 };
  app.call('session.start', { exam: { ...scope, mode: 'reading' } });
  expect(app.call('session.answer', { answer: 'にっぽん' })).toMatchObject({
    isPassed: true, correctAnswer: { reading: 'にっぽん', speech: 'にっぽん' },
  });
  app.call('session.continue');
  const listening = app.call('session.start', { exam: { ...scope, mode: 'listening' } });
  expect(listening.question.prompt.speech).toBe('にほん');
  expect(app.call('session.answer', { answer: 'にっぽん' }).isPassed).toBe(false);
});
