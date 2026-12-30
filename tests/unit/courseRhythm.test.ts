import { describe, expect, it } from 'vitest';
import { afterCourseAnswer, currentPractice, type CourseAttempt } from '../../engine/core/coursePractice.ts';
import { recallPace } from '../../engine/training/courseRhythm.ts';
import { DAY } from '../../engine/core/dates.ts';
import type { ExportFile } from '../../engine/core/learnerData.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

function device() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function finishTurn(app: HarnessApp, seed: number, options: Record<string, unknown> = {}) {
  let step = app.call('session.start', { seed, ...options });
  let graded = 0;
  for (let visible = 0; step.kind !== 'summary' && visible < 120; visible++) {
    if (step.kind === 'question') {
      if (!step.introductionCheck) graded++;
      app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 3000 });
    }
    app.now += 3000;
    step = app.call('session.continue');
  }
  expect(step.kind).toBe('summary');
  expect(graded).toBeGreaterThan(0);
  return step.summary;
}

describe('Independent evidence for continued learning', () => {
  it.each([
    [18, 5, 5], [17, 10, 5], [15, 10, 5], [14, 16, 3], [12, 16, 3], [11, 24, 1],
  ])('adapts spacing and batch size at %i independent successes out of 20', (correct, spacing, batch) => {
    expect(recallPace('1'.repeat(correct) + '0'.repeat(20 - correct))).toEqual({ spacing, batch });
    expect(recallPace('00')).toEqual({ spacing: 10, batch: 5 });
  });

  it('ignores introductions, choices, assisted writing and retries, but counts an unassisted miss', () => {
    const app = device();
    let step = app.call('session.start', { seed: 3 });
    let expectedRecall = '';
    let graded = 0;
    let hinted = false;
    let missed = false;
    let retried = false;
    for (let visible = 0; step.kind !== 'summary' && visible < 120; visible++) {
      if (step.kind === 'question') {
        const firstAttempt = !step.introductionCheck && !step.isRetry;
        const dictation = step.exercise.id === 'write-kana-sound';
        const typing = step.question.kind === 'typing';
        const hint: boolean = firstAttempt && dictation && !hinted;
        const miss: boolean = firstAttempt && typing && !missed;
        const answer = hint
          ? { kind: 'guided', strokeCount: 2, hintCount: 1, missCount: 0, outOfOrderCount: 0, reversedCount: 0 }
          : getPerfectAnswer(step.question);
        app.call('session.answer', { ...(miss ? { hasGivenUp: true } : { answer }), milliseconds: 3000 });
        if (!step.introductionCheck) graded++;
        if (firstAttempt && !hint && (dictation || typing)) expectedRecall += miss ? '0' : '1';
        hinted ||= hint;
        missed ||= miss;
        retried ||= Boolean(step.isRetry);
      }
      app.now += 3000;
      step = app.call('session.continue');
      expect(app.saved.general!.coursePractice?.recall ?? '').toBe(expectedRecall);
    }
    expect(step.kind).toBe('summary');
    expect({ hinted, missed, retried }).toEqual({ hinted: true, missed: true, retried: true });
    expect(expectedRecall).toContain('1');
    expect(app.saved.general!.coursePractice).toMatchObject({ script: 'hiragana', profileId: 'smart', practiceCount: 0 });
    expect(app.call('home').today.answerCount).toBe(graded);
    expect(graded).toBeGreaterThan(expectedRecall.length);
  });

  it('bounds independent evidence and resets only spacing for a new cohort, both for a new route or date', () => {
    const attempt: CourseAttempt = { profileId: 'smart', script: 'hiragana', independent: true, consolidating: true };
    let practice = afterCourseAnswer(undefined, attempt, START, 5, false);
    for (let index = 1; index <= 20; index++) {
      practice = afterCourseAnswer(practice, attempt, START + index, 5, index % 2 === 1);
    }
    expect(practice).toMatchObject({ recall: '10'.repeat(10), practiceCount: 21 });
    const nextRow = afterCourseAnswer(practice, { ...attempt, independent: false, consolidating: false }, START + 30, 10, true);
    expect(nextRow).toMatchObject({ recall: practice.recall, practiceCount: 0, introducedCount: 10 });
    expect(currentPractice(nextRow, 'smart', 'hiragana', START + DAY)).toBeUndefined();
    expect(currentPractice(nextRow, 'smart', 'katakana', START + 40)).toBeUndefined();
    expect(currentPractice(nextRow, 'writer', 'hiragana', START + 40)).toBeUndefined();
  });

  it('keeps the automatic signal separate from Quick Practice and manual lessons', () => {
    const app = device();
    finishTurn(app, 3);
    const signal = structuredClone(app.saved.general!.coursePractice);
    expect(signal?.recall).toContain('1');
    finishTurn(app, 4, { quickId: 'characters' });
    expect(app.saved.general!.coursePractice).toEqual(signal);
    finishTurn(app, 5, { symbols: [...'あいうえお'] });
    expect(app.saved.general!.coursePractice).toEqual(signal);
  });

  it('keeps practising known material after a pause, survives restart and sync, and accepts pre-rhythm backups', () => {
    const phone = device();
    finishTurn(phone, 3);
    const earlier = phone.call('backup.export').text;
    phone.call('settings.change', { group: 'study', key: 'newPerDay', value: 0 });
    const turn = finishTurn(phone, 4);
    expect(turn).toMatchObject({ newSymbols: [], newWords: [] });
    const latest = structuredClone(phone.saved.general!.coursePractice);
    expect(latest!.practiceCount).toBeGreaterThan(0);
    const home = phone.call('home');
    const reopened = new HarnessApp(phone.now);
    Object.assign(reopened.saved, phone.saved);
    const preview = reopened.open();
    expect(preview).toMatchObject({ newCount: 0, sessionText: home.sessionText });
    expect(preview.nextSymbol).toBe(home.nextSymbol);
    expect(reopened.saved.general!.coursePractice).toEqual(latest);
    const exported = reopened.call('backup.export').text;
    const oldFile: ExportFile = JSON.parse(exported);
    delete oldFile.general.coursePractice;
    const desktop = device();
    desktop.call('backup.import', { text: JSON.stringify(oldFile) });
    expect(desktop.saved.general!.coursePractice).toBeUndefined();
    expect(desktop.saved.reviews).toEqual(phone.saved.reviews);
    expect(desktop.saved.characters).toEqual(phone.saved.characters);
    desktop.call('sync.merge', { texts: [earlier, exported] });
    expect(desktop.saved.general!.coursePractice).toEqual(latest);
    desktop.call('sync.merge', { texts: [exported, earlier, JSON.stringify(oldFile)] });
    expect(desktop.saved.general!.coursePractice).toEqual(latest);
  });
});
