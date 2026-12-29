/**
 * Japanese analysis of one text with kuromoji (IPADIC): words, dictionary forms, readings, parts of
 * speech, sentences, kanji counts and furigana. Runs only while the library is built; the apps read
 * the results and never tokenize.
 *
 * Furigana, in order of trust:
 *   source      the base edition's own ruby, kept exactly as given;
 *   dictionary  the analyzer's reading, confirmed by JMdict for that written form;
 *   analyzer    IPADIC's reading where JMdict has no entry to confirm it.
 * Nothing else is guessed. Personal names, unknown words and number compounds whose sound changes
 * cannot be confirmed (三百 さんびゃく, 一冊 いっさつ) get no furigana at all.
 */
import { createHash } from 'node:crypto';
import { join } from 'node:path';
import kuromoji, { type IpadicFeatures, type Tokenizer } from 'kuromoji';
import { toHiragana, toKatakana } from '../../../engine/core/kana.ts';
import { countStartingAt } from './counters.ts';
import { PROJECT_DIRECTORY } from '../paths.ts';
import type { Jmdict } from './jmdict.ts';
import { LITERARY_FORMS, restoreSpacedKanaWords } from './spacedKana.ts';
import type { AnalyzedText, FuriganaConfidence, Ruby, SourceText, Token, VocabularyKey } from './types.ts';

/** Kanji, the iteration mark and the small ヶ of 一ヶ月: what furigana sits over. */
const NEEDS_READING = /[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\u{20000}-\u{3134f}々〆ヶ]/u;
/** Only real kanji are counted and indexed. */
const KANJI = /[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\u{20000}-\u{3134f}]/gu;
const KANA = /[ぁ-ゖァ-ヺー]/u;
const JAPANESE = /[ぁ-ゖァ-ヺー\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff々〆ヶ]/gu;
const SENTENCE_END = /[。！？!?]/u;
const CLOSING = /[」』）)】〕〉》"’”]/u;
const LONG_SENTENCE = 60;

const CONTENT_PARTS = new Set(['名詞', '動詞', '形容詞', '副詞', '連体詞', '接続詞', '感動詞']);
const NOT_CONTENT_DETAILS = new Set(['数', '接尾', '非自立', '代名詞', '特殊']);

const ELEMENTARY_FORMS = new Set(['ます', 'です', 'た', 'ない', 'だ']);
const INTERMEDIATE_FORMS = new Set(['れる', 'られる', 'せる', 'させる', 'ようだ', 'らしい', 'たい', 'う', 'よう']);
const INTERMEDIATE_PARTICLES = new Set(['ば', 'ながら', 'のに', 'ので', 'たり', 'ても', 'でも']);

/** Before these sounds a number's last mora can change (いっ, ろっ, はっ, じゅっ; ん + ほ → ぼ/ぽ). */
const CHANGEABLE_START = /^[かきくけこさしすせそたちつてとはひふへほ]/u;
const CHANGEABLE_END = /(ち|く|つ|ん|じゅう)$/u;

export const ANALYZER_VERSION = 'kuromoji-0.1.2+ipadic/akarui-analysis-7';

/**
 * Approximate numbers, 二、三日 (two or three days): the numerals take their short readings and 日 is
 * counted (にさんにち), never the date (みっか). Only the readings that are not in doubt are given;
 * 八 and 九 (はっ or はち, く or きゅう) stay without furigana.
 */
const RANGE_SEPARATORS = new Set(['、', '・']);
const RANGE_FIRST_READINGS: Record<string, string> = { 一: 'いち', 二: 'に', 三: 'さん', 四: 'し', 五: 'ご', 六: 'ろく', 七: 'しち' };
const RANGE_DAY_READINGS: Record<string, string> = { 二: 'ににち', 三: 'さんにち', 四: 'よっか', 五: 'ごにち', 六: 'ろくにち', 七: 'しちにち', 八: 'はちにち' };

export function hashBody(paragraphs: string[]): string {
  return createHash('sha256').update(paragraphs.join('\n').replace(/\s+/gu, '')).digest('hex');
}

function isAllKana(text: string): boolean {
  return text.length > 0 && [...text].every(character => KANA.test(character));
}

