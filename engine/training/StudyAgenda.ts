/**
 * Everything the learner could practise now, one entry for each scheduled memory: the meaning, the
 * writing, the two readings and the sound of a character, and the reading of a word. Each entry knows its stage, that is,
 * which exercises suit it, and how urgent it is. docs/LEARNING.md describes the stages.
 */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { isDerivedKana } from '../content/kanaRows.ts';
import type { Character, ReadingKind, Word } from '../content/types.ts';
import { isKanji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordProgress } from '../core/learnerData.ts';
import { getRecallChance, isDue, type Memory, type ReviewPolicy } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import { hasUniqueSound } from '../exercises/kana.ts';
import { isWrittenInKana } from '../exercises/listening.ts';
import {
  hasBeenRecalled, hasFinishedTracing, isConfidentlyRead, isHeldInMemory, isOnlyTraced, wasEverRight, KANA_WRITING_WITHOUT_SOUND, WRITING_REVIEWS_BEFORE_PAUSE,
} from './learningPlan.ts';
import { isReadingAskedAlone, SKILL_BY_READING_KIND } from './scheduledReviews.ts';
import { listSymbolsInWord } from './wordSymbols.ts';

/** One way to ask about an entry. */
export interface StudyChoice {
  exerciseId: string;
  skill: Skill;
  wordText?: string;
}

export interface StudyEntry {
  id: string;
  /** The character the question is about. For a word, one of its characters. */
  character: Character;
  /** Every character involved, to keep questions about the same one apart. */
  symbols: string[];
  /** The exercises of the current stage, most suitable first. Never empty. */
  choices: StudyChoice[];
  /** Its review is due, or its stage has just opened. */
  isWaiting: boolean;
  /** It was practised before and its review is due. */
  isDue: boolean;
  /** Below 1: can wait. From 1 to about 4: how urgent. */
  need: number;
  /** Set when it is a common kana word, which is no character's. */
  everydayWordText?: string;
  /** Writing from memory would begin with it. */
  startsWriting: boolean;
}

export function isAboutWriting({ choices }: StudyEntry): boolean {
  return choices[0].skill === 'writing';
}

export interface AgendaOptions {
  library: ContentLibrary;
  learner: Learner;
  pool: ReadonlySet<Character>;
  canUse(exerciseId: string): boolean;
  isPractised(character: Character, skill: Skill, wordText?: string): boolean;
  includesEverydayWords: boolean;
  /** Prefer one due character to incidental repetitions of every other character in a compound. */
  prefersShortWriting?: boolean;
  getNow(): number;
}

const NEED_OF_NEW_STAGE = 1.5;
const MOST_COUNTED_FORGETTING = 3;

export class StudyAgenda {
  private readonly options: AgendaOptions;
  private readonly entriesById = new Map<string, StudyEntry>();

  constructor(options: AgendaOptions) {
    this.options = options;
    const { pool, learner } = options;

    pool.forEach(character => this.refreshCharacter(character));
    learner.shownWordTexts.forEach(text => this.refreshWord(text));
  }

  /** While many writing reviews are due, characters that were only traced wait before they are written from memory. */
  get entries(): StudyEntry[] {
    const entries = [...this.entriesById.values()];

    return this.isNewWritingPaused ? entries.filter(entry => !entry.startsWriting) : entries;
  }

  get isNewWritingPaused(): boolean {
    const dueWriting = [...this.entriesById.values()].filter(entry => entry.isDue && isAboutWriting(entry));

    return dueWriting.length >= WRITING_REVIEWS_BEFORE_PAUSE;
  }

  /** Brings everything about these characters and this word up to date, after an answer or a new card. */
  refresh(symbols: Iterable<string>, wordText?: string): void {
    const { library, learner, pool } = this.options;

    for (const symbol of symbols) {
      const character = library.find(symbol);

      if (character && pool.has(character)) {
        this.refreshCharacter(character);
        const shownWords = library.getWordsFor(symbol).filter(word => learner.isWordShown(word.text));
        shownWords.forEach(word => this.refreshWord(word.text));
      }
    }

    if (wordText !== undefined && learner.isWordShown(wordText)) {
      this.refreshWord(wordText);
    }
  }

