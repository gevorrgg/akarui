/** Immutable character lesson index. Only the detail command loads examples and stroke data. */
import { findKanaRow } from '../../content/kanaRows.ts';
import type { KanjiLevel, Lesson, Script } from '../../content/types.ts';
import type { EngineContext } from '../EngineContext.ts';
import { findKanaLesson } from './kanaLessons.ts';

const DECKS_FILE = 'decks.json';
interface LibraryFile {
  searchPrefixes?: Record<string, number[]>;
  levels: { level: KanjiLevel; name: string; description: string }[];
  topics: { id: string; description: string; related: string[] }[];
  lessons: Lesson[];
  meanings: Record<string, string>;
}

/** A deck as every command sees it, built-in or the learner's own. */
export interface Deck {
  id: string;
  script: Script;
  name: string;
  description: string;
  symbols: string[];
  isCustom: boolean;
  level?: KanjiLevel;
  kanaRowLengths?: number[];
  /** "JLPT N4", "Hiragana · Basic" or "My lesson". */
  levelName: string;
  /** What search also looks through: the level and topic names and related words. */
  searchText: string;
}

/** Cache only the immutable catalogue. Counts, custom lessons and Up next always use the current learner. */
interface LessonLibrary extends LibraryFile {
  byLevel?: Map<KanjiLevel, Deck[]>;
}

const libraries = new WeakMap<EngineContext, LessonLibrary>();

export function readLibrary(context: EngineContext): LessonLibrary {
  let library = libraries.get(context);

  if (!library) {
    library = context.readContentFile<LibraryFile>(DECKS_FILE);
    libraries.set(context, library);
  }

  return library;
}

/** An empty course has no lesson: every string would otherwise match the empty string. */
function findKanjiLesson(context: EngineContext, symbol: string) {
  if (!symbol) return;
  return readLibrary(context).lessons.find(candidate => candidate.symbols.includes(symbol));
}

/** The same lesson as on the page, without constructing every deck summary for each new card. */
export function getKanjiLesson(context: EngineContext, symbol: string): string[] {
  const lesson = findKanjiLesson(context, symbol);
  return lesson ? [...lesson.symbols] : [];
}

/** Use the same catalogue as Lessons, but preview only the current row of a kana family. */
export function homeLesson(context: EngineContext, symbol: string, script: Script, learner = context.requireLearner()) {
  const row = findKanaRow(symbol);
  const lesson = row
    ? findKanaLesson(context.library, 'kana-' + script + '-' + context.library.get(row.symbols[0]).romaji)
    : findKanjiLesson(context, symbol);
  const symbols = [...(lesson?.symbols ?? [])];
  const learned = symbols.filter(sign => learner.getProgress(sign)?.learnedAt != null).length;
  const name = script[0].toUpperCase() + script.slice(1);

  return {
    lessonId: lesson?.id,
    lessonName: lesson ? name + ' · ' + lesson.name : name,
    lessonPreview: (row?.symbols ?? symbols).join(' '),
    lessonProgress: learned / Math.max(symbols.length, 1),
  };
}

export function kanjiLesson(library: LibraryFile, lesson: Lesson): Deck {
  const level = library.levels.find(candidate => candidate.level === lesson.level)!;
  const topic = library.topics.find(candidate => candidate.id === lesson.topic);
  const symbols = [...lesson.symbols];
  const description = symbols.map(symbol => library.meanings[symbol]?.split('; ')[0] ?? '').join(', ');
  const searchText = [level.name, lesson.name, topic?.description ?? '', ...topic?.related ?? []].join(' ').toLowerCase();

  return {
    id: lesson.id, script: 'kanji', name: lesson.name, description, symbols, isCustom: false, level: lesson.level, levelName: level.name, searchText,
  };
}

export function lessonsByLevel(library: LessonLibrary): Map<KanjiLevel, Deck[]> {
  if (!library.byLevel) {
    library.byLevel = new Map(library.levels.map(({ level }) => [level, []]));
    for (const lesson of library.lessons) {
      library.byLevel.get(lesson.level)!.push(kanjiLesson(library, lesson));
    }
  }

  return library.byLevel;
}
