/** Plain character order, not the locale's: every device must sort the same way. */
export function compareText(first: string, second: string): number {
  if (first === second) {
    return 0;
  }

  return first < second ? -1 : 1;
}

/** JSON with the keys of every object in order, so that equal content always reads the same. */
export function toCanonicalJson(value: unknown): string {
  return JSON.stringify(value, (_key, nestedValue: unknown) => {
    const isPlainObject = nestedValue !== null && typeof nestedValue === 'object' && !Array.isArray(nestedValue);

    if (!isPlainObject) {
      return nestedValue;
    }

    const sortedEntries = Object.entries(nestedValue).sort(([first], [second]) => compareText(first, second));

    return Object.fromEntries(sortedEntries);
  });
}
