/**
 * What a simulated person really remembers. It is deliberately not the engine's own memory model:
 * forgetting is exponential here (a half-life), while FSRS uses a power curve, so the engine is not
 * tested against its own assumptions. The numbers are round guesses, chosen before the first run
 * and not adjusted to the results.
 */
import type { RandomSource } from '../../engine/core/random.ts';

export interface PersonAbility {
  name: string;
  /** Days after which half is forgotten, for something seen once. */
  firstHalfLife: number;
  /** How much a well-spaced success lengthens the half-life. */
  growth: number;
  /** Wrong answers in spite of knowing. */
  slipChance: number;
  /** Writing sticks this much worse than the rest. */
  writingShare?: number;
}

export const PEOPLE: PersonAbility[] = [
  { name: 'weak', firstHalfLife: 0.8, growth: 1.2, slipChance: 0.06 },
  { name: 'medium', firstHalfLife: 1.5, growth: 1.8, slipChance: 0.04 },
  { name: 'strong', firstHalfLife: 2.5, growth: 2.5, slipChance: 0.02 },
  { name: 'poor-hand', firstHalfLife: 1.5, growth: 1.8, slipChance: 0.04, writingShare: 0.3 },
];

export const DAY = 24 * 60 * 60 * 1000;
const KNOWN_CHANCE = 0.8;
const LEAST_SPACING = 0.1;
const LOSS_AFTER_MISS = 0.4;
/** Choosing from options teaches less than producing the answer. */
const GAIN_FROM_CHOOSING = 0.6;

interface Trace {
  halfLife: number;
  practisedAt: number;
}

export class HumanMemory {
  private readonly traces = new Map<string, Trace>();
  private readonly ability: PersonAbility;
  private readonly random: RandomSource;

  constructor(ability: PersonAbility, random: RandomSource) {
    this.ability = ability;
    this.random = random;
  }

  getRecallChance(topic: string, now: number): number {
    const trace = this.traces.get(topic);

    return trace ? 2 ** (-(now - trace.practisedAt) / DAY / trace.halfLife) : 0;
  }

  /** Reading a card, or the right answer after a question. */
  see(topic: string, now: number): void {
    if (!this.traces.has(topic)) {
      this.traces.set(topic, { halfLife: this.ability.firstHalfLife, practisedAt: now });
    }
  }

  /** Answers a question about all these topics, and learns from it. */
  answer(topics: string[], guessChance: number, isUnaided: boolean, now: number): boolean {
    const knowsAll = topics.every(topic => this.random.chance(this.getRecallChance(topic, now) * (1 - this.ability.slipChance)));
    topics.forEach(topic => this.practise(topic, knowsAll, isUnaided, now));

    return knowsAll || this.random.chance(guessChance);
  }

  private practise(topic: string, wasRemembered: boolean, isUnaided: boolean, now: number): void {
    const trace = this.traces.get(topic);

    if (!trace) {
      this.see(topic, now);

      return;
    }

    const { firstHalfLife, writingShare = 1 } = this.ability;
    const growth = topic.startsWith('writing') ? this.ability.growth * writingShare : this.ability.growth;
    const elapsedDays = (now - trace.practisedAt) / DAY;
    const spacing = Math.min(1, Math.max(LEAST_SPACING, elapsedDays * 2));
    const effort = 0.3 + 2 * (1 - this.getRecallChance(topic, now));
    const gain = growth * effort * spacing * (isUnaided ? 1 : GAIN_FROM_CHOOSING);
    const halfLife = wasRemembered ? trace.halfLife * (1 + gain) : Math.max(firstHalfLife, trace.halfLife * LOSS_AFTER_MISS);

    this.traces.set(topic, { halfLife, practisedAt: now });
  }

  countKnown(prefix: string, now: number): number {
    return this.listKnown(prefix, now).length;
  }

  listKnown(prefix: string, now: number): string[] {
    return [...this.traces.keys()].filter(topic => topic.startsWith(prefix) && this.getRecallChance(topic, now) >= KNOWN_CHANCE);
  }
}
