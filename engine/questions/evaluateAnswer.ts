/** Judges answers. Pure: the same question and answer always give the same evaluation. */
import { identifyReadingTrap, normalizeReading, toHiragana } from '../core/kana.ts';
import { clamp } from '../core/numbers.ts';
import type { Skill } from '../core/skills.ts';
import { scoreMeaning } from './meanings.ts';
import {
  PASSING_SCORE,
  type Answer, type AnswerByKind, type CardRow, type CardRecallQuestion, type ChoiceQuestion, type Evaluation, type GuidedDrawing,
  type PairingQuestion, type PassageQuestion, type ProofreadingQuestion, type Question, type SelectionQuestion,
  type StrokeOrderQuestion, type TilesQuestion, type Trap, type TypingQuestion, type WordDrawingQuestion, type WordSprintQuestion,
} from './types.ts';

const SKILL_BY_ROW: Record<CardRow, Skill> = { meaning: 'meaning', on: 'onyomi', kun: 'kunyomi' };

/** Right with the reading shown: passed, but remembered less well than without it. */
const HIGHEST_SCORE_WITH_READING = 0.7;

function createEvaluation(changes: Partial<Evaluation>): Evaluation {
  return { score: 0, traps: [], confusions: [], note: '', characterResults: [], ...changes };
}

function evaluateChoice(question: ChoiceQuestion, answer: AnswerByKind['choice']): Evaluation {
  if (answer === null) {
    return createEvaluation({ note: 'Out of time.' });
  }

  if (answer === question.solution) {
    return createEvaluation({ score: 1 });
  }

  const chosenOption = question.options.find(option => option.value === answer);
  const mistakenSymbol = chosenOption?.symbol;
  const isAnotherCharacter = mistakenSymbol !== undefined && mistakenSymbol !== question.symbol;

  return createEvaluation({
    traps: chosenOption?.trap ? [chosenOption.trap] : [],
    confusions: isAnotherCharacter ? [{ expected: question.symbol, given: mistakenSymbol }] : [],
  });
}

function evaluateSelection(question: SelectionQuestion, answer: AnswerByKind['selection']): Evaluation {
  const { solutions } = question;
  const foundCount = answer.filter(value => solutions.includes(value)).length;
  const wrongCount = answer.length - foundCount;
  const score = Math.max(0, (foundCount - wrongCount) / solutions.length);
  const isComplete = foundCount === solutions.length && wrongCount === 0;
  const wrongNote = wrongCount > 0 ? `, ${wrongCount} wrong` : '';

  return createEvaluation({
    score,
    note: isComplete ? '' : `${foundCount} of ${solutions.length} found${wrongNote}.`,
    characterResults: solutions.map(symbol => ({
      symbol,
      skill: question.skill,
      score: answer.includes(symbol) ? 1 : 0,
    })),
  });
}

function evaluateTyping(question: TypingQuestion, answer: AnswerByKind['typing']): Evaluation {
  switch (question.input) {
    case 'meaning':
      return createEvaluation({ score: scoreMeaning(answer, [question.solution, ...question.alsoAccepted]) });

    case 'number': {
      const difference = Math.abs(Number(answer) - Number(question.solution));
      const isCorrect = answer.trim() !== '' && difference === 0;

      return createEvaluation({ score: isCorrect ? 1 : 0, note: difference === 1 ? 'One stroke off.' : '' });
    }

    case 'romaji':
    case 'kana':
      return evaluateTypedReading(question, answer);
  }
}

function evaluateTypedReading(question: TypingQuestion, answer: string): Evaluation {
  const givenReading = normalizeReading(answer);
  const acceptedReadings = [question.solution, ...question.alsoAccepted].map(normalizeReading);
  const synonyms = (question.synonyms ?? []).map(toHiragana);
  const wrongKindAnswers = (question.wrongKind?.answers ?? []).map(toHiragana);

  if (acceptedReadings.includes(givenReading)) {
    return createEvaluation({ score: 1 });
  }

  if (synonyms.includes(givenReading)) {
    return createEvaluation({ score: 0.9, note: `Also right. This card had ${question.solution}.` });
  }

  if (wrongKindAnswers.includes(givenReading)) {
    return createEvaluation({ traps: ['on-kun'], note: question.wrongKind?.note });
  }

  const trap = identifyReadingTrap(question.solution, givenReading);

  return createEvaluation({ traps: trap ? [trap] : [] });
}

function describeCount(count: number, singular: string, description: string): string | null {
  if (count === 0) {
    return null;
  }

  const noun = count === 1 ? singular : `${singular}s`;

  return `${count} ${noun} ${description}`;
}

