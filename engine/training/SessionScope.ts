/** What a session is about: the script, the levels, and the characters in it, met or still new. */
import { ALL_LEVELS } from '../content/ContentLibrary.ts';
import type { Character, KanaGroup, KanjiLevel, Script } from '../content/types.ts';
import type { Skill } from '../core/skills.ts';
import { getStudiedSkills } from './progress.ts';
import { listChosenSymbols } from './studyList.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export class SessionScope {
  private readonly options: TrainingOptions;
  /** Kanji the learner put on their list. They are studied in ordinary sessions whatever their level, and come first. */
  private readonly chosenSymbols: Set<string>;
  /** The characters the learner has met and this session may ask about. */
  readonly pool: Set<Character>;

  constructor(options: TrainingOptions) {
    this.options = options;
    const isOrdinarySession = options.onlySymbols === undefined && options.onlyLevel === undefined && options.profile.source !== 'custom';
    this.chosenSymbols = new Set(isOrdinarySession ? listChosenSymbols(options.learner) : []);
    this.pool = new Set(this.listKnownCharacters());
  }

  get script(): Script {
    return this.options.onlyLevel === undefined ? this.options.learner.settings.study.script : 'kanji';
  }

  get levels(): KanjiLevel[] {
    const { onlyLevel, learner } = this.options;

    return onlyLevel === undefined ? learner.settings.study.levels : [onlyLevel];
  }

  private get kanaGroups(): KanaGroup[] {
    return this.options.learner.settings.study.kanaGroups;
  }

  /** The learner named the characters, so daily limits and the source of the session type do not apply. */
  get isAboutChosenSymbols(): boolean {
    return this.options.onlySymbols !== undefined;
  }

  get allowsNewCharacters(): boolean {
    const { source } = this.options.profile;

    return this.isAboutChosenSymbols || (source !== 'known' && source !== 'missed');
  }

  /** Everyday words belong to studying kanji in general, not to a chosen list or a single level. */
  get includesEverydayWords(): boolean {
    const { onlyLevel, profile } = this.options;
    const isGeneral = profile.source === 'new-and-known' || profile.source === 'known';

    return this.script === 'kanji' && onlyLevel === undefined && !this.isAboutChosenSymbols && isGeneral;
  }

  private includes(character: Character): boolean {
    const { source, customSymbols, maximumStrokes } = this.options.profile;

    if (this.options.onlySymbols) {
      return this.options.onlySymbols.includes(character.symbol);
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
    const inScope = introduced.filter(character => this.includes(character));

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

  /** Characters still to be met: those the learner chose, then the others in the order the learner wants them. */
  listNewCharacters(): Character[] {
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

    if (this.script !== 'kanji') {
      return library.getKana(this.script);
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
