/** A running session: follows the plan, introduces new characters and asks missed ones again. */
import type { Character } from '../content/types.ts';
import { formatInterval } from '../core/dates.ts';
import type { AnswerRecord, SkillReview } from '../core/Learner.ts';
import { getNextReviewTime, getRecallChance, isDue, updateMemory, type Rating } from '../core/memory.ts';
import { SKILL_NAMES, type Skill } from '../core/skills.ts';
import type { Exercise } from '../exercises/types.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import { PASSING_SCORE, type Evaluation, type Question } from '../questions/types.ts';
import { Scheduler, type ChosenQuestion, type RetryRequest, type Slot, type TrainingOptions } from './Scheduler.ts';

export interface IntroductionStep {
  kind: 'introduction';
  character: Character;
}

export interface QuestionStep {
  kind: 'question';
  exercise: Exercise;
  question: Question;
  isRetry: boolean;
  /** Why this character came up now, in plain words. */
  reason: string;
}

export type SessionStep = IntroductionStep | QuestionStep | { kind: 'end' };

export interface SessionResult {
  symbol: string;
  skill: Skill;
  exercise: Exercise;
  isCorrect: boolean;
  isRetry: boolean;
}

export interface SessionProgress {
  answeredCount: number;
  totalCount: number;
}

interface PendingRetry extends RetryRequest {
  afterAnswerCount: number;
}

const QUESTIONS_BETWEEN_INTRODUCTIONS = 3;

export class Session {
  readonly scheduler: Scheduler;
  readonly results: SessionResult[] = [];
  readonly introducedCharacters: Character[] = [];
  private readonly waitingCharacters: Character[];
  private readonly plan: Slot[];
  private readonly plannedCount: number;
  private position = 0;
  private skippedCount = 0;
  private askedRetryCount = 0;
  private questionsSinceIntroduction = QUESTIONS_BETWEEN_INTRODUCTIONS;
  private pendingRetries: PendingRetry[] = [];

  constructor(options: TrainingOptions, questionCount: number = options.profile.questionCount) {
    this.scheduler = new Scheduler(options);
    this.waitingCharacters = this.scheduler.chooseNewCharacters();
    this.plan = this.scheduler.createPlan(questionCount);
    this.plannedCount = this.plan.length;
  }

  get progress(): SessionProgress {
    const retryCount = this.askedRetryCount + this.pendingRetries.length;

    return {
      answeredCount: this.results.length,
      totalCount: this.plannedCount - this.skippedCount + retryCount,
    };
  }

  private get isPlanFinished(): boolean {
    return this.position >= this.plan.length;
  }

  getNextStep(): SessionStep {
    if (this.shouldIntroduceCharacter()) {
      return this.introduceNextCharacter();
    }

    return this.askDueRetry() ?? this.askNextPlannedQuestion() ?? this.askDueRetry() ?? { kind: 'end' };
  }

  private shouldIntroduceCharacter(): boolean {
    const hasWaitingCharacter = this.waitingCharacters.length > 0;
    const hasHadEnoughPractice = this.questionsSinceIntroduction >= QUESTIONS_BETWEEN_INTRODUCTIONS;
    const hasTooFewCharacters = this.scheduler.pool.length < 2;

    return hasWaitingCharacter && !this.isPlanFinished && (hasHadEnoughPractice || hasTooFewCharacters);
  }

  private introduceNextCharacter(): IntroductionStep {
    const character = this.waitingCharacters.shift()!;
    this.scheduler.learner.introduce(character.symbol, this.scheduler.getNow());
    this.scheduler.addToPool(character);
    this.introducedCharacters.push(character);
    this.questionsSinceIntroduction = 0;

    return { kind: 'introduction', character };
  }

  private askDueRetry(): QuestionStep | null {
    const dueRetry = this.pendingRetries.find(retry => {
      return retry.afterAnswerCount <= this.results.length || this.isPlanFinished;
    });

    if (!dueRetry) {
      return null;
    }

    this.pendingRetries = this.pendingRetries.filter(retry => retry !== dueRetry);
    const chosen = this.scheduler.chooseRetry(dueRetry);

    if (!chosen) {
      return this.askDueRetry();
    }

    this.askedRetryCount += 1;

    return this.createQuestionStep(chosen, true);
  }

  private askNextPlannedQuestion(): QuestionStep | null {
    while (!this.isPlanFinished) {
      const slot = this.plan[this.position];
      this.position += 1;
      const chosen = this.scheduler.chooseQuestion(slot) ?? this.chooseFromAnotherCategory(slot);

      if (chosen) {
        return this.createQuestionStep(chosen, false);
      }

      this.skippedCount += 1;
    }

    return null;
  }

