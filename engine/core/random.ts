import { sum } from './numbers.ts';

/** A seedable source of randomness, so that question generation can be tested. */
export class RandomSource {
  private state: number;

  constructor(seed: number = Math.floor(Math.random() * 2 ** 32)) {
    this.state = seed;
  }

  /** Independent draws from this point, without advancing the original stream. */
  fork(): RandomSource {
    return new RandomSource(this.state);
  }

  /** A number from 0 up to, but not including, 1. (Mulberry32) */
  next(): number {
    this.state = (this.state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(this.state ^ (this.state >>> 15), 1 | this.state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;

    return ((mixed ^ (mixed >>> 14)) >>> 0) / 2 ** 32;
  }

  integerBelow(limit: number): number {
    return Math.floor(this.next() * limit);
  }

  chance(probability: number): boolean {
    return this.next() < probability;
  }

  pick<Item>(items: readonly Item[]): Item {
    return items[this.integerBelow(items.length)];
  }

  shuffle<Item>(items: readonly Item[]): Item[] {
    const shuffled = [...items];

    for (let index = shuffled.length - 1; index > 0; index--) {
      const otherIndex = this.integerBelow(index + 1);
      [shuffled[index], shuffled[otherIndex]] = [shuffled[otherIndex], shuffled[index]];
    }

    return shuffled;
  }

  pickWeighted<Item>(items: readonly Item[], getWeight: (item: Item) => number): Item {
    const weights = items.map(getWeight);
    let remaining = this.next() * sum(weights);

    for (let index = 0; index < items.length; index++) {
      remaining -= weights[index];

      if (remaining <= 0) {
        return items[index];
      }
    }

    return items[items.length - 1];
  }
}