function loadTokenizer(): Promise<Tokenizer> {
  const dicPath = join(PROJECT_DIRECTORY, 'node_modules', 'kuromoji', 'dict');

  return new Promise((resolve, reject) => {
    kuromoji.builder({ dicPath }).build((error, tokenizer) => (error ? reject(error) : resolve(tokenizer)));
  });
}

interface Morpheme {
  start: number;
  features: IpadicFeatures;
  reading: string | null;
}

/** Furigana for one written word: one reading per run of kanji, the kana between them left bare. */
export function splitReading(surface: string, reading: string): { offset: number; length: number; reading: string }[] | null {
  const runs: { text: string; needsReading: boolean; offset: number }[] = [];
  let offset = 0;

  for (const character of surface) {
    const needsReading = NEEDS_READING.test(character);
    const last = runs.at(-1);

    if (last && last.needsReading === needsReading) {
      last.text += character;
    } else {
      runs.push({ text: character, needsReading, offset });
    }

    offset += character.length;
  }

  if (!runs.some(run => run.needsReading)) {
    return [];
  }

  if (!runs.every(run => run.needsReading || isAllKana(run.text))) {
    return null;
  }

  const escape = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/gu, '\\$&');
  const pattern = (group: string) => new RegExp(`^${runs.map(run => (run.needsReading ? group : escape(toHiragana(run.text)))).join('')}$`, 'u');
  const lazy = toHiragana(reading).match(pattern('(.+?)'));
  const greedy = toHiragana(reading).match(pattern('(.+)'));

  if (!lazy || !greedy) {
    return null;
  }

  const isUnambiguous = lazy.slice(1).every((group, index) => group === greedy[index + 1]);

  if (!isUnambiguous) {
    // The kana could sit in more than one place: one reading over the whole word is still right.
    return [{ offset: 0, length: surface.length, reading: toHiragana(reading) }];
  }

  const kanjiRuns = runs.filter(run => run.needsReading);

  return kanjiRuns.map((run, index) => ({ offset: run.offset, length: run.text.length, reading: lazy[index + 1] }));
}

export class TextAnalyzer {
  private readonly tokenizer: Tokenizer;
  private readonly jmdict: Jmdict;

  private constructor(tokenizer: Tokenizer, jmdict: Jmdict) {
    this.tokenizer = tokenizer;
    this.jmdict = jmdict;
  }

  static async create(jmdict: Jmdict): Promise<TextAnalyzer> {
    return new TextAnalyzer(await loadTokenizer(), jmdict);
  }

  private tokenizeParagraph(text: string, paragraphStart: number, spacedKana: boolean): Morpheme[] {
    const morphemes: Morpheme[] = [];
    let cursor = 0;

    const tokens = this.tokenizer.tokenize(text);
    for (const features of spacedKana ? restoreSpacedKanaWords(tokens, this.jmdict) : tokens) {
      const found = text.indexOf(features.surface_form, cursor);
      const start = found < 0 ? cursor : found;
      cursor = start + features.surface_form.length;
      const hasReading = features.reading !== undefined && features.reading !== '*' && features.reading !== '';
      morphemes.push({ start: paragraphStart + start, features, reading: hasReading ? toHiragana(features.reading!) : null });
    }

    return this.joinPrefixes(this.joinMixedSpellings(morphemes));
  }

  /** Children's stories can spell only part of a compound in kanji. A reading valid for the
   * isolated suffix can be wrong here (りょう手 is not りょうしゅ). Require the complete word
   * and reading in JMdict; keep the edition's spelling while linking the ordinary lemma. */
  private joinMixedSpellings(parts: Morpheme[]): Morpheme[] {
    const words: Morpheme[] = [];
    for (let index = 0; index < parts.length; index++) {
      const part = parts[index];
      const next = parts[index + 1];
      const first = part.features.surface_form;
      if (next && (first === 'りょう' || first === '名') && part.start + first.length === next.start) {
        const surface = first + next.features.surface_form;
        const compound = surface === 'りょう手' ? ['両手', 'りょうて'] : surface === '名まえ' ? ['名前', 'なまえ'] : null;
        if (compound && this.jmdict.readingsOf(compound[0]).has(compound[1])) {
          const [lemma, reading] = compound;
          const features = { ...part.features, surface_form: surface, basic_form: lemma, pos: '名詞',
            pos_detail_1: '一般', reading: toKatakana(reading), pronunciation: toKatakana(reading) };
          words.push({ start: part.start, features, reading });
          index++;
          continue;
        }
      }
      words.push(part);
    }
    return words;
  }

