/** Words in the native protocol and at the memory boundary. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { DAY } from '../../engine/core/dates.ts';
import type { WordProgress } from '../../engine/core/learnerData.ts';
import { createProfile } from '../../engine/core/profiles.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { AnswerByKind } from '../../engine/questions/types.ts';
import { getTodaysWork } from '../../engine/training/progress.ts';
import { WordPractice, eligiblePracticeWords } from '../../engine/training/WordPractice.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;
beforeAll(async () => {
  library = await loadLibrary([5, 4, 3]);
});

function open(script: string, symbols: string[], hasAudio = true): HarnessApp {
  const app = new HarnessApp(START);
  app.open(hasAudio);
  app.call('settings.change', { group: 'study', key: 'script', value: script });
  for (const symbol of symbols) app.call('character.mark-known', { symbol });
  return app;
}

function answer(app: HarnessApp, step: any) {
  const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question), milliseconds: 5000 });
  expect(feedback.isPassed).toBe(true);
  return app.call('session.continue');
}

/** Complete any fresh cohort first; the following question is the first scheduled retrieval. */
function firstRetrieval(practice: WordPractice) {
  let step = practice.getNextStep();
  while (step.kind === 'word-introduction' || (step.kind === 'question' && step.introductionCheck)) {
    if (step.kind === 'question') {
      practice.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
    }
    step = practice.getNextStep();
  }
  expect(practice.results).toHaveLength(0);
  if (step.kind !== 'question') throw new Error('Expected a scheduled word retrieval.');
  return step;
}

