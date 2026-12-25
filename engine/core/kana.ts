/** Script conversion, romaji input, and the ways one reading can be mistaken for another. */

const KATAKANA_TO_HIRAGANA_OFFSET = 0x60;

export function toHiragana(text: string): string {
  return text.replace(/[ァ-ヶ]/g, katakana => {
    return String.fromCharCode(katakana.charCodeAt(0) - KATAKANA_TO_HIRAGANA_OFFSET);
  });
}

export function toKatakana(text: string): string {
  return text.replace(/[ぁ-ゖ]/g, hiragana => {
    return String.fromCharCode(hiragana.charCodeAt(0) + KATAKANA_TO_HIRAGANA_OFFSET);
  });
}

export function isKanji(character: string): boolean {
  return /[\u4e00-\u9fff々]/.test(character);
}

/** "た.べる" → "たべる" */
export function withoutOkuriganaDot(reading: string): string {
  return reading.replace(/[.\-]/g, '');
}

/** "た.べる" → "た" */
export function readingStem(reading: string): string {
  return reading.split('.')[0];
}

const VOWELS = ['a', 'i', 'u', 'e', 'o'];

const KANA_ROWS: Record<string, string> = {
  '': 'あいうえお',
  k: 'かきくけこ',
  s: 'さしすせそ',
  t: 'たちつてと',
  n: 'なにぬねの',
  h: 'はひふへほ',
  m: 'まみむめも',
  r: 'らりるれろ',
  g: 'がぎぐげご',
  z: 'ざじずぜぞ',
  d: 'だぢづでど',
  b: 'ばびぶべぼ',
  p: 'ぱぴぷぺぽ',
};

/** Spellings that begin a combined sound such as きゃ. */
const GLIDE_STEMS: Record<string, string> = {
  ky: 'き', sy: 'し', ty: 'ち', ny: 'に', hy: 'ひ', my: 'み', ry: 'り',
  gy: 'ぎ', zy: 'じ', dy: 'ぢ', by: 'び', py: 'ぴ', sh: 'し', ch: 'ち', j: 'じ',
};

const SPECIAL_SPELLINGS: Record<string, string> = {
  shi: 'し', chi: 'ち', ji: 'じ', tsu: 'つ', fu: 'ふ',
  ya: 'や', yu: 'ゆ', yo: 'よ', wa: 'わ', wo: 'を',
  jya: 'じゃ', jyu: 'じゅ', jyo: 'じょ',
  she: 'しぇ', che: 'ちぇ', je: 'じぇ', ti: 'てぃ', di: 'でぃ',
  fa: 'ふぁ', fi: 'ふぃ', fe: 'ふぇ', fo: 'ふぉ',
  thi: 'てぃ', dhi: 'でぃ',
  xtsu: 'っ', xya: 'ゃ', xyu: 'ゅ', xyo: 'ょ',
  '-': 'ー', "n'": 'ん',
};

function buildRomajiTable(): Map<string, string> {
  const table = new Map<string, string>();

  for (const [consonant, kanaRow] of Object.entries(KANA_ROWS)) {
    VOWELS.forEach((vowel, index) => table.set(consonant + vowel, kanaRow[index]));
  }

  for (const [spelling, stem] of Object.entries(GLIDE_STEMS)) {
    table.set(`${spelling}a`, `${stem}ゃ`);
    table.set(`${spelling}u`, `${stem}ゅ`);
    table.set(`${spelling}o`, `${stem}ょ`);
  }

  for (const [spelling, kana] of Object.entries(SPECIAL_SPELLINGS)) {
    table.set(spelling, kana);
  }

  // The IME spellings "ti" and "tu" are common for ち and つ; てぃ of loanwords is "thi".
  table.set('ti', 'ち');
  table.set('di', 'ぢ');

  return table;
}

const ROMAJI_TO_KANA = buildRomajiTable();
const LONGEST_SPELLING = 4;

function findSpellingAtStart(text: string): string | null {
  for (let length = LONGEST_SPELLING; length > 0; length--) {
    const spelling = text.slice(0, length);
    const isCompleteSpelling = spelling.length === length && ROMAJI_TO_KANA.has(spelling);

    if (isCompleteSpelling) {
      return spelling;
    }
  }

  return null;
}

function startsWithDoubledConsonant(text: string): boolean {
  const isDoubled = text[0] === text[1] && /[bcdfghjkmprstwz]/.test(text[0]);
  const isTch = text.startsWith('tch');

  return isDoubled || isTch;
}

interface RomajiConversionOptions {
  /** While the user is still typing, a trailing "n" may be the start of な, so it is left alone. */
  isFinished: boolean;
}

