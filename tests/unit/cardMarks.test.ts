/** Real host round trips: marks never stand in for reviews, known cards or automatic recommendations. */
import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { getNextReviewTime, updateMemory } from '../../engine/core/memory.ts';
import { RandomSource } from '../../engine/core/random.ts';
import type { MarkState, TargetKind } from '../../engine/interface/markPresentation.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { WordPractice } from '../../engine/training/WordPractice.ts';
import { collectionWords, reviewPriority } from '../../engine/training/practiceWords.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

function open() {
  const app = new HarnessApp(START);
  app.open();
  return app;
}

function lookup(app: HarnessApp, text: string, kind: TargetKind = 'word'): MarkState {
  return app.call('marks.get', { kind, text }).mark;
}

function change(app: HarnessApp, mark: MarkState, field: 'saved' | 'difficult', value: boolean): MarkState {
  return app.call('marks.set', { id: mark.id, field, value });
}

function backup(app: HarnessApp): string {
  return app.call('backup.export').text;
}

describe('Personal flags and bookmarks', () => {
  test('all four states preserve a homograph, its kanji and unrelated words, without a single review', () => {
    const app = open();
    const before = JSON.parse(backup(app));
    const target = lookup(app, '美しい');
    expect(target).toMatchObject({ saved: false, difficult: false });
    expect(change(app, target, 'difficult', true)).toEqual({ ...target, difficult: true });
    expect(change(app, target, 'saved', true)).toEqual({ ...target, saved: true, difficult: true });
    expect(change(app, target, 'difficult', false)).toEqual({ ...target, saved: true });
    expect(change(app, target, 'saved', false)).toEqual(target);
    change(app, lookup(app, '美'), 'difficult', true);
    const symbol = lookup(app, '美', 'character');
    expect(symbol.difficult).toBe(false);
    expect(symbol.id).not.toBe(lookup(app, '美').id);
    expect(lookup(app, '美術').difficult).toBe(false);
    change(app, lookup(app, '美術館'), 'saved', true);
    change(app, symbol, 'saved', true);
    const after = JSON.parse(backup(app));
    expect(after).toEqual({ ...before, general: { ...before.general,
      savedMarks: after.general.savedMarks, wordRepeatMarks: after.general.wordRepeatMarks } });
    expect(app.call('character', { symbol: '美' })).toMatchObject({ mark: { ...symbol, saved: true }, isListed: false, isIntroduced: false });
    expect(app.call('marks.get', { kind: 'word', text: '美しい', reading: 'うつくしかった' })).toEqual({});
    expect(app.call('marks.get', { kind: 'word', text: '美しかった' })).toEqual({});
    expect(app.send('marks.set', { id: 'word:unknown', field: 'saved', value: true })).toMatchObject({ ok: false, changes: [] });
  });

  test('older repeat marks are the same switch; independent devices converge and do not resurrect removals', () => {
    const first = open();
    first.call('character.repeat-often', { symbol: 'きゃ', isRepeated: true });
    const oldFile = backup(first);
    const second = open();
    second.call('backup.import', { text: oldFile });
    const kana = lookup(second, 'きゃ', 'character');
    expect(kana.difficult).toBe(true);
    expect(lookup(second, 'キャ', 'character').difficult).toBe(false);
    change(second, kana, 'difficult', false);
    change(first, kana, 'saved', true);
    const word = lookup(first, '美しい');
    change(first, word, 'saved', true);
    change(second, word, 'difficult', true);
    const stale = backup(first);
    second.call('sync.merge', { texts: [stale] });
    expect(lookup(second, '美しい')).toEqual({ ...word, saved: true, difficult: true });
    change(second, word, 'saved', false);
    first.call('sync.merge', { texts: [backup(second), oldFile, stale] });
    first.open();
    expect(first.call('character', { symbol: 'きゃ' })).toMatchObject({ isRepeatedOften: false, mark: { saved: true } });
    expect(lookup(first, '美しい')).toEqual({ ...word, difficult: true });
    expect(first.call('sync.merge', { texts: [oldFile, stale, backup(second)] }).hasChanges).toBe(false);
    const restored = open();
    restored.call('backup.import', { text: backup(first) });
    expect(restored.call('sync.merge', { texts: [stale] }).hasChanges).toBe(false);
    expect(lookup(restored, '美しい')).toEqual({ ...word, difficult: true });
  });

  test('rollback is one command wide and cannot rewind a later successful edit or an active drawing', () => {
    const app = open();
    const start = app.call('session.start', { seed: 3 });
    const guided = app.call('session.continue');
    expect(guided.mark).toEqual(start.mark);
    const drawing = app.call('drawing.start');
    const original = structuredClone(app.saved.general);
    change(app, guided.mark, 'saved', true);
    app.saved.general = original; // the host transaction was rejected
    expect(app.send('marks.rollback')).toMatchObject({ result: { rolledBack: true }, changes: [] });
    expect(app.call('marks.get', { id: guided.mark.id }).mark).toEqual(guided.mark);
    change(app, guided.mark, 'difficult', true);
    for (const stroke of drawing.strokesToDraw) {
      expect(app.call('drawing.stroke', { points: drawing.strokes.points[stroke] }).isAccepted).toBe(true);
    }
    expect(app.call('marks.rollback').rolledBack).toBe(false);
    const feedback = app.call('session.answer', { answer: getPerfectAnswer(guided.question) });
    expect(feedback.mark).toEqual({ ...start.mark, difficult: true });
    const independent = app.call('session.continue');
    expect(independent.mark).toEqual(feedback.mark);
    expect(independent.progress.answeredCount).toBe(2);
    app.call('session.answer', { answer: getPerfectAnswer(independent.question) });
    const choice = app.call('session.continue');
    expect(choice.mark).toEqual(feedback.mark);
    const wrong = choice.question.options.find((option: { value: string }) => option.value !== choice.question.solution);
    expect(app.call('session.answer', { answer: wrong.value }).mark).toEqual(choice.mark);
    change(app, choice.mark, 'saved', true);
    const again = app.call('session.continue');
    expect(again.mark).toEqual({ ...choice.mark, saved: true });
    expect(again.progress.answeredCount).toBe(4);
    expect(app.saved.reviews).toEqual([]);
  });

  test('exams do not reveal marks; a checked board refreshes each mark without a duplicate list or score change', () => {
    const app = open();
    for (const mode of ['matching', 'recognition']) {
      const step = app.call('session.start', { exam: { mode, script: 'katakana', questionCount: 1 }, seed: 2 });
      expect(step.mark).toBeUndefined();
      expect(step.markedTargets).toBeUndefined();
      const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question) });
      if (mode === 'matching') {
        expect(feedback.mark).toBeUndefined();
        expect(feedback.hidesMarkedTargets).toBe(true);
        expect(feedback.markedTargets).toEqual(step.question.pairs.map(({ symbol }: { symbol: string }) =>
          ({ text: symbol, mark: lookup(app, symbol, 'character') })));
        change(app, feedback.markedTargets[0].mark, 'saved', true);
        expect(lookup(app, feedback.markedTargets[1].text, 'character').saved).toBe(false);
      } else {
        expect(feedback.mark).toEqual(lookup(app, step.question.symbol, 'character'));
        change(app, feedback.mark, 'difficult', true);
      }
      expect(app.call('session.continue').summary.exam.scoreText).toBe('100%');
    }
    expect(app.saved.characters.size).toBe(0);
    expect(app.saved.reviews).toEqual([]);
  });

  test('four collection pins, empty results and an exact one-word drill survive a restart', () => {
    const app = open();
    const ids = ['saved-characters', 'saved-words', 'difficult-characters', 'difficult-words'];
    app.call('quick.save', { ids });
    app.open();
    expect(app.call('quick.list').pinned.map((pin: { id: string }) => pin.id)).toEqual(ids);
    for (const quickId of ids) {
      const { summary } = app.call('session.start', { quickId });
      expect(summary.isEmpty).toBe(true);
      expect(summary.emptyText).toBeTruthy();
    }
    for (const text of ['美しい', '美術館']) change(app, lookup(app, text), 'saved', true);
    const collection = app.call('collections', { kind: 'word', filter: 'saved', search: 'utsukushii' });
    expect(collection.total).toBe(1);
    const { mark } = collection.entries[0];
    expect(app.call('word.detail', { id: mark.id })).toMatchObject({ text: '美しい', reading: 'うつくしい', mark });
    const intro = app.call('session.start', { quickId: collection.quickId, search: 'utsukushii' });
    expect(intro.mark).toEqual(mark);
    expect(app.saved.words.size).toBe(0);
    const step = app.call('session.continue');
    expect(step.mark).toEqual(mark);
    expect(step.question.wordText).toBe('美しい');
    change(app, mark, 'difficult', true);
    expect(step.introductionCheck).toBe('single');
    const flagged = { ...mark, difficult: true };
    expect(app.call('session.answer', { answer: getPerfectAnswer(step.question) }).mark).toEqual(flagged);
    const practice = app.call('session.continue');
    expect(practice).toMatchObject({ mark: flagged, question: { wordText: '美しい' } });
    expect(practice.introductionCheck).toBeUndefined();
    expect(app.saved.words.get('美しい')?.meaning).toBeNull();
    app.call('session.answer', { answer: getPerfectAnswer(practice.question) });
    expect(app.call('session.continue').kind).toBe('summary');
    expect(app.saved.words.get('美しい')?.meaning?.reviewCount).toBe(1);
    expect([...app.saved.words.keys()]).toEqual(['美しい']);
    expect(app.saved.characters.size).toBe(0);
    const snapshot = app.call('widget.snapshot');
    expect(Object.keys(snapshot.wordCards).sort()).toEqual(['美しい', '美術館']);
    expect(snapshot.wordCards['美術館'].reading).toBe('びじゅつかん');
    expect(snapshot.sources.find((source: { id: string }) => source.id === 'difficult-words')).toMatchObject({ words: true, symbols: ['美しい'] });
    expect(app.call('collections', { kind: 'word', filter: 'marked' }).entries[0].mark.difficult).toBe(true);
    expect(app.call('collections', { kind: 'word', filter: 'missed' }).total).toBe(0);
  });

  test('a missed personal word is still correctable after unflagging it during feedback', () => {
    const app = open();
    const word = lookup(app, '美しい');
    change(app, word, 'difficult', true);
    app.call('session.start', { quickId: 'difficult-words' });
    const check = app.call('session.continue');
    expect(check.introductionCheck).toBe('single');
    app.call('session.answer', { answer: getPerfectAnswer(check.question) });
    const practice = app.call('session.continue');
    expect(practice.introductionCheck).toBeUndefined();
    expect(practice.question.wordText).toBe('美しい');
    app.call('session.answer', { hasGivenUp: true });
    change(app, word, 'difficult', false);
    const { summary } = app.call('session.continue');
    expect(summary.missedWords).toEqual(['美しい']);
    const correction = app.call('session.start', { words: summary.missedWords });
    expect(correction).toMatchObject({ mark: word, question: { wordText: '美しい' } });
    expect(app.saved.characters.size).toBe(0);
  });

  test('a Match board of dictionary words exposes only their canonical identities after checking', () => {
    const app = open();
    for (const text of ['美しい', '美術館']) change(app, lookup(app, text), 'saved', true);
    let step = app.call('session.start', { quickId: 'saved-words', seed: 2 });
    while (step.kind !== 'summary') {
      if (step.question) {
        const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question) });
        if (step.question.kind === 'pairing') {
          expect(step.mark).toBeUndefined();
          expect(feedback.hidesMarkedTargets).toBe(true);
          expect(feedback.markedTargets).toHaveLength(2);
          for (const { text, mark } of feedback.markedTargets) expect(mark).toEqual(lookup(app, text));
          return;
        }
      }
      step = app.call('session.continue');
    }
    throw new Error('Missing word board');
  });
});

