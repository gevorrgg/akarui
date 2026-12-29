/** Only the engine knows whether a spelling is the word being tested or a cue for one character. */
import type { Learner } from '../core/Learner.ts';
import { questionTargets, type TargetKind } from '../training/questionTargets.ts';
import type { QuestionStep } from '../training/Session.ts';
import type { EngineContext } from './EngineContext.ts';

export type { TargetKind } from '../training/questionTargets.ts';

export interface MarkState {
  id: string;
  difficult: boolean;
  saved: boolean;
}

export function markState(learner: Learner, kind: TargetKind, text: string): MarkState {
  const id = `${kind}:${text}`;
  const difficult = kind === 'word' ? learner.isDifficultWord(text) : learner.isRepeatedMoreOften(text);
  return { id, difficult, saved: learner.isSaved(id) };
}

/** Single-target practice questions share one identity for flags, bookmarks and prior knowledge. */
export function questionMarks(context: EngineContext, step: QuestionStep, afterAnswer: boolean) {
  if (step.isExam && !afterAnswer) return {};
  const { question, exercise } = step;
  const learner = context.requireLearner();
  const { library } = context;
  const exists = (kind: TargetKind, text: string) => kind === 'word' ? library.findWord(text) !== undefined : library.has(text);
  const answer = context.running?.judged?.answer;
  const target = questionTargets(question, exercise.id, Array.isArray(answer) ? answer.filter(value => typeof value === 'string') : []);
  if ('texts' in target) {
    if (!afterAnswer) return {};
    const markedTargets = [...new Set(target.texts)].filter(text => exists(target.kind, text))
      .map(text => ({ text, mark: markState(learner, target.kind, text) }));
    // Match already shows each pair. Retain reviewed marks for cache updates, not a second list.
    return question.kind === 'pairing' ? { markedTargets, hidesMarkedTargets: true } : { markedTargets };
  }

  if (!exists(target.kind, target.text)) return {};
  return {
    mark: markState(learner, target.kind, target.text),
    ...(!afterAnswer && !step.isExam && { canMarkKnown: true }),
  };
}