  /**
   * The kanji of a word that the learner could mix up: one that looks like another kanji already met.
   * Only such a word is worth completing before it is typed.
   */
  findConfusableKanji(word: Word): Character | undefined {
    const { library, learner, pool } = this.options;
    const kanjiInWord = word.text.length > 1 ? [...word.text].filter(isKanji).flatMap(symbol => library.find(symbol) ?? []) : [];

    return kanjiInWord.find(character => {
      const isKnownLookAlike = (symbol: string) => learner.isIntroduced(symbol) && !word.text.includes(symbol);

      return pool.has(character) && this.canStandFor(character, word) && character.similar.some(isKnownLookAlike);
    });
  }

  private setEntry(id: string, entry: StudyEntry | null): void {
    if (entry) {
      this.entriesById.set(id, entry);
    } else {
      this.entriesById.delete(id);
    }
  }

  private refreshCharacter(character: Character): void {
    const { symbol } = character;
    const isKanjiCharacter = character.script === 'kanji';

    this.setEntry(`${symbol} meaning`, isKanjiCharacter ? this.describeMeaning(character) : this.describeKanaSound(character));
    this.setEntry(`${symbol} writing`, this.describeWriting(character));
    this.setEntry(`${symbol} on`, isKanjiCharacter ? this.describeReading(character, 'on') : null);
    this.setEntry(`${symbol} kun`, isKanjiCharacter ? this.describeReading(character, 'kun') : null);
    this.setEntry(`${symbol} listening`, isKanjiCharacter ? this.describeListening(character) : null);
  }

  private refreshWord(text: string): void {
    const word = this.options.library.findWord(text);

    if (word) {
      const isEveryday = this.options.includesEverydayWords && this.options.library.isEverydayWord(text);
      const describe = isEveryday ? this.describeEverydayWord : this.describeWord;
      this.setEntry(`word ${text}`, describe.call(this, word, this.options.learner.getWordProgress(text)!));
    }
  }

  // Entries of a character

  private describeMeaning(character: Character): StudyEntry | null {
    const recognition = this.getMemory(character, 'recognition');
    const meaning = this.getMemory(character, 'meaning');
    const canChoose = this.canAsk(character, 'kanji-meaning', 'recognition');
    const canRecall = this.canAsk(character, 'type-meaning', 'meaning');
    const hasBeenMet = recognition?.wasLastAnswerCorrect || hasBeenRecalled(meaning) || !canChoose;

    if (hasBeenMet && canRecall) {
      return this.createEntry(`${character.symbol} meaning`, character, meaning, [{ exerciseId: 'type-meaning', skill: 'meaning' }], true);
    }

    return canChoose
      ? this.createEntry(`${character.symbol} meaning`, character, recognition, [{ exerciseId: 'kanji-meaning', skill: 'recognition' }])
      : null;
  }

  /** The sound of a kana takes the place of a meaning. Choosing and typing it train the same memory. */
  private describeKanaSound(character: Character): StudyEntry | null {
    const recognition = this.getMemory(character, 'recognition');
    const canChoose = this.canAsk(character, 'kana-romaji', 'recognition');
    const canRecall = this.canAsk(character, 'type-romaji', 'recognition');
    const hasBeenMet = recognition?.wasLastAnswerCorrect || hasBeenRecalled(recognition) || !canChoose;

    if (!canChoose && !canRecall) {
      return null;
    }

    // The card already tested the marked form with a choice. Ask for its sound unaided
    // instead of repeating the choice. After a miss, the ordinary easier stage still applies.
    const canSkipFirstChoice = !recognition && isDerivedKana(character.symbol);
    const exerciseId = (hasBeenMet || canSkipFirstChoice) && canRecall ? 'type-romaji' : 'kana-romaji';

    return this.createEntry(`${character.symbol} meaning`, character, recognition, [{ exerciseId, skill: 'recognition' }], canRecall);
  }

