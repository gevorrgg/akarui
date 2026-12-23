import { useState, type ChangeEvent, type FormEvent } from 'react';
import { normalizeReading, romajiToHiragana } from '../../core/kana.ts';
import type { TypingQuestion, WordSprintQuestion } from '../types.ts';
import { PromptView } from './PromptView.tsx';
import type { QuestionViewProps } from './QuestionBody.tsx';
import { useEffect, useEffectEvent } from 'react';

const PLACEHOLDERS: Record<TypingQuestion['input'], string> = {
  kana: 'Kana or romaji',
  romaji: 'For example: ka',
  meaning: 'In English',
  number: 'Number of strokes',
};

interface AnswerInputProps {
  value: string;
  input: TypingQuestion['input'];
  isDisabled?: boolean;
  onChange: (value: string) => void;
}

function AnswerInput({ value, input, isDisabled = false, onChange }: AnswerInputProps) {
  const isKana = input === 'kana';

  function handleChange(event: ChangeEvent<HTMLInputElement>) {
    const typedText = event.target.value;
    const { isComposing } = event.nativeEvent as InputEvent;
    // A Japanese keyboard already produces kana; converting halfway would disturb it.
    const shouldConvert = isKana && !isComposing;

    onChange(shouldConvert ? romajiToHiragana(typedText, { isFinished: false }) : typedText);
  }

  return (
    <input
      className="answer-input"
      autoFocus
      type="text"
      aria-label="Your answer"
      lang={isKana ? 'ja' : 'en'}
      inputMode={input === 'number' ? 'numeric' : 'text'}
      autoComplete="off"
      autoCapitalize="off"
      autoCorrect="off"
      spellCheck={false}
      placeholder={PLACEHOLDERS[input]}
      value={value}
      disabled={isDisabled}
      onChange={handleChange}
    />
  );
}

export function TypingView({ question, onAnswer, givenAnswer, isPassed }: QuestionViewProps<TypingQuestion>) {
  const { input, prompt, solution } = question;
  const [text, setText] = useState('');
  const isAnswered = givenAnswer !== undefined;
  const isEmpty = text.trim() === '';

  function submit(event: FormEvent) {
    event.preventDefault();

    if (!isAnswered && !isEmpty) {
      onAnswer(text);
    }
  }

  return (
    <>
      <div className="prompt"><PromptView prompt={prompt} /></div>
      <form className="typing-form" onSubmit={submit}>
        <AnswerInput value={text} input={input} isDisabled={isAnswered} onChange={setText} />
        {!isAnswered && <button type="submit" className="button primary" disabled={isEmpty}>Check</button>}
      </form>
      {isAnswered && !isPassed && (
        <p className="solution"><span>Answer</span><strong lang={input === 'kana' ? 'ja' : 'en'}>{solution}</strong></p>
      )}
    </>
  );
}

export function WordSprintView({ question, onAnswer, givenAnswer }: QuestionViewProps<WordSprintQuestion>) {
  const { symbol, acceptedWords, timeLimitSeconds, goalCount } = question;
  const [text, setText] = useState('');
  const [foundWords, setFoundWords] = useState<string[]>([]);
  const [message, setMessage] = useState('');
  const [secondsLeft, setSecondsLeft] = useState(timeLimitSeconds);
  const isAnswered = givenAnswer !== undefined;

  const countDown = useEffectEvent(() => {
    if (isAnswered) {
      return;
    }

    if (secondsLeft <= 1) {
      onAnswer(foundWords);
    }

    setSecondsLeft(Math.max(0, secondsLeft - 1));
  });

  useEffect(() => {
    const timer = window.setInterval(countDown, 1000);

    return () => window.clearInterval(timer);
  }, []);

  function submit(event: FormEvent) {
    event.preventDefault();
    const reading = normalizeReading(text);
    const matchingWord = acceptedWords.find(word => {
      const isMatch = word.text === text.trim() || normalizeReading(word.reading) === reading;

      return isMatch && !foundWords.includes(word.text);
    });

    if (matchingWord) {
      setFoundWords([...foundWords, matchingWord.text]);
      setText('');
      setMessage('');
    } else {
      setMessage('Not in the word list, or already found.');
    }
  }

  const missedWords = acceptedWords.filter(word => !foundWords.includes(word.text)).slice(0, 5);

  return (
    <>
      <div className="prompt"><div className="big-character" lang="ja">{symbol}</div></div>
      {!isAnswered && (
        <>
          <p className="sprint-status">{secondsLeft} s · {foundWords.length} of {goalCount}</p>
          <form className="typing-form" onSubmit={submit}>
            <AnswerInput value={text} input="kana" onChange={setText} />
            <button type="submit" className="button primary" disabled={text === ''}>Add</button>
          </form>
          <p className="drawing-message" aria-live="polite">{message}</p>
        </>
      )}
      <ul className="found-words" lang="ja">{foundWords.map(word => <li key={word}>{word}</li>)}</ul>
      {isAnswered && (
        <ul className="card-words">
          {missedWords.map(word => (
            <li key={word.text}><span lang="ja">{word.text}</span><span className="word-reading" lang="ja">{word.reading}</span><span className="word-meaning">{word.meaning}</span></li>
          ))}
        </ul>
      )}
      {!isAnswered && foundWords.length > 0 && (
        <button type="button" className="button quiet" onClick={() => onAnswer(foundWords)}>That is all I know</button>
      )}
    </>
  );
}
