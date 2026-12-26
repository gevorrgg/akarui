/** Words, repeat marks and known alphabets as the apps use them: saved, moved between versions and devices, and asked. */
import { beforeAll, describe, expect, it } from 'vitest';
import type { ExportFile, WordProgress } from '../../engine/core/learnerData.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { AnswerByKind, WordDrawingQuestion } from '../../engine/questions/types.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { DAY, SCENARIO_START, studyOneSession } from '../../tools/studyScenario.ts';

const STUDY = { stepLimit: 80, givesUpEvery: 9, marksKnownEvery: 0, millisecondsPerAnswer: 5000 };

function studyDays(app: HarnessApp, dayCount: number, sessionsPerDay = 2): void {
  const start = app.now;

  for (let day = 0; day < dayCount; day++) {
    app.now = start + day * DAY;

    for (let session = 0; session < sessionsPerDay; session++) {
      studyOneSession(app, { ...STUDY, seed: day * 10 + session });
    }
  }
}

function createOpenedApp(startTime = SCENARIO_START): HarnessApp {
  const app = new HarnessApp(startTime);
  app.open(true);
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });

  return app;
}

/** Starts one exercise on its own and goes past the cards to its first question. */
function startExercise(app: HarnessApp, exerciseId: string): any {
  let step = app.call('session.start', { exerciseId, seed: 2 });

  while (step.kind === 'introduction' || step.kind === 'word-introduction' || step.introductionCheck) {
    if (step.introductionCheck) {
      app.call('session.answer', { answer: getPerfectAnswer(step.question) });
    }

    step = app.call('session.continue');
  }

  return step;
}

/** Turns a backup into what version 3 wrote: no words, no marks, no count of new words. */
function toVersionThree(text: string): string {
  const file = JSON.parse(text);
  delete file.words;
  delete file.general.repeatMarks;
  Object.values<any>(file.general.days).forEach(day => delete day.introducedWordCount);

  return JSON.stringify({ ...file, version: 3, general: { ...file.general, version: 3 } });
}

let experienced: HarnessApp;
let backupText: string;

beforeAll(() => {
  experienced = createOpenedApp();
  studyDays(experienced, 12);
  experienced.call('character.repeat-often', { symbol: '日', isRepeated: true });
  backupText = experienced.call('backup.export').text;
});

describe('words', () => {
  it('are saved with how well they are read', () => {
    const words = [...experienced.saved.words.values()];

    expect(words.length).toBeGreaterThan(5);
    expect(words.some((word: WordProgress) => word.unaidedDayCount >= 2)).toBe(true);
  });

  it('come back with a backup, together with the marks', () => {
    const other = createOpenedApp();
    other.call('backup.import', { text: backupText });

    expect([...other.saved.words.values()]).toEqual([...experienced.saved.words.values()]);
    expect(other.call('character', { symbol: '日' }).isRepeatedOften).toBe(true);
  });

  it('reach the other device, and merging again changes nothing', () => {
    const phone = createOpenedApp(SCENARIO_START + 20 * DAY);
    phone.call('character.repeat-often', { symbol: '人', isRepeated: true });
    phone.call('sync.merge', { texts: [backupText] });

    expect(phone.saved.words.size).toBe(experienced.saved.words.size);
    expect(phone.call('character', { symbol: '日' }).isRepeatedOften).toBe(true);
    expect(phone.call('character', { symbol: '人' }).isRepeatedOften).toBe(true);
    expect(phone.call('sync.merge', { texts: [backupText] }).hasChanges).toBe(false);
  });

  it('a mark removed later stays removed after a merge', () => {
    const phone = createOpenedApp(SCENARIO_START + 20 * DAY);
    phone.call('backup.import', { text: backupText });
    phone.call('character.repeat-often', { symbol: '日', isRepeated: false });
    phone.call('sync.merge', { texts: [backupText] });

    expect(phone.call('character', { symbol: '日' }).isRepeatedOften).toBe(false);
  });
});

