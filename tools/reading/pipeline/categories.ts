/**
 * Categories come from two kinds of evidence and keep which one they came from:
 *   source   the source's own subject classification (NDC for Aozora Bunko) or the author's stated category;
 *   content  words of the topic that the text itself uses often, counted after analysis.
 * Nothing is assigned from the title alone.
 */
import type { AnalyzedText } from './types.ts';

export const CATEGORIES: Record<string, string> = {
  'daily-life': 'Daily Life',
  nature: 'Nature',
  animals: 'Animals',
  food: 'Food',
  culture: 'Japanese Culture',
  history: 'History',
  society: 'Society',
  science: 'Science',
  technology: 'Technology',
  education: 'Education',
  travel: 'Travel',
  literature: 'Literature',
  fiction: 'Fiction',
  poetry: 'Poetry',
  essays: 'Essays',
  drama: 'Drama',
  childrens: "Children's Stories",
  philosophy: 'Philosophy',
  religion: 'Religion and Myth',
  biography: 'Biography',
  arts: 'Arts',
  language: 'Language',
  work: 'Work and Business',
  family: 'Family',
  dialogue: 'Dialogues',
  'kana-practice': 'Kana Practice',
};

export type CategoryEvidence = 'source' | 'content';

export interface CategoryAssignment {
  category: string;
  evidence: CategoryEvidence;
}

/** Nippon Decimal Classification: the first digits AKARUI can name, most specific first. */
const NDC_CATEGORIES: [prefix: string, categories: string[]][] = [
  ['596', ['food', 'daily-life']],
  ['383', ['culture', 'food']],
  ['911', ['literature', 'poetry']],
  ['912', ['literature', 'drama']],
  ['913', ['literature', 'fiction']],
  ['914', ['literature', 'essays']],
  ['915', ['literature', 'essays', 'travel']],
  ['916', ['literature', 'society']],
  ['291', ['travel', 'culture']],
  ['29', ['travel']],
  ['28', ['history', 'biography']],
  ['2', ['history']],
  ['17', ['religion', 'culture']],
  ['18', ['religion', 'culture']],
  ['16', ['religion']],
  ['14', ['philosophy']],
  ['1', ['philosophy']],
  ['33', ['work', 'society']],
  ['36', ['society']],
  ['37', ['education']],
  ['38', ['culture']],
  ['3', ['society']],
  ['45', ['science', 'nature']],
  ['46', ['science', 'nature']],
  ['47', ['science', 'nature']],
  ['48', ['science', 'animals']],
  ['4', ['science']],
  ['59', ['daily-life']],
  ['5', ['technology']],
  ['61', ['work', 'nature']],
  ['62', ['nature']],
  ['64', ['animals', 'work']],
  ['6', ['work']],
  ['77', ['arts', 'drama']],
  ['79', ['culture']],
  ['7', ['arts']],
  ['8', ['language']],
  ['9', ['literature']],
];

export function categoriesFromNdc(classification: string): string[] {
  const found = new Set<string>();

  for (const [, isChildrens, code] of classification.matchAll(/(K)?(\d{1,3})/gu)) {
    if (isChildrens) {
      found.add('childrens');
    }

    const match = NDC_CATEGORIES.find(([prefix]) => code.startsWith(prefix));
    match?.[1].forEach(category => found.add(category));

    // Foreign literature (93x–99x) is still read by the form: 933 is a novel, 931 verse.
    if (code.length === 3 && code[0] === '9' && code[1] !== '1') {
      const form = { '1': 'poetry', '2': 'drama', '3': 'fiction', '4': 'essays' }[code[2]];

      if (form) {
        found.add(form);
      }
    }
  }

  return [...found];
}

