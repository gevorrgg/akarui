import { isKanji, withoutOkuriganaDot } from '../core/kana.ts';
import type { Skill } from '../core/skills.ts';
import { composeKanaStrokes } from './combinedKanaStrokes.ts';
import { FIRST_WORDS } from './firstWords.ts';
import type {
  BreakdownsFile, Character, DictionaryRow, EverydayWordsFile, IndexFile, KanaFile, KanjiBreakdown, KanjiLevel, KanjiLevelFile, KanjiPicture, PicturesFile, Script, Word,
} from './types.ts';

/** Reads one content file by name. The browser fetches it; tests read it from disk. */
export type ContentReader = (fileName: string) => Promise<unknown>;

export const ALL_LEVELS: KanjiLevel[] = [5, 4, 3, 2, 1, 0];

export function getLevelFileName(level: KanjiLevel): string {
  return `kanji-level-${level}.json`;
}

export function getLevelName(level: KanjiLevel): string {
  return level === 0 ? 'Beyond JLPT' : `N${level}`;
}

function addToGroup<Key, Value>(groups: Map<Key, Value[]>, key: Key, value: Value): void {
  const group = groups.get(key);

  if (group) {
    group.push(value);
  } else {
    groups.set(key, [value]);
  }
}

/** Everything there is to learn. Holds no learning progress. */
export class ContentLibrary {
  private readonly readContent: ContentReader;
  private readonly characters = new Map<string, Character>();
  private readonly strokes = new Map<string, string[]>();
  private readonly words = new Map<string, Word>();
  private readonly wordsBySymbol = new Map<string, Word[]>();
  private readonly charactersByScript = new Map<Script, Character[]>();
  private readonly kanjiByLevel = new Map<KanjiLevel, Character[]>();
  private readonly kanjiByOnReading = new Map<string, Character[]>();
  private readonly kanjiByPhonetic = new Map<string, Character[]>();
  private readonly kanjiByComponent = new Map<string, Character[]>();
  private readonly levelLoads = new Map<KanjiLevel, Promise<void>>();
  private readonly orderedWordsBySymbol = new Map<string, Word[]>();
  /** Only words assigned to a kana card can be asked in an ordinary kana session. */
  private readonly kanaCourseWords = new Set<string>();
  /** Common words written in kana (これ, とても), in the order to learn them. */
  everydayWords: Word[] = [];
  private pictures: PicturesFile['pictures'] = {};
  private breakdowns: BreakdownsFile['breakdowns'] = {};
  private readonly levelBySymbol = new Map<string, KanjiLevel>();
  private index: IndexFile = { componentNames: {}, symbolsByLevel: { 5: '', 4: '', 3: '', 2: '', 1: '', 0: '' } };

  private referenceRows?: Map<string, DictionaryRow>;

  private readonly readDictionary?: (file: string) => DictionaryRow[];

  constructor(readContent: ContentReader, readDictionary?: (file: string) => DictionaryRow[]) {
    this.readDictionary = readDictionary;
    this.readContent = readContent;
  }

  async loadBasics(): Promise<void> {
    const [kana, index, everydayWords, pictures, breakdowns] = await Promise.all([
      this.readContent('kana.json') as Promise<KanaFile>,
      this.readContent('index.json') as Promise<IndexFile>,
      this.readContent('kana-words.json') as Promise<EverydayWordsFile>,
      this.readContent('pictures.json') as Promise<PicturesFile>,
      this.readContent('breakdowns.json') as Promise<BreakdownsFile>,
    ]);

    this.addBasics(kana, index, everydayWords, pictures, breakdowns);
  }

  /** For hosts that already have the files, such as the native apps. */
  addBasics(
    kana: KanaFile, index: IndexFile, everydayWords: EverydayWordsFile, { pictures }: PicturesFile, { breakdowns }: BreakdownsFile,
  ): void {
    // Reopening the same host after a failed transaction must not append a second kana chart.
    if (this.charactersByScript.has('hiragana')) return;
    this.index = index;
    this.pictures = pictures;
    this.breakdowns = breakdowns;

    for (const level of ALL_LEVELS) {
      const symbols = this.getSymbolsOfLevel(level);
      symbols.forEach(symbol => this.levelBySymbol.set(symbol, level));
    }

    // Let the full dictionary override a starter spelling if it gains examples later.
    for (const word of FIRST_WORDS) {
      this.words.set(word.text, word);
      for (const symbol of new Set([...word.text].filter(isKanji))) addToGroup(this.wordsBySymbol, symbol, word);
    }
    this.addContent(kana);
    kana.characters.forEach(character => character.wordTexts.forEach(text => this.kanaCourseWords.add(text)));
    this.everydayWords = everydayWords.words;
    // A few also belong to the practice of single kana. Here they have sentences and their usual meaning.
    this.everydayWords.forEach(word => this.words.set(word.text, word));
  }

  /** Only some simple kanji have one. */
  getPicture(symbol: string): KanjiPicture | undefined {
    return this.pictures[symbol];
  }

