import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { DAY } from '../../engine/core/dates.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { evaluateAnswer, evaluateGivingUp, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { choosePracticeWords } from '../../engine/training/practiceWords.ts';
import { Session, type QuestionStep } from '../../engine/training/Session.ts';
import type { TrainingOptions } from '../../engine/training/trainingOptions.ts';
import { WordPractice } from '../../engine/training/WordPractice.ts';
import { createLearner, loadLibrary, START } from './helpers.ts';

let library: ContentLibrary;
beforeAll(async () => {
  library = await loadLibrary([5, 4, 3]);
});

function studyWithKnownSigns(symbols: string, newPerDay = 10): TrainingOptions {
  const learner = createLearner({ script: 'kanji', levels: [5, 4, 3], newPerDay });
  for (const symbol of symbols) learner.markAsKnown(symbol, library.getSkills(library.get(symbol)), START);
  return { learner, library, profile: learner.activeProfile, random: new RandomSource(1), getNow: () => START + DAY, hasAudio: true };
}

function finishSession(session: Session): QuestionStep[] {
  const questions: QuestionStep[] = [];
  for (let step = session.getNextStep(); step.kind !== 'end'; step = session.getNextStep()) {
    if (step.kind !== 'question') continue;
    questions.push(step);
    session.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
  }
  return questions;
}

describe('kanji the learner marked as known', () => {
  test('skipping an introduction also removes the kanji from the mix and spare practice', () => {
    const options = studyWithKnownSigns('');
    const session = new Session({ ...options, onlySymbols: ['一', '二', '三'] });
    const first = session.getNextStep();
    if (first.kind !== 'introduction') throw new Error('Expected the first card.');
    session.markAsKnown(first.character);
    const questions = finishSession(session);
    const mix = questions.find(step => step.introductionCheck === 'mix')?.question;
    if (mix?.kind !== 'pairing') throw new Error('Expected a mixed check.');
    expect(mix.pairs.map(pair => pair.symbol).sort()).toEqual(['二', '三'].sort());
    expect(questions.some(step => !step.introductionCheck)).toBe(true);
    expect(questions.some(step => step.question.symbol === first.character.symbol)).toBe(false);
    expect(options.learner.getMemory(first.character.symbol, 'meaning')?.lastExerciseId).toBe('');
  });

  test('a reminder marked known cancels the standalone question already waiting behind it', () => {
    const options = studyWithKnownSigns('');
    options.learner.introduce('水', START);
    const profile = { ...options.profile, exactQuestionCounts: { 'type-meaning': 3 } };
    const session = new Session({ ...options, profile, onlySymbols: ['水'] });
    const reminder = session.getNextStep();
    if (reminder.kind !== 'introduction') throw new Error('Expected a reminder card.');
    session.markAsKnown(reminder.character);
    expect(session.getNextStep().kind).toBe('end');
    expect(session.progress).toEqual({ answeredCount: 0, totalCount: 0 });
  });

  test('an earlier mark skips filler without cancelling scheduled reviews or targeted practice', () => {
    const options = studyWithKnownSigns('水', 0);
    options.profile = { ...options.profile, enabledSkills: ['meaning'] };
    const before = structuredClone(options.learner.getProgress('水'));
    expect(new Session(options).getNextStep().kind).toBe('end');
    expect(options.learner.getProgress('水')).toEqual(before);
    const meaningQuestion = { kind: 'question', question: { symbol: '水', skill: 'meaning' } };
    expect(new Session({ ...options, onlySymbols: ['水'] }).getNextStep()).toMatchObject(meaningQuestion);
    expect(new Session({ ...options, includesExtraExercises: true }).getNextStep()).toMatchObject(meaningQuestion);
    expect(new Session({ ...options, getNow: () => START + 30 * DAY }).getNextStep()).toMatchObject(meaningQuestion);

    const practice = new Session({ ...options, onlySymbols: ['水'] });
    const question = practice.getNextStep();
    if (question.kind !== 'question') throw new Error('Expected deliberate practice.');
    practice.recordAnswer(question, evaluateGivingUp(), 'again', 5000, true);
    expect(new Session(options).getNextStep()).toMatchObject(meaningQuestion);
  });
});

/** The immediate check rehearses the card. Only the next question can schedule a correction. */
function firstGradedWordQuestion(practice: WordPractice): QuestionStep {
  const check = practice.getNextStep();
  if (check.kind !== 'question' || check.introductionCheck !== 'single') throw new Error('Expected an ungraded word check.');
  practice.recordAnswer(check, evaluateAnswer(check.question, getPerfectAnswer(check.question)), 'good', 5000);
  expect(practice.results).toHaveLength(0);
  const question = practice.getNextStep();
  if (question.kind !== 'question' || question.introductionCheck) throw new Error('Expected a graded word question.');
  return question;
}

describe('words with known kanji', () => {
  test('Learn and Words favour compounds and okurigana over isolated signs', () => {
    const options = studyWithKnownSigns('一二三四五六七八九十');
    const automatic = new Session(options).newMaterial.words;
    const quick = choosePracticeWords(options, 20).map(entry => entry.word);
    for (const batch of [automatic, quick]) {
      expect(batch.length).toBeGreaterThan(1);
      expect(batch.every(word => word.text.length > 1)).toBe(true);
    }
    const adjective = studyWithKnownSigns('美しい');
    expect(new Session(adjective).newMaterial.words[0].text).toBe('美しい');
    expect(choosePracticeWords(adjective, 20)[0].word.text).toBe('美しい');
  });

  test('a repeated kanji forms a new word; answering it does not change the known sign', () => {
    const options = studyWithKnownSigns('九');
    const before = structuredClone(options.learner.getProgress('九'));
    const practice = new WordPractice(options, 1);
    expect(practice.getNextStep()).toMatchObject({ kind: 'word-introduction', word: { text: '九九' } });
    expect(options.learner.getWordProgress('九九')).toBeUndefined();
    const step = firstGradedWordQuestion(practice);
    expect(step.question.wordText).toBe('九九');
    practice.recordAnswer(step, evaluateAnswer(step.question, getPerfectAnswer(step.question)), 'good', 5000);
    expect(options.learner.getWordProgress('九九')).toBeDefined();
    expect(options.learner.getProgress('九')).toEqual(before);
  });

  test('single signs remain available as fallbacks, explicit choices and corrections', () => {
    expect(choosePracticeWords(studyWithKnownSigns('水'), 20)[0].word.text).toBe('水');
    const options = studyWithKnownSigns('一二三四五六七八九十');
    const practice = new WordPractice(options, 20, ['九']);
    expect(practice.getNextStep()).toMatchObject({ kind: 'word-introduction', word: { text: '九' } });
    const step = firstGradedWordQuestion(practice);
    expect(step.question.wordText).toBe('九');
    practice.recordAnswer(step, evaluateGivingUp(), 'again', 5000);
    expect(choosePracticeWords(options, 20)[0].word.text).toBe('九');
  });
});