/** Words that, used often, show what a text is about. Dictionary forms, as the analyzer gives them. */
const TOPIC_WORDS: Record<string, string[]> = {
  animals: ['犬', '猫', '鳥', '馬', '牛', '狐', '狸', '熊', '猿', '鼠', '兎', '蛙', '魚', '虫', '蜂', '蝶', '鶏', '鹿', '狼', '獣', '小鳥', '雀', '烏', '鴉', '亀', '蛇', '羊', '豚', '象', '虎', '獅子', '動物', 'ねずみ', 'からす', 'きつね', 'たぬき', 'うさぎ', 'かえる', 'ねこ', 'いぬ', 'とり'],
  food: ['食べる', '飯', 'ご飯', '御飯', '料理', '米', '茶', '酒', '菓子', 'パン', '肉', '野菜', '味', '食事', '弁当', '飲む', '台所', '餅', '豆', '芋', '果物', '林檎', '卵', '汁', '鍋', '箸', 'おいしい', '美味しい', '食物', '食う', '牛乳', 'コーヒー'],
  nature: ['山', '川', '海', '森', '林', '花', '木', '草', '空', '雲', '雪', '雨', '風', '月', '星', '野', '谷', '湖', '波', '岩', '石', '春', '夏', '秋', '冬', '植物', '自然', '樹', '桜', '葉', '枝', '田', '畑', '霧', '嵐', '太陽'],
  travel: ['旅', '旅行', '汽車', '電車', '駅', '宿', '港', '船', '乗る', '切符', '道中', '旅館', '温泉', '見物', '汽船', '列車', '旅人', '出発', '到着', '景色', '名所'],
  education: ['学校', '先生', '生徒', '教室', '勉強', '教育', '学生', '授業', '試験', '教師', '小学校', '中学', '大学', '学問', '教える', '習う', '本', '宿題'],
  work: ['仕事', '会社', '働く', '商売', '店', '金', '給料', '工場', '職業', '労働', '商人', '経済', '事業', '銀行', '社長', '職人', '稼ぐ', '買う', '売る'],
  family: ['母', '父', '母親', '父親', '兄', '姉', '弟', '妹', '家族', '子供', '息子', '娘', '祖母', '祖父', 'お母さん', 'お父さん', '夫', '妻', '親', '家庭'],
  science: ['科学', '実験', '研究', '物理', '化学', '原子', '電気', '理論', '観測', '学者', '現象', '測定', '法則', '数学', '分子', '光線', '地震', '気象', '結晶', '顕微鏡'],
  technology: ['機械', '電話', '電信', 'ラジオ', '写真', '発明', '技術', '自動車', '飛行機', '工業', '映画', '器械', '蓄音機', 'エンジン'],
  culture: ['祭', '祭り', '寺', '神社', '着物', '正月', '芝居', '歌舞伎', '茶の湯', '盆', '仏', '神', '和歌', '俳句', '能', '風俗', '習慣', '伝説', '昔話'],
  history: ['歴史', '時代', '戦争', '天皇', '将軍', '武士', '大名', '幕府', '城', '戦', '侍', '朝廷', '維新', '明治', '江戸', '古代', '王'],
};

/** A topic counts when its words make up this share of the content words, with enough different ones. */
const TOPIC_SHARE = 0.025;
const TOPIC_DISTINCT_WORDS = 4;
/** Texts shorter than this cannot show a topic by counting. */
const SMALLEST_SAMPLE = 30;

export function categoriesFromContent(text: AnalyzedText): string[] {
  const contentLemmas = text.tokens.filter(token => token.isContentWord).map(token => token.vocabulary!.lemma);

  if (contentLemmas.length < SMALLEST_SAMPLE) {
    return [];
  }

  const found: string[] = [];

  for (const [category, words] of Object.entries(TOPIC_WORDS)) {
    const wordSet = new Set(words);
    const hits = contentLemmas.filter(lemma => wordSet.has(lemma));
    const distinct = new Set(hits).size;

    if (hits.length / contentLemmas.length >= TOPIC_SHARE && distinct >= TOPIC_DISTINCT_WORDS) {
      found.push(category);
    }
  }

  return found;
}

export function assignCategories(stated: string[], sourceClassification: string | undefined, text: AnalyzedText): CategoryAssignment[] {
  const assignments = new Map<string, CategoryEvidence>();
  const fromSource = [...stated, ...(sourceClassification ? categoriesFromNdc(sourceClassification) : [])];

  for (const category of fromSource) {
    if (CATEGORIES[category]) {
      assignments.set(category, 'source');
    }
  }

  for (const category of categoriesFromContent(text)) {
    if (!assignments.has(category)) {
      assignments.set(category, 'content');
    }
  }

  return [...assignments].map(([category, evidence]) => ({ category, evidence }));
}
