/** One character in detail, what the learner changes about it, and browsing all characters. */
import { ALL_LEVELS, getLevelName } from '../../content/ContentLibrary.ts';
import type { Character, KanjiLevel, Script } from '../../content/types.ts';
import { createProfile } from '../../core/profiles.ts';
import { getOverallStrength, matchesFilter, searchCharacters } from '../../training/progress.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { isInMyList, MY_LIST_ID, presentCharacterDetail } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readCardFilter, readLevel, readOptionalText, readScript, readString } from '../requests.ts';

const CARD_FILTERS = [
  { value: 'all', label: 'All' },
  { value: 'studying', label: 'Learning' },
  { value: 'strong', label: 'Strong' },
  { value: 'unseen', label: 'Not started' },
];

const DEFAULT_LEVEL = 5;

export function createCharacterCommands(context: EngineContext): CommandTable {
  return {
    character: request => describeCharacter(context, request),
    'character.mark-known': request => markCharacterAsKnown(context, request),
    'character.forget': request => forgetCharacter(context, request),
    'character.note': request => writeNote(context, request),
    'character.prefer-reading': request => preferReading(context, request),
    'character.toggle-list': request => toggleInMyList(context, request),
    browse: request => browse(context, request),
  };
}

function findRequestedCharacter(context: EngineContext, request: EngineRequest): Character {
  const symbol = readString(request, 'symbol');

  return context.findCharacter(symbol);
}

function presentDetail(context: EngineContext, character: Character): unknown {
  const learner = context.requireLearner();

  return presentCharacterDetail(context.library, learner, character, context.now, context.hasAudio);
}

function describeCharacter(context: EngineContext, request: EngineRequest): unknown {
  const character = findRequestedCharacter(context, request);

  return presentDetail(context, character);
}

function markCharacterAsKnown(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  const skills = context.library.getSkills(character);
  learner.markAsKnown(character.symbol, skills, context.now);

  return presentDetail(context, character);
}

function forgetCharacter(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  learner.forget(character.symbol);

  return presentDetail(context, character);
}

function writeNote(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  const text = readOptionalText(request, 'text');
  learner.writeNote(character.symbol, text);

  return null;
}

function preferReading(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  const kind = request.kind === 'kun' ? 'kun' : 'on';
  const reading = readString(request, 'reading');
  const readingsOfKind = listReadingsOfKind(character, kind);

  if (!readingsOfKind.includes(reading)) {
    throw new EngineFailure('invalid-request', `${reading} is not a reading of ${character.symbol}.`);
  }

  learner.preferReadings(character.symbol, { [kind]: reading });

  return presentDetail(context, character);
}

/** Every reading of one kind, the rare ones included, since a learner may want one of those. */
function listReadingsOfKind(character: Character, kind: 'on' | 'kun'): string[] {
  if (kind === 'on') {
    return [...character.onReadings, ...character.rareOnReadings];
  }

  return [...character.kunReadings, ...character.rareKunReadings];
}

/** "My list" is a session type of its own, created with the first kanji added to it. */
function toggleInMyList(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  const { symbol } = character;
  const existingList = learner.profiles.find(profile => profile.id === MY_LIST_ID);
  const list = existingList ?? createProfile({
    id: MY_LIST_ID, name: 'My list', description: 'The kanji you collected', source: 'custom', adaptsToWeakSkills: true,
  });

  const isListed = isInMyList(learner, symbol);
  const customSymbols = isListed ? list.customSymbols.replace(symbol, '') : list.customSymbols + symbol;
  learner.saveProfile({ ...list, customSymbols });

  return presentDetail(context, character);
}

function browse(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const search = readOptionalText(request, 'search').trim();
  const filter = readCardFilter(request);
  const script = readScript(request.script, learner.settings.study.script);
  const level = readLevel(request.level, learner.settings.study.levels[0] ?? DEFAULT_LEVEL);

  const symbols = listBrowsedSymbols(context, search, script, level);
  const matchingSymbols = symbols.filter(symbol => matchesFilter(symbol, filter, learner, context.library, context.now));

  const tiles = matchingSymbols.map(symbol => {
    const isIntroduced = learner.isIntroduced(symbol);
    const strength = isIntroduced ? getOverallStrength(learner, context.library, symbol, context.now) : 0;

    return { symbol, isIntroduced, strength };
  });

  // Learned as Progress counts it, of everything on the level or script (or found), whatever the filter.
  const learnedCount = symbols.filter(symbol => Boolean(learner.getProgress(symbol)?.learnedAt)).length;

  const levels = ALL_LEVELS.map(value => {
    const label = value === 0 ? 'Advanced' : getLevelName(value);

    return { value, label };
  });

  return {
    script,
    level,
    filter,
    search,
    levels,
    filters: CARD_FILTERS,
    countText: tiles.length === 1 ? '1 character' : `${tiles.length} characters`,
    learnedCount,
    totalCount: symbols.length,
    tiles,
  };
}

/** A search looks through every level; otherwise one level of kanji, or one kana script. */
function listBrowsedSymbols(context: EngineContext, search: string, script: Script, level: KanjiLevel): string[] {
  const isSearching = search !== '';

  if (isSearching) {
    context.ensureLevelsLoaded(ALL_LEVELS);

    return searchCharacters(context.library, search);
  }

  if (script === 'kanji') {
    return context.library.getSymbolsOfLevel(level);
  }

  const kana = context.library.getKana(script);

  return kana.map(character => character.symbol);
}
