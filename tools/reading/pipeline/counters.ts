import { toRomaji } from '../../../engine/core/kana.ts';

/** Single tap targets, not vocabulary headwords. Only join an entire, unambiguous numeral and counter. */
export interface CountedExpression {
  surface: string;
  pronunciation: string;
  romaji: string;
  meaning: string;
}

const digits = ['ぜろ', 'いち', 'に', 'さん', 'よん', 'ご', 'ろく', 'なな', 'はち', 'きゅう'];
const writtenDigits = '〇一二三四五六七八九';
const units = ['', 'じゅう', 'ひゃく', 'せん'];
const writtenUnits = ['', '十', '百', '千'];
const irregular: Record<number, string> = { 300: 'さんびゃく', 600: 'ろっぴゃく', 800: 'はっぴゃく', 3000: 'さんぜん', 8000: 'はっせん' };

function numeral(value: number, kanji: boolean): string {
  if (value === 0) return kanji ? '〇' : digits[0];
  let result = '';
  for (let place = 3; place >= 0; place--) {
    const power = 10 ** place;
    const digit = Math.floor(value / power) % 10;
    if (!digit) continue;
    const omitOne = digit === 1 && place > 0;
    if (kanji) result += (omitOne ? '' : writtenDigits[digit]) + writtenUnits[place];
    else result += irregular[digit * power] ?? ((omitOne ? '' : digits[digit]) + units[place]);
  }
  return result;
}

const numbers = new Map<string, number>();
for (let value = 0; value <= 9999; value++) {
  numbers.set(numeral(value, true), value);
  numbers.set(numeral(value, false), value);
}

type Counter = [reading: string, singular: string, plural: string];
const counters: Record<string, Counter> = {
  円: ['えん', 'yen', 'yen'], 人: ['にん', 'person', 'people'], 枚: ['まい', 'sheet', 'sheets'],
  本: ['ほん', 'long object', 'long objects'], 匹: ['ひき', 'small animal', 'small animals'],
  個: ['こ', 'item', 'items'], 冊: ['さつ', 'book', 'books'], 回: ['かい', 'time', 'times'],
  分: ['ふん', 'minute', 'minutes'], 歳: ['さい', 'year old', 'years old'],
  台: ['だい', 'machine or vehicle', 'machines or vehicles'], 杯: ['はい', 'cupful', 'cupfuls'],
};
const specialCounts = new Map<string, CountedExpression>();

function counted(value: number, counter: string): CountedExpression {
  const [ending, singular, plural] = counters[counter];
  const meaning = String(value) + ' ' + (value === 1 ? singular : plural);
  const number = numeral(value, false);
  let pronunciation = number + ending;
  if ('本匹杯'.includes(counter)) {
    const voiced = { 本: 'ぼん', 匹: 'びき', 杯: 'ばい' }[counter];
    const doubled = { 本: 'ぽん', 匹: 'ぴき', 杯: 'ぱい' }[counter];
    if (/(さん|せん|ぜん)$/u.test(number)) pronunciation = number + voiced;
    if (/(いち|ろく|はち|じゅう|ひゃく|びゃく|ぴゃく)$/u.test(number)) pronunciation = number.slice(0, -1) + 'っ' + doubled;
  }
  if (counter === '分') {
    if (number.endsWith('ん')) pronunciation = number + 'ぷん';
    if (/(いち|ろく|はち|じゅう|ひゃく|びゃく|ぴゃく)$/u.test(number)) pronunciation = number.slice(0, -1) + 'っぷん';
  }
  if ('個回'.includes(counter)) pronunciation = pronunciation.replace(/(い|ろ|は|じゅ|ひゃ|びゃ|ぴゃ)[ちくう](?=こ$|かい$)/u, '$1っ');
  if ('冊歳'.includes(counter)) pronunciation = pronunciation.replace(/(いち|はち|じゅう)(?=さ[いつ]$)/u, match => match.slice(0, -1) + 'っ');
  if (counter === '歳' && value === 20) pronunciation = 'はたち';
  if (counter === '人') {
    if (value === 1) pronunciation = 'ひとり';
    else if (value === 2) pronunciation = 'ふたり';
    else pronunciation = pronunciation.replace(/よんにん$/u, 'よにん');
  }
  const romaji = counter === '円' ? toRomaji(number) + ' en' : toRomaji(pronunciation);
  return { surface: '', pronunciation, romaji, meaning };
}

