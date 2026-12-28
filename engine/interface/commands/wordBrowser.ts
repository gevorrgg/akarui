/** Compact rows for Cards and the lesson editor. Only a detail request loads the word's examples. */
import { ALL_LEVELS } from '../../content/ContentLibrary.ts';
import { isKanji, normalizeReading, toRomaji } from '../../core/kana.ts';
import { getStrength, MASTERED_STRENGTH } from '../../core/memory.ts';
import { isWordKnown } from '../../training/learningPlan.ts';
import { WORD_SKILLS } from '../../training/practiceWords.ts';
import { matchesFilter } from '../../training/progress.ts';
import type { WordProgress } from '../../core/learnerData.ts';
import type { EngineContext } from '../EngineContext.ts';
import { markState } from '../markPresentation.ts';
import { presentWord } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readCardFilter, readOptionalNumber, readOptionalText } from '../requests.ts';
import { capitalize } from '../wording.ts';

type Row = [text: string, reading: string, meaning: string, terms: string];
const catalogues = new WeakMap<EngineContext, Map<string, Row>>();

/** A single immutable index, shared by Cards, lessons and exam scopes, not a native view model. */
export function wordCatalogue(context: EngineContext): Map<string, Row> {
  const cached = catalogues.get(context);
  if (cached) return cached;
  const file = context.library.wordSearchFile;
  if (!file) context.ensureLevelsLoaded(ALL_LEVELS);
  const rows: Row[] = file ? context.readContentFile<Row[]>(file) : context.library.getAllWords().map(word =>
    [word.text, word.reading, word.meanings[0], [word.text, normalizeReading(word.reading), toRomaji(word.reading),
      ...word.meanings].join(' ').toLowerCase()]);
  const catalogue = new Map(rows.map(row => [row[0], row]));
  catalogues.set(context, catalogue);
  return catalogue;
}

export function dictionaryText(context: EngineContext, id: string): string {
  const text = id.slice(5);
  if (!id.startsWith('word:') || !wordCatalogue(context).has(text)) {
    throw new EngineFailure('invalid-request', 'Choose a word from the dictionary.');
  }
  return text;
}

/** A single strong component does not substitute for unaided word knowledge. */
function wordStrength(progress: WordProgress | undefined, now: number) {
  if (!progress) return 0;
  if (isWordKnown(progress)) return 1;
  return Math.min(MASTERED_STRENGTH - 0.01, Math.max(getStrength(progress.reading ?? undefined, 'vocabulary', now),
    getStrength(progress.meaning ?? undefined, 'meaning', now)));
}

export function wordDetail(context: EngineContext, text: string) {
  const learner = context.requireLearner();
  context.ensureSymbolsLoaded([...text]);
  const word = context.library.getWord(text);
  const progress = learner.getWordProgress(text);
  const kanji = [...new Set(text)].filter(isKanji).flatMap(symbol => {
    const sign = context.library.find(symbol);
    return sign ? [{ symbol, meaning: sign.meanings.slice(0, 2).join(', ') }] : [];
  });
  const skills = WORD_SKILLS.map(skill => {
    const memory = progress?.[skill];
    const strength = getStrength(memory ?? undefined, skill === 'reading' || skill === 'recall' ? 'vocabulary' : skill, context.now);
    return { name: capitalize(skill), state: !memory ? 'Not started' : strength >= MASTERED_STRENGTH ? 'Strong' : 'Learning' };
  });
  return { ...presentWord(word), strength: wordStrength(progress, context.now), isIntroduced: Boolean(progress), meanings: word.meanings, kanji, skills, mark: markState(learner, 'word', text) };
}

export function matchWordQuery(search: string) {
  const literal = search.toLowerCase();
  const normalized = normalizeReading(literal);
  return (row: Row) => row[3].includes(literal) || Boolean(normalized && row[3].includes(normalized));
}

/** Filtering happens before pagination. The exam uses these same keys, never just the first page. */
export function wordScope(context: EngineContext, request: EngineRequest) {
  const learner = context.requireLearner();
  const search = readOptionalText(request, 'search').trim();
  const savedOnly = request.savedOnly === true;
  const filter = readCardFilter(request);
  const matches = matchWordQuery(search);
  const catalogue = wordCatalogue(context);
  const texts: string[] = [];
  let learnedCount = 0;
  let totalCount = 0;
  for (const row of catalogue.values()) {
    const text = row[0];
    if (savedOnly && !learner.isSaved('word:' + text)) continue;
    if (search && !matches(row)) continue;
    totalCount++;
    const progress = learner.getWordProgress(text);
    const strong = progress && isWordKnown(progress);
    if (strong) learnedCount++;
    if (matchesFilter(filter, Boolean(progress), strong ? 1 : 0)) texts.push(text);
  }
  const examKey = JSON.stringify(['words', null, filter, search.toLowerCase(), savedOnly]);
  return { texts, examKey, learnedCount, totalCount, savedOnly, search, filter };
}

export function browseWords(context: EngineContext, request: EngineRequest, filters: {value: string; label: string}[]) {
  const learner = context.requireLearner();
  const { texts, ...scope } = wordScope(context, request);
  const last = learner.exams.find(exam => exam.key === scope.examKey);
  const offset = Math.max(0, Math.floor(readOptionalNumber(request, 'offset') ?? 0));
  const limit = Math.min(200, Math.max(1, Math.floor(readOptionalNumber(request, 'limit') ?? 60)));
  const catalogue = wordCatalogue(context);
  const entries = texts.slice(offset, offset + limit).map(text => {
    const [, reading, meaning] = catalogue.get(text)!;
    const progress = learner.getWordProgress(text);
    const strength = wordStrength(progress, context.now);
    return { text, reading, meaning, strength, isIntroduced: Boolean(progress), mark: markState(learner, 'word', text), missText: '' };
  });
  return {
    ...scope, entries, matchedCount: texts.length, script: 'words' as const, tiles: [], levels: [], level: 5,
    lastExamText: last ? 'Last exam: ' + Math.round(100 * last.rightCount / last.questionCount) + '%' : '',
    filters,
    countText: texts.length === 1 ? '1 word' : texts.length + ' words',
    emptyText: texts.length ? '' : scope.savedOnly ? 'No saved words match. Bookmark a word to find it here.' : 'No matching words.',
  };
}