  /** Opens once the meaning was recalled, so that a new kanji does not bring everything at once. */
  private describeReading(character: Character, kind: ReadingKind): StudyEntry | null {
    const { learner, library } = this.options;
    const skill = SKILL_BY_READING_KIND[kind];
    const canRecallMeaning = this.canAsk(character, 'type-meaning', 'meaning');
    const knowsMeaning = !canRecallMeaning || hasBeenRecalled(this.getMemory(character, 'meaning'));

    if (!knowsMeaning || !this.canAsk(character, 'type-reading', skill) || !isReadingAskedAlone(learner, library, character, kind)) {
      return null;
    }

    return this.createEntry(`${character.symbol} ${kind}`, character, this.getMemory(character, skill), [{ exerciseId: 'type-reading', skill }], true);
  }

  private describeWriting(character: Character): StudyEntry | null {
    const canBeDrawn = this.options.library.getStrokes(character.symbol).length > 0;

    if (!canBeDrawn) {
      return null;
    }

    const memory = this.getMemory(character, 'writing');
    const choices = this.listWritingChoices(character, memory);


    if (choices.length === 0) {
      return null;
    }

    const entry = this.createEntry(`${character.symbol} writing`, character, memory, choices);
    const startsWriting = isOnlyTraced(memory) && choices[0].exerciseId !== 'trace';

    return { ...entry, startsWriting, isDue: entry.isDue && !startsWriting };
  }

  private listWritingChoices(character: Character, memory: Memory | undefined): StudyChoice[] {
    const canUse = (choice: StudyChoice) => this.canAsk(character, choice.exerciseId, choice.skill);
    const tracing = [{ exerciseId: 'trace', skill: 'writing' } as const].filter(canUse);
    const fromMemory = this.listChoicesFromMemory(character).filter(canUse);

    if (!hasFinishedTracing(memory) && tracing.length > 0) {
      return tracing;
    }

    if (isHeldInMemory(memory)) {
      const inWords = this.listWordWritingChoices(character, memory!.reviewCount).filter(canUse);

      if (inWords.length > 0) {
        return inWords;
      }
    }

    return fromMemory.length > 0 ? fromMemory : tracing;
  }

  private listChoicesFromMemory(character: Character): StudyChoice[] {
    const canBeAskedBySound = character.script !== 'kanji' && hasUniqueSound(character) && this.options.canUse('write-kana-sound');

    return [{ exerciseId: canBeAskedBySound ? 'write-kana-sound' : KANA_WRITING_WITHOUT_SOUND, skill: 'writing' }];
  }

  /** An adaptive plan favours a single gap first. Whole words are still available on request,
   * or after a few writing reviews when there is no suitable gap. */
  private listWordWritingChoices(character: Character, turn: number): StudyChoice[] {
    const confidentWords = this.listShownWords(character).filter(({ progress }) => isConfidentlyRead(progress)).map(({ word }) => word);
    const wordsForOneKanji = confidentWords.filter(word => word.text.length > 1 && word.kanjiReadings[character.symbol] !== undefined);
    const prefersGap = this.options.prefersShortWriting && (turn <= 3 || wordsForOneKanji.length > 0);
    const wordsToWriteWhole = prefersGap ? [] : confidentWords.filter(word => word.sentences.length > 0 && this.canWriteEveryKanji(word));
    const choices: StudyChoice[] = [];

    if (wordsForOneKanji.length > 0) {
      choices.push({ exerciseId: 'kakitori', skill: 'writing', wordText: wordsForOneKanji[turn % wordsForOneKanji.length].text });
    }

    if (wordsToWriteWhole.length > 0) {
      choices.push({ exerciseId: 'write-in-japanese', skill: 'writing', wordText: wordsToWriteWhole[turn % wordsToWriteWhole.length].text });
    }

    return turn % 2 === 0 ? choices : choices.reverse();
  }

