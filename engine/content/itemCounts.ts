/**
 * The native つ series counts things. JMdict's first gloss is just the number,
 * which would make 一つ and 一 look identical in a meaning exercise. 十 has no つ.
 */
export const ITEM_COUNTS = [
  ['一つ', 'ひとつ', 'one'],
  ['二つ', 'ふたつ', 'two'],
  ['三つ', 'みっつ', 'three'],
  ['四つ', 'よっつ', 'four'],
  ['五つ', 'いつつ', 'five'],
  ['六つ', 'むっつ', 'six'],
  ['七つ', 'ななつ', 'seven'],
  ['八つ', 'やっつ', 'eight'],
  ['九つ', 'ここのつ', 'nine'],
].map(([text, reading, numberWord], index) => ({
  text, reading, numberWord, quantity: index + 1, meaning: numberWord + (index === 0 ? ' item' : ' items'),
}));
