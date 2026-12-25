/** A running session: shows new characters and words, asks block after block, and asks missed questions again. */
import type { Character, Word } from '../content/types.ts';
import type { Rating } from '../core/memory.ts';
import { sum } from '../core/numbers.ts';
import type { Skill } from '../core/skills.ts';
import type { Exercise } from '../exercises/types.ts';
import type { Evaluation, Question } from '../questions/types.ts';
import { createAnswerRecord } from './answerReviews.ts';
import { CardsToShow, type CardStep } from './CardsToShow.ts';
import { ExerciseSelection } from './ExerciseSelection.ts';
import { chooseNewMaterial } from './NewMaterial.ts';
import { QuestionPicker, type ChosenQuestion, type RetryRequest } from './QuestionPicker.ts';
import { planSession, type SessionBlock } from './SessionPlan.ts';
import { SessionScope } from './SessionScope.ts';
import { StudyAgenda } from './StudyAgenda.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export interface QuestionStep {
  kind: 'question';
  exercise: Exercise;
  question: Question;
  isRetry: boolean;
}

export type SessionStep = CardStep | QuestionStep | { kind: 'end' };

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

/** In an exercise the learner started on its own, one character may come up this often. */
const MOST_TIMES_IN_CHOSEN_EXERCISE = 3;

export class Session {
  readonly results: SessionResult[] = [];
  private readonly options: TrainingOptions;
  private readonly scope: SessionScope;
  private readonly selection: ExerciseSelection;
  private readonly agenda: StudyAgenda;
  private readonly picker: QuestionPicker;
  private readonly blocks: SessionBlock[];
  private readonly plannedCount: number;
  private readonly cards: CardsToShow;
  /** Chosen already, but waiting until the cards it needs have been shown. */
  private waitingQuestion: QuestionStep | null = null;
  private blockIndex = -1;
  private remainingInBlock = 0;
  private skippedCount = 0;
  /** Questions beyond the plan: retries, and others asked to keep a retry apart from its miss. */
  private additionalCount = 0;
  private askedRetryCount = 0;
  private pendingRetries: PendingRetry[] = [];

  constructor(options: TrainingOptions, questionCount: number = options.profile.questionCount) {
    const { library, learner, profile, random } = options;
    this.options = options;
    this.cards = new CardsToShow(library, learner);
    this.scope = new SessionScope(options);
    this.selection = new ExerciseSelection(options, this.scope.script);
    this.agenda = new StudyAgenda({
      library,
      learner,
      pool: this.scope.pool,
      canUse: exerciseId => this.selection.canPlan(exerciseId),
      isPractised: (character, skill) => this.scope.getPracticedSkills(character).includes(skill),
      includesEverydayWords: this.scope.includesEverydayWords,
      getNow: () => this.now,
    });
    this.picker = new QuestionPicker(options, this.scope, this.agenda, questionCount);

    const { scope, selection, agenda, picker } = this;
    const newMaterial = chooseNewMaterial({ library, learner, scope, selection, agenda, questionCount, now: this.now });
    const { favorsLiked } = learner.settings.exercises;
    this.blocks = planSession({ profile, scope, selection, agenda, picker, newMaterial, random, favorsLiked, questionCount });
    this.plannedCount = sum(this.blocks.map(block => block.questionCount));
  }

  private get now(): number {
    return (this.options.getNow ?? Date.now)();
  }

  get progress(): SessionProgress {
    return {
      answeredCount: this.results.length,
      totalCount: this.plannedCount - this.skippedCount + this.additionalCount + this.pendingRetries.length,
    };
  }

  /** The kinds of exercise in this session, easiest first. */
  get exercises(): Exercise[] {
    return this.blocks.map(({ exercise }) => exercise);
  }

  get introducedCharacters(): Character[] {
    return this.cards.introducedCharacters;
  }

  get introducedWords(): Word[] {
    return this.cards.introducedWords;
  }

  // Steps

