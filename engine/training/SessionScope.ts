/** What a session is about: the script, the levels, and the characters in it, met or still new. */
import { ALL_LEVELS } from '../content/ContentLibrary.ts';
import { findKanaRow } from '../content/kanaRows.ts';
import type { Character, KanaGroup, KanjiLevel, Script } from '../content/types.ts';
import type { Skill } from '../core/skills.ts';
import { hasUniqueSound } from '../exercises/kana.ts';
import type { Question } from '../questions/types.ts';
import { questionTargets } from './questionTargets.ts';
import { getStudiedSkills, listNewKanaToday, remainingIntroductions } from './progress.ts';
import { listChosenSymbols } from './studyList.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export class SessionScope {
  private readonly options: TrainingOptions;
  /** Kanji the learner put on their list. They are studied in ordinary sessions whatever their level, and come first. */
  private readonly chosenSymbols: Set<string>;
  /** Keep these kanji in the vocabulary pool, but don't fill spare questions with them. */
  private readonly knownBeforeStudy = new Set<string>();
  private readonly skippedHere = new Set<string>();
  private readonly skippedWords = new Set<string>();
  /** An explicit lesson uses its own script without changing what the learner normally studies. */
  readonly script: Script;
  /** The characters the learner has met and this session may ask about. */
  readonly pool: Set<Character>;

  constructor(options: TrainingOptions) {
    this.options = options;
    const { onlySymbols, onlyLevel, library, learner } = options;
    const firstChosen = onlySymbols?.find(symbol => library.has(symbol));
    const chosenScript = firstChosen ? library.get(firstChosen).script : learner.settings.study.script;
    this.script = onlyLevel === undefined ? chosenScript : 'kanji';

    const isOrdinaryKanji = this.script === 'kanji' && onlySymbols === undefined && onlyLevel === undefined && options.profile.source !== 'custom';
    this.chosenSymbols = new Set(isOrdinaryKanji ? listChosenSymbols(learner) : []);
    this.pool = new Set(this.listKnownCharacters());

    const hasRequestedExercises = Object.values(options.profile.exactQuestionCounts).some(count => count > 0);
    if (isOrdinaryKanji && options.profile.source === 'new-and-known' && !options.includesExtraExercises && !hasRequestedExercises) {
      // Marking a card known seeds its memories without an exercise. This also recognises
      // older saves, even if a word has since supplied evidence for some of the skills.
      for (const { symbol } of this.pool) {
        const memories = Object.values(learner.getProgress(symbol)?.memories ?? {});
        if (memories.some(memory => memory.lastExerciseId === '')) this.knownBeforeStudy.add(symbol);
      }
    }
  }

  /** A mark on the current card takes effect even inside a manually chosen lesson. */
  skipCharacter(symbol: string): void {
    this.skippedHere.add(symbol);
  }

  skipWord(text: string): void {
    this.skippedWords.add(text);
  }

  /** Check the actual targets: a board can test characters other than its anchor,
   * and a word can use a known sign without testing the sign itself. */
  excludes(question: Question, exerciseId: string): boolean {
    if (!this.skippedHere.size && !this.skippedWords.size) return false;
    if (question.wordText !== undefined && this.skippedWords.has(question.wordText)) return true;
    if (question.kind === 'word-sprint') return this.skippedHere.has(question.symbol);
    const target = questionTargets(question, exerciseId);
    const skipped = target.kind === 'character' ? this.skippedHere : this.skippedWords;
    return 'texts' in target ? target.texts.some(text => skipped.has(text)) : skipped.has(target.text);
  }

  canReviewWord(text: string): boolean {
    return !this.skippedWords.has(text);
  }

  /** Exercises may choose a word themselves. Keep the exclusion local to their copy of the pool. */
  get practiceWordTexts(): Set<string> {
    const available = new Set(this.options.learner.shownWordTexts);
    for (const text of this.skippedWords) available.delete(text);
    return available;
  }

  /** Reserve standalone practice for due or missed skills, unless explicitly requested.
   * Knowing the character says nothing about a word containing it. */
  canReviewCharacter({ symbol }: Character, skill: Skill): boolean {
    if (this.skippedHere.has(symbol)) return false;
    if (!this.knownBeforeStudy.has(symbol)) return true;

    const { learner, getNow = Date.now } = this.options;
    return learner.isRepeatedMoreOften(symbol) || !learner.getMemory(symbol, skill)?.wasLastAnswerCorrect
      || learner.isSkillDue(symbol, skill, getNow());
  }

  get levels(): KanjiLevel[] {
    const { onlyLevel, learner } = this.options;

    return onlyLevel === undefined ? learner.settings.study.levels : [onlyLevel];
  }

  private get kanaGroups(): KanaGroup[] {
    return this.options.learner.settings.study.kanaGroups;
  }

  /** Named characters override the session type's source. Kana still follow the daily introduction limit. */
  get isAboutChosenSymbols(): boolean {
    return this.options.onlySymbols !== undefined;
  }

  get allowsNewCharacters(): boolean {
    if (this.options.practiceTargets) return false;
    const { source } = this.options.profile;

    return this.isAboutChosenSymbols || (source !== 'known' && source !== 'missed');
  }

  get courseRhythm() { return this.options.courseRhythm; }

  get isConsolidating() { return this.options.practiceTargets !== undefined; }

  /** Everyday words belong to studying kanji in general, not to a chosen list or a single level. */
  get includesEverydayWords(): boolean {
    if (this.isConsolidating) return false;
    const { onlyLevel, profile } = this.options;
    const isGeneral = profile.source === 'new-and-known' || profile.source === 'known';

    return this.script === 'kanji' && onlyLevel === undefined && !this.isAboutChosenSymbols && isGeneral;
  }

  private includes(character: Character): boolean {
    const { source, customSymbols, maximumStrokes } = this.options.profile;

    if (this.options.onlySymbols) {
      return character.script === this.script && this.options.onlySymbols.includes(character.symbol);
    }

    if (character.script !== this.script) {
      return false;
    }

    if (this.script !== 'kanji') {
      return this.kanaGroups.includes(character.kanaGroup);
    }

    if (source === 'custom') {
      return customSymbols.includes(character.symbol);
    }

    if (this.chosenSymbols.has(character.symbol)) {
      return true;
    }

    const isWithinStrokeLimit = maximumStrokes === 0 || character.strokeCount <= maximumStrokes;

    return this.levels.includes(character.level) && isWithinStrokeLimit;
  }

  private listKnownCharacters(): Character[] {
    const { library, learner, profile } = this.options;
    const introduced = learner.introducedSymbols.flatMap(symbol => library.find(symbol) ?? []);
    const focus = this.options.practiceTargets;
    const inScope = introduced.filter(character => this.includes(character) && (!focus || focus.has(character.symbol)));

    if (this.isAboutChosenSymbols) {
      return inScope;
    }

    const wantsOnlyMissed = profile.source === 'missed';

    return inScope.filter(character => {
      const isUnwantedMastered = profile.skipsMastered && this.isMastered(character);
      const isUnwantedReliable = wantsOnlyMissed && !this.hasBeenMissedOften(character);

      return !isUnwantedMastered && !isUnwantedReliable;
    });
  }

  private isMastered(character: Character): boolean {
    const { library, learner, getNow = Date.now } = this.options;

    return learner.summarize(character.symbol, getStudiedSkills(learner, library, character), getNow()).isMastered;
  }

  private hasBeenMissedOften({ symbol }: Character): boolean {
    const memories = Object.values(this.options.learner.getProgress(symbol)?.memories ?? {});

    return memories.some(memory => {
      const missShare = memory.lapseCount / memory.reviewCount;

      return !memory.wasLastAnswerCorrect || missShare > 0.25;
    });
  }

  /** The skills of a character this session practises. */
  getPracticedSkills(character: Character): Skill[] {
    const { library, profile, hasAudio } = this.options;

    return library.getSkills(character).filter(skill => {
      const canBeHeard = hasAudio || skill !== 'listening';

      return profile.enabledSkills.includes(skill) && canBeHeard;
    });
  }

  /** Ordinary practice trains listening through dictation. A homophone uses a written
   * prompt instead, so a separate listening exercise is optional, never a prerequisite. */
  countSkillsForLearning(character: Character): number {
    const skills = this.getPracticedSkills(character);
    const skipsDictation = character.script !== 'kanji' && !hasUniqueSound(character);

    // Vocabulary is assessed on its own word row. Without unique dictation (e.g. づ)
    // requiring it as a third character skill can block the next alphabet forever.
    return Math.max(1, skills.filter(skill => !(skipsDictation && skill === 'listening')
      && !(this.options.characterTurn && character.script !== 'kanji' && skill === 'vocabulary')).length);
  }

  /** A chosen kana lesson can include disabled groups, but never starts two rows at once. */
  listNewCharacters(now: number): Character[] {
    const { learner, library, onlySymbols } = this.options;

    if (this.script !== 'kanji') {
      if (onlySymbols) {
        // A custom lesson may put any row first. Keep its order, even for a subset of a row.
        const unseen = [...new Set(onlySymbols)].filter(symbol => findKanaRow(symbol)?.script === this.script && !learner.isIntroduced(symbol));
        const nextRow = findKanaRow(unseen[0]);
        const remaining = remainingIntroductions(learner, now);

        return unseen.filter(symbol => findKanaRow(symbol) === nextRow).slice(0, remaining).map(symbol => library.get(symbol));
      }

      return listNewKanaToday(library, learner, this.script, now, this.courseRhythm?.newCharacters);
    }

    const inOrder = this.listUnseenCharacters();
    const chosen = [...this.chosenSymbols].flatMap(symbol => inOrder.find(character => character.symbol === symbol) ?? []);

    return [...chosen, ...inOrder.filter(({ symbol }) => !this.chosenSymbols.has(symbol))];
  }

  private listUnseenCharacters(): Character[] {
    const { learner, profile } = this.options;
    const unseen = this.listAllCharacters().filter(character => !learner.isIntroduced(character.symbol) && this.includes(character));

    if (profile.order === 'frequency') {
      return unseen.toSorted((first, second) => first.frequencyRank - second.frequencyRank);
    }

    if (profile.order === 'strokes') {
      return unseen.toSorted((first, second) => first.strokeCount - second.strokeCount);
    }

    return unseen;
  }

  private listAllCharacters(): Character[] {
    const { library, profile, onlySymbols } = this.options;

    if (onlySymbols) {
      return onlySymbols.flatMap(symbol => library.find(symbol) ?? []);
    }

    if (profile.source === 'custom') {
      return [...new Set(profile.customSymbols)].flatMap(symbol => library.find(symbol) ?? []);
    }

    const easiestLevelFirst = ALL_LEVELS.filter(level => this.levels.includes(level));

    const inLevels = easiestLevelFirst.flatMap(level => library.getKanjiOfLevel(level));
    const chosen = [...this.chosenSymbols].flatMap(symbol => library.find(symbol) ?? []);

    return [...new Set([...inLevels, ...chosen])];
  }
}