  private chooseFromAnotherCategory(slot: Slot): ChosenQuestion | null {
    const weights = this.scheduler.getCategoryWeights();
    const otherCategories = [...weights.keys()].filter(category => {
      return category !== slot.category && weights.get(category)! > 0;
    });

    for (const category of this.scheduler.random.shuffle(otherCategories)) {
      const chosen = this.scheduler.chooseQuestion({ category });

      if (chosen) {
        return chosen;
      }
    }

    return null;
  }

  private createQuestionStep(chosen: ChosenQuestion, isRetry: boolean): QuestionStep {
    this.scheduler.noteAsked(chosen);
    this.questionsSinceIntroduction += 1;
    const { exercise, question } = chosen;
    const reason = isRetry ? 'You missed this a moment ago.' : this.explainChoice(question);

    return { kind: 'question', exercise, question, isRetry, reason };
  }

  private explainChoice({ symbol, skill }: Question): string {
    const { learner, getNow } = this.scheduler;
    const memory = learner.getMemory(symbol, skill);
    const skillName = SKILL_NAMES[skill];
    const now = getNow();

    if (!memory) {
      return `${skillName} of ${symbol} has not been practised yet.`;
    }

    if (!memory.wasLastAnswerCorrect) {
      return `${skillName} of ${symbol} was missed last time.`;
    }

    if (isDue(memory, learner.reviewPolicy, now)) {
      const recallPercentage = Math.round(getRecallChance(memory, now) * 100);

      return `Due for review: about ${recallPercentage}% likely to be remembered now.`;
    }

    const timeUntilDue = getNextReviewTime(memory, learner.reviewPolicy) - now;

    return `Extra practice of a weaker skill. Its review is due ${formatInterval(timeUntilDue)}.`;
  }

  // Answers

  /** What the memory model takes from an answer unless the learner decides otherwise. */
  suggestRating(step: QuestionStep, evaluation: Evaluation, milliseconds: number): Rating {
    return this.rateScore(step.exercise, evaluation.score, milliseconds);
  }

  private rateScore(exercise: Exercise, score: number, milliseconds: number): Rating {
    if (score < PASSING_SCORE) {
      return 'again';
    }

    if (score < 0.85) {
      return 'hard';
    }

    const { answerCount, totalMilliseconds } = this.scheduler.learner.getExerciseStatistics(exercise.id);
    const usualMilliseconds = totalMilliseconds / Math.max(1, answerCount);
    const isWellMeasured = answerCount > 5;
    const isUnaided = exercise.answerMode === 'recall';
    const isQuick = isUnaided && isWellMeasured && milliseconds < usualMilliseconds * 0.6;

    return isQuick ? 'easy' : 'good';
  }

  /** How long until the tested skill would be due again after this rating. */
  predictNextInterval(step: QuestionStep, rating: Rating): number {
    const { learner, getNow } = this.scheduler;
    const { question, exercise } = step;
    const now = getNow();
    const memory = learner.getMemory(question.symbol, question.skill);
    const isUnaided = exercise.answerMode === 'recall';
    const event = { rating, reviewedAt: now, evidence: exercise.evidence, isUnaided, exerciseId: exercise.id };
    const updatedMemory = updateMemory(memory, event);

    return getNextReviewTime(updatedMemory, learner.reviewPolicy) - now;
  }

  /** Called when the learner moves on, so that a changed rating is taken into account. */
  recordAnswer(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number): void {
    const { exercise, question } = step;
    const { learner, library, getNow } = this.scheduler;
    const isCorrect = rating !== 'again';
    const wasOverruled = isCorrect && !isPassed(evaluation);
    const score = wasOverruled ? 1 : evaluation.score;
    const reviews = [
      ...this.createTestedReviews(step, evaluation, rating, milliseconds),
      ...this.createSupportingReviews(step, score, rating),
    ];

    const record: AnswerRecord = {
      exerciseId: exercise.id,
      reviews,
      isCorrect,
      milliseconds,
      traps: isCorrect ? [] : evaluation.traps,
      confusions: isCorrect ? [] : evaluation.confusions,
      answeredAt: getNow(),
    };

    learner.recordAnswer(record, symbol => this.scheduler.getPracticedSkills(library.get(symbol)).length);

    const { symbol, skill } = question;
    this.results.push({ symbol, skill, exercise, isCorrect, isRetry: step.isRetry });

    if (!isCorrect) {
      this.planRetry(step, reviews);
    }
  }

