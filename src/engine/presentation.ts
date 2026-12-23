/**
 * Turns content and progress into what a screen shows. Every app draws the same card from the same
 * presentation, so a reading that is chosen, hidden or ordered by a setting is the same everywhere.
 */
import { getDisplayedReadings, getLevelName, getMainPronunciation, type ContentLibrary } from '../content/ContentLibrary.ts';
import { parseFurigana, type FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { Character, ReadingKind, Word } from '../content/types.ts';
import { formatInterval } from '../core/dates.ts';
import { isKanji, toHiragana, toKatakana, toRomaji, withoutOkuriganaDot } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import { getNextReviewTime } from '../core/memory.ts';
import { placeStrokeNumbers } from '../core/strokeNumbers.ts';
import { getPathPoints, type Point } from '../core/strokePath.ts';
import { SKILL_NAMES, type Skill } from '../core/skills.ts';
import { getKanaSpeech } from '../exercises/readings.ts';
import type { Prompt, Question } from '../questions/types.ts';

export const MY_LIST_ID = 'my-list';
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
  /** What to say aloud: "たべる". */
  spoken: string;
  romaji: string;
  /** Real, but not found in common words. */
  isRare: boolean;
}

export interface WordPresentation {
  text: string;
  reading: string;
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

export function presentReading(reading: string, kind: ReadingKind, isRare: boolean): ReadingPresentation {
  const [stem, okurigana = ''] = reading.split('.');
  const spoken = withoutOkuriganaDot(reading);
  const label = kind === 'on' ? 'On’yomi' : 'Kun’yomi';

  return { kind, label, stem, okurigana, spoken, romaji: toRomaji(spoken), isRare };
}

export function presentWord(word: Word): WordPresentation {
  const [firstSentence] = word.sentences;
  const meaning = word.meanings.slice(0, 2).join(', ');
  let example: WordPresentation['example'] = null;

  if (firstSentence) {
    example = { segments: parseFurigana(firstSentence.markup), translation: firstSentence.translation };
  }

  return { text: word.text, reading: word.reading, meaning, segments: parseFurigana(word.markup), example };
}

/** The one reading of each kind the card shows. A rare reading stands in only when there is no common one. */
function chooseCardReadings(learner: Learner, character: Character): ReadingPresentation[] {
  const preferred = learner.getPreferredReadings(character.symbol);
  const { on, kun } = getDisplayedReadings(character, preferred);
  const readings: ReadingPresentation[] = [];

  const rareOn = character.rareOnReadings[0];
  const rareKun = character.rareKunReadings[0];

  if (on) {
    readings.push(presentReading(on, 'on', false));
  } else if (rareOn) {
    readings.push(presentReading(rareOn, 'on', true));
  }

  if (kun) {
    readings.push(presentReading(kun, 'kun', false));
  } else if (rareKun) {
    readings.push(presentReading(rareKun, 'kun', true));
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

  return getMainPronunciation(library, character, learner.getPreferredReadings(character.symbol));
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
  /** "due now", "in 4 days" or "not practised yet". */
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
  isListed: boolean;
  skills: SkillPresentation[];
  note: string;
}

function listReadingChoices(learner: Learner, character: Character, kind: ReadingKind): ReadingChoice[] {
  const isOn = kind === 'on';
  const commonReadings = isOn ? character.onReadings : character.kunReadings;
  const rareReadings = isOn ? character.rareOnReadings : character.rareKunReadings;
  const shownReading = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol))[kind];

  const commonChoices = commonReadings.map(reading => {
    return { reading: presentReading(reading, kind, false), isChosen: reading === shownReading };
  });

  const rareChoices = rareReadings.map(reading => {
    return { reading: presentReading(reading, kind, true), isChosen: reading === shownReading };
  });

  return [...commonChoices, ...rareChoices];
}

function presentSkill(learner: Learner, symbol: string, skill: Skill, now: number): SkillPresentation {
  const memory = learner.getMemory(symbol, skill);
  const strength = learner.getStrength(symbol, skill, now);
  const name = SKILL_NAMES[skill];

  if (!memory) {
    return { skill, name, strength, nextReview: 'not practised yet', nextReviewAt: null };
  }

  const nextReviewAt = getNextReviewTime(memory, learner.reviewPolicy);
  const timeLeft = nextReviewAt - now;
  const nextReview = timeLeft <= 0 ? 'due now' : formatInterval(timeLeft);

  return { skill, name, strength, nextReview, nextReviewAt };
}