/** Converts romaji to hiragana. Existing kana pass through, so it can run after every keystroke. */
export function romajiToHiragana(input: string, options: RomajiConversionOptions): string {
  const { isFinished } = options;
  let converted = '';
  let remaining = input.toLowerCase();

  while (remaining.length > 0) {
    if (startsWithDoubledConsonant(remaining)) {
      converted += 'っ';
      remaining = remaining.slice(1);
      continue;
    }

    const isDoubleNBeforeVowel = /^nn[aiueoy]/.test(remaining);
    const isUnfinishedDoubleN = remaining === 'nn' && !isFinished;

    if (isUnfinishedDoubleN) {
      return `${converted}んn`;
    }

    if (isDoubleNBeforeVowel) {
      converted += 'ん';
      remaining = remaining.slice(1);
      continue;
    }

    const nextLetter = remaining[1];
    const isLoneN = remaining[0] === 'n' && (nextLetter ? !/[aiueoy']/.test(nextLetter) : isFinished);

    if (isLoneN) {
      // Typing "honn" or "shinnbun" is an IME habit; the extra n is not a second ん.
      const isExtraN = converted.endsWith('ん');
      converted += isExtraN ? '' : 'ん';
      remaining = remaining.slice(1);
      continue;
    }

    const spelling = findSpellingAtStart(remaining);

    if (spelling) {
      converted += ROMAJI_TO_KANA.get(spelling);
      remaining = remaining.slice(spelling.length);
      continue;
    }

    converted += remaining[0];
    remaining = remaining.slice(1);
  }

  return converted;
}

/** Brings any typed answer (romaji, katakana, spaced, dotted) to plain hiragana for comparison. */
export function normalizeReading(input: string): string {
  const withoutSeparators = input.trim().replace(/[\s.・\-－]/g, '');
  const kana = romajiToHiragana(withoutSeparators, { isFinished: true });

  return toHiragana(kana);
}

const HEPBURN_EXCEPTIONS: Record<string, string> = {
  し: 'shi', ち: 'chi', つ: 'tsu', ふ: 'fu', じ: 'ji', ぢ: 'ji', づ: 'zu',
  や: 'ya', ゆ: 'yu', よ: 'yo', わ: 'wa', を: 'o', ん: 'n',
  ぁ: 'a', ぃ: 'i', ぅ: 'u', ぇ: 'e', ぉ: 'o', ゔ: 'vu',
};

function buildHepburnTable(): Map<string, string> {
  const table = new Map<string, string>();

  for (const [consonant, kanaRow] of Object.entries(KANA_ROWS)) {
    VOWELS.forEach((vowel, index) => table.set(kanaRow[index], consonant + vowel));
  }

  for (const [kana, spelling] of Object.entries(HEPBURN_EXCEPTIONS)) {
    table.set(kana, spelling);
  }

  return table;
}

const KANA_TO_HEPBURN = buildHepburnTable();
const SMALL_GLIDES: Record<string, string> = { ゃ: 'a', ゅ: 'u', ょ: 'o' };
const SMALL_VOWELS: Record<string, string> = { ぁ: 'a', ぃ: 'i', ぅ: 'u', ぇ: 'e', ぉ: 'o' };

function joinGlide(consonantSpelling: string, vowel: string): string {
  const stem = consonantSpelling.slice(0, -1);
  const isAlreadyPalatal = ['sh', 'ch', 'j'].includes(stem);

  return isAlreadyPalatal ? stem + vowel : `${stem}y${vowel}`;
}

/** Hepburn-style romaji, long vowels spelled out as in kana ("gakkou"). */
export function toRomaji(kana: string): string {
  const letters = [...toHiragana(kana)];
  let romaji = '';

  for (let index = 0; index < letters.length; index++) {
    const letter = letters[index];
    const nextLetter = letters[index + 1];
    const spelling = KANA_TO_HEPBURN.get(letter);
    const glideVowel = SMALL_GLIDES[nextLetter];
    const smallVowel = SMALL_VOWELS[nextLetter];

    if (letter === 'っ') {
      const nextSpelling = KANA_TO_HEPBURN.get(nextLetter) ?? '';
      const doubledConsonant = nextSpelling.startsWith('ch') ? 't' : nextSpelling.charAt(0);
      romaji += doubledConsonant;
      continue;
    }

    if (letter === 'ー') {
      romaji += romaji.slice(-1);
      continue;
    }

    if (spelling && glideVowel) {
      romaji += joinGlide(spelling, glideVowel);
      index++;
      continue;
    }

    if (spelling && smallVowel && spelling.length > 1) {
      romaji += spelling.slice(0, -1) + smallVowel;
      index++;
      continue;
    }

    const needsSeparator = letter === 'ん' && /^[あいうえおやゆよ]$/.test(nextLetter ?? '');
    romaji += (spelling ?? letter) + (needsSeparator ? "'" : '');
  }

  return romaji;
}

/** "コーヒー" as someone types it who spells long vowels out: こおひい. */
export function spellOutLongVowels(reading: string): string {
  return [...toHiragana(reading)].reduce((spelled, letter) => {
    const lastVowel = toRomaji(spelled).at(-1) ?? '';

    return spelled + (letter === 'ー' ? romajiToHiragana(lastVowel, { isFinished: true }) : letter);
  }, '');
}

export type ReadingTrap = 'long-vowel' | 'voicing' | 'double-consonant' | 'glide';

const VOICING_PAIRS = 'かがきぎくぐけげこごさざしじすずせぜそぞただちぢつづてでとどはばひびふぶへべほぼ';
const LENGTHENED_WITH_U = 'おこそとのほもよろごぞどぼぽょうくすつぬふむゆるぐずづぶぷゅ';
const LENGTHENED_WITH_I = 'えけせてねへめれげぜでべぺ';
const CAN_FOLLOW_SMALL_TSU = 'かきくけこさしすせそたちつてとぱぴぷぺぽ';
const SMALL_KANA = 'ゃゅょっ';

function getVoicedCounterpart(kana: string): string | null {
  const position = VOICING_PAIRS.indexOf(kana);

  if (position < 0) {
    return null;
  }

  const isUnvoiced = position % 2 === 0;

  return isUnvoiced ? VOICING_PAIRS[position + 1] : VOICING_PAIRS[position - 1];
}

function getLongVowelMark(kana: string): string | null {
  if (LENGTHENED_WITH_U.includes(kana)) {
    return 'う';
  }

  if (LENGTHENED_WITH_I.includes(kana)) {
    return 'い';
  }

  return null;
}

/** Every plausible mishearing or misreading of a hiragana string, with the trap behind it. */
export function getNearMisses(reading: string): Map<string, ReadingTrap> {
  const kana = [...reading];
  const nearMisses = new Map<string, ReadingTrap>();

  function add(position: number, removedCount: number, inserted: string, trap: ReadingTrap) {
    const changed = [...kana];
    const insertedKana = inserted ? [inserted] : [];
    changed.splice(position, removedCount, ...insertedKana);
    const candidate = changed.join('');

    const isPronounceable = candidate.length > 0 && !/^[っんー]/.test(candidate) && !candidate.endsWith('っ');
    const isNew = candidate !== reading && !nearMisses.has(candidate);

    if (isPronounceable && isNew) {
      nearMisses.set(candidate, trap);
    }
  }

  kana.forEach((current, index) => {
    const previous = kana[index - 1] ?? '';
    const next = kana[index + 1] ?? '';

    const longVowelMark = getLongVowelMark(current);
    const isItselfALongVowelMark = current === 'う' && getLongVowelMark(previous) === 'う';
    const isFollowedBySmallKana = next !== '' && SMALL_KANA.includes(next);

    if (longVowelMark && next === longVowelMark) {
      add(index + 1, 1, '', 'long-vowel');
    } else if (longVowelMark && !isItselfALongVowelMark && !isFollowedBySmallKana) {
      add(index + 1, 0, longVowelMark, 'long-vowel');
    }

    const voicedCounterpart = getVoicedCounterpart(current);

    if (voicedCounterpart) {
      add(index, 1, voicedCounterpart, 'voicing');
    }

    const canInsertSmallTsu = next !== '' && CAN_FOLLOW_SMALL_TSU.includes(next) && !'んっ'.includes(current);

    if (current === 'っ') {
      add(index, 1, '', 'double-consonant');
    } else if (canInsertSmallTsu) {
      add(index + 1, 0, 'っ', 'double-consonant');
    }

    if (current === 'ゅ') {
      add(index, 1, 'ょ', 'glide');
    }

    if (current === 'ょ') {
      add(index, 1, 'ゅ', 'glide');
    }
  });

  return nearMisses;
}

/** Names the mistake that turns the right reading into the given one, if it is a known kind. */
export function identifyReadingTrap(correctReading: string, givenReading: string): ReadingTrap | null {
  const nearMisses = getNearMisses(toHiragana(correctReading));

  return nearMisses.get(toHiragana(givenReading)) ?? null;
}