  /** The simpler parts of a kanji. A kanji that cannot be divided into meaningful parts has none. */
  getBreakdown(symbol: string): KanjiBreakdown | undefined {
    return this.breakdowns[symbol];
  }

  isEverydayWord(text: string): boolean {
    return this.everydayWords.some(word => word.text === text);
  }

  isKanaCourseWord(text: string): boolean {
    return this.kanaCourseWords.has(text);
  }

  isLevelLoaded(level: KanjiLevel): boolean {
    return this.kanjiByLevel.has(level);
  }

  /** For hosts that already have the file, such as the native apps. */
  addLevel(level: KanjiLevel, levelFile: KanjiLevelFile): void {
    if (this.isLevelLoaded(level)) {
      return;
    }

    this.addContent(levelFile);
    this.kanjiByLevel.set(level, this.sortByLessons(level, levelFile.characters));
    this.levelLoads.set(level, Promise.resolve());
  }

  private sortByLessons(level: KanjiLevel, characters: Character[]): Character[] {
    const positions = new Map(this.getSymbolsOfLevel(level).map((symbol, position) => [symbol, position]));

    return characters.toSorted((first, second) => (positions.get(first.symbol) ?? 0) - (positions.get(second.symbol) ?? 0));
  }

  async loadLevels(levels: KanjiLevel[]): Promise<void> {
    await Promise.all(levels.map(level => this.loadLevel(level)));
  }

  private loadLevel(level: KanjiLevel): Promise<void> {
    const currentLoad = this.levelLoads.get(level);

    if (currentLoad) {
      return currentLoad;
    }

    const load = this.readContent(getLevelFileName(level)).then(file => {
      this.addLevel(level, file as KanjiLevelFile);
    });

    // A failed download must not block a later attempt.
    load.catch(() => this.levelLoads.delete(level));
    this.levelLoads.set(level, load);

    return load;
  }

  private addContent(file: KanjiLevelFile | KanaFile): void {
    for (const character of file.characters) {
      this.characters.set(character.symbol, character);
      addToGroup(this.charactersByScript, character.script, character);
      character.onReadings.forEach(reading => addToGroup(this.kanjiByOnReading, reading, character));
      character.components.forEach(component => addToGroup(this.kanjiByComponent, component, character));

      if (character.phoneticComponent) {
        addToGroup(this.kanjiByPhonetic, character.phoneticComponent, character);
      }
    }

    for (const [symbol, paths] of Object.entries(file.strokes)) {
      this.strokes.set(symbol, paths);
    }

    for (const word of file.words) {
      this.words.set(word.text, word);
      const kanjiInWord = new Set([...word.text].filter(isKanji));
      kanjiInWord.forEach(kanji => addToGroup(this.wordsBySymbol, kanji, word));
    }

    this.orderedWordsBySymbol.clear();
  }

  find(symbol: string): Character | undefined {
    return this.characters.get(symbol);
  }

  get(symbol: string): Character {
    const character = this.characters.get(symbol);

    if (!character) {
      throw new Error(`"${symbol}" has not been loaded.`);
    }

    return character;
  }

  has(symbol: string): boolean {
    return this.characters.has(symbol);
  }

  getStrokes(symbol: string): string[] {
    const paths = this.strokes.get(symbol);

    if (paths?.length || this.find(symbol)?.kanaGroup !== 'combined') {
      return paths ?? [];
    }

    // Combined sounds reuse the two letter models for both introductions and scheduled practice.
    const combined = composeKanaStrokes(symbol, this.strokes);
    this.strokes.set(symbol, combined);

    return combined;
  }

  /** Looking up a word must never add it to the lists that feed automatic introductions. */
  get dictionary(): ReadonlyMap<string, DictionaryRow> {
    if (!this.referenceRows) {
      const file = this.index.dictionaryFile;
      const rows = file && this.readDictionary ? this.readDictionary(file) : [];
      this.referenceRows = new Map(rows.map(row => [row[0], row]));
    }
    return this.referenceRows;
  }

  /** Speculative course lookups must not load a dictionary or change after a search. */
  findCourseWord(text: string): Word | undefined {
    return this.words.get(text);
  }

  /** Resolve a specific card, including a saved word from an earlier launch. */
  findWord(text: string): Word | undefined {
    const courseWord = this.words.get(text);
    if (courseWord) return courseWord;
    const row = this.dictionary.get(text);
    if (!row) return undefined;
    const [, reading, , meanings, wordClass, markup, otherReadings] = row;
    return { text, reading, otherReadings, meanings, wordClass, markup, sentences: [], kanjiReadings: {} };
  }

  getWord(text: string): Word {
    const word = this.findWord(text);

    if (!word) {
      throw new Error(`The word "${text}" has not been loaded.`);
    }

    return word;
  }

  /** Older content packs have no spelling index and use the level-file fallback. */
  get characterSearchFile(): string | undefined {
    return this.index.characterSearchFile;
  }

  get wordSearchFile(): string | undefined {
    return this.index.wordSearchFile;
  }

  get indexedSpellings(): readonly string[] | undefined {
    return this.index.wordSpellings;
  }

