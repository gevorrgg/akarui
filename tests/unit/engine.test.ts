/**
 * The engine as the native apps use it: the built bundle, run in an empty sandbox, with progress
 * saved only through the changes it reports.
 */
import { readFileSync } from 'node:fs';
import { beforeAll, describe, expect, it, vi } from 'vitest';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp, loadEngineBundle } from '../../tools/engineHarness.ts';
import { recordStandardScenario, VECTORS_PATH } from '../../tools/buildEngineVectors.ts';
import { DAY, SCENARIO_START, studyOneSession, type ScenarioOptions } from '../../tools/studyScenario.ts';
import { mergeChanges } from '../../engine/interface/RecordingStorage.ts';
import type { StorageChange } from '../../engine/interface/protocol.ts';
import { findJsonDifference } from './jsonComparison.ts';

const STUDY: ScenarioOptions = { seed: 3, stepLimit: 50, givesUpEvery: 3, marksKnownEvery: 0, millisecondsPerAnswer: 5000 };

function createOpenedApp(startTime = SCENARIO_START): HarnessApp {
  const app = new HarnessApp(startTime);
  app.open(true);
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });

  return app;
}

/** A second app on the same saved data, as after closing and opening the app again. */
function reopen(app: HarnessApp): HarnessApp {
  const reopened = new HarnessApp(app.now);
  reopened.saved.characters = new Map(app.saved.characters);
  reopened.saved.words = new Map(app.saved.words);
  reopened.saved.general = app.saved.general;
  reopened.saved.reviews = [...app.saved.reviews];
  reopened.open(true);

  return reopened;
}

/** Goes past the cards of new characters and words to the next question. */
function skipCards(app: HarnessApp, firstStep: any): any {
  let step = firstStep;

  while (step.kind === 'introduction' || step.kind === 'word-introduction' || step.introductionCheck) {
    if (step.introductionCheck) {
      app.call('session.answer', { answer: getPerfectAnswer(step.question) });
    }

    step = app.call('session.continue');
  }

  expect(step.kind).toBe('question');

  return step;
}

describe('typed text', () => {
  it('turns romaji into kana while typing and leaves a trailing n alone', () => {
    const app = new HarnessApp(SCENARIO_START);

    expect(app.call('text.to-kana', { text: 'kan', isFinished: false })).toEqual({ kana: 'かn', reading: 'かん' });
    expect(app.call('text.to-kana', { text: 'kan', isFinished: true })).toEqual({ kana: 'かん', reading: 'かん' });
  });

  it('compares readings in one normal form', () => {
    const app = new HarnessApp(SCENARIO_START);

    expect(app.call('text.to-kana', { text: 'カ・ン' })).toMatchObject({ reading: 'かん' });
  });
});

describe('the engine bundle', () => {
  it('runs with nothing but standard JavaScript', () => {
    const { AkaruiEngine } = loadEngineBundle();
    expect(AkaruiEngine.protocolVersion).toBe(2);
  });

  it('saves the defaults on the very first start', () => {
    const app = new HarnessApp(SCENARIO_START);
    const home = app.open(true);

    expect(home.hasStarted).toBe(false);
    expect(home.script).toBe('hiragana');
    expect(app.saved.general?.version).toBe(4);
  });

  it('answers every failure with a code instead of throwing', () => {
    const app = new HarnessApp(SCENARIO_START);

    expect(app.send('home')).toMatchObject({ ok: false, error: { code: 'not-open' } });
    app.open(true);
    expect(app.send('no.such.command')).toMatchObject({ ok: false, error: { code: 'unknown-command' } });
    expect(app.send('session.continue')).toMatchObject({ ok: false, error: { code: 'no-session' } });

    const badChange = app.send('settings.change', { group: 'study', key: 'newPerDay', value: 5000 });
    expect(badChange).toMatchObject({ ok: false, error: { code: 'invalid-request' } });
    expect(badChange.changes).toEqual([]);
  });

  it('switches the script from the Learn page, and only to a real script', () => {
    const app = new HarnessApp(SCENARIO_START);
    app.open(true);

    app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
    expect(app.call('home')).toMatchObject({ script: 'hiragana' });
    expect(app.send('settings.change', { group: 'study', key: 'script', value: 'cyrillic' }))
      .toMatchObject({ ok: false, error: { code: 'invalid-request' } });
  });
});