describe('Quick Practice → Words', () => {
  test.each([
    { script: 'hiragana', signs: 'あいうえお', expected: ['いいえ', 'ええ', 'いい'], foreign: /[ァ-ヺ一-鿿]/u },
    { script: 'katakana', signs: 'アイウエオ', expected: ['アイ', 'エア', 'エイ', 'アイウエア'], foreign: /[ぁ-ゖ一-鿿]/u },
  ])('a full $script session starts with the first row, never a foreign choice or unseen answer', ({ script, signs, expected, foreign }) => {
    const app = open(script, [...signs]);
    const characters = structuredClone(app.saved.characters);
    let step = app.call('session.start', { quickId: 'words', seed: 7 });
    expect(step).toMatchObject({ kind: 'word-introduction', progress: { answeredCount: 0 } });
    const plannedSteps = step.progress.totalCount;
    expect(app.saved.words.size).toBe(0);
    app.call('session.close');
    expect(app.saved.words.size).toBe(0);
    step = app.call('session.start', { quickId: 'words', seed: 7 });
    const types = new Set<string>();
    const skills = new Set<string>();
    let questionCount = 0;
    let singleChecks = 0;
    let mixedChecks = 0;

    while (step.kind !== 'summary') {
      expect(JSON.stringify(step)).not.toMatch(foreign);
      if (step.kind === 'word-introduction') {
        expect(step.word).toMatchObject({ reading: step.word.text, meaning: expect.any(String) });
        expect(step.speakNow).toBe(step.word.reading);
        expect([...step.word.text].every(sign => signs.includes(sign))).toBe(true);
        const previous = step.progress;
        step = app.call('session.continue');
        expect(step.introductionCheck).toBe('single');
        expect(step.question.wordText).toBe([...app.saved.words.keys()].at(-1));
        expect(step.progress.answeredCount).toBe(previous.answeredCount + 1);
        expect(step.progress.totalCount).toBe(previous.totalCount);
        continue;
      }

      expect(step.kind).toBe('question');
      const { question } = step;
      expect(app.saved.words.has(question.wordText)).toBe(true);
      if (question.kind === 'choice') {
        expect(question.options).toHaveLength(4);
        expect(new Set(question.options.map((option: any) => option.label)).size).toBe(4);
        expect(question.options.filter((option: any) => option.value === question.solution)).toHaveLength(1);
      }
      if (question.kind === 'pairing') {
        for (const pair of question.pairs) expect(app.saved.words.has(pair.id)).toBe(true);
      }
      if (question.kind === 'word-drawing') {
        const first = question.parts.find((part: any) => part.isDrawn);
        expect(app.call('drawing.start', { position: 0 }).symbol).toBe(first.text);
      }
      types.add(question.kind);
      skills.add(question.wordSkill);
      if (step.introductionCheck === 'single') singleChecks++;
      else if (step.introductionCheck === 'mix') mixedChecks++;
      else questionCount++;
      step = answer(app, step);
    }

    expect(questionCount).toBe(20);
    expect(singleChecks).toBe(app.saved.words.size);
    expect(mixedChecks).toBe(1);
    expect(plannedSteps).toBe(questionCount + app.saved.words.size + singleChecks + mixedChecks);
    expect([...app.saved.words.keys()]).toEqual(expect.arrayContaining(expected));
    // Three natural hiragana words cannot furnish four unambiguous alternatives.
    const expectedKinds = new Set(['typing', 'tiles', 'pairing', 'word-drawing']);
    if (expected.length >= 4) expectedKinds.add('choice');
    expect(types).toEqual(expectedKinds);
    expect(skills).toEqual(new Set(['meaning', 'reading', 'writing', 'listening', 'recall']));
    expect(app.saved.characters).toEqual(characters);
    expect(step.summary).toMatchObject({ isQuick: true, missedSymbols: [], missedWords: [] });
  });

  test('the romaji taught for a long vowel is accepted both in reading and in dictation', () => {
    const app = open('katakana', ['コ', 'ヒ']);
    expect(app.call('reading.practice', { words: ['コーヒー'] }).words).toEqual([]);
    app.call('character.mark-known', { symbol: 'オ' });
    expect(app.call('reading.practice', { words: ['コーヒー'] }).words).toEqual([]);
    app.call('character.mark-known', { symbol: 'イ' });
    expect(app.call('session.start', { words: ['コーヒー'] }).word.text).toBe('コーヒー');
    let step = app.call('session.continue');
    const tested = new Set<string>();
    while (step.kind === 'question' && tested.size < 2) {
      if (step.question.kind === 'typing') {
        expect(step.question.input).toBe('romaji');
        expect(evaluateAnswer(step.question, 'kohi').score).toBe(0);
        expect(app.call('session.answer', { answer: 'koohii' }).isPassed).toBe(true);
        tested.add(step.question.wordSkill);
        step = app.call('session.continue');
      } else {
        step = answer(app, step);
      }
    }
    expect(tested).toEqual(new Set(['reading', 'listening']));
  });

  test.each([
    { script: 'hiragana', spelling: 'いいえ', hint: 'iie' },
    { script: 'katakana', spelling: 'エア', hint: 'ea' },
    { script: 'kanji', spelling: '火山', hint: 'かざん' },
  ])('a $script reading hint neither reveals the spelling nor counts as independent handwriting', ({ script, spelling, hint }) => {
    const app = open(script, [...spelling]);
    app.call('session.start', { words: [spelling] });
    let step = app.call('session.continue');
    while (step.kind === 'question' && step.question.kind !== 'word-drawing') step = answer(app, step);
    expect(step.question).toMatchObject({ kind: 'word-drawing', reading: hint, speech: script === 'kanji' ? hint : spelling });
    const drawing = getPerfectAnswer(step.question) as AnswerByKind['word-drawing'];
    expect(app.call('session.answer', { answer: { ...drawing, hasSeenReading: true } }).score).toBe(0.7);
    step = app.call('session.continue');
    expect(app.saved.words.get(spelling)?.writing).toMatchObject({ reviewCount: 1, unaidedSuccessCount: 0 });
    while (step.kind === 'question' && step.question.kind !== 'word-drawing') step = answer(app, step);
    expect(step.question.kind).toBe('word-drawing');
    answer(app, step);
    expect(app.saved.words.get(spelling)?.writing).toMatchObject({ reviewCount: 2, unaidedSuccessCount: 1 });
  });

  test('without a voice no listening is offered; a new word is neither learned nor shown on cancel', () => {
    const app = open('hiragana', [], false);
    expect(app.call('session.start', { quickId: 'words' })).toMatchObject({ kind: 'summary', summary: { isEmpty: true } });
    for (const symbol of ['い', 'え']) app.call('character.mark-known', { symbol });
    const request = { words: ['いいえ'], seed: 9 };
    expect(app.call('session.start', request).word.text).toBe('いいえ');
    app.call('session.close');
    expect(app.saved.words.size).toBe(0);
    let step = app.call('session.start', request);
    step = app.call('session.continue');
    expect(step.introductionCheck).toBe('single');
    step = answer(app, step);
    for (let index = 0; index < 20; index++) {
      expect(step.question.wordSkill).not.toBe('listening');
      expect(step.question.prompt?.kind).not.toBe('audio');
      step = answer(app, step);
    }
    expect(step.kind).toBe('summary');
    expect(app.saved.words.has('いいえ')).toBe(true);
    expect(app.saved.words.get('いいえ')?.listening).toBeUndefined();
  });

  test('Reading and corrections use the same dictionary, respect a whole glide, and never change the study script', () => {
    const app = open('kanji', ['キ', 'ラ', 'あ', 'い', '火', '山']);
    const words = ['missing', 'キャラ', '火山', 'あい'];
    expect(app.call('reading.practice', { words }).words).toEqual(['火山']);
    app.call('character.mark-known', { symbol: 'キャ' });
    expect(app.call('reading.practice', { words }).words).toEqual(['キャラ']);
    expect(app.call('session.start', { words })).toMatchObject({ kind: 'word-introduction', word: { text: 'キャラ' } });
    const tiles = app.call('session.continue').question;
    expect(tiles.solution).toEqual(['キャ', 'ラ']);
    app.call('session.close');
    const first = app.call('session.start', { words: ['火山', 'キャラ'] });
    expect(first.word.kanji.map((part: any) => part.symbol)).toEqual(['火', '山']);
    expect(first.word.kanji.every((part: any) => Boolean(part.meaning))).toBe(true);
    app.call('session.mark-known');
    expect(app.saved.words.get('火山')?.reading).not.toBeNull();
    expect(app.call('home').script).toBe('kanji');
  });

  test('only mistaken pairs take a lapse, get a retry, or appear in the summary', () => {
    const app = open('hiragana', [...'あいうえお']);
    let step = app.call('session.start', { quickId: 'words', seed: 7 });
    while (step.kind !== 'summary' && (step.introductionCheck || step.question?.kind !== 'pairing')) {
      step = step.kind === 'word-introduction' ? app.call('session.continue') : answer(app, step);
    }
    const [right, wrong] = step.question.pairs;
    const feedback = app.call('session.answer', { answer: { mistakenIds: [wrong.id] } });
    expect(feedback.isPassed).toBe(false);
    step = app.call('session.continue');
    expect(app.saved.words.get(wrong.id)?.meaning?.lapseCount).toBe(1);
    expect(app.saved.words.get(right.id)?.meaning?.lapseCount).toBe(0);
    let retried = false;
    while (step.kind !== 'summary') {
      if (step.isRetry && step.question.wordText === wrong.id) retried = true;
      step = step.kind === 'word-introduction' ? app.call('session.continue') : answer(app, step);
    }
    expect(retried).toBe(true);
    expect(step.summary).toMatchObject({ missedWords: [wrong.id], missedSymbols: [] });
  });
});

