/**
 * Typing views turn romaji into kana while the learner types, exactly as the web app does, and
 * compare finished readings in one normal form.
 */
import { normalizeReading, romajiToHiragana } from '../../core/kana.ts';
import type { CommandTable } from '../EngineContext.ts';
import type { EngineRequest } from '../protocol.ts';
import { readOptionalText } from '../requests.ts';

export function createTextCommands(): CommandTable {
  return {
    'text.to-kana': request => convertTypedText(request),
  };
}

function convertTypedText(request: EngineRequest): { kana: string; reading: string } {
  const text = readOptionalText(request, 'text');
  const isFinished = request.isFinished === true;
  const kana = romajiToHiragana(text, { isFinished });
  const reading = normalizeReading(text);

  return { kana, reading };
}
