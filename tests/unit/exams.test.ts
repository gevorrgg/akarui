import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import type { Question } from '../../engine/questions/types.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { START } from './helpers.ts';

function student(audio = true) {
  const app = new HarnessApp(START);
  app.open(audio);
  return app;
}

function sitExam(app: HarnessApp, request: Record<string, unknown>, wrong = 0) {
  let step = app.call('session.start', request);
  const questions: Question[] = [];
  const symbols: string[] = [];
  while (step.kind === 'question') {
    expect(step.introductionCheck).toBeUndefined();
    expect(step.isRetry).toBe(false);
    expect(step.progress.answeredCount).toBe(questions.length);
    const question: Question = step.question;
    if (question.kind === 'choice') {
      expect(new Set(question.options.map(option => option.label)).size).toBe(4);
      expect(new Set(question.options.map(option => option.value)).size).toBe(4);
      expect(question.options.filter(option => option.value === question.solution)).toHaveLength(1);
    }
    if (question.kind === 'drawing') {
      expect(question.guidance).toBe('none');
      expect(step.drawing.allowsHints).toBe(false);
    }
    if (question.kind === 'word-drawing') {
      for (const [position] of question.parts.filter(part => part.isDrawn).entries()) {
        expect(app.call('drawing.start', { position })).toMatchObject({ allowsHints: false, mode: 'when-finished' });
      }
    }
    questions.push(question);
    symbols.push(...(question.kind === 'pairing' ? question.pairs.map(pair => pair.symbol) : [question.symbol]));
    app.now += 3000;
    const feedback = app.call('session.answer', questions.length <= wrong
      ? { hasGivenUp: true } : { answer: getPerfectAnswer(question), milliseconds: 3000 });
    expect(feedback.isPassed).toBe(questions.length > wrong);
    expect(feedback.canBeOverruled).toBe(false);
    step = app.call('session.continue');
    if (questions.length > 500) throw Error('Exam never ended.');
  }
  expect(step.kind).toBe('summary');
  expect(step.summary.exam.questionCount).toBe(questions.length);
  return { questions, symbols, result: step.summary.exam, summary: step.summary };
}