  /**
   * A prefix and the noun after it, as one word when JMdict has the whole: IPADIC parts 小狐 into
   * 小 (しょう) + 狐, but the word is 小狐, こぎつね. The reading is the dictionary's: the one the parts
   * make when JMdict has it, else the only one, else that of the commonest entry. Prefixes whose
   * compound JMdict does not know, or whose reading does not fit its kanji, stay as they are.
   */
  private joinPrefixes(morphemes: Morpheme[]): Morpheme[] {
    const joined: Morpheme[] = [];

    for (let index = 0; index < morphemes.length; index += 1) {
      const prefix = morphemes[index];
      const noun = morphemes[index + 1];
      const isPrefixOfNoun = prefix.features.pos === '接頭詞' && noun?.features.pos === '名詞' && noun.features.pos_detail_1 !== '数'
        && noun.start === prefix.start + prefix.features.surface_form.length
        // Names and unknown words get no furigana; joined, they would take the prefix's with them.
        && noun.features.pos_detail_2 !== '人名' && noun.features.word_type !== 'UNKNOWN';

      if (!isPrefixOfNoun) {
        joined.push(prefix);
        continue;
      }

      const surface = prefix.features.surface_form + noun.features.surface_form;
      const known = this.jmdict.readingsOf(surface);
      const partsReading = prefix.reading !== null && noun.reading !== null ? prefix.reading + noun.reading : null;
      const reading = partsReading !== null && known.has(partsReading) ? partsReading
        : known.size === 1 ? [...known][0]
        : known.size > 1 ? this.jmdict.findEntry(surface, null)?.readings[0] ?? null
        : null;

      // A reading that cannot be laid over the word's kanji would leave it without furigana.
      const fits = reading !== null && (splitReading(surface, reading)?.length ?? 0) > 0;

      if (!fits) {
        joined.push(prefix);
        continue;
      }

      const features: IpadicFeatures = {
        ...noun.features,
        surface_form: surface,
        basic_form: noun.features.basic_form === noun.features.surface_form ? surface : noun.features.basic_form,
        reading: toKatakana(reading),
        pronunciation: toKatakana(reading),
      };
      joined.push({ start: prefix.start, features, reading: reading! });
      index += 1;
    }

    return joined;
  }

  private lemmaReading(surface: string, surfaceReading: string | null, lemma: string): string | null {
    if (isAllKana(lemma)) {
      return /^[ァ-ヺー]+$/u.test(lemma) ? lemma : toHiragana(lemma);
    }

    let computed: string | null = null;

    if (lemma === surface) {
      computed = surfaceReading;
    } else if (surfaceReading) {
      let prefix = 0;

      while (prefix < surface.length && surface[prefix] === lemma[prefix]) {
        prefix += 1;
      }

      const surfaceEnding = surface.slice(prefix);
      const lemmaEnding = lemma.slice(prefix);
      const endingsAreKana = (surfaceEnding === '' || isAllKana(surfaceEnding)) && (lemmaEnding === '' || isAllKana(lemmaEnding));

      if (endingsAreKana && surfaceReading.endsWith(toHiragana(surfaceEnding))) {
        computed = surfaceReading.slice(0, surfaceReading.length - surfaceEnding.length) + toHiragana(lemmaEnding);
      }
    }

    const known = this.jmdict.readingsOf(lemma);

    if (computed && (known.size === 0 || known.has(computed))) {
      return computed;
    }

    if (known.size === 1) {
      return [...known][0];
    }

    // 来た → 来る: several entries are written 来る; the commonest (くる) is the verb meant.
    return this.jmdict.findEntry(lemma, null)?.readings[0] ?? null;
  }

