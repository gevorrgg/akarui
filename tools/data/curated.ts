/** Hand-checked additions to the open datasets. */

/** Kanji that learners classically confuse, on top of the computed similarity. */
export const CONFUSABLE_GROUPS = `人入八 大犬太天夫 日目白自百 土士工上 千干十午牛 未末木本 石右左 待持特時侍 己已巳 刀力九 口回国 田由甲申
貝見具 今令 会合 先洗 休体本 車東 問間聞開閉 読続 話語説 買員 教数 書昼 住往注主 作昨 料科 理埋 氷水永 万方 夕名多 小少
鳥島 王玉主 牛午 毎海 使便 考者老 週遅達 熱勢 暑者著署 若苦 冬終 夏複 知和 績積 険検験 議義儀 識織職 微徴 徹撤 輸輪 遺遣
設投役 幸辛 困因 比北 爪瓜 矢失夫 鳴鳥 雪雷電雲 兄元 顔頭額 弟第 菜採 堂党 緑縁録 線綿 官宮 族旅 陽場湯 防妨坊 池地他 結給 歴暦
逃桃挑 難離 観歓勧 適敵滴摘 幣弊 衝衡 殻穀 奮奪 専恵 剣険 哀衰衷 侯候 遂逐 概慨 殿段 晴清精請 福副幅 低底抵 径経軽 複復腹 側測則 講構購 導道 陸睦`.split(/\s+/);

/** Kana that look alike in handwriting or print. */
export const CONFUSABLE_KANA_GROUPS = `あおめぬ いりこ うらちろつ きさちま くへし けはほに しつも ねれわぬ はほまよ るろそ たなに てとそ のめぬあ ひしつ ふらい やかせ よまはほ
アマヤヌ イトノ ウワフク エユコニ カヌヤセ キモチ クケタワ コユヨロ サセナ シツミン スヌフ ソンリノ タクケヌ チテナ ツシソ テチラ トイ ナメチ ニミ ネホオ ノソメ ハルレ ヒセ フワウラ ヘ マアム ミシニ ムマ メナノ モキ ヤカ ユコヨ ヨユコ ラフテ リソル ルレハ レルノ ロコヨ ワウクフ ヲラヨ ンソシ`.split(/\s+/);

/** The reading to teach first, where frequency alone picks an awkward one. */
export const PRIMARY_KUN_READINGS = parsePairs(`食:た.べる 上:うえ 下:した 外:そと 来:く.る 十:とお 空:そら 新:あたら.しい 明:あか.るい 歩:ある.く 夜:よる
開:あ.ける 私:わたし 入:はい.る 四:よん 三:みっ.つ 六:むっ.つ 建:た.てる 試:ため.す 生:い.きる 行:い.く 後:あと 着:き.る 通:とお.る 分:わ.ける 止:と.まる
教:おし.える 悪:わる.い 重:おも.い 楽:たの.しい 代:か.わる 形:かたち 頭:あたま 支:ささ.える 登:のぼ.る 有:あ.る 次:つぎ 係:かかり 大:おお.きい
風:かぜ 覚:おぼ.える 冷:つめ.たい 背:せ 達:たち 煙:けむり 七:なな`);

/** Kanji that learners meet mostly through their on'yomi, so that is the sound to introduce them with. */
export const LEADING_ON_READINGS = parsePairs(`一:イチ 二:ニ 三:サン 五:ゴ 六:ロク 八:ハチ 九:キュウ 十:ジュウ 亡:ボウ 午:ゴ 語:ゴ 自:ジ 画:ガ 図:ズ 反:ハン 面:メン 徒:ト 辞:ジ 愛:アイ 説:セツ 由:ユウ 用:ヨウ 計:ケイ 公:コウ 注:チュウ
化:カ 要:ヨウ 報:ホウ 政:セイ 経:ケイ 供:キョウ 性:セイ 解:カイ 路:ロ 差:サ`);

/** Common kanji that the community level lists leave out. */
export const MISSING_JLPT_LEVELS = parsePairs('分:4 無:4 的:3 身:3 畑:2 里:1');

