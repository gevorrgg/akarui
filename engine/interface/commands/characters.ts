/** One character in detail, what the learner changes about it, and browsing all characters. */
import { ALL_LEVELS, getLevelName } from '../../content/ContentLibrary.ts';
import type { Character, KanjiLevel, Script } from '../../content/types.ts';
import { getOverallStrength, matchesFilter, searchCharacters } from '../../training/progress.ts';
import { listChosenSymbols, saveChosenSymbols } from '../../training/studyList.ts';
import { advanceStudyRoute } from '../../training/studyRoute.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { presentCharacterDetail } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readCardFilter, readLevel, readOptionalText, readScript, readString } from '../requests.ts';
import { browseWords } from './wordBrowser.ts';
import { describeKanaRows } from './kanaLessons.ts';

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
  advanceStudyRoute(learner);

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

function toggleInMyList(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = findRequestedCharacter(context, request);
  const { symbol } = character;
  const listed = listChosenSymbols(learner);
  saveChosenSymbols(learner, listed.includes(symbol) ? listed.filter(other => other !== symbol) : [...listed, symbol], context.now);

  return presentDetail(context, character);
}

export function browse(context: EngineContext, request: EngineRequest) {
  const learner = context.requireLearner();
  const search = readOptionalText(request, 'search').trim();
  if (request.script === 'words') return browseWords(context, request, CARD_FILTERS);
  const savedOnly = request.savedOnly === true;
  const filter = readCardFilter(request);
  const script = readScript(request.script, learner.settings.study.script);
  const level = readLevel(request.level, learner.settings.study.levels[0] ?? DEFAULT_LEVEL);

  const found = listBrowsedSymbols(context, search, script, level);
  const symbols = savedOnly ? found.filter(symbol => learner.isSaved('character:' + symbol)
    && (script === 'kanji' ? context.library.getLevel(symbol) === level : context.library.find(symbol)?.script === script)) : found;
  const tiles = [];
  let learnedCount = 0;

  for (const symbol of symbols) {
    const progress = learner.getProgress(symbol);
    const isIntroduced = progress !== undefined;
    // The count is for the entire level, alphabet or search, even with a filter applied.
    if (progress && progress.learnedAt !== null) {
      learnedCount++;
    }

    // A Learning or Strong tile uses the same strength for filtering and presentation.
    const strength = isIntroduced && filter !== 'unseen' ? getOverallStrength(learner, context.library, symbol, context.now) : 0;
    if (matchesFilter(filter, isIntroduced, strength)) {
      tiles.push({ symbol, isIntroduced, strength });
    }
  }

  const levels = ALL_LEVELS.map(value => {
    const label = value === 0 ? 'Advanced' : getLevelName(value);

    return { value, label };
  });

  const examKey = JSON.stringify([script, script === 'kanji' ? level : null, filter, search.toLowerCase(), ...savedOnly ? [true] : []]);
  const last = learner.exams.find(exam => exam.key === examKey);
  const lastExamText = last ? 'Last exam: ' + Math.round(100 * last.rightCount / last.questionCount) + '%' : '';

  return {
    examKey,
    lastExamText, savedOnly, matchedCount: tiles.length,
    emptyText: tiles.length ? '' : savedOnly ? 'No saved characters match. Bookmark a character to find it here.' : 'No matching characters.',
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
    ...(script !== 'kanji' && !search ? { kanaRows: describeKanaRows(context.library, script, tiles.map(tile => tile.symbol)) } : {}),
  };
}

/** Cache only the immutable matches. Strength and the active filter still change between requests. */
const searchIndexes = new WeakMap<EngineContext, Record<string, string>>();
const lastSearch = new WeakMap<EngineContext, { text: string; symbols: string[] }>();

/** A search looks through every level; otherwise one level of kanji, or one kana script. */
function listBrowsedSymbols(context: EngineContext, search: string, script: Script, level: KanjiLevel): string[] {
  const isSearching = search !== '';

  if (isSearching) {
    const cached = lastSearch.get(context);
    if (cached?.text === search) {
      return cached.symbols;
    }

    const file = context.library.characterSearchFile;
    let index = searchIndexes.get(context);
    if (file && !index) {
      index = context.readContentFile<Record<string, string>>(file);
      searchIndexes.set(context, index);
    }
    if (!index) context.ensureLevelsLoaded(ALL_LEVELS);
    const matches = searchCharacters(context.library, search, index);
    lastSearch.set(context, { text: search, symbols: matches });

    return matches;
  }

  if (script === 'kanji') {
    return context.library.getSymbolsOfLevel(level);
  }

  const kana = context.library.getKana(script);

  return kana.map(character => character.symbol);
}
