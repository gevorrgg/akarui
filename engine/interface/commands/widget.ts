/** Export only the learner-dependent membership of home-screen decks, never answers or study state. */
import type { WidgetSnapshot, WidgetSource } from '../../content/widgetCards.ts';
import type { Learner } from '../../core/Learner.ts';
import { listChosenSymbols } from '../../training/studyList.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { compareText } from '../syncOrdering.ts';
import { capitalize } from '../wording.ts';
import { customLesson } from './customLessons.ts';
import { savedTexts, availableTexts } from './collections.ts';
import { difficultWords, difficultGroups } from './repeats.ts';

const RECENT_CARD_COUNT = 20;

export function createWidgetCommands(context: EngineContext): CommandTable {
  return { 'widget.snapshot': () => widgetSnapshot(context) };
}

/** Bind by ID, never by name. Duplicate lesson titles are allowed even within a single script. */
function lessonSources(context: EngineContext): WidgetSource[] {
  const nameCounts = new Map<string, number>();
  return context.requireLearner().decks.map(deck => {
    const isWordLesson = deck.script === 'words';
    const lesson = isWordLesson ? { ...deck, script: 'words',
      symbols: availableTexts(context, 'word', (deck.wordIds ?? []).map(id => id.slice(5))) } : customLesson(context, deck);
    const title = `${lesson.name} · ${capitalize(lesson.script)}`;
    const occurrence = (nameCounts.get(title) ?? 0) + 1;
    nameCounts.set(title, occurrence);
    const name = occurrence === 1 ? title : `${title} (${occurrence})`;

    return { id: `lesson:${lesson.id}`, name, symbols: lesson.symbols, ...(isWordLesson ? { words: true } : {}) };
  });
}

/**
 * Seeing an introduction is not a completed learning event. A batch can have one timestamp;
 * break ties consistently so a different SQLite or sync order cannot replace the first 20.
 */
function recentlyLearned(learner: Learner): string[] {
  return learner.introducedSymbols.flatMap(symbol => {
    const learnedAt = learner.getProgress(symbol)?.learnedAt;
    return learnedAt == null ? [] : [{ symbol, learnedAt }];
  }).sort((first, second) => second.learnedAt - first.learnedAt || compareText(first.symbol, second.symbol))
    .slice(0, RECENT_CARD_COUNT)
    .map(card => card.symbol);
}

/** No session or review commands are involved. The host keeps its own cursor for each widget. */
function widgetSnapshot(context: EngineContext): WidgetSnapshot {
  const learner = context.requireLearner();
  const { practiceSymbols, confused } = difficultGroups(context);
  const confusedSymbols = [...new Set(confused.flatMap(pair => pair.symbols))];
  const savedCharacters = availableTexts(context, 'character', savedTexts(context, 'character'));
  const savedWords = availableTexts(context, 'word', savedTexts(context, 'word'));
  const hardWords = availableTexts(context, 'word', difficultWords(learner).practiceWords);
  const lessons = lessonSources(context);
  const personalWords = lessons.flatMap(lesson => lesson.words ? lesson.symbols : []);
  const wordCards = Object.fromEntries([...new Set([...savedWords, ...hardWords, ...personalWords])].map(text => {
    const word = context.library.getWord(text);
    return [text, { reading: word.reading, meaning: word.meanings.slice(0, 2).join(', ') }];
  }));
  const sources = [
    ...lessons,
    { id: 'difficult', name: 'Difficult Characters', symbols: practiceSymbols },
    { id: 'difficult-words', name: 'Difficult Words', symbols: hardWords, words: true },
    { id: 'saved-characters', name: 'Saved Characters', symbols: savedCharacters },
    { id: 'saved-words', name: 'Saved Words', symbols: savedWords, words: true },
    { id: 'my-list', name: 'My List', symbols: listChosenSymbols(learner) },
    { id: 'confused', name: 'Often Confused', symbols: confusedSymbols },
    { id: 'recent', name: 'Recently Learned', symbols: recentlyLearned(learner) },
  ];

  return { version: 1, sources, wordCards };
}
