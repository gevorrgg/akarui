/**
 * Finds the stem of an English word, so that a search for "hesitation" finds the meaning "hesitate":
 * both become "hesit". This is the Porter stemmer (M. F. Porter, "An algorithm for suffix stripping",
 * 1980), the usual choice for search: it is small and predictable, and it never needs a dictionary.
 *
 * A stem is not always a real word ("hesit", "happi"); it is only compared with other stems.
 * Some forms stay apart, such as "decide" (decid) and "decision" (decis): the algorithm prefers
 * missing a match to joining words that are not related.
 */

const VOWELS = new Set(['a', 'e', 'i', 'o', 'u']);

/**
 * Stems found before. A search compares thousands of meanings on every key press, and the engine may run in a
 * slow JavaScript engine on a phone, but the meanings hold only a few thousand different words.
 */
const knownStems = new Map<string, string>();

/**
 * @param word One word in lower-case Latin letters.
 * @returns Its stem; a word of one or two letters, or one with other characters, is returned as it is.
 */
export function findEnglishStem(word: string): string {
  let stem = knownStems.get(word);

  if (stem === undefined) {
    stem = stemWord(word);
    knownStems.set(word, stem);
  }

  return stem;
}

function stemWord(word: string): string {
  if (word.length <= 2 || !/^[a-z]+$/u.test(word)) {
    return word;
  }

  let stem = word;
  stem = removePlural(stem);
  stem = removePastAndProgressive(stem);
  stem = turnFinalYIntoI(stem);
  stem = replaceLongSuffix(stem);
  stem = replaceMediumSuffix(stem);
  stem = removeShortSuffix(stem);
  stem = removeFinalE(stem);
  stem = undoubleFinalL(stem);

  return stem;
}

// Letters and measure, as the algorithm defines them

/** A consonant is any letter but a vowel; y is a consonant at the start and after a vowel. */
function isConsonant(word: string, index: number): boolean {
  const letter = word[index];

  if (VOWELS.has(letter)) {
    return false;
  }

  if (letter === 'y') {
    return index === 0 || !isConsonant(word, index - 1);
  }

  return true;
}

/** How many times a vowel group is followed by a consonant group: "tr-ee" 0, "tr-ou-bl-e" 1, "pr-iv-at-e" 2. */
function measure(stem: string): number {
  let count = 0;
  let index = 0;

  while (index < stem.length && isConsonant(stem, index)) {
    index++;
  }

  while (index < stem.length) {
    while (index < stem.length && !isConsonant(stem, index)) {
      index++;
    }

    if (index >= stem.length) {
      break;
    }

    count++;

    while (index < stem.length && isConsonant(stem, index)) {
      index++;
    }
  }

  return count;
}

function containsVowel(stem: string): boolean {
  return [...stem].some((_, index) => !isConsonant(stem, index));
}

function endsWithDoubleConsonant(stem: string): boolean {
  const last = stem.length - 1;

  return last >= 1 && stem[last] === stem[last - 1] && isConsonant(stem, last);
}

/** Consonant, vowel, consonant at the end, the last not w, x or y: "hop", but not "snow". */
function endsWithShortSyllable(stem: string): boolean {
  const last = stem.length - 1;

  if (last < 2) {
    return false;
  }

  const isShortSyllable = isConsonant(stem, last - 2) && !isConsonant(stem, last - 1) && isConsonant(stem, last);

  return isShortSyllable && !['w', 'x', 'y'].includes(stem[last]);
}

/**
 * Replaces the longest suffix of the table that the word ends with, when what is left meets the condition.
 * Only the longest one is tried: when it fails, the word stays as it is.
 */
function replaceSuffix(word: string, replacements: [string, string][], condition: (stem: string, suffix: string) => boolean): string {
  const match = replacements
    .filter(([suffix]) => word.endsWith(suffix))
    .sort(([first], [second]) => second.length - first.length)[0];

  if (!match) {
    return word;
  }

  const [suffix, replacement] = match;
  const stem = word.slice(0, -suffix.length);

  return condition(stem, suffix) ? stem + replacement : word;
}

// The steps, in the order of the algorithm

