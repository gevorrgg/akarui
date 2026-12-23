export function clamp(value: number, minimum: number, maximum: number): number {
  return Math.min(maximum, Math.max(minimum, value));
}

export function sum(values: number[]): number {
  return values.reduce((total, value) => total + value, 0);
}

export function average(values: number[]): number {
  return values.length > 0 ? sum(values) / values.length : 0;
}

/** Splits a whole number in proportion to weights, so that the shares add up exactly. */
export function divideProportionally(total: number, weights: number[]): number[] {
  const totalWeight = sum(weights);

  if (totalWeight === 0) {
    return weights.map(() => 0);
  }

  const exactShares = weights.map(weight => (weight / totalWeight) * total);
  const shares = exactShares.map(Math.floor);
  const unassignedCount = total - sum(shares);

  const indexesByRemainder = exactShares
    .map((exactShare, index) => ({ index, remainder: exactShare - shares[index] }))
    .toSorted((first, second) => second.remainder - first.remainder);

  for (const { index } of indexesByRemainder.slice(0, unassignedCount)) {
    shares[index] += 1;
  }

  return shares;
}