  private toVocabulary(morpheme: Morpheme): VocabularyKey | null {
    const { features } = morpheme;
    const surface = features.surface_form;

    if (features.pos === '記号' || !/[ぁ-ゖァ-ヺ\u3400-\u9fff\uf900-\ufaff々〆ヶ\u{20000}-\u{3134f}]/u.test(surface)) {
      return null;
    }

    if (features.pos === '名詞' && features.pos_detail_1 === '数') {
      return null;
    }

    const lemma = features.basic_form !== '*' ? features.basic_form : surface;
    const isUnknownKanjiWord = features.word_type === 'UNKNOWN' && !isAllKana(lemma);
    const reading = isUnknownKanjiWord ? null : this.lemmaReading(surface, morpheme.reading, lemma);

    return { lemma, reading, partOfSpeech: features.pos };
  }

  private isContentWord(features: IpadicFeatures): boolean {
    return CONTENT_PARTS.has(features.pos) && !NOT_CONTENT_DETAILS.has(features.pos_detail_1);
  }

  /** Confirmed when JMdict reads this written form so, or has the word's dictionary form with that reading. */
  private confirm(surface: string, reading: string, vocabulary: VocabularyKey | null): FuriganaConfidence {
    if (this.jmdict.readingsOf(surface).has(reading)) {
      return 'dictionary';
    }

    const isConfirmedWord = vocabulary?.reading != null && this.jmdict.readingsOf(vocabulary.lemma).has(toHiragana(vocabulary.reading));

    return isConfirmedWord ? 'dictionary' : 'analyzer';
  }

  /** A run of numerals and the counter after it, read as one word; null when its reading is uncertain. */
  private readNumberRun(run: Morpheme[]): { reading: string; confidence: FuriganaConfidence } | null {
    const surface = run.map(morpheme => morpheme.features.surface_form).join('');

    if (run.some(morpheme => morpheme.reading === null)) {
      return null;
    }

    const readings = run.map(morpheme => morpheme.reading!);
    const joined = readings.join('');
    const known = this.jmdict.readingsOf(surface);

    if (known.has(joined)) {
      return { reading: joined, confidence: 'dictionary' };
    }

    if (known.size === 1) {
      return { reading: [...known][0], confidence: 'dictionary' };
    }

    if (known.size > 1) {
      return null;
    }

    const hasUncertainJoin = readings.some((reading, index) => index > 0 && CHANGEABLE_START.test(reading) && CHANGEABLE_END.test(readings[index - 1]));

    if (!hasUncertainJoin) {
      return { reading: joined, confidence: 'analyzer' };
    }

    // 三百円: the numeral (三百, さんびゃく) may be in the dictionary when the whole is not.
    const counter = run.at(-1)!;
    const isCounter = run.length > 1 && counter.features.pos_detail_2 === '助数詞';
    const numeral = isCounter ? this.readNumberRun(run.slice(0, -1)) : null;
    const joinsSafely = numeral !== null && !(CHANGEABLE_START.test(counter.reading!) && CHANGEABLE_END.test(numeral.reading));

    return joinsSafely ? { reading: numeral.reading + counter.reading!, confidence: numeral.confidence } : null;
  }