function evaluateDrawing(drawing: AnswerByKind['drawing']): Evaluation {
  const isGuided = drawing.kind === 'guided';
  const outOfOrderCount = isGuided ? drawing.outOfOrderCount : drawing.comparison.outOfOrderCount;
  const reversedCount = isGuided ? drawing.reversedCount : drawing.comparison.reversedCount;
  const missingCount = isGuided ? 0 : drawing.comparison.missingCount;
  const extraCount = isGuided ? 0 : drawing.comparison.extraCount;
  const hintCost = 1.2;
  const missCost = 0.5;

  let score: number;

  if (isGuided) {
    const lostCredit = drawing.missCount * missCost + drawing.hintCount * hintCost;
    score = 1 - lostCredit / Math.max(1, drawing.strokeCount);
  } else {
    const referenceCount = Math.max(1, drawing.comparison.strokes.length + missingCount);
    score = drawing.comparison.score - (drawing.hintCount * hintCost) / referenceCount;
  }

  const traps: Trap[] = [];

  if (outOfOrderCount > 0) {
    traps.push('stroke-order');
  }

  if (reversedCount > 0) {
    traps.push('stroke-direction');
  }

  const notes = [
    describeCount(missingCount, 'stroke', 'missing'),
    describeCount(extraCount, 'stroke', 'not recognised'),
    describeCount(outOfOrderCount, 'stroke', 'out of order'),
    describeCount(reversedCount, 'stroke', 'drawn backwards'),
    describeCount(drawing.hintCount, 'hint', 'used'),
  ];
  const relevantNotes = notes.filter(note => note !== null);

  return createEvaluation({ score: clamp(score, 0, 1), traps, note: relevantNotes.join(', '),
    ...(drawing.hintCount > 0 && { usedDrawingHint: true }) });
}

/** The word is as good as its weakest kanji, but each kanji keeps its own result. */
function evaluateWordDrawing(question: WordDrawingQuestion, { drawings, hasSeenReading }: AnswerByKind['word-drawing']): Evaluation {
  const highestScore = hasSeenReading ? HIGHEST_SCORE_WITH_READING : 1;
  const drawnSymbols = question.parts.filter(part => part.isDrawn).map(part => part.text);
  const evaluations = drawnSymbols.map((_, index) => drawings[index] ? evaluateDrawing(drawings[index]) : createEvaluation({}));
  const scores = evaluations.map(({ score }) => Math.min(score, highestScore));
  const weakest = scores.indexOf(Math.min(...scores));

  return createEvaluation({
    score: scores[weakest],
    ...(hasSeenReading ? { hasSeenReading } : {}),
    ...(evaluations.some(result => result.usedDrawingHint) && { usedDrawingHint: true }),
    traps: evaluations[weakest].traps,
    note: evaluations[weakest].note,
    characterResults: drawnSymbols.map((symbol, index) => ({ symbol, skill: question.skill, score: scores[index] })),
  });
}

function evaluateStrokeOrder(question: StrokeOrderQuestion, answer: AnswerByKind['stroke-order']): Evaluation {
  const isCorrect = question.swappedStrokes.includes(answer);
  const [first, second] = question.swappedStrokes;

  if (isCorrect) {
    return createEvaluation({ score: 1 });
  }

  return createEvaluation({ traps: ['stroke-order'], note: `Strokes ${first + 1} and ${second + 1} were swapped.` });
}

function evaluatePairing(question: PairingQuestion, { mistakenIds }: AnswerByKind['pairing']): Evaluation {
  const { pairs } = question;
  // In Words an incomplete board must put the missed words in the summary. Individual
  // pairs still get independent memory updates, so a neighbour's miss costs no credit.
  const failedWordBoard = question.wordSkill !== undefined && mistakenIds.length > 0;

  return createEvaluation({
    score: failedWordBoard ? 0 : Math.max(0, 1 - mistakenIds.length / pairs.length),
    note: mistakenIds.length > 0 ? `Mixed up: ${mistakenIds.join(', ')}` : '',
    characterResults: pairs.map(pair => ({
      symbol: pair.symbol,
      skill: question.skill,
      score: mistakenIds.includes(pair.id) ? 0 : 1,
    })),
  });
}

function evaluateTiles(question: TilesQuestion, answer: AnswerByKind['tiles']): Evaluation {
  const { solution, orderMatters } = question;
  const isSameOrder = answer.join() === solution.join();
  const hasSameTiles = answer.toSorted().join() === solution.toSorted().join();
  const isCorrect = isSameOrder || (hasSameTiles && !orderMatters);

  if (isCorrect) {
    return createEvaluation({ score: 1 });
  }

  return createEvaluation({ note: hasSameTiles ? 'Right kanji, wrong order.' : '' });
}