  private canWriteEveryKanji(word: Word): boolean {
    return [...word.text].filter(isKanji).every(symbol => isHeldInMemory(this.options.learner.getMemory(symbol, 'writing')));
  }

  private describeListening(character: Character): StudyEntry | null {
    const memory = this.getMemory(character, 'listening');
    const readableWords = this.listShownWords(character).filter(({ word, progress }) => {
      return hasBeenRecalled(progress.reading) && word.kanjiReadings[character.symbol] !== undefined && isWrittenInKana(word.reading);
    });

    if (readableWords.length === 0 || !this.canAsk(character, 'listen-type', 'listening')) {
      return null;
    }

    const { word } = readableWords[(memory?.reviewCount ?? 0) % readableWords.length];
    const choice: StudyChoice = { exerciseId: 'listen-type', skill: 'listening', wordText: word.text };

    return this.createEntry(`${character.symbol} listening`, character, memory, [choice]);
  }

  private listShownWords(character: Character): { word: Word; progress: WordProgress }[] {
    const { library, learner } = this.options;

    return library.getWordsFor(character.symbol).flatMap(word => {
      const progress = learner.getWordProgress(word.text);

      return progress ? [{ word, progress }] : [];
    });
  }

  // Entries of a word

  private describeWord(word: Word, progress: WordProgress): StudyEntry | null {
    const { library, pool } = this.options;
    const symbols = listSymbolsInWord(library, word);
    // An independently opened word can outlive, or reach beyond, the active
    // character catalogue. Never schedule it against a partial spelling.
    const charactersInPool: Character[] = [];
    for (const symbol of symbols) {
      const character = library.find(symbol);
      if (!character) return null;
      if (pool.has(character)) charactersInPool.push(character);
    }
    const askedCharacters = charactersInPool.filter(character => this.canStandFor(character, word));

    if (askedCharacters.length === 0) {
      return null;
    }

    const kanjiToComplete = progress.reading === null && !wasEverRight(progress.meaning) ? this.findConfusableKanji(word) : undefined;
    const character = kanjiToComplete ?? askedCharacters[(progress.reading?.reviewCount ?? 0) % askedCharacters.length];
    const choices = this.listWordChoices(word, progress, character).filter(choice => this.canAsk(character, choice.exerciseId, choice.skill, word.text));

    if (choices.length === 0) {
      return null;
    }

    const canRecall = choices.some(({ exerciseId }) => exerciseId !== 'reading-in-word');

    return this.createEntry(`word ${word.text}`, character, progress.reading ?? undefined, choices, canRecall, symbols, word.text);
  }

  /** Reading kana is no test, so the meaning is what is remembered: first chosen, then recalled. */
  private describeEverydayWord(word: Word, progress: WordProgress): StudyEntry | null {
    const { library, canUse } = this.options;
    const { meaning } = progress;
    const [firstSymbol] = listSymbolsInWord(library, word);
    const canChoose = canUse('everyday-word-meaning');
    const canRecall = canUse('everyday-word-recall');
    const hasBeenMet = meaning?.wasLastAnswerCorrect || hasBeenRecalled(meaning) || !canChoose;

    if (!canChoose && !canRecall) {
      return null;
    }

    const exerciseId = hasBeenMet && canRecall ? 'everyday-word-recall' : 'everyday-word-meaning';
    const choice: StudyChoice = { exerciseId, skill: 'vocabulary', wordText: word.text };
    const entry = this.createEntry(`word ${word.text}`, library.get(firstSymbol), meaning ?? undefined, [choice], canRecall, [word.text], word.text);

    return { ...entry, everydayWordText: word.text };
  }

  /** A question about a word is asked through one of its characters, which must list the word or have a reading in it. */
  private canStandFor(character: Character, word: Word): boolean {
    if (character.script === 'kanji') {
      return word.kanjiReadings[character.symbol] !== undefined;
    }

    return character.wordTexts.includes(word.text) && this.options.isPractised(character, 'vocabulary');
  }

