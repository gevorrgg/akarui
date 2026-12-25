/**
 * Turns content and progress into what a screen shows. Every app draws the same card from the same
 * presentation, so a reading that is chosen, hidden or ordered by a setting is the same everywhere.
 */
import { getDisplayedReadings, getLevelName, getMainPronunciation, type ContentLibrary } from '../content/ContentLibrary.ts';
import { parseFurigana, type FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { Character, KanjiBreakdown, KanjiPicture, ReadingKind, Word } from '../content/types.ts';
import { formatInterval } from '../core/dates.ts';
import { toHiragana, toKatakana, toRomaji, withoutOkuriganaDot } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import { getNextReviewTime } from '../core/memory.ts';
import { placeStrokeNumbers } from '../core/strokeNumbers.ts';
import { getPathPoints, type Point } from '../core/strokePath.ts';
import { SKILL_NAMES, type Skill } from '../core/skills.ts';
import { getMainSoundSpeech, getReadingSpeech, getWordSpeech } from '../core/speech.ts';
import { getKanaSpeech } from '../exercises/readings.ts';
import { getMastery, type Mastery } from '../training/mastery.ts';
import { listScheduledSkills } from '../training/scheduledReviews.ts';
import { listChosenSymbols } from '../training/studyList.ts';

const NO_FREQUENCY_RANK = 9999;
const CARD_WORD_COUNT = 3;
const DETAIL_WORD_COUNT = 10;

export interface ReadingPresentation {
  kind: ReadingKind;
  label: string;
  /** The part written with the kanji: "た" of "た.べる". */
  stem: string;
  /** The kana tail, shown set back: "べる". Empty for most readings. */
  okurigana: string;
  /** What to say aloud, as engine/core/speech.ts names it: "たべる|食べる". */
  spoken: string;
  romaji: string;
  /** Real, but not found in common words. */
  isRare: boolean;
}

export interface WordPresentation {
  text: string;
  reading: string;
  /** What to say aloud, as engine/core/speech.ts names it: "かみ|神". */
  speech: string;
  meaning: string;
  /** Each part of the word with its reading, for furigana. */
  segments: FuriganaSegment[];
  example: { segments: FuriganaSegment[]; translation: string } | null;
}

export interface KanaPresentation {
  romaji: string;
  counterpartLabel: string;
  counterpart: string;
}

export interface CardPresentation {
  symbol: string;
  script: Character['script'];
  /** Up to three meanings, joined. For kana, the romaji. */
  meaning: string;
  /** Exactly one on and one kun reading at most, in the learner's order. */
  readings: ReadingPresentation[];
  showsMeaning: boolean;
  showsReadings: boolean;
  showsRomaji: boolean;
  kana: KanaPresentation | null;
  words: WordPresentation[];
  /** The one sound that best stands for the character. */
  mainSound: string;
  strokeCount: number;
  facts: string;
  /** Only where the card is there to be learned from, and only for some simple kanji. */
  picture: PicturePresentation | null;
  /** Only where the card is there to be learned from, and only for kanji made of simpler parts. */
  breakdown: KanjiBreakdown | null;
}

/** A drawing that helps to remember a kanji. Draw its shapes, then the strokes of the kanji on top. */
export interface PicturePresentation extends KanjiPicture {
  /** KanjiVG path data of the kanji, in the same 109 by 109 box as the shapes. */
  strokes: string[];
}

export interface StrokePresentation {
  symbol: string;
  /** KanjiVG path data, in a 109 by 109 box. */
  paths: string[];
  /** The same strokes as points, for drawing and animating without a path parser. */
  points: Point[][];
  /** Where to put each stroke's number. */
  numberPositions: Point[];
}

function roundPoint({ x, y }: Point): Point {
  const roundedX = Math.round(x * 10) / 10;
  const roundedY = Math.round(y * 10) / 10;

  return { x: roundedX, y: roundedY };
}

export function presentStrokes(library: ContentLibrary, symbol: string): StrokePresentation {
  const paths = library.getStrokes(symbol);

  const points = paths.map(path => {
    const strokePoints = getPathPoints(path);

    return strokePoints.map(roundPoint);
  });

  const numberPositions = placeStrokeNumbers(paths).map(roundPoint);

  return { symbol, paths, points, numberPositions };
}

export function presentReading(symbol: string, reading: string, kind: ReadingKind, isRare: boolean): ReadingPresentation {
  const [stem, okurigana = ''] = reading.split('.');
  const label = kind === 'on' ? 'On’yomi' : 'Kun’yomi';

  const spoken = getReadingSpeech(symbol, reading, kind);
  const romaji = toRomaji(withoutOkuriganaDot(reading));

  return { kind, label, stem, okurigana, spoken, romaji, isRare };
}

export function presentWord(word: Word): WordPresentation {
  const [firstSentence] = word.sentences;
  const meaning = word.meanings.slice(0, 2).join(', ');
  let example: WordPresentation['example'] = null;

  if (firstSentence) {
    example = { segments: parseFurigana(firstSentence.markup), translation: firstSentence.translation };
  }

  return {
    text: word.text,
    reading: word.reading,
    speech: getWordSpeech(word),
    meaning,
    segments: parseFurigana(word.markup),
    example,
  };
}

/** The one reading of each kind the card shows. A rare reading stands in only when there is no common one. */
function chooseCardReadings(learner: Learner, character: Character): ReadingPresentation[] {
  const preferred = learner.getPreferredReadings(character.symbol);
  const { on, kun } = getDisplayedReadings(character, preferred);
  const readings: ReadingPresentation[] = [];

  const rareOn = character.rareOnReadings[0];
  const rareKun = character.rareKunReadings[0];

  if (on) {
    readings.push(presentReading(character.symbol, on, 'on', false));
  } else if (rareOn) {
    readings.push(presentReading(character.symbol, rareOn, 'on', true));
  }

  if (kun) {
    readings.push(presentReading(character.symbol, kun, 'kun', false));
  } else if (rareKun) {
    readings.push(presentReading(character.symbol, rareKun, 'kun', true));
  }

  const wantsKunFirst = learner.settings.card.readingOrder === 'kun-first';

  return wantsKunFirst ? readings.reverse() : readings;
}

function presentKana(character: Character): KanaPresentation {
  const isHiragana = character.script === 'hiragana';
  const counterpart = isHiragana ? toKatakana(character.symbol) : toHiragana(character.symbol);
  const counterpartLabel = isHiragana ? 'Katakana' : 'Hiragana';

  return { romaji: character.romaji, counterpartLabel, counterpart };
}

export function getMainSoundOf(library: ContentLibrary, learner: Learner, character: Character): string {
  if (character.script !== 'kanji') {
    return getKanaSpeech(character.symbol);
  }

  const mainSound = getMainPronunciation(library, character, learner.getPreferredReadings(character.symbol));

  return getMainSoundSpeech(character, mainSound);
}

export function describeFacts(character: Character): string {
  const { script, level, strokeCount, schoolGrade, radical, frequencyRank } = character;

  if (script !== 'kanji') {
    return strokeCount > 0 ? `${script}, ${strokeCount} strokes` : script;
  }

  const facts = [getLevelName(level), `${strokeCount} strokes`, `radical ${radical}`];
  const isTaughtAtPrimarySchool = schoolGrade > 0 && schoolGrade <= 6;
  const hasFrequencyRank = frequencyRank < NO_FREQUENCY_RANK;

  if (isTaughtAtPrimarySchool) {
    facts.push(`school grade ${schoolGrade}`);
  }

  if (hasFrequencyRank) {
    facts.push(`no. ${frequencyRank} by use in newspapers`);
  }

  return facts.join(' · ');
}

export function presentCard(library: ContentLibrary, learner: Learner, character: Character): CardPresentation {
  const { card } = learner.settings;
  const isKanji = character.script === 'kanji';
  const words = library.getWordsFor(character.symbol).slice(0, CARD_WORD_COUNT);
  const meaning = isKanji ? character.meanings.slice(0, 3).join(', ') : character.romaji;

  return {
    symbol: character.symbol,
    script: character.script,
    meaning,
    readings: isKanji ? chooseCardReadings(learner, character) : [],
    showsMeaning: card.showsMeaning,
    showsReadings: card.showsReadings,
    showsRomaji: card.showsRomaji,
    kana: isKanji ? null : presentKana(character),
    words: words.map(presentWord),
    mainSound: getMainSoundOf(library, learner, character),
    strokeCount: character.strokeCount,
    facts: describeFacts(character),
    picture: null,
    breakdown: null,
  };
}

/** The card as it is studied: with the picture and the parts of the kanji, which a question must not show. */
export function presentCardToStudy(library: ContentLibrary, learner: Learner, character: Character): CardPresentation {
  const picture = library.getPicture(character.symbol);
  const strokes = library.getStrokes(character.symbol);

  return {
    ...presentCard(library, learner, character),
    picture: picture ? { ...picture, strokes } : null,
    breakdown: library.getBreakdown(character.symbol) ?? null,
  };
}

// The full sheet about one character

export interface ReadingChoice {
  reading: ReadingPresentation;
  isChosen: boolean;
}

export interface SkillPresentation {
  skill: Skill;
  name: string;
  strength: number;
  /** "due now", "in 4 days", "not practised yet", or how a skill is practised that is not asked on its own. */
  nextReview: string;
  nextReviewAt: number | null;
}

export interface CharacterDetailPresentation {
  card: CardPresentation;
  strokes: StrokePresentation;
  onReadingChoices: ReadingChoice[];
  kunReadingChoices: ReadingChoice[];
  words: WordPresentation[];
  isIntroduced: boolean;
  /** Its stars, once it was met. */
  mastery: Mastery | null;
  isListed: boolean;
  /** The learner marked it "Repeat more often". */
  isRepeatedOften: boolean;
  skills: SkillPresentation[];
  note: string;
}

function listReadingChoices(learner: Learner, character: Character, kind: ReadingKind): ReadingChoice[] {
  const isOn = kind === 'on';
  const commonReadings = isOn ? character.onReadings : character.kunReadings;
  const rareReadings = isOn ? character.rareOnReadings : character.rareKunReadings;
  const shownReading = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol))[kind];

  const commonChoices = commonReadings.map(reading => {
    return { reading: presentReading(character.symbol, reading, kind, false), isChosen: reading === shownReading };
  });

  const rareChoices = rareReadings.map(reading => {
    return { reading: presentReading(character.symbol, reading, kind, true), isChosen: reading === shownReading };
  });

  return [...commonChoices, ...rareChoices];
}

