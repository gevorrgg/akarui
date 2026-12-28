/** Curated frequency bonus for Smart sessions. Editing the optional topic library must not
 * silently change the order of the automatic course or admit new kana vocabulary.
 */
export const COURSE_VOCABULARY = [
  'こんにちは ようこそ ありがとう おはよう こんばんは おやすみ さようなら おめでとう',
  'いいえ これ ここ それ どこ とても もう まだ',
  '家族 父 母 兄 姉 弟 妹 子供 両親',
  'ご飯 水 魚 肉 野菜 牛乳 卵 パン 果物',
  '昨日 時間 朝 昼 夜 今 毎日',
  '学校 学生 先生 勉強 教室 大学',
  '電車 駅 車 自転車 バス 飛行機 タクシー',
  '店 お金 買う 値段 売る 高い 安い',
  '食べる 飲む 見る 行く 来る する 帰る 話す',
  '美しい 大きい 小さい 高い 新しい 古い 安い',
  '山 川 海 空 木 花 雨 雪',
  '家 部屋 机 椅子 台所 窓 庭',
  '一人 二人 一つ 二つ 三つ 四つ 五つ',
  'カメラ テレビ ラジオ ホテル タクシー コーヒー レストラン サラダ',
  '人 大人 日本 日本人 学生 大学',
].flatMap(group => group.split(' '));