  analyze(source: SourceText): AnalyzedText {
    const body = source.paragraphs.join('\n');
    const headings = new Set(source.headingIndexes);
    const paragraphs: AnalyzedText['paragraphs'] = [];
    const morphemes: Morpheme[] = [];
    let offset = 0;

    source.paragraphs.forEach((text, index) => {
      paragraphs.push({ start: offset, length: text.length, isHeading: headings.has(index) });

      if (text) {
        const spacedKana = source.origin === 'original' && source.assignedLevel === 6 && text.includes(' ');
        morphemes.push(...this.tokenizeParagraph(text, offset, spacedKana));
      }

      offset += text.length + 1;
    });

    const phrases = new Map(source.alignments?.filter(span => !span.sentence).map(span => [span.start + ':' + span.end, span.translation]));
    const sourceByStart = new Map(source.sourceRuby.map(annotation => [annotation.start, annotation]));
    const coveredBySource = new Uint8Array(body.length);

    for (const ruby of source.sourceRuby) {
      coveredBySource.fill(1, ruby.start, ruby.start + ruby.length);
    }

    const ruby: Ruby[] = source.sourceRuby.map(annotation => ({ ...annotation, reading: annotation.reading, confidence: 'source' as const }));
    const tokens: Token[] = [];
    const grammar = { elementary: 0, intermediate: 0, literary: 0 };
    let unreadKanji = 0;
    let unknownWords = 0;
    let rareWords = 0;

    const countKanji = (surface: string) => [...surface].filter(character => NEEDS_READING.test(character)).length;
    const isCoveredBySource = (start: number, length: number) => coveredBySource.subarray(start, start + length).some(Boolean);

    /** The furigana of one word, or of a number compound; unread kanji are counted. */
    const readWord = (start: number, surface: string, reading: string | null) => {
      const kanjiCount = countKanji(surface);

      if (kanjiCount === 0 || isCoveredBySource(start, surface.length)) {
        return null;
      }

      const parts = reading === null ? null : splitReading(surface, reading);

      if (!parts || parts.length === 0) {
        unreadKanji += kanjiCount;
        return null;
      }

      return parts;
    };

    for (let index = 0; index < morphemes.length; index += 1) {
      const morpheme = morphemes[index];
      const { features } = morpheme;
      const surface = features.surface_form;

      // Count as one selectable form, without enrolling its components as a new study word.
      const count = countStartingAt(body, morpheme.start, morpheme.reading ?? undefined);
      if (count && !isCoveredBySource(morpheme.start, count.surface.length)) {
        const end = morpheme.start + count.surface.length;
        let last = index;
        while (morphemes[last + 1]?.start < end) last++;
        const lastPart = morphemes[last];
        const runEnd = lastPart.start + lastPart.features.surface_form.length;
        // An unknown kana tail can absorb the following copula (びゃくえんです). Re-tokenize
        // that suffix, not the sentence, so the copula stays a separate word and tap target.
        if (runEnd > end && lastPart.features.word_type === 'UNKNOWN' && count.surface.endsWith('えん')) {
          morphemes.splice(last + 1, 0, ...this.tokenizeParagraph(body.slice(end, runEnd), end, false));
        }
        // Do not cut a known word or name merely because its prefix resembles a number.
        if (runEnd === end || morphemes[last + 1]?.start === end) {
          const annotation = countKanji(count.surface) && !/[0-9０-９]/u.test(count.surface)
            ? [{ offset: 0, length: count.surface.length, reading: count.pronunciation }] : null;
          tokens.push({
            start: morpheme.start, length: count.surface.length, isContentWord: false,
            vocabulary: { lemma: count.surface, reading: count.pronunciation, partOfSpeech: '数詞' },
            ruby: annotation, rubyConfidence: annotation ? 'analyzer' : null,
            pronunciation: count.pronunciation, romaji: count.romaji, meaning: count.meaning,
          });
          index = last;
          continue;
        }
      }

      if (features.pos === '名詞' && features.pos_detail_1 === '数') {
        const run = [morpheme];

        while (morphemes[index + run.length]?.features.pos_detail_1 === '数' && morphemes[index + run.length].start === run.at(-1)!.start + run.at(-1)!.features.surface_form.length) {
          run.push(morphemes[index + run.length]);
        }

        const counter = morphemes[index + run.length];
        const hasCounter = counter?.features.pos_detail_2 === '助数詞' && counter.start === run.at(-1)!.start + run.at(-1)!.features.surface_form.length;

        if (hasCounter) {
          run.push(counter);
        }

        const runSurface = run.map(part => part.features.surface_form).join('');
        const isNumeral = (candidate: Morpheme | undefined) => candidate?.features.pos === '名詞' && candidate.features.pos_detail_1 === '数';
        const startsRange = run.length === 1 && RANGE_SEPARATORS.has(morphemes[index + 1]?.features.surface_form ?? '') && isNumeral(morphemes[index + 2]);
        const endsRange = RANGE_SEPARATORS.has(morphemes[index - 1]?.features.surface_form ?? '') && isNumeral(morphemes[index - 2]);
        let read = this.readNumberRun(run);

        if (startsRange) {
          const reading = RANGE_FIRST_READINGS[runSurface];
          read = reading ? { reading, confidence: 'analyzer' } : null;
        } else if (endsRange && run.length === 2 && run[1].features.surface_form === '日') {
          const reading = RANGE_DAY_READINGS[run[0].features.surface_form];
          read = reading ? { reading, confidence: 'analyzer' } : null;
        }
        const parts = readWord(morpheme.start, runSurface, read?.reading ?? null) ?? [];

        for (const part of parts) {
          ruby.push({ start: morpheme.start + part.offset, length: part.length, reading: part.reading, confidence: read!.confidence });
        }

        for (const part of run) {
          tokens.push({ start: part.start, length: part.features.surface_form.length, vocabulary: this.toVocabulary(part), isContentWord: false, ruby: null, rubyConfidence: null });
        }

        index += run.length - 1;
        continue;
      }

      const vocabulary = this.toVocabulary(morpheme);
      const isContentWord = vocabulary !== null && this.isContentWord(features);
      const isPersonalName = features.pos_detail_1 === '固有名詞' && features.pos_detail_2 === '人名';
      // After a number and its counter IPADIC may take a noun for a suffix and give it a one-kana
      // reading (三日雨: 雨 read う). Such a reading is only kept when JMdict has it for that kanji.
      // Longer suffix readings stay: they are mostly right (一国 こく, 三方 ぽう) though JMdict lacks them.
      const previous = morphemes[index - 1]?.features;
      const followsNumber = previous !== undefined && (previous.pos_detail_1 === '数' || previous.pos_detail_2 === '助数詞');
      const isUnconfirmedSuffix = followsNumber && features.pos_detail_1 === '接尾' && surface.length === 1 && morpheme.reading?.length === 1
        && !this.jmdict.readingsOf(surface).has(morpheme.reading);
      const reading = isPersonalName || features.word_type === 'UNKNOWN' || isUnconfirmedSuffix ? null : morpheme.reading;
      const wordRuby = readWord(morpheme.start, surface, reading);
      const rubyConfidence = wordRuby ? this.confirm(surface, reading!, vocabulary) : null;
      const annotation = sourceByStart.get(morpheme.start);
      const explicit = annotation?.length === surface.length ? annotation : undefined;
      const particle = features.pos === '助詞' ? ({ は: 'わ', を: 'お', へ: 'え' } as Record<string, string>)[surface] : undefined;
      const pronunciation = explicit?.reading ?? particle ?? (isAllKana(surface) ? surface : reading ?? undefined);
      let meaning: string | undefined;
      if (features.pos === '助詞') {
        const particles: Record<string, string> = {
          を: 'marks the object of an action', へ: 'towards (direction)', は: 'marks the topic or a contrast',
          も: 'also; too', が: 'marks the subject; but', の: 'of; links a noun to what follows',
        };
        meaning = particles[surface];
      }
      if (surface === 'いっぱい' && /(?:おなか|お腹|腹)\s*[がはも]?\s*$/u.test(body.slice(Math.max(0, morpheme.start - 12), morpheme.start))) {
        meaning = 'full (not hungry)';
      }
      if (surface === 'ください' || surface === '下さい') {
        const before = body.slice(Math.max(0, morpheme.start - 12), morpheme.start).trimEnd();
        const requestedItem = /(?:[をも]|だけ|ひとつ|ふたつ|[一二三四五六七八九]つ)$/u.test(before);
        meaning = requestedItem ? 'please give me …' : /[てで]$/u.test(before) ? 'please … (request)' : 'please';
      }
      // Spacing in graded texts can make IPADIC treat で as a sentence-initial conjunction.
      if (surface === 'で' && /(?:ぜんぶ|全部|合計|あわせて|合わせて)\s*$/u.test(body.slice(Math.max(0, morpheme.start - 10), morpheme.start))) {
        meaning = 'marks the total (altogether)';
      }
      meaning = phrases.get(morpheme.start + ':' + (morpheme.start + surface.length)) ?? meaning;
      tokens.push({ start: morpheme.start, length: surface.length, vocabulary, isContentWord, ruby: wordRuby, rubyConfidence, pronunciation, meaning });

      if (isContentWord) {
        const entry = this.jmdict.findEntry(vocabulary.lemma, vocabulary.reading);
        unknownWords += entry ? 0 : 1;
        rareWords += entry && entry.rarity <= 40 ? 0 : 1;
      }

      const basicForm = features.basic_form;

      if (features.pos === '助動詞') {
        grammar.literary += LITERARY_FORMS.has(basicForm) ? 1 : 0;
        grammar.intermediate += INTERMEDIATE_FORMS.has(basicForm) ? 1 : 0;
        grammar.elementary += ELEMENTARY_FORMS.has(basicForm) ? 1 : 0;
      } else if (features.pos === '助詞' && INTERMEDIATE_PARTICLES.has(basicForm)) {
        grammar.intermediate += 1;
      }
    }

    ruby.sort((first, second) => first.start - second.start);

    const kanjiCounts: Record<string, number> = {};

    for (const [kanji] of body.matchAll(KANJI)) {
      kanjiCounts[kanji] = (kanjiCounts[kanji] ?? 0) + 1;
    }

    const sentences = this.splitSentences(body, paragraphs);
    const japaneseCharacters = body.match(JAPANESE)?.length ?? 0;
    const kanjiCharacters = Object.values(kanjiCounts).reduce((total, count) => total + count, 0);
    const kanaCharacters = [...body].filter(character => KANA.test(character)).length;
    const sentenceLengths = sentences.map(sentence => sentence.length);
    const contentTokens = tokens.filter(token => token.isContentWord).length;
    const furiganaBySource = { source: 0, dictionary: 0, analyzer: 0 };

    for (const annotation of ruby) {
      furiganaBySource[annotation.confidence] += 1;
    }

    for (const token of tokens) {
      furiganaBySource[token.rubyConfidence ?? 'source'] += token.ruby ? token.ruby.length : 0;
    }

    return {
      uid: source.uid,
      contentHash: hashBody(source.paragraphs),
      body,
      paragraphs,
      sentences,
      tokens,
      ruby,
      kanjiCounts,
      statistics: {
        characters: body.replace(/\n/gu, '').length,
        japaneseCharacters,
        kanjiCharacters,
        kanaOnlyShare: japaneseCharacters ? kanaCharacters / japaneseCharacters : 0,
        averageSentenceLength: sentenceLengths.length ? sentenceLengths.reduce((total, length) => total + length, 0) / sentenceLengths.length : 0,
        longSentenceShare: sentenceLengths.length ? sentenceLengths.filter(length => length > LONG_SENTENCE).length / sentenceLengths.length : 0,
        contentTokens,
        unknownWordShare: contentTokens ? unknownWords / contentTokens : 0,
        rareWordShare: contentTokens ? rareWords / contentTokens : 0,
        grammar,
        furiganaBySource,
        unreadKanji,
      },
    };
  }

  /** Sentences end at 。！？ and the closing brackets right after; 「…。」と言った stays one sentence. */
  private splitSentences(body: string, paragraphs: AnalyzedText['paragraphs']): AnalyzedText['sentences'] {
    const sentences: AnalyzedText['sentences'] = [];

    for (const paragraph of paragraphs) {
      const end = paragraph.start + paragraph.length;
      let sentenceStart = paragraph.start;
      let position = paragraph.start;

      while (position < end) {
        if (SENTENCE_END.test(body[position])) {
          let close = position + 1;

          while (close < end && (SENTENCE_END.test(body[close]) || CLOSING.test(body[close]))) {
            close += 1;
          }

          const continuesAsQuote = close < end && CLOSING.test(body[close - 1]) && /^(と|って|とか)/u.test(body.slice(close, close + 2));

          if (!continuesAsQuote) {
            sentences.push({ start: sentenceStart, length: close - sentenceStart });
            sentenceStart = close;
          }

          position = close;
          continue;
        }

        position += 1;
      }

      if (sentenceStart < end && body.slice(sentenceStart, end).trim()) {
        sentences.push({ start: sentenceStart, length: end - sentenceStart });
      }
    }

    return sentences;
  }
}
