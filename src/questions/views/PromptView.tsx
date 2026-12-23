import { useEffect, useState } from 'react';
import { useApp, useVoice } from '../../app/AppContext.tsx';
import { Furigana, FuriganaSentence } from '../../components/Furigana.tsx';
import { Icon } from '../../components/Icon.tsx';
import { StrokeDrawing } from '../../components/StrokeDrawing.tsx';
import { parseFurigana } from '../../content/furiganaMarkup.ts';
import { isKanji } from '../../core/kana.ts';
import type { Prompt } from '../types.ts';

type PromptOf<Kind extends Prompt['kind']> = Extract<Prompt, { kind: Kind }>;

function BigCharacter({ symbol }: { symbol: string }) {
  return <div className="big-character" lang="ja">{symbol}</div>;
}

function Note({ children }: { children?: string }) {
  return children ? <p className="prompt-note">{children}</p> : null;
}

function FlashPrompt({ symbol, visibleMilliseconds }: PromptOf<'flash'>) {
  const [phase, setPhase] = useState<'ready' | 'shown' | 'covered'>('ready');

  useEffect(() => {
    const timeBeforeShowing = 700;
    const showTimer = window.setTimeout(() => setPhase('shown'), timeBeforeShowing);
    const coverTimer = window.setTimeout(() => setPhase('covered'), timeBeforeShowing + visibleMilliseconds);

    return () => {
      window.clearTimeout(showTimer);
      window.clearTimeout(coverTimer);
    };
  }, [visibleMilliseconds]);

  if (phase === 'shown') {
    return <BigCharacter symbol={symbol} />;
  }

  return <div className="flash-cover" aria-label={phase === 'ready' ? 'Get ready' : 'Covered'} />;
}

function MaskedWord({ wordText, hiddenKanji }: { wordText: string; hiddenKanji: string }) {
  return (
    <p className="word-prompt" lang="ja">
      {[...wordText].map((letter, index) => {
        return letter === hiddenKanji ? <span key={index} className="blank-letter" /> : <span key={index}>{letter}</span>;
      })}
    </p>
  );
}

function AudioPrompt({ speech, wordText, hiddenKanji, note }: PromptOf<'audio'>) {
  const voice = useVoice();

  return (
    <div className="audio-prompt">
      <button type="button" className="play-button" aria-label="Play again" onClick={() => voice.say(speech)}><Icon name="speaker" /></button>
      <button type="button" className="button quiet" onClick={() => voice.saySlowly(speech)}>Slower</button>
      {wordText && hiddenKanji && <MaskedWord wordText={wordText} hiddenKanji={hiddenKanji} />}
      <Note>{note}</Note>
    </div>
  );
}

function WordLetters({ wordText, highlight, blank, asKana, showsKanjiMeanings }: PromptOf<'word'>) {
  const { library } = useApp();
  const word = library.getWord(wordText);
  const segments = parseFurigana(word.markup);

  return (
    <p className="word-prompt" lang="ja">
      {segments.map((segment, index) => {
        if (segment.text === asKana) {
          return <mark key={index}>{segment.reading}</mark>;
        }

        return [...segment.text].map((letter, letterIndex) => {
          const key = `${index}-${letterIndex}`;

          if (letter === blank) {
            return <span key={key} className="blank-letter" />;
          }

          const meaning = showsKanjiMeanings && isKanji(letter) ? library.find(letter)?.meanings[0] : undefined;
          const className = letter === highlight ? 'letter highlighted' : 'letter';

          return <span key={key} className={className}>{letter}{meaning && <small lang="en">{meaning}</small>}</span>;
        });
      })}
    </p>
  );
}

function WordPrompt(prompt: PromptOf<'word'>) {
  const { library } = useApp();
  const word = library.getWord(prompt.wordText);

  return (
    <>
      <WordLetters {...prompt} />
      {prompt.showsReading && <p className="prompt-reading" lang="ja">{word.reading}</p>}
      <Note>{prompt.note}</Note>
    </>
  );
}

function SentencePrompt({ segments, translation, target, hidesTranslation, note }: PromptOf<'sentence'>) {
  return (
    <>
      <FuriganaSentence segments={segments} target={target} hidesTargetReading={hidesTranslation} />
      {!hidesTranslation && <p className="translation">{translation}</p>}
      <Note>{note}</Note>
    </>
  );
}

function FamilyPrompt({ symbol, relatives }: PromptOf<'family'>) {
  const { library } = useApp();

  return (
    <>
      <ul className="relatives">
        {relatives.map(relative => (
          <li key={relative}>
            <span lang="ja">{relative}</span>
            <small lang="ja">{library.get(relative).onReadings[0]}</small>
          </li>
        ))}
      </ul>
      <BigCharacter symbol={symbol} />
    </>
  );
}

export function PromptView({ prompt }: { prompt: Prompt }) {
  switch (prompt.kind) {
    case 'card':
      return <BigCharacter symbol={prompt.symbol} />;
    case 'text':
      return (
        <>
          <p className={prompt.isJapanese ? 'text-prompt japanese' : 'text-prompt'} lang={prompt.isJapanese ? 'ja' : undefined}>{prompt.text}</p>
          <Note>{prompt.note}</Note>
        </>
      );
    case 'pair':
      return (
        <>
          <BigCharacter symbol={prompt.symbol} />
          <p className="text-prompt">{prompt.text}</p>
        </>
      );
    case 'flash':
      return <FlashPrompt {...prompt} />;
    case 'audio':
      return <AudioPrompt {...prompt} />;
    case 'word':
      return <WordPrompt {...prompt} />;
    case 'sentence':
      return <SentencePrompt {...prompt} />;
    case 'partial-kanji':
      return (
        <>
          <div className="partial-character"><StrokeDrawing symbol={prompt.symbol} hiddenStrokes={prompt.hiddenStrokes} /></div>
          <Note>{prompt.note}</Note>
        </>
      );
    case 'family':
      return <FamilyPrompt {...prompt} />;
  }
}

export function WordWithFurigana({ markup, showsReading }: { markup: string; showsReading: boolean }) {
  return <Furigana markup={markup} showsReading={showsReading} />;
}