describe('word memories', () => {
  test('a dictionary-only word returns in Words rather than creating an unanswerable ordinary review', () => {
    const learner = createLearner({ script: 'hiragana' });
    for (const symbol of 'ようこそ') learner.introduce(symbol, START);
    learner.showWord('ようこそ', START);
    learner.recordAnswer({
      reviews: [], exerciseId: 'type-word', isCorrect: false, milliseconds: 5000, answeredAt: START, traps: [], confusions: [],
      wordReview: { text: 'ようこそ', tested: 'reading', rating: 'again', isUnaided: true, evidence: 1 },
    }, () => 0);
    expect(getTodaysWork(library, learner, START + DAY, true).dueSymbols).toEqual([]);
    const practice = new WordPractice({
      library, learner, profile: createProfile({}), random: new RandomSource(1), hasAudio: true, getNow: () => START + DAY,
    }, 20);
    expect(firstRetrieval(practice)).toMatchObject({ kind: 'question', question: { wordText: 'ようこそ', wordSkill: 'reading' } });
  });

  test('a missed skill has priority over fresh words on restart, without borrowing recall from another skill', () => {
    const learner = createLearner({ script: 'hiragana' });
    for (const symbol of 'あいうえお') learner.markAsKnown(symbol, library.getSkills(library.get(symbol)), START);
    expect(eligiblePracticeWords(library, learner, ['いいえ', 'いいえ', 'ええ', 'あい', 'いえ', 'きゃ', '家'])).toEqual(['いいえ', 'ええ']);
    learner.showWord('いいえ', START);
    learner.recordAnswer({
      reviews: [], exerciseId: 'listen-type', isCorrect: false, milliseconds: 5000, answeredAt: START, traps: [], confusions: [],
      wordReview: { text: 'いいえ', tested: 'listening', rating: 'again', isUnaided: true, evidence: 1 },
    }, () => 0);
    const practice = new WordPractice({
      library, learner, profile: createProfile({}), random: new RandomSource(2), hasAudio: true, getNow: () => START + DAY,
    }, 10);
    const first = firstRetrieval(practice);
    expect(first).toMatchObject({ kind: 'question', question: { wordText: 'いいえ', wordSkill: 'listening' } });
    practice.recordAnswer(first, evaluateAnswer(first.question, getPerfectAnswer(first.question)), 'good', 5000);
    const word = learner.getWordProgress('いいえ')!;
    expect(word.listening?.reviewCount).toBe(2);
    expect(word).toMatchObject({ reading: null, meaning: null, unaidedDayCount: 0 });
    expect(word.writing).toBeUndefined();
    expect(word.recall).toBeUndefined();
  });

  test('backup validation, restore and offline merge retain each word skill separately', () => {
    const app = open('hiragana', [...'あいうえお']);
    let step = app.call('session.start', { quickId: 'words', seed: 7 });
    while (step.kind !== 'summary') {
      step = step.kind === 'word-introduction' ? app.call('session.continue') : answer(app, step);
    }
    const saved = JSON.parse(app.call('backup.export').text);
    const words: WordProgress[] = saved.words;
    const original = words.find(word => word.writing && word.listening && word.recall)!;
    expect(original).toBeDefined();
    const phone = open('hiragana', []);
    const tablet = open('hiragana', []);
    const writingOnly = structuredClone(saved);
    const listeningOnly = structuredClone(saved);
    writingOnly.words.forEach((word: WordProgress) => delete word.listening);
    listeningOnly.words.forEach((word: WordProgress) => delete word.writing);
    phone.call('backup.import', { text: JSON.stringify(writingOnly) });
    tablet.call('backup.import', { text: JSON.stringify(listeningOnly) });
    const texts = [tablet.call('backup.export').text];
    expect(phone.call('sync.merge', { texts }).hasChanges).toBe(true);
    expect(phone.call('sync.merge', { texts }).hasChanges).toBe(false);
    expect(phone.saved.words.get(original.text)).toEqual(original);
    const corrupted = structuredClone(saved);
    corrupted.words[0].listening = { reviewCount: 'no' };
    expect(phone.send('backup.import', { text: JSON.stringify(corrupted) })).toMatchObject({ ok: false, error: { code: 'invalid-backup' } });
    expect(phone.saved.words.get(original.text)).toEqual(original);
  });
});
