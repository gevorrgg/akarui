import type { Answer, AnswerByKind, Question } from '../types.ts';
import { PairingView, PassageView, TilesView } from './boardViews.tsx';
import { CardRecallView, DrawingView, ProofreadingView, StrokeOrderView } from './cardViews.tsx';
import { ChoiceView, SelectionView } from './choiceViews.tsx';
import { TypingView, WordSprintView } from './TypingView.tsx';

export interface QuestionViewProps<QuestionType extends Question> {
  question: QuestionType;
  onAnswer: (answer: AnswerByKind[QuestionType['kind']]) => void;
  /** Undefined until answered. Null when time ran out or the learner gave up. */
  givenAnswer: Answer | undefined;
  isPassed: boolean;
}

export function QuestionBody(props: Omit<QuestionViewProps<Question>, 'onAnswer'> & { onAnswer: (answer: Answer) => void }) {
  const { question, ...rest } = props;

  switch (question.kind) {
    case 'choice': return <ChoiceView question={question} {...rest} />;
    case 'selection': return <SelectionView question={question} {...rest} />;
    case 'typing': return <TypingView question={question} {...rest} />;
    case 'drawing': return <DrawingView question={question} {...rest} />;
    case 'stroke-order': return <StrokeOrderView question={question} {...rest} />;
    case 'pairing': return <PairingView question={question} {...rest} />;
    case 'tiles': return <TilesView question={question} {...rest} />;
    case 'card-recall': return <CardRecallView question={question} {...rest} />;
    case 'proofreading': return <ProofreadingView question={question} {...rest} />;
    case 'passage': return <PassageView question={question} {...rest} />;
    case 'word-sprint': return <WordSprintView question={question} {...rest} />;
  }
}
