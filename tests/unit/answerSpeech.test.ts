/** Spoken feedback should agree with the accepted spelling, not just the first dictionary entry. */
import { describe, expect, it } from 'vitest';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function askForFour() {
  const app = new HarnessApp(SCENARIO_START);
  app.open(true);
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });
  app.call('character.mark-known', { symbol: '四' });
  const first = app.call('session.start', { words: ['四'], seed: 2 });
  expect(first).toMatchObject({ kind: 'word-introduction', word: { text: '四' } });
  const step = app.call('session.continue');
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
