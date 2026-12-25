/** Difficult cards: the ones the learner marked "Repeat more often", and the ones worth marking. */
import { FEWEST_MISSES_TO_SUGGEST, LEAST_MISS_SHARE_TO_SUGGEST } from '../../training/learningPlan.ts';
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

function describeRepeats(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const marked = learner.symbolsRepeatedMoreOften.filter(symbol => learner.isIntroduced(symbol));
  const suggested = learner.introducedSymbols
    .filter(symbol => !learner.isRepeatedMoreOften(symbol) && isOftenMissed(learner, symbol))
    .toSorted((first, second) => countMisses(learner, second) - countMisses(learner, first))
    .slice(0, MOST_SUGGESTIONS);

  context.ensureSymbolsLoaded([...marked, ...suggested]);

  return {
    marked: marked.map(symbol => presentDifficultCharacter(context, symbol)),
    suggested: suggested.map(symbol => presentDifficultCharacter(context, symbol)),
  };
}

function countMisses(learner: Learner, symbol: string): number {
  return sum(Object.values(learner.getProgress(symbol)?.memories ?? {}).map(memory => memory.lapseCount));
}

function isOftenMissed(learner: Learner, symbol: string): boolean {
  const missCount = countMisses(learner, symbol);
  const reviewCount = sum(Object.values(learner.getProgress(symbol)!.memories).map(memory => memory.reviewCount));

  return missCount >= FEWEST_MISSES_TO_SUGGEST && missCount / reviewCount >= LEAST_MISS_SHARE_TO_SUGGEST;
}

function presentDifficultCharacter(context: EngineContext, symbol: string): unknown {
  const { script, meanings, romaji } = context.findCharacter(symbol);
  const missCount = countMisses(context.requireLearner(), symbol);
  const missText = missCount === 1 ? 'missed once' : `missed ${missCount} times`;

  return { symbol, meaning: script === 'kanji' ? meanings[0] : romaji, missText: missCount === 0 ? '' : missText };
}