describe('Cards assessments', () => {
  test.each(['hiragana', 'katakana', 'kanji'])('All covers each %s target once, including after reopening', script => {
    const app = student();
    app.open();
    const scope = { script, level: 5 };
    const shelf = app.call('browse', scope).tiles.map((tile: any) => tile.symbol).sort();
    const options = app.call('exam.options', scope);
    expect(options.mode).toBe('mixed');
    expect(options.count).toBe(shelf.length);
    const { symbols, result, questions } = sitExam(app, { exam: { ...scope, questionCount: 0 }, seed: 37 });
    expect(symbols.sort()).toEqual(shelf);
    expect(result.skills.map((skill: any) => skill.name).sort()).toEqual(['Listening', 'Matching', 'Reading', 'Recognition', 'Writing']);
    expect(result.scoreText).toBe('100%');
    expect(new Set(questions.map(question => question.kind))).toEqual(new Set(['choice', 'typing', 'drawing', 'pairing']));
    expect(app.saved.reviews).toEqual([]);
    expect(app.saved.characters.size).toBe(0);
    expect(app.call('home')).toMatchObject({ script: 'hiragana', hasStarted: false, today: { answerCount: 0 } });
  });

  test.each([5, 4, 3, 2, 1, 0])('even distractors stay in the current kanji level %i', level => {
    const app = student();
    const scope = { script: 'kanji', level, filter: 'unseen' };
    const shelf = new Set(app.call('browse', scope).tiles.map((tile: any) => tile.symbol));
    const { questions, symbols } = sitExam(app, { exam: { ...scope, questionCount: 17 }, seed: 407 });
    expect(questions).toHaveLength(17);
    expect(new Set(symbols).size).toBe(symbols.length);
    for (const symbol of symbols) expect(shelf.has(symbol)).toBe(true);
    for (const question of questions) {
      if (question.kind === 'choice') {
        for (const option of question.options) expect(shelf.has(option.symbol)).toBe(true);
      }
    }
    expect(app.call('browse', scope).lastExamText).toBe('Last exam: 100%');
    expect(app.call('browse', { ...scope, filter: 'all' }).lastExamText).toBe('');
  });

  test('respects the current filter, audio availability and insufficient material for a board or four choices', () => {
    const app = student(false);
    app.call('character.mark-known', { symbol: 'あ' });
    const scope = { script: 'hiragana', filter: 'studying' };
    const options = app.call('exam.options', scope);
    expect(options.count).toBe(1);
    expect(options.modes.map((mode: any) => mode.value)).not.toContain('listening');
    expect(options.modes.map((mode: any) => mode.value)).not.toContain('matching');
    const exam = { ...scope, mode: 'recognition', questionCount: 0 };
    const { questions, symbols } = sitExam(app, { exam });
    expect(symbols).toEqual(['あ']);
    expect(questions[0].kind).toBe('typing');
    for (const questionCount of [-1, 10001, 1.5]) {
      expect(app.send('session.start', { exam: { ...exam, questionCount } }).ok).toBe(false);
    }
  });

  test.each([
    ['hiragana', 'を', 'o'], ['hiragana', 'ぢ', 'di'], ['katakana', 'ヅ', 'du'],
    ['kanji', '本', 'もと'], ['kanji', '食', 'た'],
  ])('a %s reading exam accepts the alternate spelling or reading of %s', (script, symbol, answer) => {
    const app = student();
    app.call('character.mark-known', { symbol });
    const exam = { script, level: 5, filter: 'studying', mode: 'reading', questionCount: 1 };
    const step = app.call('session.start', { exam });
    expect(step.question).toMatchObject({ kind: 'typing', symbol });
    expect(app.call('session.answer', { answer }).isPassed).toBe(true);
    expect(app.call('session.continue').summary.exam.scoreText).toBe('100%');
  });

  test('a reading of the right kanji that was not spoken does not pass dictation', () => {
    const app = student();
    app.call('character.mark-known', { symbol: '本' });
    const exam = { script: 'kanji', level: 5, filter: 'studying', mode: 'listening', questionCount: 1 };
    expect(app.call('session.start', { exam }).question).toMatchObject({ kind: 'typing', prompt: { kind: 'audio', speech: 'ホン' } });
    expect(app.call('session.answer', { answer: 'もと' }).isPassed).toBe(false);
  });

  test.each(['reading', 'listening'])('no %s option competes with another card’s rare reading', mode => {
    const app = student();
    // 何 also has カ (火), 山 also has セン (川). This set cannot make a fair four-way choice.
    for (const symbol of '何火山川') app.call('character.mark-known', { symbol });
    const exam = { script: 'kanji', level: 5, filter: 'studying', mode, questionCount: 0 };
    const { questions } = sitExam(app, { exam, seed: 2 });
    expect(questions).toHaveLength(4);
    expect(questions.every(question => question.kind === 'typing')).toBe(true);
  });

  test.each([['hiragana', 'じずぢづ'], ['katakana', 'ジズヂヅ']])('writing in %s distinguishes voiced rows without showing a model', (script, signs) => {
    const app = student();
    for (const symbol of signs) app.call('character.mark-known', { symbol });
    const exam = { script, filter: 'studying', mode: 'writing', questionCount: 0 };
    const { questions } = sitExam(app, { exam, seed: 8 });
    expect(questions).toHaveLength(4);
    for (const question of questions) {
      const row = signs.indexOf(question.symbol) < 2 ? 'Za' : 'Da';
      expect(question).toMatchObject({ kind: 'drawing', prompt: { note: script + ' · ' + row + ' row' } });
    }
  });

  test('indistinguishable kanji variants are assessed without asking which one to draw', () => {
    const app = student();
    for (const symbol of '祐佑') app.call('character.mark-known', { symbol });
    const scope = { script: 'kanji', level: 1, filter: 'studying' };
    const options = app.call('exam.options', scope);
    expect(options.count).toBe(2);
    expect(options.modes.map((mode: { value: string }) => mode.value)).not.toContain('writing');
    const { symbols } = sitExam(app, { exam: { ...scope, mode: 'mixed', questionCount: 0 }, seed: 3 });
    expect(symbols.sort()).toEqual(['祐', '佑'].sort());
  });

  test('scores only the first matching attempt and records the chosen translation', () => {
    const app = student();
    const exam = { script: 'katakana', mode: 'matching', questionCount: 1 };
    const { question } = app.call('session.start', { exam, seed: 90 });
    const [first, other] = question.pairs;
    app.call('session.answer', { answer: { mistakenIds: [first.id], mistakenAnswers: { [first.id]: other.right } } });
    const { summary } = app.call('session.continue');
    expect(summary.exam.scoreText).toBe('0%');
    expect(summary.exam.mistakes).toEqual([{ symbol: first.symbol, correct: first.right, answer: other.right }]);
    expect(app.saved.general?.confusions[first.symbol][other.symbol]).toBe(1);
    const practice = app.call('session.start', { examMistakes: true });
    expect(practice.card.symbol).toBe(first.symbol);
    expect(app.call('session.continue').introductionCheck).toBe('guided');
  });

  test('Mixed All compares equal scopes across different board counts, not fixed-length exams', () => {
    const app = student();
    for (const symbol of 'あいうえお') app.call('character.mark-known', { symbol });
    const exam = { script: 'hiragana', filter: 'studying', mode: 'mixed', questionCount: 0 };
    const first = sitExam(app, { exam, seed: 1 }, 1);
    const second = sitExam(app, { retake: true, seed: 2 });
    expect(second.symbols.sort()).toEqual(first.symbols.sort());
    expect(second.questions.length).not.toBe(first.questions.length);
    const improvement = 100 - Math.round(100 * first.result.rightCount / first.questions.length);
    expect(second.result.changeText).toBe('+' + improvement + ' pp');

    const fixed = sitExam(app, { exam: { ...exam, questionCount: second.questions.length }, seed: 2 });
    expect(fixed.result.changeText).toBe('');
    const backup = JSON.parse(app.call('backup.export').text);
    const restored = student();
    restored.call('backup.import', { text: JSON.stringify(backup) });
    expect(restored.call('statistics').examHistory).toEqual(app.call('statistics').examHistory);

    // Older backups cannot distinguish All from a fixed-length exam of that size.
    for (const entry of backup.general.exams) delete entry.coversAll;
    restored.call('backup.import', { text: JSON.stringify(backup) });
    expect(restored.call('statistics').examHistory[0].changeText).toBe('0 pp');
    expect(restored.call('statistics').examHistory[1].changeText).toBe('');
    backup.general.exams[0].coversAll = 'true';
    expect(restored.send('backup.import', { text: JSON.stringify(backup) })).toMatchObject({ ok: false, error: { code: 'invalid-backup' } });
  });

  test('an aborted exam is not completed; retaking reshuffles but preserves settings and compares only like scores', () => {
    const app = student();
    const exam = { script: 'katakana', mode: 'reading', questionCount: 10 };
    app.call('session.start', { exam });
    app.call('session.close');
    expect(app.call('statistics').examHistory).toEqual([]);
    const first = sitExam(app, { exam, seed: 31 }, 2);
    expect(first.summary.durationText).toBe('30 s');
    expect(first.result).toMatchObject({ scoreText: '80%', rightCount: 8, changeText: '' });
    expect(first.result.mistakes).toHaveLength(2);
    const second = sitExam(app, { retake: true, seed: 32 }, 1);
    expect(second.symbols).not.toEqual(first.symbols);
    expect(second.result).toMatchObject({ scoreText: '90%', changeText: '+10 pp' });
    expect(app.open().script).toBe('hiragana');
    expect(app.call('exam.options', { script: 'katakana' })).toMatchObject({ mode: 'reading', questionCount: 10 });
    expect(app.call('browse', { script: 'katakana' }).lastExamText).toBe('Last exam: 90%');
    expect(app.call('browse', { script: 'hiragana' }).lastExamText).toBe('');
    expect(sitExam(app, { exam: { ...exam, questionCount: 5 } }).result.changeText).toBe('');
    const { text } = app.call('backup.export');
    const restored = student();
    restored.call('backup.import', { text });
    expect(restored.call('statistics').examHistory).toEqual(app.call('statistics').examHistory);
    const secondDevice = student();
    secondDevice.now += DAY;
    secondDevice.call('sync.merge', { texts: [text, text] });
    expect(secondDevice.call('statistics').examHistory).toHaveLength(3);
    expect(secondDevice.call('sync.merge', { texts: [text] }).hasChanges).toBe(false);
    expect(secondDevice.saved.characters.size).toBe(0);
  });
});

