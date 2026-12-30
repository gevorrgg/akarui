/** The writing and choice steps of a new card, kept apart from scheduled practice. */
import type { Character } from '../content/types.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import type { Evaluation } from '../questions/types.ts';
import type { CardsToShow, CardStep } from './CardsToShow.ts';
import { createIntroductionDrawing } from './introductionDrawing.ts';
import { choosePairLabels, createIntroductionCheck, createIntroductionMix } from './introductionQuestions.ts';
import { createKanaContrastCheck } from './kanaContrast.ts';
import type { ChosenQuestion } from './QuestionPicker.ts';
import type { QuestionStep, SessionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export type IntroductionStage = 'guided' | 'independent' | 'single' | 'mix';

export class IntroductionRound {
  private readonly options: TrainingOptions;
  private readonly cards: CardsToShow;
  private isFinished: boolean;
  private readonly pending: QuestionStep[] = [];
  private repeatingChoice = false;
  private lastSkippedSymbol: string | null = null;

  constructor(options: TrainingOptions, cards: CardsToShow, characters: Character[]) {
    // Trying a check again must not change the random choices in the scheduled exercises.
    this.options = { ...options, random: options.random.fork() };
    this.cards = cards;
    this.isFinished = characters.length === 0;
    cards.addNew(characters, []);
  }

  /** Only confirmed, newly studied cards participate. "Already known" also works on a second showing. */
  next(confirmed: CardStep | null): SessionStep | null {
    if (this.isFinished) {
      return null;
    }

    if (confirmed?.kind === 'introduction') {
      const studying = this.studying;
      if (studying.includes(confirmed.character)) {
        this.planCard(confirmed.character, studying);
      }

      this.repeatingChoice = false;
    }

    const next = this.pending.shift() ?? this.cards.showNext();

    if (next) {
      return next;
    }

    this.isFinished = true;
    const mix = createIntroductionMix(this.studying, this.options.random);

    return mix ? checkStep(mix, 'mix') : null;
  }

  private get studying(): Character[] {
    return this.cards.introducedCharacters.filter(({ symbol }) => this.options.learner.getProgress(symbol)?.learnedAt === null);
  }

  /** The queue contains the remaining guided, independent and choice checks for this card only. */
  skip(): void {
    this.pending.length = 0;
    this.repeatingChoice = false;
    this.lastSkippedSymbol = null;
  }

  /** Estimate only future checks, without generating distractors or advancing the random stream.
   * Confirmed cards use the actual queue, so skipping a known card removes its remaining work. */
  get pendingChecks(): number {
    if (this.isFinished) return 0;

    const participants = this.studying;
    let count = this.pending.length;
    for (const card of this.cards.unconfirmed) {
      if (card.kind !== 'introduction') continue;
      count += 1;
      if (card.repeatsCheck) continue;
      participants.push(card.character);
      if (this.options.library.getStrokes(card.character.symbol).length) count += 2;
    }

    return count + (choosePairLabels(participants).size >= 2 ? 1 : 0);
  }

  /** Finish one character before touching the next card. A missed choice needs a reminder, not two more drawings. */
  private planCard(character: Character, studying: Character[]): void {
    if (!this.repeatingChoice) {
      for (const stage of ['guided', 'independent'] as const) {
        const drawing = createIntroductionDrawing(this.options, character, stage);

        if (drawing) {
          this.pending.push(checkStep(drawing, stage));
        }
      }
    }

    const choice = createKanaContrastCheck(this.options, character)
      ?? createIntroductionCheck(this.options, character, studying);

    if (choice) {
      this.pending.push(checkStep(choice, 'single'));
    }
  }

  /** A wrong choice always brings the card back. Declining twice lets the learner move on without credit. */
  recordAnswer(step: QuestionStep, evaluation: Evaluation, hasGivenUp: boolean): void {
    if (step.introductionCheck !== 'single' || isPassed(evaluation)) {
      return;
    }

    const { symbol } = step.question;
    const skippedTwice = hasGivenUp && this.lastSkippedSymbol === symbol;
    this.lastSkippedSymbol = hasGivenUp ? symbol : null;

    if (!skippedTwice) {
      this.repeatingChoice = true;
      this.cards.repeatCharacter(this.options.library.get(symbol));
    }
  }
}

function checkStep(chosen: ChosenQuestion, introductionCheck: IntroductionStage): QuestionStep {
  return { kind: 'question', ...chosen, isRetry: false, introductionCheck };
}
