/**
 * What a reader needs to know about the learner to choose a text: every character they have met,
 * how strong it is, and the levels they study. It reads progress only and changes nothing; the
 * reading library itself lives outside the engine, in the app's reading pack.
 */
import { MASTERED_STRENGTH } from '../../core/memory.ts';
import { getOverallStrength } from '../../training/progress.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';

export function createReadingCommands(context: EngineContext): CommandTable {
  return {
    'reading.profile': () => describeReader(context),
  };
}

function describeReader(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const { script, levels } = learner.settings.study;

  const characters = learner.introducedSymbols.map(symbol => {
    const strength = getOverallStrength(learner, context.library, symbol, context.now);

    return { symbol, strength, isStrong: strength >= MASTERED_STRENGTH };
  });

  return { characters, studyScript: script, studyLevels: levels, strongStrength: MASTERED_STRENGTH };
}