describe('studying through the engine', () => {
  let app: HarnessApp;

  beforeAll(() => {
    app = createOpenedApp();
    studyOneSession(app, STUDY);
  });

  it('saves progress only through the reported changes', () => {
    expect(app.saved.characters.size).toBeGreaterThan(0);
    expect(app.saved.reviews.length).toBeGreaterThan(0);

    const today = app.saved.general!.days['2026-01-05'];
    expect(today.answerCount).toBeGreaterThan(5);
  });

  it('keeps the same progress after the app is opened again', () => {
    const reopened = reopen(app);
    const home = reopened.call('home');
    const statistics = reopened.call('statistics');

    expect(home.hasStarted).toBe(true);
    expect(statistics.totals.startedCount).toBe(app.saved.characters.size);
    expect(statistics.totals.reviewCount).toBe(home.today.answerCount);
  });

  it('answers with one right answer, one line of explanation and no ratings', () => {
    const later = reopen(app);
    later.now += DAY;
    const step = skipCards(later, later.call('session.start', { seed: 11 }));
    const feedback = later.call('session.answer', { answer: null, hasGivenUp: true, milliseconds: 4000 });

    expect(step.reason).toBeUndefined();
    expect(feedback.ratings).toBeUndefined();
    expect(feedback).toMatchObject({ isPassed: false, canBeOverruled: false });
    expect(feedback.correctAnswer.text.length).toBeGreaterThan(0);
    expect(feedback.speakNow).toBe(feedback.correctAnswer.speech);
    expect(feedback.explanation).not.toContain('\n');
  });

  it('stays silent after an answer when automatic sound is off', () => {
    const later = reopen(app);
    later.call('settings.change', { group: 'sound', key: 'playsAutomatically', value: false });
    skipCards(later, later.call('session.start', { seed: 11 }));

    expect(later.call('session.answer', { answer: null, hasGivenUp: true }).speakNow).toBeNull();
  });

  it('counts an answered question when the session is closed early', () => {
    const later = reopen(app);
    const countAnswers = () => later.call('home').today.answerCount;
    const answerCountBefore = countAnswers();
    skipCards(later, later.call('session.start', { seed: 12 }));

    later.call('session.answer', { answer: null, hasGivenUp: true, milliseconds: 3000 });
    const closed = later.call('session.close');

    expect(closed.kind).toBe('summary');
    expect(countAnswers()).toBe(answerCountBefore + 1);
  });

  it('is deterministic for the same seed, time and answers', () => {
    const first = createOpenedApp();
    const second = createOpenedApp();
    studyOneSession(first, STUDY);
    studyOneSession(second, STUDY);

    expect(JSON.stringify(second.exchanges)).toBe(JSON.stringify(first.exchanges));
  });
});

describe('progress', () => {
  it('counts answers across days, including questions that log no skills or several skills', () => {
    const app = createOpenedApp();
    app.call('kana.mark-known', { script: 'hiragana' });
    skipCards(app, app.call('session.start', { exerciseId: 'everyday-word-recall', seed: 4 }));
    app.call('session.answer', { hasGivenUp: true });
    app.call('session.close');
    expect(app.saved.reviews).toHaveLength(0);
    expect(app.call('statistics').totals).toMatchObject({ reviewCount: 1, accuracy: 0 });

    app.now += DAY;
    skipCards(app, app.call('session.start', { exerciseId: 'card-recall', symbols: ['日'], seed: 4 }));
    app.call('session.answer', { answer: { meaning: true, on: true, kun: true } });
    app.call('session.close');
    expect(app.saved.reviews).toHaveLength(3);
    expect(reopen(app).call('statistics').totals).toMatchObject({ reviewCount: 2, accuracy: 0.5 });
  });

  it('shows the first review at midnight as tomorrow, even before a short or long day', () => {
    vi.stubEnv('TZ', 'America/New_York');

    try {
      for (const evening of [new Date(2026, 2, 7, 23, 45), new Date(2026, 9, 31, 23, 45)]) {
        const app = createOpenedApp(evening.getTime());
        skipCards(app, app.call('session.start', { exerciseId: 'type-meaning', symbols: ['日'], seed: 4 }));
        app.call('session.answer', { answer: 'day' });
        app.call('session.close');

        const midnight = new Date(evening).setHours(24, 0, 0, 0);
        const detail = app.call('character', { symbol: '日' });
        expect(detail.skills).toContainEqual(expect.objectContaining({ skill: 'meaning', nextReview: 'tomorrow', nextReviewAt: midnight }));
        expect(app.call('statistics').forecast.slice(0, 3)).toEqual([
          { label: 'Today', count: 0 }, { label: 'Sunday', count: 1 }, { label: 'Monday', count: 0 },
        ]);
      }
    } finally {
      vi.unstubAllEnvs();
    }
  });
});