const SKILLS_PRACTISED_IN_WORDS: Skill[] = ['onyomi', 'kunyomi', 'vocabulary'];

function presentSkill(learner: Learner, symbol: string, skill: Skill, now: number, isScheduled: boolean): SkillPresentation {
  const memory = learner.getMemory(symbol, skill);
  const strength = learner.getStrength(symbol, skill, now);
  const name = SKILL_NAMES[skill];

  if (!memory) {
    return { skill, name, strength, nextReview: 'not practised yet', nextReviewAt: null };
  }

  if (!isScheduled) {
    const nextReview = SKILLS_PRACTISED_IN_WORDS.includes(skill) ? 'practised in words' : 'practised with other questions';

    return { skill, name, strength, nextReview, nextReviewAt: null };
  }

  const nextReviewAt = getNextReviewTime(memory, learner.getReviewPolicy([symbol]));
  const timeLeft = nextReviewAt - now;
  const nextReview = timeLeft <= 0 ? 'due now' : formatInterval(timeLeft);

  return { skill, name, strength, nextReview, nextReviewAt };
}

export function presentCharacterDetail(
  library: ContentLibrary, learner: Learner, character: Character, now: number, hasAudio: boolean,
): CharacterDetailPresentation {
  const { symbol } = character;
  const isKanji = character.script === 'kanji';
  const words = library.getWordsFor(symbol).slice(0, DETAIL_WORD_COUNT);
  const isIntroduced = learner.isIntroduced(symbol);
  const scheduledSkills = listScheduledSkills(learner, library, symbol, character.script, hasAudio);
  const skills = library.getSkills(character).map(skill => presentSkill(learner, symbol, skill, now, scheduledSkills.includes(skill)));

  return {
    card: presentCardToStudy(library, learner, character),
    strokes: presentStrokes(library, symbol),
    onReadingChoices: isKanji ? listReadingChoices(learner, character, 'on') : [],
    kunReadingChoices: isKanji ? listReadingChoices(learner, character, 'kun') : [],
    words: words.map(presentWord),
    isIntroduced,
    mastery: isIntroduced ? getMastery(learner, library, character) : null,
    isListed: listChosenSymbols(learner).includes(symbol),
    isRepeatedOften: learner.isRepeatedMoreOften(symbol),
    skills: isIntroduced ? skills : [],
    note: learner.getNote(symbol),
  };
}
