import { useEffect, useEffectEvent, useRef, useState } from 'react';
import type { AnswerOption, ChoiceQuestion, SelectionQuestion } from '../types.ts';
import { PromptView } from './PromptView.tsx';
import type { QuestionViewProps } from './QuestionBody.tsx';

const LANGUAGE_BY_STYLE: Record<AnswerOption['style'], string | undefined> = {
  text: undefined,
  character: 'ja',
  word: 'ja',
  kana: 'ja',
};

/** Number keys choose options, unless the learner is typing or a dialog is open. */
export function useNumberKeys(optionCount: number, onChoose: (index: number) => void): void {
  const chooseByKey = useEffectEvent((event: KeyboardEvent) => {
    const index = Number(event.key) - 1;
    const isOption = Number.isInteger(index) && index >= 0 && index < optionCount;
    const hasModifier = event.ctrlKey || event.metaKey || event.altKey;
    const isElsewhere = event.target instanceof HTMLInputElement || document.querySelector('dialog[open]') !== null;

    if (isOption && !hasModifier && !isElsewhere) {
      event.preventDefault();
      onChoose(index);
    }
  });

  useEffect(() => {
    window.addEventListener('keydown', chooseByKey);

    return () => window.removeEventListener('keydown', chooseByKey);
  }, []);
}

function TimeBar({ seconds, isRunning, onTimeOut }: { seconds: number; isRunning: boolean; onTimeOut: () => void }) {
  const endInTime = useEffectEvent(onTimeOut);

  useEffect(() => {
    if (!isRunning) {
      return;
    }

    const timer = window.setTimeout(endInTime, seconds * 1000);

    return () => window.clearTimeout(timer);
  }, [seconds, isRunning]);

  return (
    <div className="time-bar" aria-hidden="true">
      <span style={{ animationDuration: `${seconds}s`, animationPlayState: isRunning ? 'running' : 'paused' }} />
    </div>
  );
}

interface OptionButtonProps {
  option: AnswerOption;
  state: 'open' | 'chosen' | 'right' | 'wrong' | 'dimmed';
  showsExplanation: boolean;
  onChoose: () => void;
}

function OptionButton({ option, state, showsExplanation, onChoose }: OptionButtonProps) {
  const isAnswered = state === 'right' || state === 'wrong' || state === 'dimmed';

  return (
    <button
      type="button"
      className={`option ${option.style} ${state}`}
      aria-pressed={state === 'chosen' || undefined}
      disabled={isAnswered}
      onClick={onChoose}
    >
      <span lang={LANGUAGE_BY_STYLE[option.style]}>{option.label}</span>
      {showsExplanation && option.explanation && <small>{option.explanation}</small>}
    </button>
  );
}

function getOptionLayout(question: ChoiceQuestion): string {
  if (question.layout === 'grid') {
    return 'options character-grid';
  }

  const usesCharacters = question.options.every(option => option.style === 'character');
  const isShort = question.options.every(option => option.label.length <= 14);

  if (usesCharacters) {
    return 'options characters';
  }

  return isShort ? 'options two-columns' : 'options';
}

export function ChoiceView({ question, onAnswer, givenAnswer }: QuestionViewProps<ChoiceQuestion>) {
  const { options, solution, prompt, revealedPrompt, timeLimitSeconds } = question;
  const isAnswered = givenAnswer !== undefined;
  const shownPrompt = isAnswered && revealedPrompt ? revealedPrompt : prompt;

  function choose(option: AnswerOption) {
    if (!isAnswered) {
      onAnswer(option.value);
    }
  }

  useNumberKeys(options.length, index => choose(options[index]));

  function getState(option: AnswerOption): OptionButtonProps['state'] {
    if (!isAnswered) {
      return 'open';
    }

    if (option.value === solution) {
      return 'right';
    }

    return option.value === givenAnswer ? 'wrong' : 'dimmed';
  }

  return (
    <>
      <div className="prompt"><PromptView prompt={shownPrompt} /></div>
      {timeLimitSeconds && <TimeBar seconds={timeLimitSeconds} isRunning={!isAnswered} onTimeOut={() => onAnswer(null)} />}
      <div className={getOptionLayout(question)}>
        {options.map(option => (
          <OptionButton key={option.value} option={option} state={getState(option)} showsExplanation={isAnswered} onChoose={() => choose(option)} />
        ))}
      </div>
    </>
  );
}

export function SelectionView({ question, onAnswer, givenAnswer }: QuestionViewProps<SelectionQuestion>) {
  const { options, solutions, prompt } = question;
  const [selected, setSelected] = useState<string[]>([]);
  const isAnswered = givenAnswer !== undefined;
  const checkButton = useRef<HTMLButtonElement>(null);

  function toggle({ value }: AnswerOption) {
    if (isAnswered) {
      return;
    }

    const isSelected = selected.includes(value);
    setSelected(isSelected ? selected.filter(other => other !== value) : [...selected, value]);
  }

  useNumberKeys(options.length, index => toggle(options[index]));

  function getState({ value }: AnswerOption): OptionButtonProps['state'] {
    const isSelected = selected.includes(value);

    if (!isAnswered) {
      return isSelected ? 'chosen' : 'open';
    }

    if (solutions.includes(value)) {
      return 'right';
    }

    return isSelected ? 'wrong' : 'dimmed';
  }

  return (
    <>
      <div className="prompt"><PromptView prompt={prompt} /></div>
      <div className="options character-grid">
        {options.map(option => (
          <OptionButton key={option.value} option={option} state={getState(option)} showsExplanation={isAnswered} onChoose={() => toggle(option)} />
        ))}
      </div>
      {!isAnswered && (
        <button ref={checkButton} type="button" className="button primary wide" disabled={selected.length === 0} onClick={() => onAnswer(selected)}>
          Check
        </button>
      )}
    </>
  );
}