  private listWordChoices(word: Word, progress: WordProgress, character: Character): StudyChoice[] {
    const wordText = word.text;

    if (character.script !== 'kanji') {
      return [{ exerciseId: 'read-kana-word', skill: 'vocabulary', wordText }];
    }

    const readingSkill = word.kanjiReadings[character.symbol].kind === 'on' ? 'onyomi' : 'kunyomi';
    const chooseReading: StudyChoice = { exerciseId: 'reading-in-word', skill: readingSkill, wordText };
    const typeWord: StudyChoice = { exerciseId: 'type-word', skill: 'vocabulary', wordText };
    const readSentence: StudyChoice = { exerciseId: 'read-sentence', skill: 'vocabulary', wordText };

    if (isConfidentlyRead(progress) && word.sentences.length > 0 && this.options.canUse('read-sentence')) {
      return [readSentence];
    }

    if (hasBeenRecalled(progress.reading) && this.options.canUse('type-word')) {
      return [typeWord];
    }

    // One easy question comes before typing: a new word with a confusable kanji is completed, any other has its reading chosen.
    const isNew = progress.reading === null;
    const hasAnsweredEasyQuestion = isNew ? wasEverRight(progress.meaning) : progress.reading!.wasLastAnswerCorrect;
    const hasSeveralReadings = character.onReadings.length + character.kunReadings.length > 1;
    const typeOrChoose = hasSeveralReadings ? [chooseReading, typeWord] : [typeWord];

    if (hasAnsweredEasyQuestion) {
      return [typeWord];
    }

    return isNew && this.findConfusableKanji(word) ? [{ exerciseId: 'missing-kanji', skill: 'vocabulary', wordText }, ...typeOrChoose] : typeOrChoose;
  }

  // Shared

  private getMemory(character: Character, skill: Skill): Memory | undefined {
    return this.options.learner.getMemory(character.symbol, skill);
  }

  private canAsk(character: Character, exerciseId: string, skill: Skill, wordText?: string): boolean {
    return this.options.canUse(exerciseId) && this.options.isPractised(character, skill, wordText);
  }

  /** @param needsProof The answer should be recalled without options once, soon after it was chosen right. */
  private createEntry(
    id: string, character: Character, memory: Memory | undefined, choices: StudyChoice[], needsProof = false, symbols = [character.symbol], wordText?: string,
  ): StudyEntry {
    const policy = this.options.learner.getReviewPolicy(symbols, wordText);
    const now = this.options.getNow();
    const isReviewDue = memory !== undefined && isDue(memory, policy, now);
    const isStageNew = memory === undefined || (needsProof && !hasBeenRecalled(memory));
    const need = memory ? getReviewNeed(memory, policy, now, isReviewDue) : 0;

    return {
      id, character, symbols, choices,
      isWaiting: isReviewDue || isStageNew,
      isDue: isReviewDue,
      need: isStageNew ? Math.max(NEED_OF_NEW_STAGE, need) : need,
      startsWriting: false,
    };
  }
}

/** Grows with forgetting beyond what the learner accepts, and with past misses. */
export function getReviewNeed(memory: Memory, policy: ReviewPolicy, now: number, isReviewDue: boolean): number {
  const allowedForgetting = 1 - policy.desiredRetention;
  const currentForgetting = 1 - getRecallChance(memory, now);
  const relativeForgetting = Math.min(MOST_COUNTED_FORGETTING, currentForgetting / allowedForgetting);
  const forgetting = isReviewDue ? Math.max(1, relativeForgetting) : Math.min(0.99, relativeForgetting);

  const lastMiss = !memory.wasLastAnswerCorrect && isReviewDue ? 0.9 : 0;
  const pastMisses = isReviewDue ? (0.6 * memory.lapseCount) / (memory.reviewCount + 1) : 0;

  return forgetting + lastMiss + pastMisses;
}
