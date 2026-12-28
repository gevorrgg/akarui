/** The eight disclosure addresses are the two alphabets and the six Akarui kanji stages.
 * Topic captions are typography inside a stage, never another navigation or study choice.
 */
import { placementAfter } from '../../training/coursePlacement.ts';
import type { EngineContext } from '../EngineContext.ts';
import { lessonsByLevel, readLibrary, type Deck } from './lessonCatalogue.ts';
import { listKanaLessons } from './kanaLessons.ts';
import { topicSections, type VocabularyLesson } from './wordLessons.ts';

const subjects: Record<string, string> = {
  numbers: 'Numbers & Counters', time: 'Time & Calendar', people: 'People & Family',
  education: 'School', transportation: 'Transport', places: 'Places & Travel',
  food: 'Food & Drinks', body: 'Body & Health', nature: 'Nature', weather: 'Weather',
  animals: 'Animals', plants: 'Plants', colors: 'Colours & Qualities', emotions: 'Feelings & Relationships',
  work: 'Work', business: 'Business & Money', technology: 'Science & Technology',
  culture: 'Culture & Conversation', society: 'Society', legend: 'Stories & Beliefs',
  concepts: 'Actions & Ideas', components: 'Kanji by Component',
};

/** The earliest hand-written lessons use broader dictionary tags or predate them.
 * Keep their real order: the planner also reads the sign sequence from this catalogue.
 */
const earlySubjects: Record<string, string> = {
  'lesson-5-1': 'numbers', 'lesson-5-2': 'numbers', 'lesson-5-3': 'nature',
  'lesson-5-8': 'places', 'lesson-5-11': 'numbers', 'lesson-5-14': 'weather',
  'lesson-5-16': 'food', 'lesson-4-9': 'time', 'lesson-4-16': 'business', 'lesson-4-24': 'body',
};

/** These dictionary sets repeat the exact first two kanji lessons. Revisit their
 * readings when composing larger numbers, not as another introduction to 1–10.
 */
const numeralReadings = new Set(['topic-words-set-digits-feo', 'topic-words-set-upperdigits-g31']);

interface Chapter {
  level: number;
  name: string;
  lessons: Deck[];
}

interface CourseIndex {
  chapters: Chapter[];
  bySymbol: Map<string, Deck>;
  following: Map<string, VocabularyLesson[]>;
  headings: Map<string, string>;
  words: VocabularyLesson[];
}
const catalogues = new WeakMap<EngineContext, CourseIndex>();

/** Generated IDs encode a permanent semantic field followed by the lead
 * spelling. The same field can contain several lessons; do not scatter them
 * under dozens of identical captions. Starter lessons have their own identities.
 */
function semanticFamily(id: string) {
  return /^topic-words-set-([^-]+)-/u.exec(id)?.[1] ?? id;
}

/** Keep each family together within its stage, after the final spelling
 * prerequisite of all its members. A later stage starts a new group, not
 * a reason to defer the earlier lessons. The independent library never moves.
 */
function indexVocabulary(context: EngineContext, index: CourseIndex) {
  const order = new Map(index.chapters.flatMap(chapter => chapter.lessons).map((lesson, position) => [lesson, position]));
  for (const section of topicSections) {
    const families = new Map<string, { anchor: Deck; lessons: VocabularyLesson[] }>();
    for (const lesson of section.lessons) {
      const lastSign = placementAfter(context.library, lesson.texts);
      const anchor = index.bySymbol.get(lastSign ?? '');
      if (!anchor) throw new Error('Missing course prerequisites for ' + lesson.id);
      const key = (anchor.level ?? anchor.script) + ':' + semanticFamily(lesson.id);
      const family = families.get(key) ?? { anchor, lessons: [] };
      if (order.get(anchor)! > order.get(family.anchor)!) family.anchor = anchor;
      family.lessons.push(lesson);
      families.set(key, family);
      index.words.push(lesson);
    }
    for (const family of families.values()) {
      const readingPractice = numeralReadings.has(family.lessons[0].id);
      const anchor = readingPractice ? index.bySymbol.get('万')! : family.anchor;
      const subject = subjects[section.pathTopic];
      const related = subject === index.headings.get(anchor.id);
      let heading = related || section.pathTopic === 'numbers' ? subject : section.name;
      if (readingPractice) heading = 'Number readings';
      if (anchor.script !== 'kanji') heading = index.headings.get(anchor.id)!;
      for (const lesson of family.lessons) index.headings.set(lesson.id, heading);
      const following = index.following.get(anchor.id) ?? [];
      following.push(...family.lessons);
      index.following.set(anchor.id, following);
    }
  }
  for (const [anchor, group] of index.following) {
    const heading = index.headings.get(anchor)!;
    // Keep vocabulary on the same subject directly under the sign lesson,
    // then start each remaining subject once in editorial order.
    const groups = new Map<string, VocabularyLesson[]>([[heading, []]]);
    for (const lesson of group) {
      const title = index.headings.get(lesson.id)!;
      const members = groups.get(title) ?? [];
      members.push(lesson);
      groups.set(title, members);
    }
    index.following.set(anchor, [...groups.values()].flat());
  }
}

export function courseIndex(context: EngineContext): CourseIndex {
  const cached = catalogues.get(context);
  if (cached) return cached;
  const library = readLibrary(context);
  const levels = lessonsByLevel(library);
  const hiragana = listKanaLessons(context.library, 'hiragana');
  const katakana = listKanaLessons(context.library, 'katakana');
  const chapters: Chapter[] = [
    { level: 11, name: 'Hiragana', lessons: hiragana },
    { level: 12, name: 'Katakana', lessons: katakana },
    ...library.levels.map(({ level, name }) => ({ level, name, lessons: levels.get(level)! })),
  ];
  const headings = new Map<string, string>();
  for (const lesson of [...hiragana, ...katakana]) {
    headings.set(lesson.id, lesson.kanaGroup === 'combined' ? 'Combined' : 'Basic');
  }
  for (const lesson of library.lessons) {
    const subject = earlySubjects[lesson.id] ?? lesson.topic ?? (/\p{Script=Han}/u.test(lesson.name) ? 'components' : 'concepts');
    headings.set(lesson.id, subjects[subject]);
  }
  const bySymbol = new Map<string, Deck>();
  for (const chapter of chapters) {
    for (const lesson of chapter.lessons) {
      for (const symbol of lesson.symbols) bySymbol.set(symbol, lesson);
    }
  }
  const index: CourseIndex = { bySymbol, chapters, headings, following: new Map(), words: [] };
  indexVocabulary(context, index);
  catalogues.set(context, index);
  return index;
}
