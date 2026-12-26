/** Dashboard pins are a local ordering, not votes for the automatic scheduler. */
import { ALL_EXERCISES } from '../../exercises/index.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalStrings } from '../requests.ts';
import { describeRepeats } from './repeats.ts';

const DEFAULT_PINS = ['characters', 'words', 'handwriting', 'listening'];

/** Fill legacy short lists in default order. Opening a dashboard must not rewrite an older backup.
 * A temporarily unavailable exercise (for example Listening without a voice) keeps its slot.
 */
function practiceSlots<Choice extends { id: string }>(choices: Choice[], ids: string[]): Choice[] {
  const byId = new Map(choices.map(choice => [choice.id, choice]));
  const slots: Choice[] = [];
  for (const id of new Set([...ids, ...DEFAULT_PINS])) {
    const choice = byId.get(id);
    if (choice) slots.push(choice);
    if (slots.length === DEFAULT_PINS.length) break;
  }
  return slots;
}

export function createQuickCommands(context: EngineContext): CommandTable {
  return {
    'quick.list': () => practiceMenu(context),
    'quick.save': request => {
      const ids = request.reset === true ? DEFAULT_PINS : readOptionalStrings(request, 'ids');
      const choices = practiceMenu(context).choices;
      if (!ids || new Set(ids).size !== ids.length || ids.some(id => !choices.some(choice => choice.id === id))) {
        throw new EngineFailure('invalid-request', 'Choose each exercise at most once.');
      }
      context.requireLearner().savePracticePins(practiceSlots(choices, ids).map(choice => choice.id));
      return practiceMenu(context);
    },
  };
}

export function practiceMenu(context: EngineContext, learner = context.requireLearner()) {
  const { script } = learner.settings.study;
  const choices = [
    { id: 'characters', name: 'Characters', available: true },
    { id: 'words', name: 'Words', available: true },
    { id: 'handwriting', name: 'Handwriting', available: true },
    { id: 'listening', name: 'Listening', available: context.hasAudio },
    { id: 'difficult', name: 'Difficult Cards', available: true },
    ...ALL_EXERCISES.map(({ id, name, scripts, needsAudio }) => ({
      id, name, available: scripts.includes(script) && (!needsAudio || context.hasAudio),
    })),
  ];
  const defaults = practiceSlots(choices, DEFAULT_PINS);
  const pinned = learner.practicePins ? practiceSlots(choices, learner.practicePins) : defaults;
  return { pinned, choices, defaults };
}

/** Direct practice uses the session's length, not the remaining daily goal or a separate timer. */
export function resolvePractice(context: EngineContext, request: EngineRequest): EngineRequest {
  const id = request.quickId;
  if (!id) return request;
  if (!practiceMenu(context).choices.some(choice => choice.id === id && choice.available)) {
    throw new EngineFailure('invalid-request', 'This exercise is unavailable for the current script or voice.');
  }
  switch (id) {
    case 'words': return request;
    case 'characters': return { ...request, category: 'recognition' };
    case 'handwriting': return { ...request, category: 'writing' };
    case 'listening': return { ...request, category: 'listening' };
    case 'difficult': return { ...request, symbols: describeRepeats(context).practiceSymbols };
    default: return { ...request, exerciseId: id };
  }
}
