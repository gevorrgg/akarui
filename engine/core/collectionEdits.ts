/** Edits travel in general data, separate from the profiles and lessons shown to the apps. */
import type { ListChange } from './learnerData.ts';

/** Two edits on one device can share a millisecond, or its clock may have gone back. */
export function recordEdit(times: Record<string, number> = {}, id: string, now: number): Record<string, number> {
  const changedAt = Math.max(now, (times[id] ?? -1) + 1);

  return { ...times, [id]: changedAt };
}

/** An addition or removal must not override independent edits to other kanji on another device. */
export function recordListChanges(
  saved: Record<string, ListChange> = {}, previous: string, current: string, changedAt: number,
): Record<string, ListChange> {
  const changes = { ...saved };
  const before = new Set(previous);
  const after = new Set(current);
  const retainedBefore = [...before].filter(symbol => after.has(symbol));
  const retainedAfter = [...after].filter(symbol => before.has(symbol));
  const reordered = retainedBefore.join('') !== retainedAfter.join('') || !current.startsWith(retainedAfter.join(''));

  for (const symbol of before) {
    if (!after.has(symbol)) {
      changes[symbol] = { changedAt, position: null };
    }
  }

  [...after].forEach((symbol, position) => {
    if (!before.has(symbol)) {
      changes[symbol] = { changedAt, position };
    } else if (reordered) {
      changes[symbol] = { changedAt: changes[symbol]?.changedAt ?? 0, position, orderedAt: changedAt };
    }
  });

  return changes;
}