describe('settings', () => {
  it('change what the card shows', () => {
    const app = createOpenedApp();
    const before = app.call('character', { symbol: '日' });
    app.call('settings.change', { group: 'card', key: 'readingOrder', value: 'kun-first' });
    const after = app.call('character', { symbol: '日' });

    expect(before.card.readings.map((reading: { kind: string }) => reading.kind)).toEqual(['on', 'kun']);
    expect(after.card.readings.map((reading: { kind: string }) => reading.kind)).toEqual(['kun', 'on']);
  });

  it('show exactly one on and one kun reading on the card', () => {
    const app = createOpenedApp();
    const detail = app.call('character', { symbol: '生' });

    expect(detail.onReadingChoices.length).toBeGreaterThan(1);
    expect(detail.kunReadingChoices.length).toBeGreaterThan(1);
    expect(detail.card.readings).toHaveLength(2);
  });

  it('let the learner choose which reading the card shows', () => {
    const app = createOpenedApp();
    const detail = app.call('character', { symbol: '生' });
    const otherKun = detail.kunReadingChoices.find((choice: { isChosen: boolean }) => !choice.isChosen);
    const reading = `${otherKun.reading.stem}${otherKun.reading.okurigana ? `.${otherKun.reading.okurigana}` : ''}`;

    const changed = app.call('character.prefer-reading', { symbol: '生', kind: 'kun', reading });
    const shownKun = changed.card.readings.find((shown: { kind: string }) => shown.kind === 'kun');

    expect(shownKun.spoken).toBe(otherKun.reading.spoken);
  });

  it('describe only choices that the engine accepts', () => {
    const app = createOpenedApp();
    const { sections, values } = app.call('settings');

    for (const section of sections) {
      for (const setting of section.settings) {
        const currentValue = values[setting.group][setting.key];
        const response = app.send('settings.change', { group: setting.group, key: setting.key, value: currentValue });
        expect(response.ok, `${setting.group}.${setting.key}`).toBe(true);
      }
    }
  });
});

describe('settings and exercises apart', () => {
  it('put every section either with the app or with learning', () => {
    const app = createOpenedApp();
    const { sections } = app.call('settings');
    const scopeOf = Object.fromEntries(sections.map((section: { id: string; scope: string }) => [section.id, section.scope]));

    expect(scopeOf).toEqual({ study: 'learning', appearance: 'application', sound: 'application', card: 'learning', drawing: 'learning', reviews: 'learning' });
  });
});

