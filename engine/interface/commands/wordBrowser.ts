/** Compact rows for Cards and the lesson editor. Only a detail request loads the word's examples. */
import { wordCatalogue, wordMatchRank } from './wordSearch.ts';
import { isKanji } from '../../core/kana.ts';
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

/** Filtering happens before pagination. The exam uses these same keys, never just the first page. */
export function wordScope(context: EngineContext, request: EngineRequest) {
  const learner = context.requireLearner();
  const search = readOptionalText(request, 'search').trim();
  const savedOnly = request.savedOnly === true;
  const filter = readCardFilter(request);
  const rankMatch = search ? wordMatchRank(search) : undefined;
  const catalogue = wordCatalogue(context);
  const matchesByRank: string[][] = [[], [], [], []];
  let learnedCount = 0;
  let totalCount = 0;
  for (const rows of catalogue.rows(learner, Boolean(search))) {
    for (const row of rows) {
      const text = row[0];
      if (savedOnly && !learner.isSaved('word:' + text)) continue;
      const rank = rankMatch ? rankMatch(row) : 0;
      if (rank < 0) continue;
      totalCount++;
      const progress = learner.getWordProgress(text);
      const strong = progress && isWordKnown(progress);
      if (strong) learnedCount++;
      if (matchesFilter(filter, Boolean(progress), strong ? 1 : 0)) matchesByRank[rank].push(text);
    }
  }
  const texts = search ? matchesByRank.flat() : matchesByRank[0];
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