describe('data of version 3', () => {
  it('opens as a backup without losing anything', () => {
    const app = createOpenedApp(SCENARIO_START + 13 * DAY);
    app.call('backup.import', { text: toVersionThree(backupText) });
    const original = JSON.parse(backupText) as ExportFile;

    expect([...app.saved.characters.values()]).toEqual(original.characters);
    expect(app.saved.reviews).toEqual(original.reviews);
    expect(app.saved.general!.settings).toEqual(original.general.settings);
    expect(app.saved.words.size).toBe(0);
  });

  it('opens from the database of an app that knew no words, and words are then introduced', () => {
    const old = JSON.parse(toVersionThree(backupText));
    const app = new HarnessApp(SCENARIO_START + 13 * DAY);
    app.saved.characters = new Map(old.characters.map((progress: { symbol: string }) => [progress.symbol, progress]));
    app.saved.general = old.general;
    app.saved.reviews = old.reviews;
    app.call('open', { characters: old.characters, general: old.general, hasAudio: true });

    expect(app.saved.general!.version).toBe(4);
    studyDays(app, 3, 3);
    expect(app.saved.words.size).toBeGreaterThan(0);
    expect(app.saved.characters.size).toBeGreaterThanOrEqual(old.characters.length);
  });
});

describe('difficult cards', () => {
  it('are listed when marked, and suggested but never marked by the app', () => {
    const app = createOpenedApp();
    app.call('backup.import', { text: backupText });
    const { marked, suggested } = app.call('repeats');

    expect(marked.map((card: { symbol: string }) => card.symbol)).toEqual(['日']);
    expect(suggested.some((card: { symbol: string }) => card.symbol === '日')).toBe(false);
    expect(Object.keys(app.saved.general!.repeatMarks)).toEqual(['日']);
  });

  it('can be practised now', () => {
    const app = createOpenedApp(SCENARIO_START + 13 * DAY);
    app.call('backup.import', { text: backupText });
    let step = app.call('session.start', { symbols: ['日'], seed: 1 });
    const asked: string[] = [];

    while (step.kind !== 'summary') {
      if (step.kind === 'question') {
        asked.push(step.question.symbol);
        app.call('session.answer', { answer: null, hasGivenUp: true });
      }

      step = app.call('session.continue');
    }

    expect(asked.length).toBeGreaterThan(1);
    expect(new Set(asked)).toEqual(new Set(['日']));
  });
});

describe('a known alphabet', () => {
  it('is marked as a whole and keeps what was practised', () => {
    const app = createOpenedApp();
    app.call('settings.change', { group: 'study', key: 'script', value: 'hiragana' });
    expect(app.call('home').kanaToConfirm).toMatchObject({ script: 'hiragana', buttonLabel: 'I already know hiragana' });
    studyDays(app, 1, 1);
    const practised = structuredClone([...app.saved.characters.values()]);

    const home = app.call('kana.mark-known', { script: 'hiragana' });
    expect(home.kanaToConfirm).toMatchObject({ script: 'katakana' });
    expect(app.saved.characters.size).toBe(app.call('browse', { script: 'hiragana' }).totalCount);

    for (const { symbol, memories, introducedAt } of practised) {
      expect(app.saved.characters.get(symbol)).toMatchObject({ introducedAt, memories });
    }
  });

  it('exists only for kana', () => {
    expect(createOpenedApp().send('kana.mark-known', { script: 'kanji' })).toMatchObject({ ok: false, error: { code: 'invalid-request' } });
  });
});