describe('session types', () => {
  it('keep a change after the app is opened again', () => {
    const app = createOpenedApp();
    const { profile } = app.call('profile.get', { id: 'smart' });
    const [exercise] = app.call('exercises');
    app.call('profile.save', { profile: { ...profile, questionCount: 35, difficulty: 'hard', disabledExerciseIds: [exercise.id] } });

    const reopened = reopen(app);
    const saved = reopened.call('profile.get', { id: 'smart' }).profile;

    expect(saved).toMatchObject({ questionCount: 35, difficulty: 'hard', disabledExerciseIds: [exercise.id] });
  });

  it('copy one into a new one in use, which can be deleted again', () => {
    const app = createOpenedApp();
    const copied = app.call('profile.copy', { id: 'writer' });

    expect(copied.profile.name).toBe('Handwriting copy');
    expect(copied.activeProfileId).toBe(copied.profile.id);
    expect(copied.profile.categoryShares.writing).toBe(75);

    const afterDelete = app.call('profile.delete', { id: copied.profile.id });

    expect(afterDelete.profiles.some((profile: { id: string }) => profile.id === copied.profile.id)).toBe(false);
    expect(afterDelete.activeProfileId).toBe('smart');
  });

  it('give two copies made at the same moment different ids', () => {
    const app = createOpenedApp();
    const first = app.call('profile.copy', { id: 'smart' }).profile;
    const second = app.call('profile.copy', { id: 'smart' }).profile;

    expect(second.id).not.toBe(first.id);
  });

  it('refuse values no session could follow, and change nothing', () => {
    const app = createOpenedApp();
    const { profile } = app.call('profile.get', { id: 'smart' });
    const [exercise] = app.call('exercises');
    const noShares = Object.fromEntries(Object.keys(profile.categoryShares).map(category => [category, 0]));
    const broken = [
      { questionCount: 0 },
      { categoryShares: noShares },
      { categoryShares: { ...profile.categoryShares, writing: 101 } },
      { difficulty: 'impossible' },
      { recallShare: 120 },
      { enabledSkills: [] },
      { disabledExerciseIds: ['no-such-exercise'] },
      { exerciseFrequencies: { [exercise.id]: 'always' } },
      { exactQuestionCounts: { [exercise.id]: 2.5 } },
      { maximumStrokes: 30 },
      { name: '  ' },
    ];

    for (const change of broken) {
      const response = app.send('profile.save', { profile: { ...profile, ...change } });
      expect(response.ok, JSON.stringify(change)).toBe(false);
    }

    expect(app.send('profile.save', { profile: { ...profile, id: 'no-such-profile' } }).ok).toBe(false);
    expect(app.call('profile.get', { id: 'smart' }).profile).toEqual(profile);
  });

  it('keep only kanji in a list of chosen characters', () => {
    const app = createOpenedApp();
    const { profile } = app.call('profile.get', { id: 'smart' });
    const saved = app.call('profile.save', { profile: { ...profile, source: 'custom', customSymbols: '日 本, abc 水' } }).profile;

    expect(saved.customSymbols).toBe('日本水');
  });

  it('shape the next session: switched-off exercises are never asked', () => {
    const app = createOpenedApp();
    const exercises: { id: string; category: string; isAvailable: boolean }[] = app.call('exercises');
    const recognition = exercises.filter(exercise => exercise.category === 'recognition' && exercise.isAvailable).map(exercise => exercise.id);
    const { profile } = app.call('profile.get', { id: 'smart' });
    const onlyRecognition = Object.fromEntries(Object.keys(profile.categoryShares).map(category => [category, category === 'recognition' ? 100 : 0]));
    const [kept, ...switchedOff] = recognition;
    app.call('profile.save', { profile: { ...profile, categoryShares: onlyRecognition, disabledExerciseIds: switchedOff, adaptsToWeakSkills: false } });

    const asked = new Set<string>();
    let step = app.call('session.start', { seed: 4 });

    for (let count = 0; count < 40 && step.kind !== 'summary'; count += 1) {
      if (step.kind !== 'question') {
        step = app.call('session.continue');
        continue;
      }

      if (!step.introductionCheck) {
        asked.add(step.exercise.id);
      }

      app.call('session.answer', { answer: null, hasGivenUp: true, milliseconds: 3000 });
      step = app.call('session.continue');
    }

    expect(switchedOff.length).toBeGreaterThan(0);
    expect([...asked].filter(id => switchedOff.includes(id))).toEqual([]);
    expect(asked.has(kept)).toBe(true);
  });
});

describe('drawing', () => {
  it('accepts the model strokes in order and reports a perfect drawing', () => {
    const app = createOpenedApp();
    const drawing = app.call('drawing.start', { symbol: '木' });
    let lastVerdict: any = null;

    for (const strokeIndex of drawing.strokesToDraw) {
      lastVerdict = app.call('drawing.stroke', { points: drawing.strokes.points[strokeIndex] });
      expect(lastVerdict.isAccepted).toBe(true);
    }

    expect(lastVerdict.isFinished).toBe(true);
    expect(lastVerdict.finishedDrawing).toMatchObject({ kind: 'guided', missCount: 0, hintCount: 0 });
  });

  it('tells a reversed stroke from one that comes later', () => {
    const app = createOpenedApp();
    const drawing = app.call('drawing.start', { symbol: '木' });
    const firstStroke = drawing.strokes.points[0];
    const reversedFirstStroke = [...firstStroke].reverse();
    const laterStroke = drawing.strokes.points[1];

    const reversed = app.call('drawing.stroke', { points: reversedFirstStroke });
    const outOfOrder = app.call('drawing.stroke', { points: laterStroke });

    expect(reversed).toMatchObject({ isAccepted: false, problem: 'reversed' });
    expect(outOfOrder).toMatchObject({ isAccepted: false, problem: 'out-of-order' });
    expect(outOfOrder.hintStrokeIndex).toBe(0);
  });

  it('rejects points that are not numbers', () => {
    const app = createOpenedApp();
    app.call('drawing.start', { symbol: '木' });

    expect(app.send('drawing.stroke', { points: [{ x: 'a', y: 1 }] })).toMatchObject({ ok: false, error: { code: 'invalid-request' } });
  });
});

