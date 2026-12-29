/** A mixed list of weaknesses is studied in small, single-script rounds. */
import type { Character, Word } from '../content/types.ts';
import { MOST_NEW_CHARACTERS_PER_SESSION } from './learningPlan.ts';
import { focusedExercises } from './focusedExercises.ts';
import { Session, type SessionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';

/**
 * Each round uses the ordinary planner, retries and memory scheduler. Build the next round only
 * when the first ends, so two scripts can't spend the same remaining introduction allowance.
 */
export class DifficultPractice {
  private readonly rounds: Session[] = [];
  private readonly groups: string[][];
  private readonly budget: number;
  private readonly options: TrainingOptions;

  constructor(options: TrainingOptions, budget: number) {
    this.options = options;
    this.budget = budget;
    const byScript = new Map<string, string[]>();
    for (const symbol of options.onlySymbols ?? []) {
      const script = options.library.get(symbol).script;
      if (!byScript.has(script)) byScript.set(script, []);
      byScript.get(script)!.push(symbol);
    }
    // A failed All exam may contain thousands of unseen kanji. Keep familiar errors available
    // but never turn the corrections button into an unbounded introduction sequence.
    const kanji = byScript.get('kanji');
    if (kanji) {
      const familiar = kanji.filter(symbol => options.learner.isIntroduced(symbol));
      const newSigns = kanji.filter(symbol => !options.learner.isIntroduced(symbol));
      byScript.set('kanji', [...familiar, ...newSigns.slice(0, MOST_NEW_CHARACTERS_PER_SESSION)]);
    }
    this.groups = [...byScript.values()].slice(0, budget);
    this.startRound();
  }

  private get current() { return this.rounds.at(-1)!; }
  get script() { return this.current.script; }
  get pendingIntroductions() { return this.current.pendingIntroductions; }
  get isKanaLessonBlockedByLimit() { return this.current.isKanaLessonBlockedByLimit; }
  get results() { return this.rounds.flatMap(round => round.results); }
  get introducedCharacters() { return this.rounds.flatMap(round => round.introducedCharacters); }
  get introducedWords() { return this.rounds.flatMap(round => round.introducedWords); }

  get progress() {
    const future = this.groups.slice(this.rounds.length).reduce((sum, _, index) =>
      sum + this.roundSize(this.rounds.length + index), 0);
    return {
      answeredCount: this.rounds.reduce((sum, round) => sum + round.progress.answeredCount, 0),
      totalCount: this.rounds.reduce((sum, round) => sum + round.progress.totalCount, future),
    };
  }

  private roundSize(index: number): number {
    const count = Math.max(1, this.groups.length);
    return Math.floor(this.budget / count) + (index < this.budget % count ? 1 : 0);
  }

  private startRound() {
    const index = this.rounds.length;
    const count = this.roundSize(index);
    const onlySymbols = this.groups[index] ?? [];
    const script = this.options.library.find(onlySymbols[0])?.script ?? this.options.learner.settings.study.script;
    const profile = focusedExercises(this.options.profile, 'difficult', script, count, this.options.hasAudio);
    this.rounds.push(new Session({ ...this.options, profile, onlySymbols }, count));
  }

  getNextStep(): SessionStep {
    let next = this.current.getNextStep();
    while (next.kind === 'end' && this.rounds.length < this.groups.length) {
      this.startRound();
      next = this.current.getNextStep();
    }
    return next;
  }

  recordAnswer(...args: Parameters<Session['recordAnswer']>) { this.current.recordAnswer(...args); }
  dismissGradedQuestion() { this.current.dismissGradedQuestion(); }
  markAsKnown(character: Character) { this.current.markAsKnown(character); }
  markWordAsKnown(word: Word) { this.current.markWordAsKnown(word); }
}