describe('Write it in Japanese', () => {
  it('asks for each kanji of a familiar word, and shown readings lower the credit', () => {
    const app = createOpenedApp(SCENARIO_START + 13 * DAY);
    app.call('backup.import', { text: backupText });
    const step = startExercise(app, 'write-in-japanese');
    const { question, resources } = step;
    const drawn = question.parts.filter((part: { isDrawn: boolean }) => part.isDrawn).map((part: { text: string }) => part.text);

    expect(question.kind).toBe('word-drawing');
    expect(question.prompt).toMatchObject({ kind: 'sentence', target: 'hidden' });
    expect(question.prompt.segments.filter((segment: { isTarget: boolean }) => segment.isTarget)).toEqual([
      { text: '＿＿', reading: null, isTarget: true },
    ]);
    expect(question.prompt.translation.length).toBeGreaterThan(0);
    expect(Object.keys(resources.strokes)).toEqual(expect.arrayContaining(drawn));
    expect(app.saved.words.has(question.wordText)).toBe(true);
    expect(drawn.map((_: string, position: number) => app.call('drawing.start', { position }).symbol)).toEqual(drawn);
    expect(app.send('drawing.start', { position: drawn.length }).ok).toBe(false);

    const perfect = { kind: 'guided', strokeCount: 5, missCount: 0, hintCount: 0, outOfOrderCount: 0, reversedCount: 0 };
    const feedback = app.call('session.answer', { answer: { drawings: drawn.map(() => perfect), hasSeenReading: true } });
    expect(feedback.isPassed).toBe(true);
    expect(feedback.score).toBeLessThan(0.85);
    expect(feedback.speakNow).toBe(question.speech);
  });

  it.each([true, false])('records recall for the word and each drawn sign only without help (reading shown: %s)', hasSeenReading => {
    const app = createOpenedApp(SCENARIO_START + 13 * DAY);
    app.call('backup.import', { text: backupText });
    const question: WordDrawingQuestion = startExercise(app, 'write-in-japanese').question;
    const signs = question.parts.filter(part => part.isDrawn).map(part => part.text);
    const text = question.wordText!;
    const counts = () => [
      app.saved.words.get(text)?.writing?.unaidedSuccessCount ?? 0,
      ...signs.map(symbol => app.saved.characters.get(symbol)?.memories.writing?.unaidedSuccessCount ?? 0),
    ];
    const before = counts();
    const perfect = getPerfectAnswer(question) as AnswerByKind['word-drawing'];
    const answer = { ...perfect, hasSeenReading };
    expect(app.call('session.answer', { answer }).isPassed).toBe(true);
    app.call('session.continue');
    expect(counts()).toEqual(before.map(count => count + (hasSeenReading ? 0 : 1)));
    expect(app.saved.words.get(text)?.writing?.wasLastAnswerCorrect).toBe(true);
  });
});

describe('a typed answer', () => {
  it('can be right after all, others cannot', () => {
    const app = createOpenedApp(SCENARIO_START + 13 * DAY);
    app.call('backup.import', { text: backupText });
    const typing = startExercise(app, 'type-meaning');
    expect(app.call('session.answer', { answer: 'something else entirely' })).toMatchObject({ isPassed: false, canBeOverruled: true });
    app.call('session.continue', { wasRight: true });
    expect(app.saved.characters.get(typing.question.symbol)!.memories.meaning!.wasLastAnswerCorrect).toBe(true);

    const choosing = startExercise(app, 'kanji-meaning');
    expect(choosing.question.kind).toBe('choice');
    app.call('session.answer', { answer: 'nothing' });
    expect(app.send('session.continue', { wasRight: true }).ok).toBe(false);
  });
});

describe('the list of exercises', () => {
  it('tells core exercises from extra ones for the script', () => {
    const app = createOpenedApp();
    const listCore = () => app.call('exercises').filter((exercise: { isCore: boolean }) => exercise.isCore).map((exercise: { id: string }) => exercise.id);

    expect(listCore()).toHaveLength(14);
    app.call('settings.change', { group: 'study', key: 'script', value: 'katakana' });
    expect(listCore().sort()).toEqual(['kana-romaji', 'read-kana-word', 'trace', 'type-romaji', 'write-kana-sound']);
  });
});
