/** Difficult cards: the ones the learner marked "Repeat more often", and the ones worth marking. */
import { FEWEST_MISSES_TO_SUGGEST, LEAST_MISS_SHARE_TO_SUGGEST } from '../../training/learningPlan.ts';
import { getScript } from '../../training/progress.ts';
import { DAY } from '../../core/dates.ts';
import { getMainSoundOf } from '../presentation.ts';
import { sum } from '../../core/numbers.ts';
import type { Learner } from '../../core/Learner.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { presentCharacterDetail } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readString } from '../requests.ts';

const MOST_SUGGESTIONS = 12;

export function createRepeatCommands(context: EngineContext): CommandTable {
  return {
    repeats: () => describeRepeats(context),
    'character.repeat-often': request => repeatMoreOften(context, request),
  };
}

function repeatMoreOften(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const character = context.findCharacter(readString(request, 'symbol'));

  if (typeof request.isRepeated !== 'boolean') {
    throw new EngineFailure('invalid-request', '"isRepeated" must be true or false.');
  }

  learner.repeatMoreOften(character.symbol, request.isRepeated, context.now);

  return presentCharacterDetail(context.library, learner, character, context.now, context.hasAudio);
}

export function describeRepeats(context: EngineContext) {
  const { marked, suggested, confused, practiceSymbols } = difficultGroups(context);
  context.ensureSymbolsLoaded(practiceSymbols);

  return {
    confused: confused.map(({ symbols, count }) => {
      const cards = symbols.map(symbol => context.library.get(symbol));
      const labels = cards.map(card => card.romaji || card.meanings[0] || '');
      const sounds = cards.map(card => getMainSoundOf(context.library, context.requireLearner(), card));
      return { symbols, count, labels, sounds };
    }),
    practiceSymbols,
    marked: marked.map(symbol => presentDifficultCharacter(context, symbol)),
    suggested: suggested.map(symbol => presentDifficultCharacter(context, symbol)),
  };
}

/** The widget needs exactly the same selection as Difficult Cards, without loading dictionary levels. */
export function difficultGroups(context: EngineContext) {
  const learner = context.requireLearner();
  const marked = learner.symbolsRepeatedMoreOften.filter(symbol => learner.isIntroduced(symbol));
  const examMisses = learner.exams.filter(exam => context.now - exam.finishedAt <= 30 * DAY)
    .flatMap(exam => exam.missedSymbols);
  const seenMisses = new Set<string>();
  const frequentlyMissed = new Set<string>();
  for (const symbol of examMisses) {
    if (seenMisses.has(symbol)) frequentlyMissed.add(symbol);
    seenMisses.add(symbol);
  }
  const suggested = [...new Set([...learner.introducedSymbols, ...frequentlyMissed])]
    .filter(symbol => !learner.isRepeatedMoreOften(symbol) && (frequentlyMissed.has(symbol) || isOftenMissed(learner, symbol)))
    .toSorted((first, second) => countMisses(learner, second) - countMisses(learner, first))
    .slice(0, MOST_SUGGESTIONS);

  const confused = confusionPairs(context);
  const practiceSymbols = [...new Set([...marked, ...suggested, ...confused.flatMap(pair => pair.symbols)])];
  return { marked, suggested, confused, practiceSymbols };
}

/** Combine both directions. A one-off miss never interrupts study; old pairs fall away. */
function confusionPairs(context: EngineContext) {
  const learner = context.requireLearner();
  const pairs = new Map<string, { symbols: string[]; count: number; last: number }>();
  for (const [target, chosen] of Object.entries(learner.confusions)) {
    for (const [other, count] of Object.entries(chosen)) {
      if (other === target) continue;
      const symbols = [target, other].sort();
      const key = symbols.join('|');
      const last = learner.confusedAt[key] ?? 0;
      if (last && context.now - last > 45 * DAY) continue;
      const previous = pairs.get(key);
      pairs.set(key, { symbols, count: (previous?.count ?? 0) + count, last });
    }
  }

  return [...pairs.values()].filter(({ symbols, count }) => {
    if (count < 3) return false;
    const attempts = sum(symbols.flatMap(symbol => Object.values(learner.getProgress(symbol)?.memories ?? {})
      .map(memory => memory.reviewCount)));
    return count >= 5 || count >= attempts * 0.05;
  }).sort((first, second) => second.last - first.last || second.count - first.count)
    .slice(0, MOST_SUGGESTIONS).filter(({ symbols }) => {
      const { library } = context;
      const bothInCourse = symbols.every(symbol => library.has(symbol) || library.getLevel(symbol) !== undefined);
      return bothInCourse && getScript(symbols[0], library) === getScript(symbols[1], library);
    });
}

export function countMisses(learner: Learner, symbol: string): number {
  return sum(Object.values(learner.getProgress(symbol)?.memories ?? {}).map(memory => memory.lapseCount));
}

export function isOftenMissed(learner: Learner, symbol: string): boolean {
  const missCount = countMisses(learner, symbol);
  const reviewCount = sum(Object.values(learner.getProgress(symbol)?.memories ?? {}).map(memory => memory.reviewCount));

  return missCount >= FEWEST_MISSES_TO_SUGGEST && missCount / reviewCount >= LEAST_MISS_SHARE_TO_SUGGEST;
}

function presentDifficultCharacter(context: EngineContext, symbol: string): unknown {
  const { script, meanings, romaji } = context.findCharacter(symbol);
  const missCount = countMisses(context.requireLearner(), symbol);
  const missText = missCount === 1 ? 'missed once' : `missed ${missCount} times`;

  return { symbol, meaning: script === 'kanji' ? meanings[0] : romaji, missText: missCount === 0 ? '' : missText };
}