describe('backups and other devices', () => {
  it('restores a backup on another device', () => {
    const first = createOpenedApp();
    studyOneSession(first, STUDY);
    const backup = first.call('backup.export');

    const second = createOpenedApp();
    const inspected = second.call('backup.inspect', { text: backup.text });
    second.call('backup.import', { text: backup.text });

    expect(inspected.characterCount).toBe(first.saved.characters.size);
    expect([...second.saved.characters.keys()].sort()).toEqual([...first.saved.characters.keys()].sort());
    expect(second.saved.reviews).toHaveLength(first.saved.reviews.length);
  });

  it('refuses a file that is not a backup, and changes nothing', () => {
    const app = createOpenedApp();
    const response = app.send('backup.import', { text: '{"hello": 1}' });

    expect(response).toMatchObject({ ok: false, error: { code: 'invalid-backup' } });
    expect(response.changes).toEqual([]);
  });

  it('merges two devices to the same progress, and merging again changes nothing', () => {
    const phone = createOpenedApp();
    const desktop = createOpenedApp(SCENARIO_START + 3 * 60 * 60 * 1000);
    desktop.call('settings.change', { group: 'study', key: 'levels', value: [4] });
    studyOneSession(phone, STUDY);
    studyOneSession(desktop, { ...STUDY, seed: 9 });

    const phoneFile = phone.call('backup.export').text;
    const desktopFile = desktop.call('backup.export').text;
    const phoneMerge = phone.call('sync.merge', { texts: [desktopFile] });
    const desktopMerge = desktop.call('sync.merge', { texts: [phoneFile] });

    expect(phoneMerge.hasChanges).toBe(true);
    expect(desktopMerge.hasChanges).toBe(true);

    const phoneSymbols = [...phone.saved.characters.keys()].sort();
    const desktopSymbols = [...desktop.saved.characters.keys()].sort();
    expect(phoneSymbols).toEqual(desktopSymbols);
    expect(phone.saved.reviews).toHaveLength(desktop.saved.reviews.length);

    const repeatedMerge = phone.call('sync.merge', { texts: [desktopFile] });
    expect(repeatedMerge.hasChanges).toBe(false);

    // Settings stay with each device.
    expect(phone.saved.general!.settings.study.levels).toEqual([5]);
    expect(desktop.saved.general!.settings.study.levels).toEqual([4]);
  });
});

describe('recorded changes', () => {
  it('keep only the last state of each character and the last general data', () => {
    const general = { version: 3 } as never;
    const changes: StorageChange[] = [
      { kind: 'save-character', progress: { symbol: '日', introducedAt: 1, learnedAt: null, memories: {} } },
      { kind: 'save-general', general },
      { kind: 'add-reviews', reviews: [{ symbol: '日', skill: 'meaning', exerciseId: 'x', score: 1, reviewedAt: 1 }] },
      { kind: 'save-character', progress: { symbol: '日', introducedAt: 1, learnedAt: 2, memories: {} } },
      { kind: 'save-general', general },
    ];

    const merged = mergeChanges(changes);

    expect(merged.map(change => change.kind)).toEqual(['add-reviews', 'save-character', 'save-general']);
  });
});

describe('the shared test vectors', () => {
  it('match what the engine does now; run "npm run vectors" after changing it', () => {
    const previousTimeZone = process.env.TZ;
    process.env.TZ = 'UTC';

    try {
      const recorded = JSON.parse(readFileSync(VECTORS_PATH, 'utf8'));
      const current = JSON.parse(recordStandardScenario());
      expect(findJsonDifference(recorded, current, 'vectors')).toBeNull();
    } finally {
      process.env.TZ = previousTimeZone;
    }
  });
});
