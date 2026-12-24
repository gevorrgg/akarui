declare module 'kuromoji' {
  /** One morpheme, with the IPADIC features. Fields the dictionary does not know are "*". */
  export interface IpadicFeatures {
    word_position: number;
    word_type: 'KNOWN' | 'UNKNOWN';
    surface_form: string;
    pos: string;
    pos_detail_1: string;
    pos_detail_2: string;
    pos_detail_3: string;
    conjugated_type: string;
    conjugated_form: string;
    basic_form: string;
    reading?: string;
    pronunciation?: string;
  }

  export interface Tokenizer {
    tokenize(text: string): IpadicFeatures[];
  }

  interface Builder {
    build(callback: (error: Error | null, tokenizer: Tokenizer) => void): void;
  }

  const kuromoji: { builder(options: { dicPath: string }): Builder };
  export default kuromoji;
}
