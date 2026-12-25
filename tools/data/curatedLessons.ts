/**
 * The lessons of N5 and N4, put together by hand, in the order they are studied: easy shapes and everyday
 * meanings first. Every kanji of the level is in exactly one of them, which tools/buildDecks.ts checks.
 */
import type { KanjiLevel } from '../../engine/content/types.ts';

export interface CuratedLesson {
  name: string;
  symbols: string;
}

function readLessons(text: string): CuratedLesson[] {
  return text.trim().split('\n').map(line => {
    const [name, symbols] = line.split(':').map(part => part.trim());

    return { name, symbols };
  });
}

export const CURATED_LESSONS: Partial<Record<KanjiLevel, CuratedLesson[]>> = {
  5: readLessons(`
    Count 1 to 5: 一二三四五
    Count 6 to 10: 六七八九十
    Sun, Moon and Land: 日月山川
    The Elements: 火水木金土
    People: 人子女男
    Size: 大小中高長
    Directions: 上下左右
    In and Out: 出入外前後
    School: 学校先生本
    Family and Friends: 父母友名
    Big Numbers: 百千万円
    Time: 年時間今毎
    What Time Is It: 午半何
    Sky and Weather: 天気雨白
    Getting Around: 行来車電
    Every Day: 食休見
    Language: 話語聞読書
    Compass and Country: 東西南北国
  `),
  4: readLessons(`
    The Body: 口目手足体力
    Brothers and Sisters: 兄弟姉妹親
    Family and Home: 私家族主者
    Nature: 空海地野花田
    Seasons: 春夏秋冬風
    Animals: 犬鳥牛魚
    Colors: 赤青黒色明
    Times of Day: 朝昼夕夜早
    Days and Dates: 週曜去代度
    Food and Drink: 肉茶味飯飲料
    Around Town: 町京場公
    Buildings: 店屋館院堂室
    On Foot: 歩走道通止動
    Travel: 駅旅運転着
    Shopping: 売買品安銀
    Lending and Using: 借貸持使用
    Study: 勉習研究教
    Exams: 試験問題答
    Ideas: 思考知意注心
    Letters and Paper: 文字言紙写図
    Work: 仕事会社員業
    Making Things: 作工建計
    Art and Music: 音楽歌画映
    Health: 病医死急悪
    Beginnings and Ends: 始終開起発
    Coming Together: 立待帰送切集
    Things at Home: 住服物台
    The World: 世界洋英漢
    New, Old and Many: 新古多少広
    Strong and True: 強重近正真
    Same and Different: 同別方以
    To Have or Not: 有無不特
    Self and Nature: 自分元理質
  `),
};