describe('Vocabulary assessments', () => {
  test('uses the saved intersection, checks all without paging, retakes and practises only mistakes', () => {
    const app = student();
    const texts = ['学校', '大学', '学生', '日本', '先生', '美しい'];
    for (const text of texts) app.call('marks.set', { id: 'word:' + text, field: 'saved', value: true });
    const scope = { script: 'words', filter: 'unseen', savedOnly: true, limit: 1 };
    expect(app.call('browse', scope).entries).toHaveLength(1);
    expect(app.call('exam.options', { ...scope, search: '学' }).count).toBe(3);
    const options = app.call('exam.options', scope);
    expect(options.count).toBe(texts.length);
    expect(options.modes.map((choice: any) => choice.value)).toEqual(['mixed', 'recognition', 'reading', 'writing', 'listening', 'matching']);
    const before = structuredClone(app.saved);
    const attempt = sitExam(app, { exam: { ...scope, mode: 'mixed', questionCount: 0 }, seed: 171 }, 1);
    const seen = attempt.questions.flatMap(question => question.kind === 'pairing' ? question.pairs.map(pair => pair.id) : question.wordText!);
    expect(seen.sort()).toEqual(texts.toSorted());
    expect(attempt.summary.missedSymbols).toEqual([]);
    expect(attempt.summary.missedWords.length).toBeGreaterThan(0);
    expect(attempt.result.mistakes.map((miss: any) => miss.wordId)).toEqual(attempt.summary.missedWords.map((text: string) => 'word:' + text));
    expect(app.saved.words).toEqual(before.words);
    expect(app.saved.characters).toEqual(before.characters);
    expect(app.saved.general!.settings.study).toEqual(before.general!.settings.study);
    expect(app.saved.general!.days).toEqual(before.general!.days);
    expect(app.saved.reviews).toEqual([]);
    const repeat = sitExam(app, { retake: true, seed: 212 }, 1);
    expect(repeat.result.changeText).toContain('pp');
    const first = app.call('session.start', { examMistakes: true });
    expect(repeat.summary.missedWords).toContain(first.word.text);
    app.call('session.close');
    app.open();
    expect(app.call('browse', scope).lastExamText).toContain('Last exam:');
    expect(app.call('browse', { ...scope, savedOnly: false }).lastExamText).toBe('');
    expect(app.saved.general!.exams).toHaveLength(2);
  });

  test.each(['recognition', 'reading', 'writing', 'listening', 'matching'])('runs a scoped %s exam without teaching the words', mode => {
    const app = student();
    const scope = { script: 'words', search: '学', mode, questionCount: 9 };
    const { questions, result } = sitExam(app, { exam: scope, seed: 3 });
    expect(questions).toHaveLength(9);
    expect(result.scoreText).toBe('100%');
    expect(result.skills).toHaveLength(1);
    expect(questions.every(question => question.wordText?.includes('学'))).toBe(true);
    expect(app.saved.words.size).toBe(0);
  });

  test('a lone unknown word needs neither four invented choices nor an audio-only mode without a voice', () => {
    const app = student(false);
    const scope = { script: 'words', search: 'utsukushii' };
    const options = app.call('exam.options', scope);
    expect(options.count).toBe(1);
    expect(options.modes.map((choice: any) => choice.value)).not.toContain('listening');
    expect(options.modes.map((choice: any) => choice.value)).not.toContain('matching');
    expect(sitExam(app, { exam: { ...scope, mode: 'recognition', questionCount: 0 } }).questions[0].kind).toBe('typing');
    expect(app.send('session.start', { exam: { ...scope, savedOnly: true } }).ok).toBe(false);
  });
});
