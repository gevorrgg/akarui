/**
 * The lessons of N5 to N2, put together by hand, in the order they are studied: easy shapes and everyday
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
  3: readLessons(`
    Head and Face: 耳首頭顔面歯
    From Head to Back: 髪身腹背指
    Stones and Plants: 石草原葉果種
    Weather: 晴雪寒冷熱
    Light and Shade: 光陽景暗煙
    Animals: 馬猫鳴飛
    People: 王民君客師
    Husband and Wife: 夫妻婦婚娘
    Young and Old: 若老育祖
    City: 市都局所園港
    Staying Somewhere: 宿宅居庭留
    Inside the House: 窓座席箱杯靴
    Paths: 路横途段
    Water and Boats: 船泳流深浮
    Getting On and Off: 乗登降渡越
    Numbers: 数両番号幾
    Then and Now: 昔昨期歳予
    Late and Early: 晩暮遅速刻
    First and Last: 初次最末未
    Shapes: 点形太平束回
    Where It Is: 表内側位置頂
    Which Way: 向直対遠反
    Balls and Games: 球投打勝負
    War and Peace: 戦争和守敗
    On Stage: 曲舞演遊絵
    Joy and Love: 幸好喜笑愛
    Fear and Sorrow: 悲苦怒恐怖
    Feelings: 感情念恥忙
    Hopes and Dreams: 望願夢欲求
    In the Mind: 想覚忘疑
    Understanding: 認識解論
    Telling: 談記調説議
    Giving Notice: 申告報伝示
    Calling and Visiting: 声呼招訪迎
    Science and Method: 科化法術機
    Rice and Sake: 米酒配精
    Medicine: 薬痛疲治
    Sleep and Breath: 寝眠息吸吹
    Money: 商費資財富
    Paying: 払値給収貧
    Growing and Gaining: 利得増加満
    Work: 労働職務任
    Duty: 役係責勤
    Government: 官政権制
    Rules and Limits: 規約限程
    Crime: 罪犯盗殺警
    Danger: 危険害破
    Breaking and Falling: 折倒断絶割
    What Is Lost, What Is Left: 失亡欠残落余
    Coming and Going: 進退返戻到
    Running Away: 逃追込抜
    Along the Way: 徒連達過寄
    Hands: 押引抱捕取
    More Hands: 掛探放突
    Giving and Receiving: 与受供付
    Help: 助支備頼
    Meeting: 交共互合参
    Groups and Wholes: 組部全皆列等
    Connections: 関続経緒
    Choosing: 選決定判相
    Beauty and Goodness: 良美優偉
    Life: 命活在存
    Faith: 神福礼信
    Quality: 性状能格才
    Alike: 似例様類式
    Different: 差違変更雑
    Certainty: 必確実現
    Yes and No: 許賛否非
    Simple and Usual: 常然当単易
    Difficulties: 難困努迷誤
    Reasons and Aims: 由因件際要的
    Clearing Away: 消除洗閉散
    Other People: 他彼御偶
    Watching Quietly: 観察候静
    Finishing: 完済処辞
    What Suits You: 便適容慣
    Making: 産成構積具
  `),
  2: readLessons(`
    Trees and Woods: 林森竹枝根咲
    Rocks and Water: 岩谷池島岸波
    Lakes and Rivers: 湖河湾泉砂
    Sky and Light: 星雲曇照灯
    Animals: 虫貝羽毛象畜
    House Parts: 門戸柱床畳
    Colors: 黄緑紅灰
    Shapes: 丸角線
    Farming: 畑農麦植耕豊
    Land: 坂陸境
    At the Table: 皿缶瓶机
    Food: 塩粉菜卵乳菓
    Taste and Smell: 甘辛香油脂
    Cooking: 焼蒸沸湯
    Head and Skin: 鼻額皮肌膚
    Bones and Blood: 骨血脳胃臓
    Arms and Waist: 肩腕胸腰
    Threads and Cloth: 糸綿布帯
    Clothes: 衣装帽袋
    Hot and Cold: 温涼凍氷燃
    Wet and Dry: 湿汗乾燥干
    Drops: 滴涙液零
    Bathing and Cleaning: 浴清濯掃汚
    Metals and Mines: 鉄銅鉱針炭
    Building Material: 材板棒管筒
    Building: 築設造型
    Tall Buildings: 塔城階層
    Homes and Halls: 殿軒宇庫蔵
    Temple and Prayer: 寺仏祭祈拝祝
    Children and Names: 児童幼孫姓仲
    Age and Time: 齢久永旧
    Seasons and Moments: 季秒翌
    Regions: 県府州区域欧
    Around the Village: 村郊辺周囲
    Offices: 省庁署委
    Groups: 団党群諸各
    Army: 軍兵武将
    Leaders: 臣領令勇
    Covering and Protecting: 防禁封被
    Violence: 乱暴爆震圧
    Harm: 損刺荒枯
    Illness and Healing: 毒患療
    Trade: 貿販貨輸
    Money: 税貯預券札
    Treasure and Honor: 宝玉賞栄績
    Workers: 雇募営
    Skills: 技芸練磨競
    Study: 課講訓導卒
    Finding Out: 査伺占
    Numbers Large and Small: 億兆倍匹
    Counting Things: 枚冊個粒片隻
    Measuring: 算量測均比
    Size: 巨幅厚薄
    Soft and Hard: 柔軟硬固
    Thin, Weak and Light: 細短鋭鈍弱軽
    High and Low: 低底極浅昇
    Middle and Corner: 央隅奥裏
    Writing: 筆印章詞
    Books: 巻編著誌
    Printing: 版刷刊録
    Records: 籍簡略符
    History: 史歴跡
    Theatre: 劇踊像
    Hearts: 恋希悩憎快
    By Mouth: 叫召述含喫
    Respect: 尊敬賢
    Rare and Special: 珍専純普
    Ships: 舟航漁般
    Mail: 郵届贈
    Moving Things: 移換替担荷
    Stopping: 泊停駐了
    In the Mud: 掘埋塗泥沈
    Taking: 採拾捜捨
    Touching and Packing: 接触挟包詰
    Wheels and Bridges: 輪橋械
    Rules: 則律準
    Order: 順逆並副再
    Increase and Decrease: 減補超総
    Repair and Reform: 改復革
    Stretching: 伸延傾
    Joining: 協絡紹介
    Mixing: 混溶濃複双
    Agreement: 承肯依
    Condition: 況勢効
  `),
};