  /** Asking for the next step also says that the learner went on from the card before it. */
  getNextStep(): SessionStep {
    this.confirmCardOnScreen();
    const step = this.cards.showNext() ?? this.takeWaitingQuestion() ?? this.chooseNextStep();

    return step.kind === 'question' ? this.showUnlearnedCardsFirst(step) : step;
  }

  private chooseNextStep(): SessionStep {
    return this.askDueRetry() ?? this.askPlannedQuestion() ?? this.finishRetries() ?? { kind: 'end' };
  }

  private confirmCardOnScreen(): void {
    const card = this.cards.confirmCardOnScreen(this.now);

    if (card?.kind === 'introduction') {
      const { character } = card;
      this.scope.pool.add(character);
      this.noteShown(character.symbol, [character.symbol]);
    } else if (card?.kind === 'word-introduction') {
      this.noteShown(card.word.text, [], card.word.text);
    }
  }

  private takeWaitingQuestion(): QuestionStep | null {
    const question = this.waitingQuestion;
    this.waitingQuestion = null;

    return question;
  }

  private showUnlearnedCardsFirst(step: QuestionStep): SessionStep {
    this.cards.addUnlearnedCardsFor(step.question);
    const card = this.cards.showNext();

    if (!card) {
      return step;
    }

    this.waitingQuestion = step;

    return card;
  }

  private noteShown(shown: string, changedSymbols: string[], changedWordText?: string): void {
    this.picker.noteShown(shown);
    this.agenda.refresh(changedSymbols, changedWordText);
  }

  private askPlannedQuestion(): SessionStep | null {
    while (this.remainingInBlock > 0 || this.blockIndex < this.blocks.length - 1) {
      if (this.remainingInBlock === 0) {
        this.startNextBlock();
        const card = this.cards.showNext();

        if (card) {
          return card;
        }
      }

      const chosen = this.pickForBlock(this.blocks[this.blockIndex].exercise);

      if (chosen) {
        this.remainingInBlock -= 1;

        return this.createQuestionStep(chosen, false);
      }

      this.passRemainingOn();
    }

    return null;
  }

  private startNextBlock(): void {
    this.blockIndex += 1;
    const block = this.blocks[this.blockIndex];
    this.remainingInBlock += block.questionCount;
    this.cards.addNew(block.newCharacters, [...block.newWords, ...block.newEverydayWords]);
  }

  /** The block has nothing more to ask, so the next one gets its questions. After the last one, extra practice does. */
  private passRemainingOn(): void {
    const nextBlock = this.blocks[this.blockIndex + 1];

    if (nextBlock) {
      nextBlock.questionCount += this.remainingInBlock;
    } else {
      this.skippedCount += this.remainingInBlock;
    }

    this.remainingInBlock = 0;
  }

  private pickForBlock(exercise: Exercise): ChosenQuestion | null {
    const isPlanned = this.selection.canPlan(exercise.id);
    const isChosenByLearner = this.selection.exactCounts.some(exact => exact.exercise === exercise);
    const isLastBlock = this.blockIndex === this.blocks.length - 1;
    const mostTimes = isChosenByLearner ? MOST_TIMES_IN_CHOSEN_EXERCISE : 1;
    const mayIgnoreStage = !isPlanned || isChosenByLearner;

    return (isPlanned ? this.picker.pickByStage(exercise) : null)
      ?? (mayIgnoreStage ? this.picker.pickAnything(exercise, mostTimes) : null)
      ?? (isLastBlock ? this.pickExtraPractice() : null);
  }

  /** Something from this session's kinds of exercise that was not asked yet. Tracing again would teach nothing new. */
  private pickExtraPractice(): ChosenQuestion | null {
    for (const exercise of this.exercises.toReversed()) {
      const chosen = exercise.id === 'trace' ? null : this.picker.pickAnything(exercise, 1);

      if (chosen) {
        return chosen;
      }
    }

    return null;
  }

