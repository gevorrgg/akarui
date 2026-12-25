/** What an answer says about memory: its rating, and which memories it counts for. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { AnswerRecord, Learner, SkillReview } from '../core/Learner.ts';
import type { WordReview } from '../core/LearnedWords.ts';
import type { Rating } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import type { Exercise } from '../exercises/types.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import { PASSING_SCORE, type Evaluation, type Question } from '../questions/types.ts';
import type { ChosenQuestion } from './QuestionPicker.ts';

const GOOD_SCORE = 0.85;
/** Speed says something only once the learner's usual speed is known. */
const FEWEST_ANSWERS_TO_JUDGE_SPEED = 6;
const QUICK_SHARE_OF_USUAL_TIME = 0.6;

function rateScore(learner: Learner, exercise: Exercise, score: number, milliseconds: number): Rating {
  if (score < PASSING_SCORE) {
    return 'again';
  }

  if (score < GOOD_SCORE) {
    return 'hard';
  }

  const { answerCount, totalMilliseconds } = learner.getExerciseStatistics(exercise.id);
  const usualMilliseconds = totalMilliseconds / Math.max(1, answerCount);
  const isUnaided = exercise.answerMode === 'recall';
  const isWellMeasured = answerCount >= FEWEST_ANSWERS_TO_JUDGE_SPEED;
  const isQuick = isUnaided && isWellMeasured && milliseconds < usualMilliseconds * QUICK_SHARE_OF_USUAL_TIME;

  return isQuick ? 'easy' : 'good';
}

/** What the memory model takes from an answer. An answer the learner insists was right counts as "good". */
export function suggestRating(learner: Learner, exercise: Exercise, evaluation: Evaluation, milliseconds: number, wasRight = false): Rating {
  const wasOverruled = wasRight && !isPassed(evaluation);

  return wasOverruled ? 'good' : rateScore(learner, exercise, evaluation.score, milliseconds);
}

export interface JudgedQuestion extends ChosenQuestion {
  evaluation: Evaluation;
  rating: Rating;
  milliseconds: number;
  answeredAt: number;
}

export function createAnswerRecord(learner: Learner, library: ContentLibrary, judged: JudgedQuestion): AnswerRecord {
  const { exercise, evaluation, rating, milliseconds, answeredAt } = judged;
  const isCorrect = rating !== 'again';

  return {
    exerciseId: exercise.id,
    // An everyday word is no character's: its kana is only a place to hang the question on.
    reviews: exercise.isAboutEverydayWords ? [] : [...createTestedReviews(learner, judged), ...createSupportingReviews(library, judged)],
    wordReview: createWordReview(judged),
    isCorrect,
    milliseconds,
    traps: isCorrect ? [] : evaluation.traps,
    confusions: isCorrect ? [] : evaluation.confusions,
    answeredAt,
  };
}

function createTestedReviews(learner: Learner, judged: JudgedQuestion): SkillReview[] {
  const { exercise, question, evaluation, rating, milliseconds } = judged;
  const shared = { evidence: exercise.evidence, isUnaided: exercise.answerMode === 'recall', isSupporting: false };
  const { symbol, skill } = question;

  if (evaluation.characterResults.length === 0) {
    return [{ symbol, skill, score: evaluation.score, rating, ...shared }];
  }

  return evaluation.characterResults.map((result): SkillReview => {
    const isMainReview = result.symbol === symbol && result.skill === skill;
    const isRemembered = result.score >= PASSING_SCORE && rating !== 'again';
    const ownRating = rateScore(learner, exercise, result.score, milliseconds);

    return { ...result, rating: isMainReview && isRemembered ? rating : ownRating, ...shared };
  });
}

/** Skills that a right answer also strengthens. A miss says something only about the skill under test. */
function createSupportingReviews(library: ContentLibrary, { exercise, question, evaluation, rating }: JudgedQuestion): SkillReview[] {
  if (rating === 'again') {
    return [];
  }

  const { symbol } = question;
  const applicableSkills = library.getSkills(library.get(symbol));
  const supportingSkills = Object.entries(exercise.supportingSkills ?? {}) as [Skill, number][];
  const score = isPassed(evaluation) ? evaluation.score : 1;

  return supportingSkills
    .map(([skill, weight]) => ({ skill: getSkillUsedInWord(library, question, skill), weight }))
    .filter(({ skill }) => skill !== question.skill && applicableSkills.includes(skill))
    .map(({ skill, weight }) => ({ symbol, skill, score, rating, evidence: weight * exercise.evidence, isUnaided: false, isSupporting: true }));
}

/** Reading 山 as やま in a word supports its kun reading, whichever kind the exercise names. */
function getSkillUsedInWord(library: ContentLibrary, { symbol, wordText }: Question, skill: Skill): Skill {
  const isReadingSkill = skill === 'onyomi' || skill === 'kunyomi';
  const readingInWord = wordText === undefined ? undefined : library.findWord(wordText)?.kanjiReadings[symbol];

  if (!isReadingSkill || !readingInWord) {
    return skill;
  }

  return readingInWord.kind === 'on' ? 'onyomi' : 'kunyomi';
}

function createWordReview({ exercise, question, rating }: JudgedQuestion): WordReview | undefined {
  if (question.wordText === undefined) {
    return undefined;
  }

  return { text: question.wordText, tested: getTestedSide(exercise), rating, evidence: exercise.evidence, isUnaided: exercise.answerMode === 'recall' };
}

function getTestedSide({ testsWordReading, isAboutEverydayWords }: Exercise): WordReview['tested'] {
  if (isAboutEverydayWords) {
    return 'meaning';
  }

  return testsWordReading ? 'reading' : null;
}