/** Clearer lead meanings for beginners' levels. */
export const CLEARER_MEANINGS = parsePairs(`中:middle/inside|行:go/carry out|話:talk/story|先:ahead/previous|高:tall/expensive|子:child|半:half|出:go out/exit
後:after/behind|何:what|川:river|木:tree/wood|外:outside|書:write|間:interval/between|気:spirit/mood|画:picture/brush stroke|計:measure/plan|歩:walk
会:meet/meeting|帰:return home|道:road/way|春:spring (season)|族:family/tribe|着:wear/arrive|漢:Han/China|院:institution|度:degree/occurrence|始:begin
起:wake up/get up|堂:hall|仕:serve/work|料:fee/materials|服:clothes|運:carry/luck|送:send|理:reason/logic|去:leave/past|勉:effort/exertion|験:test/verify
用:use/business|注:pour/pay attention|発:departure/emit|台:stand/platform|研:polish/research|質:quality/substance|写:copy/photograph|字:character/letter
通:pass through/commute|曜:day of the week|昼:noon/daytime|旅:trip/travel|品:goods/article|員:member/employee|者:person/someone|元:origin/beginning
自:oneself|場:place|地:ground/earth|明:bright/clear|言:say/word|作:make|公:public|家:house/family|多:many|重:heavy/pile up|集:gather|使:use
急:hurry/sudden|転:turn/roll over|究:research/investigate|待:wait|医:medicine/doctor|味:taste|屋:shop/roof|不:not/un-|特:special|借:borrow|貸:lend
私:I/private|映:reflect/project|安:cheap/peaceful|有:have/exist|業:business/work|問:question/ask|動:move|主:master/main|意:idea/intention|持:hold/have
世:world/generation|物:thing|死:death|住:live/reside|真:true|切:cut|親:parent/intimate|室:room|風:wind/style|教:teach|近:near|考:think/consider
立:stand|田:rice field|空:sky/empty|文:sentence/writing|京:capital|同:same|社:company/shrine|方:direction/way|体:body|強:strong|野:field/plain
思:think|心:heart/mind|知:know|店:shop|答:answer|図:diagram/map|飲:drink`);

/** Names for components that are not standalone kanji, or whose dictionary gloss is unhelpful. */
export const COMPONENT_NAMES = parsePairs(`亻:person|氵:water|扌:hand|忄:heart|艹:grass|⺾:grass|辶:road|⻌:road|宀:roof|冖:cover|广:building|厂:cliff|疒:sickness
阝:hill / village|犭:animal|礻:altar|衤:clothes|訁:speech|糹:thread|飠:food|钅:metal|刂:sword|灬:fire|囗:enclosure|攵:strike|夂:winter|彳:step|冫:ice
勹:wrap|匚:box|冂:frame|几:table|卩:seal|厶:private|又:again|尸:corpse|巛:river|彡:hair strokes|彑:pig snout|戈:spear|斤:axe|殳:weapon|欠:lack
歹:death|爫:claw|罒:net|耂:old|覀:west|隹:small bird|頁:page / head|豕:pig|虍:tiger|癶:footsteps|禾:grain|穴:hole|立:stand|竹:bamboo|米:rice|缶:can
羊:sheep|羽:feather|聿:brush|舛:opposed feet|艮:stopping|虫:insect|衣:clothes|酉:sake jar|釆:separate|里:village|門:gate|阜:mound|雨:rain|馬:horse
魚:fish|鳥:bird|鹿:deer|麻:hemp|凵:open box|卜:divination|丶:dot|丿:slash|亅:hook|丨:line|乙:second|儿:legs|亠:lid|弋:ceremony stake|廾:two hands
幺:tiny|廴:stretch|弓:bow|彐:snout|屮:sprout|巾:cloth|寸:inch|士:samurai|夕:evening|尢:lame|爿:split wood|片:slice|疋:bolt of cloth|皿:dish|矛:halberd
矢:arrow|示:show|禸:track|糸:thread|豸:badger|貝:shell|走:run|足:foot|辰:dragon sign|邑:town|韋:tanned leather|髟:long hair|鬯:herbs|鬲:tripod|鬼:demon
月:moon / flesh|止:stop|比:compare|毋:do not|攴:hit|支:branch|斗:dipper|无:without|曰:say|尺:measure|龶:grown grass|龷:grass pair|⺌:small`);

function parsePairs(source: string): Map<string, string> {
  const separator = source.includes('|') ? /[|\n]/ : /\s+/;
  const entries = source.split(separator).map(entry => {
    const [key, value] = entry.split(':');
    return [key.trim(), value.trim()] as const;
  });

  return new Map(entries);
}

/** Which sense of the dictionary entry an everyday word is mostly used in, counted from 0, where it is not the first. */
export const EVERYDAY_WORD_SENSES: Record<string, number> = { すごい: 1, あまり: 1, ただ: 3, どんどん: 1, ため: 1 };

/** Common in the sentences, but only as part of other forms, too formal, or misleading as a word of its own. */
export const UNSUITABLE_EVERYDAY_WORDS = new Set(['される', 'したい', 'ごらん', 'ギザギザ', 'おる', 'いたす', 'まあ', 'なんて', 'そうだ', 'がん', 'せい', 'とる']);