export function isInMyList(learner: Learner, symbol: string): boolean {
  const myList = learner.profiles.find(profile => profile.id === MY_LIST_ID);

  return myList?.customSymbols.includes(symbol) ?? false;
}

export function presentCharacterDetail(library: ContentLibrary, learner: Learner, character: Character, now: number): CharacterDetailPresentation {
  const { symbol } = character;
  const isKanji = character.script === 'kanji';
  const words = library.getWordsFor(symbol).slice(0, DETAIL_WORD_COUNT);
  const isIntroduced = learner.isIntroduced(symbol);
  const skills = library.getSkills(character).map(skill => presentSkill(learner, symbol, skill, now));

  return {
    card: presentCard(library, learner, character),
    strokes: presentStrokes(library, symbol),
    onReadingChoices: isKanji ? listReadingChoices(learner, character, 'on') : [],
    kunReadingChoices: isKanji ? listReadingChoices(learner, character, 'kun') : [],
    words: words.map(presentWord),
    isIntroduced,
    isListed: isInMyList(learner, symbol),
    skills: isIntroduced ? skills : [],
    note: learner.getNote(symbol),
  };
}

// What a question needs besides itself

export interface QuestionResources {
  cards: Record<string, CardPresentation>;
  words: Record<string, WordPresentation>;
  strokes: Record<string, StrokePresentation>;
  /** Names of kanji components, for tile questions that show them. */
  componentNames: Record<string, string>;
}

function listPromptSymbols(prompt: Prompt): string[] {
  switch (prompt.kind) {
    case 'card':
    case 'pair':
    case 'flash':
    case 'partial-kanji':
      return [prompt.symbol];
    case 'family':
      return [prompt.symbol, ...prompt.relatives];
    case 'word':
      return prompt.showsKanjiMeanings ? [...prompt.wordText].filter(isKanji) : [];
    default:
      return [];
  }
}

function listPromptWords(prompt: Prompt): string[] {
  if (prompt.kind === 'word') {
    return [prompt.wordText];
  }

  if (prompt.kind === 'audio' && prompt.wordText) {
    return [prompt.wordText];
  }

  return [];
}

function listPrompts(question: Question): Prompt[] {
  const prompts: Prompt[] = [];

  if ('prompt' in question) {
    prompts.push(question.prompt);
  }

  if (question.kind === 'choice' && question.revealedPrompt) {
    prompts.push(question.revealedPrompt);
  }

  return prompts;
}

function listQuestionSymbols(question: Question): string[] {
  const promptSymbols = listPrompts(question).flatMap(listPromptSymbols);
  const optionSymbols: string[] = [];

  if (question.kind === 'choice' || question.kind === 'selection') {
    for (const option of question.options) {
      if (option.symbol) {
        optionSymbols.push(option.symbol);
      }
    }
  }

  if (question.kind === 'pairing') {
    optionSymbols.push(...question.pairs.map(pair => pair.symbol));
  }

  if (question.kind === 'passage') {
    optionSymbols.push(...question.goals.map(goal => goal.symbol));
  }

  return [question.symbol, ...promptSymbols, ...optionSymbols];
}

function needsStrokes(question: Question): boolean {
  const isDrawingQuestion = question.kind === 'drawing' || question.kind === 'stroke-order';
  const showsPartialKanji = listPrompts(question).some(prompt => prompt.kind === 'partial-kanji');

  return isDrawingQuestion || showsPartialKanji;
}

/** Cards for every character, and every word, that the question or its result mentions. */
export function collectQuestionResources(library: ContentLibrary, learner: Learner, question: Question): QuestionResources {
  const resources: QuestionResources = { cards: {}, words: {}, strokes: {}, componentNames: {} };
  const symbols = new Set(listQuestionSymbols(question));

  for (const symbol of symbols) {
    const character = library.find(symbol);

    if (character) {
      resources.cards[symbol] = presentCard(library, learner, character);
    }
  }

  const wordTexts = new Set(listPrompts(question).flatMap(listPromptWords));

  if (question.wordText) {
    wordTexts.add(question.wordText);
  }

  for (const text of wordTexts) {
    const word = library.findWord(text);

    if (word) {
      resources.words[text] = presentWord(word);
    }
  }

  if (needsStrokes(question)) {
    resources.strokes[question.symbol] = presentStrokes(library, question.symbol);
  }

  const showsComponentNames = question.kind === 'tiles' && question.showsComponentNames;

  if (showsComponentNames) {
    for (const tile of question.tiles) {
      resources.componentNames[tile] = library.getComponentName(tile);
    }
  }

  return resources;
}