  private createQuestionStep(chosen: ChosenQuestion, isRetry: boolean): QuestionStep {
    this.picker.noteAsked(chosen);

    return { kind: 'question', ...chosen, isRetry };
  }

  // Asking again

  private askDueRetry(): QuestionStep | null {
    const dueRetry = this.pendingRetries.find(retry => retry.afterAnswerCount <= this.results.length);

    return dueRetry ? this.askRetry(dueRetry) : null;
  }

  private askRetry(retry: PendingRetry): QuestionStep | null {
    this.pendingRetries = this.pendingRetries.filter(other => other !== retry);
    const chosen = this.picker.pickRetry(retry, this.exercises);

    if (!chosen) {
      return null;
    }

    this.askedRetryCount += 1;
    this.additionalCount += 1;

    return this.createQuestionStep(chosen, true);
  }

  /** The plan is done but misses are still waiting. Other questions keep them apart; if there are none, they come now. */
  private finishRetries(): QuestionStep | null {
    if (this.pendingRetries.length === 0) {
      return null;
    }

    const practice = this.pickExtraPractice();

    if (practice) {
      this.additionalCount += 1;

      return this.createQuestionStep(practice, false);
    }

    // Repeating the answer that was on the screen a moment ago would test nothing.
    const { lastAsked } = this.picker;
    const retry = this.pendingRetries.find(({ symbol, wordText }) => {
      return symbol !== lastAsked?.symbol || (wordText !== undefined && wordText !== lastAsked.wordText);
    });

    if (!retry) {
      this.pendingRetries = [];

      return null;
    }

    return this.askRetry(retry) ?? this.finishRetries();
  }

  private planRetry({ exercise, question }: QuestionStep, missed: { symbol: string; skill: Skill }): void {
    const { questionsBeforeRetry } = this.options.learner.settings.study;
    const retryCount = this.askedRetryCount + this.pendingRetries.length;
    const mostRetries = Math.ceil(this.plannedCount / 2);

    if (questionsBeforeRetry === 0 || retryCount >= mostRetries) {
      return;
    }

    const { symbol, skill } = missed;
    const wordText = exercise.testsWordReading || exercise.testsWordMeaning || exercise.isAboutEverydayWords ? question.wordText : undefined;
    const isAlreadyPlanned = this.pendingRetries.some(retry => {
      return retry.symbol === symbol && retry.skill === skill && retry.wordText === wordText;
    });

    if (!isAlreadyPlanned) {
      const afterAnswerCount = this.results.length + questionsBeforeRetry;
      this.pendingRetries.push({ symbol, skill, wordText, failedExercise: exercise, afterAnswerCount });
    }
  }

  // Answers

  recordAnswer(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number): void {
    const { exercise, question } = step;
    const { learner, library } = this.options;
    const record = createAnswerRecord(learner, library, { exercise, question, evaluation, rating, milliseconds, answeredAt: this.now });

    learner.recordAnswer(record, symbol => this.scope.getPracticedSkills(library.get(symbol)).length);
    this.agenda.refresh(new Set([question.symbol, ...record.reviews.map(({ symbol }) => symbol)]), question.wordText);

    const { symbol, skill } = question;
    this.results.push({ symbol, skill, exercise, isCorrect: record.isCorrect, isRetry: step.isRetry });

    if (!record.isCorrect) {
      const missedReview = record.reviews.find(review => review.rating === 'again' && learner.isIntroduced(review.symbol));
      this.planRetry(step, missedReview ?? question);
    }
  }

  /** The learner already knew the character that was just shown. */
  markAsKnown(character: Character): void {
    const { learner, library } = this.options;
    learner.markAsKnown(character.symbol, library.getSkills(character), this.now);
    this.agenda.refresh([character.symbol]);
  }

  markWordAsKnown(word: Word): void {
    this.options.learner.markWordAsKnown(word.text, this.now);
    this.agenda.refresh([], word.text);
  }
}
