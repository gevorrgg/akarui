import { parseFurigana, type FuriganaSegment } from '../content/furiganaMarkup.ts';

function Segment({ segment, showsReading }: { segment: FuriganaSegment; showsReading: boolean }) {
  const hasReading = segment.reading !== null && showsReading;

  if (!hasReading) {
    return segment.text;
  }

  return <ruby>{segment.text}<rt>{segment.reading}</rt></ruby>;
}

export function Furigana({ markup, showsReading = true }: { markup: string; showsReading?: boolean }) {
  const segments = parseFurigana(markup);

  return (
    <span lang="ja">
      {segments.map((segment, index) => <Segment key={index} segment={segment} showsReading={showsReading} />)}
    </span>
  );
}

interface FuriganaSentenceProps {
  segments: FuriganaSegment[];
  target: 'hidden' | 'marked';
  /** The reading of the marked word would give the answer away. */
  hidesTargetReading?: boolean;
}

export function FuriganaSentence({ segments, target, hidesTargetReading = false }: FuriganaSentenceProps) {
  const targetIndexes = segments.flatMap((segment, index) => segment.isTarget ? [index] : []);
  const [firstTargetIndex] = targetIndexes;

  return (
    <p className="sentence" lang="ja">
      {segments.map((segment, index) => {
        if (!segment.isTarget) {
          return <Segment key={index} segment={segment} showsReading />;
        }

        if (target === 'marked') {
          return <mark key={index}><Segment segment={segment} showsReading={!hidesTargetReading} /></mark>;
        }

        return index === firstTargetIndex ? <span key={index} className="gap" aria-label="missing word" /> : null;
      })}
    </p>
  );
}
