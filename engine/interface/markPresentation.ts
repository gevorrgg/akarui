/** Only the engine knows whether a spelling is the word being tested or a cue for one character. */
import type { Learner } from '../core/Learner.ts';
import type { Question } from '../questions/types.ts';
import type { QuestionStep } from '../training/Session.ts';
import type { EngineContext } from './EngineContext.ts';

export type TargetKind = 'word' | 'character';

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

/** Return the actual answer keys of a board. An anchor for exercise generation is not a target. */
function boardTargets(question: Question, submittedWords: string[]): { kind: TargetKind; texts: string[] } | undefined {
  switch (question.kind) {
    case 'pairing':
      return question.wordText !== undefined
        ? { kind: 'word', texts: question.pairs.map(pair => pair.id) }
        : { kind: 'character', texts: question.pairs.map(pair => pair.symbol) };
    case 'passage': return { kind: 'character', texts: question.goals.map(goal => goal.symbol) };
    case 'selection': return { kind: 'character', texts: question.solutions };
    case 'word-sprint':
      return { kind: 'word', texts: question.acceptedWords.filter(word => submittedWords.includes(word.text)).map(word => word.text) };
  }
}

/** A kanji gap, a highlighted reading or a single drawing can use a word as context.
 * All other word questions, including dictation and a whole handwritten word, own the word.
 */
export function questionMarks(context: EngineContext, step: QuestionStep, afterAnswer: boolean) {
  if (step.isExam && !afterAnswer) return {};
  const { question, exercise } = step;
  const learner = context.requireLearner();
  const { library } = context;
  const exists = (kind: TargetKind, text: string) => kind === 'word' ? library.findWord(text) !== undefined : library.has(text);
  const answer = context.running?.judged?.answer;
  const board = boardTargets(question, Array.isArray(answer) ? answer.filter(value => typeof value === 'string') : []);
  if (board) {
    if (!afterAnswer) return {};
    const markedTargets = [...new Set(board.texts)].filter(text => exists(board.kind, text))
      .map(text => ({ text, mark: markState(learner, board.kind, text) }));
    // Match already shows each pair. Retain reviewed marks for cache updates, not a second list.
    return question.kind === 'pairing' ? { markedTargets, hidesMarkedTargets: true } : { markedTargets };
  }

  const asksCharacter = question.kind === 'drawing' || ['missing-kanji', 'reading-in-word'].includes(exercise.id);
  const asksWord = question.wordText !== undefined && !asksCharacter;
  const kind = asksWord ? 'word' : 'character';
  const text = asksWord ? question.wordText! : question.symbol;
  return exists(kind, text) ? { mark: markState(learner, kind, text) } : {};
}