describe('Real word schedules and recovery', () => {
  test('only the weak, newly due skill moves up; two flags never compound and clearing keeps history', async () => {
    const library = await loadLibrary([3]);
    const learner = createLearner({ desiredRetention: 0.90 });
    const text = '美しい';
    learner.markWordAsKnown(text, START);
    const history = structuredClone(learner.getWordProgress(text)!);
    const memory = history.reading!;
    const usual = getNextReviewTime(memory, learner.getReviewPolicy(['美'], text));
    const options = { learner, library, hasAudio: true, random: new RandomSource(1), profile: learner.activeProfile };
    const [target] = collectionWords(options, [text], 1);
    learner.setMark('wordRepeatMarks', text, true, START);
    const policy = learner.getReviewPolicy(['美'], text);
    expect(policy.desiredRetention).toBe(0.95);
    expect(learner.getReviewPolicy(['美'], '美術館').desiredRetention).toBe(0.90);
    const early = getNextReviewTime(memory, policy);
    expect(early).toBeLessThan(usual);
    expect(reviewPriority(target, 'reading', options, early)).toBeGreaterThanOrEqual(4);
    learner.repeatMoreOften('美', true, START);
    expect(learner.getReviewPolicy(['美'], text)).toEqual(policy);
    learner.repeatMoreOften('美', false, START);
    learner.setMark('wordRepeatMarks', text, false, START);
    expect(reviewPriority(target, 'reading', options, early)).toBeLessThan(4);
    expect(learner.getWordProgress(text)).toEqual(history);
    learner.changeSettings('study', { desiredRetention: 0.97 });
    learner.setMark('wordRepeatMarks', text, true, START);
    expect(learner.getReviewPolicy([], text).desiredRetention).toBe(0.97);
  });

  test('a flag changes the selected skill at the earlier due date, not the other skills or the bookmark', async () => {
    const learner = createLearner({ script: 'kanji', desiredRetention: 0.90 });
    const library = await loadLibrary([3]);
    const text = '美しい';
    learner.markWordAsKnown(text, START);
    const history = learner.getWordProgress(text)!;
    // A stronger meaning is not due even under the tighter policy.
    history.meaning = { ...history.meaning!, stability: history.reading!.stability * 4 };
    const early = getNextReviewTime(history.reading!, { ...learner.settings.study, desiredRetention: 0.95 });
    const firstSkill = () => {
      const options = { learner, library, hasAudio: true, random: new RandomSource(1), profile: learner.activeProfile, getNow: () => early };
      const step = new WordPractice(options, 20, [text], 'collection').getNextStep();
      return step.kind === 'question' ? step.question.wordSkill : undefined;
    };
    const original = firstSkill();
    expect(original).not.toBe('reading');
    learner.setMark('savedMarks', 'word:' + text, true, START);
    expect(firstSkill()).toBe(original);
    learner.setMark('wordRepeatMarks', text, true, START);
    expect(firstSkill()).toBe('reading');
    learner.setMark('wordRepeatMarks', text, false, START);
    expect(firstSkill()).toBe(original);
  });

  test('old misses fade only after successes on separate days, without touching manual marks', () => {
    const app = open();
    const event = (day: number, correct: boolean) => ({
      rating: correct ? 'good' as const : 'again' as const, reviewedAt: START + day * DAY,
      evidence: 1, isUnaided: true, exerciseId: 'type-word',
    });
    let memory = updateMemory(undefined, event(0, false));
    for (let index = 1; index < 4; index++) memory = updateMemory(memory, event(0, false));
    const missed = (kind: TargetKind) => app.call('collections', { kind, filter: 'missed' }).total;
    for (const day of [1, 1, 2, 3]) {
      memory = updateMemory(memory, event(day, true));
      app.saved.words.set('美しい', { text: '美しい', reading: memory, shownAt: START, meaning: null, unaidedDayCount: 0, lastUnaidedDay: '' });
      app.saved.characters.set('美', { symbol: '美', introducedAt: START, learnedAt: null, memories: { recognition: memory } });
      app.open();
      expect(missed('character')).toBe(day < 3 ? 1 : 0);
      expect(missed('word')).toBe(day < 3 ? 1 : 0);
      expect(lookup(app, '美しい').difficult).toBe(false);
    }
  });
});
