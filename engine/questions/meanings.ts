import { ITEM_COUNTS } from '../content/itemCounts.ts';

const countsByMeaning = new Map(ITEM_COUNTS.map(count => [count.meaning, count]));

function normalizeMeaning(meaning: string): string {
  return meaning
    .toLowerCase()
    .replace(/\(.*?\)/g, ' ')
    .replace(/[^a-z0-9' ]+/g, ' ')
    .trim()
    .replace(/^(to|a|an|the)\s+/, '')
    .replace(/\s+/g, ' ');
}

function countEdits(first: string, second: string): number {
  let previousRow = Array.from({ length: second.length + 1 }, (_, index) => index);

  for (let row = 1; row <= first.length; row++) {
    const currentRow = [row];

    for (let column = 1; column <= second.length; column++) {
      const isSameLetter = first[row - 1] === second[column - 1];
      const replaced = previousRow[column - 1] + (isSameLetter ? 0 : 1);
      const removed = previousRow[column] + 1;
      const inserted = currentRow[column - 1] + 1;
      currentRow.push(Math.min(replaced, removed, inserted));
    }

    previousRow = currentRow;
  }

  return previousRow[second.length];
}

function withoutPluralEnding(text: string): string {
  return text.replace(/s$/, '');
}

function getAllowedTypos(meaning: string): number {
  if (meaning.length >= 9) {
    return 2;
  }

  return meaning.length >= 5 ? 1 : 0;
}

/** Accepts any listed meaning, forgiving articles, plurals and small typos. */
export function scoreMeaning(given: string, acceptedMeanings: string[]): number {
  const answer = normalizeMeaning(given);
  const accepted = acceptedMeanings.map(normalizeMeaning).filter(meaning => meaning !== '');

  if (answer === '') {
    return 0;
  }

  // Accept the original short dictionary answer too. Fuzzy matching on the
  // longer gloss would incorrectly accept "nine items" for "five items".
  const count = accepted.length === 1 ? countsByMeaning.get(accepted[0]) : undefined;
  if (count) {
    const quantity = answer.replace(/ (?:item|thing)s?$/, '');
    return quantity === count.numberWord || quantity === String(count.quantity) ? 1 : 0;
  }

  const isExact = accepted.some(meaning => withoutPluralEnding(meaning) === withoutPluralEnding(answer));

  if (isExact) {
    return 1;
  }

  const isNearlyRight = accepted.some(meaning => countEdits(answer, meaning) <= getAllowedTypos(meaning));

  return isNearlyRight ? 0.9 : 0;
}

function getSignificantWords(meanings: string[]): Set<string> {
  // The shared noun "items" does not make different quantities interchangeable.
  const words = meanings.flatMap(meaning => {
    const count = countsByMeaning.get(meaning);
    return count ? [count.numberWord] : meaning.toLowerCase().replace(/\(.*?\)/g, '').split(/[^a-z]+/);
  });
  const significantWords = words.filter(word => word.length > 2 && word !== 'the');

  return new Set(significantWords);
}

/** Two items that share a meaning must never appear as right and wrong options together. */
export function meaningsOverlap(first: string[], second: string[]): boolean {
  const wordsOfSecond = getSignificantWords(second);
  const sharesWord = [...getSignificantWords(first)].some(word => wordsOfSecond.has(word));
  const sharesMeaning = first.some(meaning => second.includes(meaning));

  return sharesWord || sharesMeaning;
}