function evaluateCardRecall(question: CardRecallQuestion, answer: AnswerByKind['card-recall']): Evaluation {
  const rememberedRows = question.rows.filter(row => answer[row]);

  return createEvaluation({
    score: rememberedRows.length / question.rows.length,
    characterResults: question.rows.map(row => ({
      symbol: question.symbol,
      skill: SKILL_BY_ROW[row],
      score: answer[row] ? 1 : 0,
    })),
  });
}

function evaluateProofreading(question: ProofreadingQuestion, answer: AnswerByKind['proofreading']): Evaluation {
  const solution = question.falseRow ?? 'none';

  return createEvaluation({ score: answer === solution ? 1 : 0 });
}

function evaluatePassage(question: PassageQuestion, answer: AnswerByKind['passage']): Evaluation {
  const { goals } = question;
  const foundGoals = goals.filter(goal => answer[goal.symbol] === goal.symbol);
  const missedGoals = goals.filter(goal => answer[goal.symbol] !== goal.symbol);
  const confusedGoals = missedGoals.filter(goal => answer[goal.symbol] !== undefined);

  return createEvaluation({
    score: foundGoals.length / goals.length,
    confusions: confusedGoals.map(goal => ({ expected: goal.symbol, given: answer[goal.symbol] })),
    characterResults: goals.map(goal => ({
      symbol: goal.symbol,
      skill: question.skill,
      score: foundGoals.includes(goal) ? 1 : 0,
    })),
  });
}

function evaluateWordSprint(question: WordSprintQuestion, foundWords: AnswerByKind['word-sprint']): Evaluation {
  const foundCount = foundWords.length;

  return createEvaluation({
    score: Math.min(1, foundCount / question.goalCount),
    note: `${foundCount} found, goal ${question.goalCount}.`,
  });
}

export function evaluateAnswer(question: Question, answer: Answer): Evaluation {
  switch (question.kind) {
    case 'choice': return evaluateChoice(question, answer as AnswerByKind['choice']);
    case 'selection': return evaluateSelection(question, answer as AnswerByKind['selection']);
    case 'typing': return evaluateTyping(question, answer as AnswerByKind['typing']);
    case 'drawing': return evaluateDrawing(answer as AnswerByKind['drawing']);
    case 'word-drawing': return evaluateWordDrawing(question, answer as AnswerByKind['word-drawing']);
    case 'stroke-order': return evaluateStrokeOrder(question, answer as AnswerByKind['stroke-order']);
    case 'pairing': return evaluatePairing(question, answer as AnswerByKind['pairing']);
    case 'tiles': return evaluateTiles(question, answer as AnswerByKind['tiles']);
    case 'card-recall': return evaluateCardRecall(question, answer as AnswerByKind['card-recall']);
    case 'proofreading': return evaluateProofreading(question, answer as AnswerByKind['proofreading']);
    case 'passage': return evaluatePassage(question, answer as AnswerByKind['passage']);
    case 'word-sprint': return evaluateWordSprint(question, answer as AnswerByKind['word-sprint']);
  }
}

export function evaluateGivingUp(): Evaluation {
  return createEvaluation({});
}

export function isPassed(evaluation: Evaluation): boolean {
  return evaluation.score >= PASSING_SCORE;
}

const PERFECT_DRAWING: GuidedDrawing = { kind: 'guided', strokeCount: 1, missCount: 0, hintCount: 0, outOfOrderCount: 0, reversedCount: 0 };

/** The answer that earns full marks. Used to check generated questions. */
export function getPerfectAnswer(question: Question): Answer {
  switch (question.kind) {
    case 'choice': return question.solution;
    case 'selection': return question.solutions;
    case 'typing': return question.solution;
    case 'drawing': return PERFECT_DRAWING;
    case 'word-drawing': return { drawings: question.parts.filter(part => part.isDrawn).map(() => PERFECT_DRAWING), hasSeenReading: false };
    case 'stroke-order': return question.swappedStrokes[0];
    case 'pairing': return { mistakenIds: [] };
    case 'tiles': return question.solution;
    case 'card-recall': return Object.fromEntries(question.rows.map(row => [row, true]));
    case 'proofreading': return question.falseRow ?? 'none';
    case 'passage': return Object.fromEntries(question.goals.map(goal => [goal.symbol, goal.symbol]));
    case 'word-sprint': return question.acceptedWords.slice(0, question.goalCount).map(word => word.text);
  }
}
