export type TopicLesson = [slug: string, title: string, spellings: string];

/** Stable topic and lesson keys. Entries reference dictionary spellings, never generated glosses or readings. */
export function topic(level: number, pathTopic: string, name: string, lessons: TopicLesson[]) {
  return {
    level, pathTopic, name,
    lessons: lessons.map(([slug, title, spellings]) => ({
      id: 'topic-words-' + slug, name: title, texts: spellings.split(' '),
    })),
  };
}

/** These lessons predate the generated catalogue; retain their IDs, order and exact membership. */
export const INTRODUCTORY_TOPICS = [
  topic(101, 'culture', 'Greetings', [
    ['greetings', 'Basic greetings', 'おはよう こんにちは こんばんは おやすみ さようなら'],
    ['polite', 'Polite expressions', 'ようこそ ありがとう おめでとう どうぞ ください'],
  ]),
  topic(102, 'culture', 'First conversations', [
    ['first', 'This, that and where', 'これ それ あれ ここ そこ どこ'],
    ['questions', 'Simple questions', '何 誰 いつ どう どうして'],
    ['replies', 'Short replies', 'はい いいえ もちろん まだ もう'],
  ]),
  topic(103, 'people', 'Family', [
    ['family', 'Family members', '家族 両親 父 母 子供'],
    ['siblings', 'Brothers and sisters', '兄 姉 弟 妹 赤ちゃん'],
    ['relatives', 'Across generations', '祖父 祖母 夫 妻 息子 娘'],
  ]),
  topic(104, 'people', 'People', [
    ['people', 'People and places', '人 大人 日本 日本人 外国人 友達'],
    ['introductions', 'Introductions', '名前 私 自分 彼 彼女'],
  ]),
  topic(105, 'food', 'Food & Drinks', [
    ['drinks', 'Drinks', '水 お茶 牛乳 ジュース コーヒー 紅茶'],
    ['food', 'At the table', 'ご飯 パン 魚 卵 野菜 果物'],
    ['meals', 'Eating and drinking', '食べる 飲む 料理 夕食 おいしい'],
  ]),
  topic(106, 'places', 'Home', [
    ['home', 'Around the house', '家 部屋 台所 玄関 庭 風呂'],
    ['indoors', 'In a room', '机 椅子 窓 ドア 時計 鍵'],
  ]),
  topic(107, 'education', 'School', [
    ['school', 'In the classroom', '学校 学生 先生 教室 大学'],
    ['study', 'Study and tests', '勉強 授業 宿題 試験 辞書 鉛筆'],
  ]),
  topic(108, 'work', 'Work', [
    ['work', 'At the office', '仕事 会社 社員 事務所 会議 働く'],
    ['messages', 'Keeping in touch', '電話 メール 手紙 話す 聞く'],
  ]),
  topic(109, 'time', 'Time', [
    ['time', 'Parts of the day', '朝 昼 夕方 夜 今 時間'],
    ['week', 'Days and weeks', '昨日 毎日 先週 今週 来週'],
    ['year', 'Through the year', '季節 春 夏 秋 冬'],
  ]),
  topic(110, 'numbers', 'Numbers & Counters', [
    ['counting', 'Counting things', '一つ 二つ 三つ 四つ 五つ'],
    ['quantity', 'People and quantities', '一人 二人 三人 多い 少ない'],
    ['prices', 'Prices in yen', '円 百 千 万 値段'],
  ]),
  topic(111, 'transportation', 'Transport', [
    ['transport', 'Getting around', '車 自転車 バス タクシー 地下鉄'],
    ['rail', 'At the station', '駅 電車 新幹線 切符 地図'],
  ]),
  topic(112, 'transportation', 'Travel', [
    ['travel', 'Going abroad', '旅行 外国 空港 飛行機 荷物'],
    ['town', 'Around town', 'ホテル 旅館 観光 道 銀行 公園'],
  ]),
  topic(113, 'business', 'Shopping', [
    ['shopping', 'At the shop', '買い物 店 買う 売る お金 財布 安い'],
  ]),
  topic(114, 'nature', 'Nature', [
    ['nature', 'Land and water', '山 川 海 島 湖'],
    ['plants', 'In the forest', '森 木 花 草 石'],
  ]),
  topic(115, 'weather', 'Weather', [
    ['weather', 'The forecast', '天気 晴れ 曇り 雨 雪 暑い 寒い'],
  ]),
  topic(116, 'animals', 'Animals', [
    ['animals', 'Familiar animals', '犬 猫 鳥 うさぎ 馬 動物'],
  ]),
  topic(117, 'colors', 'Colours', [
    ['colours', 'Everyday colours', '色 赤い 青い 白い 黒い 緑 黄色'],
  ]),
  topic(118, 'body', 'Body', [
    ['face', 'The face', '顔 目 耳 鼻 口'],
    ['body', 'Parts of the body', '体 手 足 指 首'],
  ]),
  topic(119, 'body', 'Health', [
    ['health', 'At the doctor', '病院 医者 病気 風邪 薬 痛い'],
  ]),
  topic(120, 'people', 'Clothing', [
    ['clothes', 'Getting dressed', '服 シャツ ズボン 靴下 靴 帽子 着る'],
  ]),
  topic(121, 'work', 'Everyday verbs', [
    ['verbs', 'Daily routines', '起きる 行く 来る 帰る 寝る'],
    ['movement', 'Moving around', '歩く 走る 座る 立つ 待つ'],
    ['activities', 'Things we do', 'する 見る 読む 書く 遊ぶ'],
  ]),
  topic(122, 'colors', 'Adjectives', [
    ['size', 'Size and shape', '大きい 小さい 長い 短い 高い'],
    ['adjectives', 'Descriptions', '美しい 新しい 古い 重い 軽い'],
    ['contrasts', 'Opposites', '近い 遠い 強い 弱い 早い 遅い'],
  ]),
  topic(123, 'emotions', 'Feelings', [
    ['feelings', 'How you feel', '嬉しい 楽しい 悲しい 怖い 心配 安心'],
  ]),
  topic(124, 'culture', 'Common expressions', [
    ['common', 'Everyday phrases', 'とても ちょっと もっと また すぐ'],
  ]),
  topic(125, 'culture', 'Everyday katakana', [
    ['katakana', 'Everyday objects', 'カメラ テレビ ラジオ テーブル ベッド'],
    ['out', 'Out for lunch', 'レストラン サラダ ケーキ スーパー トイレ'],
  ]),
];