/** caresses → caress, ponies → poni, cats → cat. */
function removePlural(word: string): string {
  if (word.endsWith('sses')) {
    return word.slice(0, -2);
  }

  if (word.endsWith('ies')) {
    return word.slice(0, -2);
  }

  if (word.endsWith('ss')) {
    return word;
  }

  return word.endsWith('s') ? word.slice(0, -1) : word;
}

/** agreed → agree, hesitating → hesitate, hopping → hop, filing → file. */
function removePastAndProgressive(word: string): string {
  if (word.endsWith('eed')) {
    return measure(word.slice(0, -3)) > 0 ? word.slice(0, -1) : word;
  }

  const ending = ['ed', 'ing'].find(suffix => word.endsWith(suffix) && containsVowel(word.slice(0, -suffix.length)));

  if (!ending) {
    return word;
  }

  return restoreEndingAfterRemoval(word.slice(0, -ending.length));
}

/** What is left after -ed or -ing may need its e back, or a doubled letter made single. */
function restoreEndingAfterRemoval(stem: string): string {
  if (stem.endsWith('at') || stem.endsWith('bl') || stem.endsWith('iz')) {
    return `${stem}e`;
  }

  if (endsWithDoubleConsonant(stem) && !['l', 's', 'z'].includes(stem.at(-1)!)) {
    return stem.slice(0, -1);
  }

  if (measure(stem) === 1 && endsWithShortSyllable(stem)) {
    return `${stem}e`;
  }

  return stem;
}

/** happy → happi, so that it meets happiness; sky stays sky. */
function turnFinalYIntoI(word: string): string {
  const stem = word.slice(0, -1);

  return word.endsWith('y') && containsVowel(stem) ? `${stem}i` : word;
}

const LONG_SUFFIXES: [string, string][] = [
  ['ational', 'ate'], ['tional', 'tion'], ['enci', 'ence'], ['anci', 'ance'], ['izer', 'ize'], ['abli', 'able'],
  ['alli', 'al'], ['entli', 'ent'], ['eli', 'e'], ['ousli', 'ous'], ['ization', 'ize'], ['ation', 'ate'],
  ['ator', 'ate'], ['alism', 'al'], ['iveness', 'ive'], ['fulness', 'ful'], ['ousness', 'ous'], ['aliti', 'al'],
  ['iviti', 'ive'], ['biliti', 'ble'],
];

/** relational → relate, hesitation → hesitate. */
function replaceLongSuffix(word: string): string {
  return replaceSuffix(word, LONG_SUFFIXES, stem => measure(stem) > 0);
}

const MEDIUM_SUFFIXES: [string, string][] = [
  ['icate', 'ic'], ['ative', ''], ['alize', 'al'], ['iciti', 'ic'], ['ical', 'ic'], ['ful', ''], ['ness', ''],
];

/** hopeful → hope, goodness → good. */
function replaceMediumSuffix(word: string): string {
  return replaceSuffix(word, MEDIUM_SUFFIXES, stem => measure(stem) > 0);
}

const SHORT_SUFFIXES: [string, string][] = [
  'al', 'ance', 'ence', 'er', 'ic', 'able', 'ible', 'ant', 'ement', 'ment', 'ent', 'ion', 'ou', 'ism', 'ate', 'iti',
  'ous', 'ive', 'ize',
].map(suffix => [suffix, '']);

/** hesitate → hesit, hesitant → hesit, adoption → adopt. -ion goes only after s or t. */
function removeShortSuffix(word: string): string {
  return replaceSuffix(word, SHORT_SUFFIXES, (stem, suffix) => {
    const isLongEnough = measure(stem) > 1;

    return suffix === 'ion' ? isLongEnough && /[st]$/u.test(stem) : isLongEnough;
  });
}

/** probate → probat, rate stays rate. */
function removeFinalE(word: string): string {
  if (!word.endsWith('e')) {
    return word;
  }

  const stem = word.slice(0, -1);
  const stemMeasure = measure(stem);
  const removesE = stemMeasure > 1 || (stemMeasure === 1 && !endsWithShortSyllable(stem));

  return removesE ? stem : word;
}

/** controll → control, roll stays roll. */
function undoubleFinalL(word: string): string {
  const isDoubleL = word.endsWith('ll') && measure(word) > 1;

  return isDoubleL ? word.slice(0, -1) : word;
}