// Only register spoken counts when the whole expression is a lexical unit. In particular, にほん
// is overwhelmingly Japan, not two cylindrical objects. Avoid ordinary homophones such as せんこ.
for (const counter of Object.keys(counters)) {
  for (let value = 1; value <= 100; value++) {
    const count = counted(value, counter);
    if (count.pronunciation !== 'にほん') specialCounts.set(count.pronunciation, count);
  }
}
for (const [index, pronunciation] of ['ひとつ', 'ふたつ', 'みっつ', 'よっつ', 'いつつ', 'むっつ', 'ななつ', 'やっつ', 'ここのつ'].entries()) {
  const count = { surface: '', pronunciation, romaji: toRomaji(pronunciation), meaning: String(index + 1) + (index ? ' items' : ' item') };
  specialCounts.set(pronunciation, count);
  specialCounts.set(writtenDigits[index + 1] + 'つ', count);
}

export function readCount(surface: string): CountedExpression | undefined {
  const special = specialCounts.get(surface);
  if (special) return { ...special, surface };
  const counter = surface.endsWith('えん') ? '円' : surface.slice(-1);
  if (!Object.hasOwn(counters, counter)) return;
  const prefix = surface.slice(0, surface.endsWith('えん') ? -2 : -1).normalize('NFKC');
  const value = /^(0|[1-9][0-9]{0,3})$/u.test(prefix) ? Number(prefix) : numbers.get(prefix);
  if (value === undefined || (value === 0 && counter !== '円')) return;
  return { ...counted(value, counter), surface };
}

/** Reject homophones unless the context supports counting. The tokenizer often reads 十分
 * as “sufficient” even in a phrase giving the walking time to a destination. */
function inContext(count: CountedExpression | undefined, body: string, start: number, analyzerReading?: string) {
  if (!count) return;
  const before = body.slice(Math.max(0, start - 24), start).trimEnd();
  const after = body.slice(start + count.surface.length, start + count.surface.length + 14).trimStart();
  if (count.surface === '十分' && analyzerReading === 'じゅうぶん') {
    if (!/^(?:間|ほど|ぐらい|くらい|後|前に|以内|かか)/u.test(after)
        && !/(?:歩いて|走って|徒歩|車で|電車で|バスで|あと|残り|約)$/u.test(before)) return;
  }
  if (count.surface === 'いっぱい' || count.surface === '一杯') {
    if (!/(?:水|みず|お茶|おちゃ|紅茶|コーヒー|ビール|酒|杯|グラス|コップ|スープ|もう)\s*[をにで]?$/u.test(before)
        && !/^(?:飲|のんで|のみ|ください|ずつ)/u.test(after)) return;
  }
  const floor = count.surface.endsWith('かい') ? numbers.get(count.surface.slice(0, -2)) : undefined;
  if (floor && /(?:へや|部屋|売り場|うりば|受付|フロント)\s*[はがも]?$/u.test(before)) {
    return { ...count, meaning: 'floor ' + floor };
  }
  return count;
}

/** Only accept whole spoken counts, or yen before a clear grammatical boundary. */
export function countStartingAt(body: string, start: number, analyzerReading?: string): CountedExpression | undefined {
  const first = body[start];
  if (/[0-9０-９〇一二三四五六七八九十百千]/u.test(first)) {
    if (start && /[0-9０-９〇一二三四五六七八九十百千万億兆.,，．]/u.test(body[start - 1])) return;
    const candidate = body.slice(start, start + 18).match(/^[0-9０-９〇一二三四五六七八九十百千]+[円人枚本匹個冊回分歳台杯つ]/u);
    if (candidate) return inContext(readCount(candidate[0]), body, start, analyzerReading);
  } else if (/[いにさよごろなはきじひびぴせやふみむこ]/u.test(first) && (!start || /[\s「『、。でがにはともを]/u.test(body[start - 1]))) {
    const tail = body.slice(start, start + 32);
    const price = tail.match(/^[ぁ-ゖ]{1,26}?えん(?=です|でした|ください|[がにではとをも\s。、！？!?」』]|$)/u);
    if (price) return readCount(price[0]);
    if (start && !/[\s「『、。]/u.test(body[start - 1])) return;
    const candidate = tail.match(/^[ぁ-ゖ]{1,28}(?=[\s。、！？!?」』]|$)/u);
    if (candidate) return inContext(readCount(candidate[0]), body, start, analyzerReading);
  }
}
