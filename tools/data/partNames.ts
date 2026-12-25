/** What the parts of kanji are called in a breakdown. Clearer there than the first gloss of the dictionary. */

/** Radical shapes that few fonts have, and the common character for the same shape. */
export const COMMON_SHAPES: Record<string, string> = {
  '⺨': '犭', '⻌': '辶', '⺕': '彐', '⺤': '爫', '⻞': '飠', '⺌': '小', '⺗': '心', '⺷': '羊', '⺶': '羊', '⺦': '丬', '㓁': '罒', '氺': '水', '⺾': '艹', '⻖': '阝', '⻏': '阝',
};

/** The two radicals that share the shape 阝: on the left it is a mound, on the right a town. */
export const NAMES_BY_RADICAL_SHAPE: Record<string, string> = { '⻖': 'mound', '⻏': 'town' };

export const PART_NAMES: Record<string, string> = Object.fromEntries(`
亻:person|氵:water|扌:hand|忄:heart|辶:road|冖:cover|广:building|厂:cliff|疒:sickness|犭:animal|礻:altar|示:altar|衤:clothes|刂:blade|灬:fire|囗:walls|攵:hand with a stick
攴:hand with a stick|夂:slow feet|彳:step|冫:ice|勹:wrapping|匚:box|匸:hiding place|几:table|卩:kneeling person|㔾:crouching person|厶:private|又:hand|尸:bent body|彡:hair strokes
戈:spear|斤:axe|殳:hand with a weapon|欠:open mouth|歹:bones|爫:hand from above|罒:net|耂:old person|覀:lid|隹:bird|頁:head|豕:pig|癶:two feet|禾:grain|穴:hole|聿:brush|艮:stopping
酉:sake jar|儿:legs|亠:lid|弋:stake|廾:two hands|幺:small thread|廴:long stride|彐:hand|巾:cloth|寸:hand, inch|士:samurai|里:village|門:gate|止:foot, stop|龶:sprouting plant|匕:spoon
丬:bed board|爿:bed board|髟:long hair|虍:tiger|飠:food|凵:open box|卜:fortune-telling|占:fortune-telling|日:sun|月:moon, flesh|田:rice field|木:tree|土:earth|口:mouth|目:eye|言:words
糸:thread|金:metal|石:stone|山:mountain|火:fire|水:water|手:hand|足:foot|大:big|小:small|少:few|白:white|王:king|玉:jewel|子:child|女:woman|力:power|刀:sword|車:cart|矢:arrow|羊:sheep|牛:cow
馬:horse|鳥:bird|魚:fish|虫:insect|犬:dog|雨:rain|竹:bamboo|米:rice|豆:bean, footstool|羽:wings|耳:ear|舌:tongue|自:nose, oneself|心:heart|工:craftsman|云:cloud|舟:boat|皿:dish|瓦:tile
革:leather|韋:walking around|音:sound|立:stand|五:five|七:seven|九:nine|八:eight, divide|十:ten|廿:twenty|千:thousand|百:hundred|万:ten thousand|人:person|入:enter|一:one|二:two|三:three
寺:temple|吾:I|干:dry|旦:daybreak|昜:sunshine|由:reason|反:against|者:someone|各:each|圭:jewel tablet|肖:likeness|其:that|尚:high, still|夫:man|令:order|乍:suddenly|至:arrive|台:platform
生:life|辛:spicy|軍:army|免:escape|未:not yet|非:not|区:ward|區:ward|也:to be|巳:snake|巴:snake|戸:door|戶:door|予:in advance|申:speak humbly|才:talent|旬:ten days|冊:volume|青:blue|交:mix
古:old|可:can|丁:street, nail|合:fit|己:oneself|奇:strange|毛:fur|鬼:demon|僉:everyone|㑒:everyone|林:grove|正:correct|束:bundle|莫:do not|毎:every|臣:retainer|加:add|曷:why|此:this|甘:sweet
卒:soldier|堯:high|尺:measure|句:phrase|直:straight|今:now|京:capital|亡:gone|曽:formerly|共:together|兆:omen|良:good|吉:good luck|兄:big brother|攸:relaxed|番:turn|皮:skin|且:stacked up
文:text|方:direction|首:head, neck|動:move|責:blame|甲:armour|谷:valley|侖:good order|余:too much|亥:hog|川:river|巛:river|付:attach|从:two people|支:branch|麻:hemp|玄:dark|公:public|我:self
倉:storehouse|龍:dragon|竜:dragon|瓜:melon|有:have|高:tall|甚:extremely|享:enjoy|童:child|秋:autumn|兪:agreement|夾:squeezed between|襄:help|壽:long life|寿:long life|單:single|単:simple
專:only|専:only|重:heavy|勿:not|斗:dipper|疋:foot|永:eternity|奴:servant|夭:bent person|次:next|弗:dollar|召:summon|禺:monkey|東:east|果:fruit|告:announce|司:director|行:go|朋:companion
旡:choking|斬:behead|夸:boast|它:other|差:difference|西:west|弟:little brother|戔:small|戋:small|眞:true|真:true|甬:pipe, passage|周:around|主:master|央:centre|夬:break through
義:what is right|取:take|去:leave|亦:also|兌:exchange|元:origin|更:change|半:half|咼:crooked|冓:crossed beams|卯:rabbit|不:not|及:reach|孚:hatching|凡:ordinary|民:people|中:middle|男:man
固:hard|亢:high|同:same|叟:old man|朿:thorn|并:side by side|票:slip of paper|昌:prosperous|利:profit|牙:tusk|爰:lead|平:flat|章:chapter|帝:emperor|巨:gigantic|卆:soldier|尓:you
兼:at the same time|骨:bone|光:light|彖:divination|監:oversee|出:go out|缶:can|登:climb|敝:worn out|下:below|久:long time|气:steam|介:between|官:officials|昔:long ago|旨:delicious
了:finish|炎:flames|則:rule|列:row|矛:spear|幸:luck|角:horn|壬:load|皆:all|喬:tall|失:lose|胡:barbarian|意:idea|呂:spine|扁:flat|片:slice|員:member|于:going|垂:hang down|間:interval|屯:camp
酋:chief|屈:bend|長:long|朱:vermilion|尤:excellent|任:duty|岡:hill|因:cause|叔:uncle|般:carry|空:sky|折:fold|頼:trust|曼:wide|卓:table, excellent|旁:side|疑:doubt|定:decide|宗:religion
需:demand|尊:respected|朔:new moon|委:entrust|鹿:deer|弱:weak|無:nothing|皇:emperor|將:commander|将:commander|亞:next in rank|亜:next in rank|爭:fight|争:fight|樂:music|楽:music|冥:dark
刄:blade|刃:blade|齊:even|斉:even|奧:inside|賓:guest|蒙:ignorance|化:change|市:market|完:complete|具:tool|父:father|釆:separate|兀:high|咸:all|午:noon|右:right|先:ahead|戍:guard|戌:dog sign
泉:spring|成:become|井:well|昆:many|広:wide|或:some|凶:bad luck|奐:clear|頃:time|宛:address|容:contain|戻:return|尼:nun|胃:stomach|安:peaceful|食:food|敢:daring|貴:precious|亘:span|必:surely
天:heaven|斥:reject|歩:walk|郷:home village|乃:from|豸:badger|戊:halberd|戉:battle axe|既:already|某:certain|居:reside|亶:truly|曹:office|知:know|卑:lowly|虚:empty|奚:servant|風:wind|焦:char
末:end|爻:crossing lines|留:stay|念:thought|希:hope|奄:cover|矣:final word|妻:wife|前:before|咢:outspoken|敖:play|臼:mortar|丑:ox sign|爾:you|夏:summer|宣:proclaim|卷:roll|母:mother
壯:robust|壮:robust|皀:fragrant|柬:select|夷:barbarian|嗇:stingy|盧:hut|婁:frequent|克:overcome|斯:this|寧:rather|廣:wide|與:give|与:give|早:early|艹:grass|帚:broom|哥:big brother|売:sell
貫:pierce|呉:lose the way|昏:dusk|卬:look up|菫:violet|祭:festival|喜:joy|憂:sorrow|代:in place of|屰:upside down|会:meet|弔:mourn|是:just so|相:each other|吏:officer|丙:third|系:lineage
求:seek|黄:yellow|巷:lane|廷:court|到:arrive|貝:shell, money|害:harm|北:north|卸:take down|寅:tiger sign|卦:fortune sign|原:meadow|氏:clan|身:body|弓:bow|竟:in the end|袁:long robe
彦:handsome|式:ceremony|巽:offering|世:generation|苗:young plant|敬:respect|坐:sit|乎:question|甫:just begun|包:wrap|畐:full jar|罙:deep|复:again|隺:crane|㕣:marsh|尹:governor|呈:present
冂:frame|龰:foot|乂:crossed strokes|羔:lamb|亩:field|宀:roof|囟:skull|壴:drum|聶:whisper|豈:how|尞:bonfire|蜀:caterpillar|韭:leek|舀:scoop|睪:spy on|粦:will-o'-the-wisp|隶:catch|彔:carve
芻:hay|巠:warp threads|圣:warp threads|堇:clay|夆:peak|闌:railing|辟:law|翏:flying high|翟:pheasant|喿:chirping|冘:hesitate|叚:borrow|匊:handful|咠:whisper|畺:border|夗:curl up|枼:leaf
离:part|朮:millet|曲:bend|本:origin|全:whole|来:come|來:come|見:see|兒:child|児:child|开:frame|咅:splitting|关:bar|啇:stem|乇:leaning
`.trim().split(/[|\n]/).map(entry => entry.split(':')));

/** Bare strokes. A division that needs one is an accident of the drawing and explains nothing. */
export const BARE_STROKES = [...'丿丨亅丶乙丆コマ㇆㇒㇁'];