  getAllWords(): Word[] {
    return [...this.words.values()];
  }

  /** The chosen words first, then any other loaded word with this character. */
  getWordsFor(symbol: string): Word[] {
    const known = this.orderedWordsBySymbol.get(symbol);

    if (known) {
      return known;
    }

    const chosenWords = (this.find(symbol)?.wordTexts ?? []).flatMap(text => this.words.get(text) ?? []);
    const otherWords = this.wordsBySymbol.get(symbol) ?? [];
    const words = [...new Set([...chosenWords, ...otherWords])];
    this.orderedWordsBySymbol.set(symbol, words);

    return words;
  }

  getKanjiOfLevel(level: KanjiLevel): Character[] {
    return this.kanjiByLevel.get(level) ?? [];
  }

  getKana(script: 'hiragana' | 'katakana'): Character[] {
    return this.charactersByScript.get(script) ?? [];
  }

  /** Characters a learner would meet alongside this one. */
  getPeers(character: Character): Character[] {
    if (character.script === 'kanji') {
      return this.getKanjiOfLevel(character.level);
    }

    return this.getKana(character.script);
  }

  getLoadedKanji(): Character[] {
    return this.charactersByScript.get('kanji') ?? [];
  }

  getKanjiWithOnReading(reading: string): Character[] {
    return this.kanjiByOnReading.get(reading) ?? [];
  }

  getKanjiWithPhonetic(component: string): Character[] {
    return this.kanjiByPhonetic.get(component) ?? [];
  }

  getKanjiWithComponent(component: string): Character[] {
    return this.kanjiByComponent.get(component) ?? [];
  }

  getComponentName(component: string): string {
    return this.index.componentNames[component] ?? '';
  }

  /** Known for every kanji, even before its level has been loaded. */
  getSymbolsOfLevel(level: KanjiLevel): string[] {
    return [...this.index.symbolsByLevel[level]];
  }

  /** Reuse the ordered sign index instead of loading the full kanji catalogue on a kana or word shelf. */
  indexedKanjiLessons(): string[][] | undefined {
    const sizes = this.index.kanjiLessonSizes;
    if (!sizes) return;
    const signs = ALL_LEVELS.flatMap(level => this.getSymbolsOfLevel(level));
    let start = 0;
    return sizes.map(size => {
      const lesson = signs.slice(start, start + size);
      start += size;
      return lesson;
    });
  }

  getLevel(symbol: string): KanjiLevel | undefined {
    return this.levelBySymbol.get(symbol);
  }

  /** The skills that make sense for a character: 語 has no common kun reading, きゃ has no vocabulary examples. */
  getSkills(character: Character): Skill[] {
    const hasWords = character.wordTexts.length > 0;
    const hasKunReading = character.kunReadings.length > 0;

    if (character.script !== 'kanji') {
      const kanaSkills: Skill[] = ['recognition', 'listening'];

      if (this.getStrokes(character.symbol).length > 0) {
        kanaSkills.push('writing');
      }

      if (hasWords) {
        kanaSkills.push('vocabulary');
      }

      return kanaSkills;
    }

    const skills: Skill[] = ['recognition', 'meaning', 'writing'];

    if (character.onReadings.length > 0) {
      skills.push('onyomi');
    }

    if (hasKunReading) {
      skills.push('kunyomi');
    }

    if (hasWords || hasKunReading) {
      skills.push('listening');
    }

    if (hasWords) {
      skills.push('vocabulary');
    }

    return skills;
  }
}

/** The preferred readings can be changed by the learner for each kanji. */
export interface PreferredReadings {
  on?: string;
  kun?: string;
}

export function getDisplayedReadings(character: Character, preferred: PreferredReadings = {}): { on: string | null; kun: string | null } {
  return {
    on: preferred.on ?? character.onReadings[0] ?? null,
    kun: preferred.kun ?? character.kunReadings[0] ?? null,
  };
}

/**
 * The one sound that best stands for a character: 人 is "hito", 食 is "taberu", 本 is "hon".
 * A kun reading that works as a word comes first, then the word written with this kanji alone.
 */
export function getMainPronunciation(library: ContentLibrary, character: Character, preferred: PreferredReadings = {}): string {
  if (character.script !== 'kanji') {
    return character.symbol;
  }

  const { on, kun } = getDisplayedReadings(character, preferred);
  const wordAlone = library.findCourseWord(character.symbol);
  const isKunChosenByLearner = preferred.kun !== undefined;
  const isLedByOn = character.leadingReading === 'on' && !isKunChosenByLearner;
  const isLedByKun = character.leadingReading === 'kun' || isKunChosenByLearner;

  if (on && isLedByOn) {
    return on;
  }

  const isKunACompleteWord = kun !== null && (kun.includes('.') || wordAlone?.reading === kun);

  if (kun && (isKunACompleteWord || isLedByKun)) {
    return withoutOkuriganaDot(kun);
  }

  if (wordAlone) {
    return wordAlone.reading;
  }

  return withoutOkuriganaDot(kun ?? on ?? character.symbol);
}