  private createTestedReviews(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number): SkillReview[] {
    const { exercise, question } = step;
    const { evidence } = exercise;
    const isUnaided = exercise.answerMode === 'recall';
    const mainReview: SkillReview = {
      symbol: question.symbol,
      skill: question.skill,
      score: evaluation.score,
      rating,
      evidence,
      isUnaided,
      isSupporting: false,
    };

    if (evaluation.characterResults.length === 0) {
      return [mainReview];
    }

    const reviews = evaluation.characterResults.map((result): SkillReview => {
      return { ...result, rating: this.rateScore(exercise, result.score, milliseconds), evidence, isUnaided, isSupporting: false };
    });

    // The learner's own rating is about the character in question.
    return reviews.map(review => {
      const isMainReview = review.symbol === question.symbol && review.skill === question.skill;
      const isRemembered = review.score >= PASSING_SCORE;

      return isMainReview && isRemembered && rating !== 'again' ? { ...review, rating } : review;
    });
  }

  private createSupportingReviews(step: QuestionStep, score: number, rating: Rating): SkillReview[] {
    const { exercise, question } = step;

    if (rating === 'again') {
      return [];
    }

    const { library } = this.scheduler;
    const applicableSkills = library.getSkills(library.get(question.symbol));
    const supportingSkills = Object.entries(exercise.supportingSkills ?? {}) as [Skill, number][];
    const relevantSkills = supportingSkills.filter(([skill]) => {
      return skill !== question.skill && applicableSkills.includes(skill);
    });

    return relevantSkills.map(([skill, weight]) => ({
      symbol: question.symbol,
      skill,
      score,
      rating,
      evidence: weight * exercise.evidence,
      isUnaided: false,
      isSupporting: true,
    }));
  }

  private planRetry({ exercise, question }: QuestionStep, reviews: SkillReview[]): void {
    const { questionsBeforeRetry } = this.scheduler.learner.settings.study;
    const retryCount = this.askedRetryCount + this.pendingRetries.length;
    const mostRetries = Math.ceil(this.plannedCount / 2);
    const canRetry = questionsBeforeRetry > 0 && retryCount < mostRetries;

    if (!canRetry) {
      return;
    }

    const missedReview = reviews.find(review => review.rating === 'again' && this.scheduler.learner.isIntroduced(review.symbol));
    const { symbol, skill } = missedReview ?? question;
    const isAlreadyPlanned = this.pendingRetries.some(retry => retry.symbol === symbol && retry.skill === skill);

    if (!isAlreadyPlanned) {
      const afterAnswerCount = this.results.length + questionsBeforeRetry;
      this.pendingRetries.push({ symbol, skill, failedExerciseId: exercise.id, afterAnswerCount });
    }
  }

  /** Follows up a new character the learner already knew. */
  markAsKnown(character: Character): void {
    const { learner, library, getNow } = this.scheduler;
    learner.markAsKnown(character.symbol, library.getSkills(character), getNow());
    this.questionsSinceIntroduction = QUESTIONS_BETWEEN_INTRODUCTIONS;
  }
}

/** Questions of one kind, for trying out an exercise. Every kana counts as known. Nothing is recorded. */
export function createTrial(options: TrainingOptions, exercise: Exercise): () => ChosenQuestion | null {
  const scheduler = new Scheduler(options);
  const { script } = options.learner.settings.study;
  const trialScript = exercise.scripts.includes(script) ? script : exercise.scripts[0];
  const { library, random } = scheduler;
  const allCharacters = trialScript === 'kanji' ? library.getLoadedKanji() : library.getKana(trialScript);
  const knownCharacters = scheduler.pool.filter(character => character.script === trialScript);
  const easiestCharacters = random.shuffle(allCharacters.slice(0, 80));
  const kana = [...library.getKana('hiragana'), ...library.getKana('katakana')];
  const kanaSymbols = kana.map(({ symbol }) => symbol);
  const candidates = [...new Set([...random.shuffle(knownCharacters), ...easiestCharacters])];

  return () => {
    for (const character of candidates) {
      const skill = random.pick(exercise.targetSkills);
      const context = scheduler.createContext();
      kanaSymbols.forEach(symbol => context.knownSymbols.add(symbol));
      const question = exercise.generate(context, character, { skill, difficulty: 0.4 });

      if (question) {
        // Move this character to the back, so that the next question is about another one.
        candidates.splice(candidates.indexOf(character), 1);
        candidates.push(character);

        return { exercise, question };
      }
    }

    return null;
  };
}
