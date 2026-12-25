/**
 * How the kanji of N5, N4 and N3 are put together, written by hand for Akarui: "symbol: parts | why they make this meaning".
 * They are memory aids, not a history of the characters. A part is named by partNames.ts, or here after "=", where another
 * name helps more. A kanji with a picture has no sentence, because the hint of the picture is its sentence.
 * `npm run breakdowns` writes public/content/breakdowns.json.
 */
const STORIES_N5 = `
見: 目 儿 |
休: 亻 木 |
明: 日 月=moon |
林: 木 木 |
森: 木 木 木 |
三: 一 一 一 | Three lines: three.
四: 囗 儿 | Four walls with a pair of legs inside: a room for four.
学: 冖 子 | A child under a roof, with ideas sparking above it: learning.
気: 气=steam 乂=crossed strokes | Steam rises and swirls around: the air, and the mood in it.
百: 一 白 | One more than white hair can count: a hundred.
名: 夕 口 | In the dark evening nobody sees you, so your mouth calls out your name.
千: 丿=a stroke 十 | Ten with an extra stroke on top grows into a thousand.
男: 田 力 | The one who gives his power to the rice field: a man.
校: 木 交 | Children mix together in a wooden building: a school.
天: 一 大 | Above even the biggest person there is one more line: heaven.
右: 口 | The hand that brings food to the mouth: the right one.
左: 工 | The hand that holds the tool while the other one works: the left.
国: 囗 玉 | A treasure kept inside its borders: a country.
時: 日 寺 | The temple bell tells where the sun is: time.
後: 彳 幺 夂 | Small steps with slow feet: you end up behind.
間: 門 日 | Sunlight shines through the space between the doors of a gate.
東: 木 日 | The sun rises behind a tree: the east.
高: 亠 口 冂 | A tower with a roof on top and a gate below: tall.
外: 夕 卜 | A fortune-teller who works in the evening has to stand outside.
話: 言 舌 | Words on the tongue: to talk.
書: 聿 日 | A brush writes down what happened today: to write.
語: 言 五 口 | Words from five mouths: every people has its language.
聞: 門 耳 | An ear at the gate: to listen and hear.
何: 亻 可 | A person asks if it can be: what?
読: 言 売 | Words that are sold, as in a book: to read.
友: 又 | One hand reaches out to another hand: friends.
半: 八 牛=cow | Eight splits things apart. Cut a cow down the middle and you have half.
電: 雨 申=lightning | Rain and lightning: electricity. The part below is 申 with a tail, the old picture of a lightning bolt.
今: 人 | People gathered under one roof at this very moment: now.
父: 八 乂 | Two crossed axes: father chops the wood.
毎: 人 母 | A person thinks of mother every day.
先: 土 儿 | Legs already up on the hill: that one is ahead.
前: 月 刂 | The knife cuts the meat before it is cooked: before.
六: 亠 八 | Put a lid on eight and fewer fit inside: six.
金: 人 王 | Under the cover of a roof the king keeps his nuggets: gold.
食: 人 良 | Something good for a person: food, to eat.
`;

const STORIES_N4 = `
正: 一 止 | Stop exactly at the line: correct.
町: 田 丁 | Streets run between the rice fields: a town.
空: 穴 工 | A hole that a craftsman opened in the roof: you see the empty sky.
早: 日 十 | The sun is only just above the grass: it is early.
字: 宀 子 | A child sits at home under the roof and practises characters.
音: 立 日 | The sun stands up and everything wakes: the first sounds of the day.
花: 艹 化 | A plant that changes its looks: it turns into a flower.
赤: 土 火 | The top was once 大, big: a big fire glows red.
青: 龶 月=moon | Fresh plants in the moonlight look blue.
会: 人 云 | People gather like clouds: to meet.
同: 冂 一 口 | Everyone inside the frame speaks with one mouth: the same.
社: 礻 土 | An altar on a piece of land: a shrine, and the company that gathers there.
分: 八 刀 | A sword cuts something apart: to divide, a part.
地: 土 也 | Earth that winds along like a snake: the ground.
新: 立 木 斤 | An axe cuts a standing tree, and the wood inside is new.
場: 土 昜 | Ground with the sun shining on it: an open place.
京: 亠 口 小 | A tall gate over many small people: the capital.
通: 甬 辶 | A road that runs through like a pipe: to pass through.
理: 王=jewel 里 | A jeweller follows the lines in the stone, as a village follows its paths: reason.
体: 亻 本 | What a person is at the root: the body.
作: 亻 乍 | A person suddenly gets to work: to make.
強: 弓 厶 虫 | An insect with a shell as tough as a bow: strong.
公: 八 厶 | Divide up what is private and it belongs to all: public.
野: 里 予 | Past the last village: the open field.
思: 田=head 心 | The head and the heart work together: to think.
家: 宀 豕 | A pig under the roof: a farmer's house and family.
多: 夕 夕 | Evening after evening after evening: many.
教: 耂 子 攵 | An old person with a stick and a child: to teach.
元: 二 儿 | Legs with a big head on top: the head, the beginning, as in 元旦, the first day of the year.
近: 斤 辶 | The road is as short as an axe: near.
考: 耂 | An old person bends over a problem: to think it through.
画: 一 田 凵 | A field inside a frame: a picture.
海: 氵 毎 | Water that is there every day: the sea.
売: 士=出, take out 冖 儿 | Once 賣: 出, take out, over 買, buy. Put out what you bought: to sell, as in 売買, trade.
知: 矢 口 | The answer flies from the mouth like an arrow: you know it.
道: 首 辶 | Your head leads you along the road: the way.
計: 言 十 | Say the numbers up to ten: to count and measure.
朝: 十 日 月=moon | The sun comes up in the grass while the moon is still there: morning.
台: 厶 口 | A private spot for one mouth to speak from: a stand.
広: 广 厶 | A building all to myself: so wide!
少: 小 丿=a cut | Something small, and a piece of it is cut off too: few.
切: 七 刀 | A sword makes seven pieces: to cut.
楽: 白 木 | A drum on a wooden stand makes everybody happy: music and fun.
店: 广 占 | A building where a fortune-teller has a stall: a shop.
親: 立 木 見 | They stand on a tree and watch over you from afar: parents.
答: 竹 合 | Two halves of a bamboo stick that fit each other: question and answer.
夜: 亠 亻 夕 | A person under the cover of the late evening: night.
帰: 帚 | Someone with a broom comes back home: to return. The strokes on the left are what is left of an old part, not a blade.
古: 十 口 | Told by ten mouths, one after another: an old story.
歌: 哥=two voices 欠 | Two voices and a wide open mouth: to sing a song.
買: 罒 貝 | A net full of shells, the old money: to buy.
図: 囗 | Marks inside a frame: a map or a diagram.
週: 周 辶 | The road goes once around: a week.
室: 宀 至 | Under the roof, where you arrive: a room.
歩: 止=foot | 止 on top is one foot. Below is the other foot, drawn the other way round, so it has no dot and is not 少. One foot, then the other: to walk.
紙: 糸 氏 | Threads pressed flat: paper.
黒: 里 灬 | After the fire the village is black.
春: 三 人 日 | Three people enjoy the sun: spring.
走: 土 龰=foot | Feet push off from the earth: to run.
秋: 禾 火 | The grain turns the colour of fire: autumn.
夏: 自 夂 | You drag yourself along with slow feet: the heat of summer.
曜: 日 羽 隹 | The sun flies by like a bird on its wings: another day of the week.
冬: 夂 冫 | Slow feet on the ice: winter.
昼: 尺 旦 | Measure how high the sun has climbed: noon.
茶: 艹 人 木 | A person between the leaves and the wood of a bush: tea.
兄: 口 儿 | A mouth on legs that always tells you what to do: a big brother.
妹: 女 未 | A girl who is not yet grown: a little sister.
姉: 女 | The right side looks like 市, market, but its long stroke runs straight down from the top. The older girl who goes to the market alone: a big sister.
発: 癶 二 儿 | Two feet and two legs: off they go, departure.
者: 耂 日 | An old person in the sun: that is someone.
業: 羊 木 | A heavy frame of wood carried like a sheep on the shoulders: work.
員: 口 貝 | A mouth to feed and money to pay: a member.
開: 門 廾=two hands | Two hands lift the bar of the gate: to open.
問: 門 口 | A mouth at the gate: to ask.
代: 亻 弋 | A person puts a stake in the ground for someone else: to take the place of.
動: 重 力 | Something heavy needs power: to move it.
主: 丶=flame 王 | The flame above the king: the master.
題: 是 頁 | Just what stands at the head of the page: the title.
意: 音 心 | The sound of your heart: what you mean, an idea.
度: 广 廿 又 | A hand measures the building twenty times: a degree.
持: 扌 寺 | A hand holds the beads in the temple: to hold.
世: 十 十 十 | Three tens joined together: thirty years, a generation.
安: 宀 女 | A woman is at home under the roof: all is peaceful.
院: 阝=mound 完 | A perfect building on a mound: an institution.
界: 田 介 | What lies between the fields: the border of a world.
重: 千 里 | A thousand villages on one load: heavy.
集: 隹 木 | Birds gather in a tree.
物: 牛 勿 | A cow was the most valuable of all things.
使: 亻 吏 | A person sends an officer: to use someone.
品: 口 口 口 | Three boxes piled up: goods.
死: 歹 匕 | Bones, and a person fallen beside them: death.
始: 女 台 | A woman steps on the platform: now it begins.
運: 軍 辶 | An army on the road has a lot to carry: to transport.
終: 糸 冬 | The thread of the year runs out in winter: the end.
住: 亻 主 | The person who is master here: this is where they live.
有: 月=meat | A hand holds a piece of meat: to have.
送: 关=hands with torch 辶 | Hands hold up a torch and walk the road with a guest: to see off, to send.
転: 車 云 | A cart rolls along like a cloud: to turn over.
研: 石 廾=two hands | Two hands rub it on a stone: to polish.
究: 穴 九 | Crawl nine times into the hole to look: to investigate.
起: 走 己 | You make yourself run: to get up.
着: 羊 目 | Wool from the sheep, right up to the eyes: to wear.
病: 疒 丙 | Sickness that keeps you in bed: ill.
待: 彳 寺 | Take a few steps in front of the temple: to wait.
族: 方 矢 | Under one flag, with arrows in hand: a tribe, a family.
銀: 金 艮 | The metal that stops just short of gold: silver.
医: 匚 矢 | A box for the arrow that was pulled out: the work of a doctor.
仕: 亻 士 | A person behaves like a samurai: to serve.
去: 土 厶 | Take what is yours and leave this land behind: to go away.
味: 口 未 | The mouth is not yet sure: it has to taste.
写: 冖 与 | A cover is given to a sheet and the shape comes through: to copy.
注: 氵 主 | The master pours the water: to pour with attention.
悪: 亜 心 | A heart that is twisted: bad.
館: 飠 官 | A large building where officials get to eat: a hall.
屋: 尸=hanging roof 至 | Under this roof you arrive: a shop or a house.
習: 羽 白 | A white bird tries its wings again and again: to learn.
駅: 馬 尺 | Where the length of a ride on horseback was measured: a station.
洋: 氵 羊 | Waves like the woolly backs of a flock of sheep: the ocean.
旅: 方 人 | People follow a flag in one direction: a journey.
服: 月=body 卩 又 | A hand helps a kneeling person cover the body: clothes.
飲: 飠 欠 | Food that only needs an open mouth: a drink.
勉: 免 力 | No escape: use all your power to study.
漢: 氵 艹 口 夫 | The grass, the mouth and the man on the right were once one part, the name of a river. With water: the Han river, which gave its name to the Han dynasty, and so to China. 漢字 are the characters of Han.
別: 口 力 刂 | A blade parts what the mouth cannot: separate.
特: 牛 寺 | A cow in a temple: now that is special.
料: 米 斗 | Rice measured with a dipper: ingredients, and what they cost.
建: 聿 廴 | Draw the plan with a brush, then stretch it up high: to build.
試: 言 式 | Say it in the proper form: a test.
験: 馬 㑒 | Everyone examines the horse before buying it: to test.
英: 艹 央 | The flower at the centre of the meadow: brilliant.
借: 亻 昔 | A person remembers what was given long ago: borrowed.
飯: 飠 反 | Food you turn over again and again in the pot: cooked rice.
質: 斤 斤 貝 | Two axes weigh as much as the money: their quality is right.
貸: 代 貝 | Money goes to someone in my place for a while: to lend.
堂: 尚 土 | A building that stands high above the earth: a hall.
私: 禾 厶 | My own private grain: I, me.
映: 日 央 | The sun falls on the centre of the screen: to project.
不: 一 | Something grows, but the line above says no: not.
急: 彐=hand 心 | A hand grabs at your heart: hurry!
色: 勹 巴 | Something wrapped and bent, painted all over: colour.
真: 十 具 | Check the tool ten times over: it is the real thing.
風: 几=sail 虫 | The wind blows an insect into the sail.
弟: 弓 | A boy with braids plays with his bow: a little brother.
事: 口 彐=hand | A hand holds up the sign with orders from the mouth: a matter to deal with.
肉: 冂 人 | Ribs seen inside the frame of the body: meat.
無: 灬 | Everything stacked on the fire burns away: nothing is left.
以: 人 | A person points at the mark: from here on, by means of this.
`;

const STORIES_N3 = `
草: 艹 早 | What comes up early in the year: grass.
合: 人 一 口 | One lid for one mouth: it fits.
市: 亠 巾 | Cloth hung up under a roof: a market.
内: 冂 人 | A person inside the frame: inside.
回: 囗 口 | A ring within a ring: it turns round and round.
当: 小 彐=hand | A hand hits something small: right on target.
数: 米 女 攵 | A woman counts the grains of rice with a stick: number.
記: 言 己 | Words you keep for yourself: to write down.
点: 占 灬 | Sparks from the fire mark the spot: a point.
活: 氵 舌 | Water on the tongue brings you back to life: lively.
原: 厂 白 小 | Under the cliff a small white spring rises: the meadow where it all began.
交: 亠 父 | Father crosses his legs under his hat: to cross and mix.
組: 糸 且 | Threads laid one on top of another: to put together.
引: 弓 丨=string | Take the string of the bow: to pull.
直: 十 目 | Ten eyes check that the line is straight.
番: 釆 田 | Each plot of the field gets its rice in order: whose turn is it?
声: 士=stone chime 尸=door | A stone chime hangs behind a door: you hear its voice before you see it.
形: 开 彡 | Hair strokes follow the outline of the frame: a shape.
頭: 豆 頁 | A head as round as a bean: the head.
光: 小 儿 | Rays shoot up above two legs: a torchbearer brings light.
科: 禾 斗 | Grain is sorted with a dipper: a department for every kind.
太: 大 丶=a drop | Big, and still a drop more: fat.
園: 囗 袁 | People in long robes stroll inside a fence: a garden.
顔: 彦 頁 | The handsome side of the head: the face.
船: 舟 㕣 | A boat that goes out over the marshes and beyond: a ship.
遠: 袁 辶 | Put on your long robe for this road: it is far.
絵: 糸 会 | Threads of all colours meet: a picture.
晴: 日 青 | The sun in a blue sky: it clears up.
雪: 雨 彐=broom | Rain you can sweep up with a broom: snow.
鳴: 口 鳥 | The mouth of a bird: to chirp.
対: 文 寸 | A text against a ruler: to compare two sides.
部: 咅 阝=town | One piece of the town: a section.
相: 木 目 | A tree and an eye face each other: each other.
定: 宀 疋=foot | Put your foot down under your own roof: it is decided.
実: 宀 三 人 | Three people at home around the table: a real meal, the fruit of work.
決: 氵 夬 | The water breaks through on one side: decided.
全: 人 王 | Everything under the roof belongs to the king: the whole.
調: 言 周 | Go around with your questions: to investigate.
化: 亻 匕=fallen person | A person stands, then sits bent over: a change.
期: 其 月=moon | From that moon to the next: a period.
取: 耳 又 | A hand takes an ear: warriors cut off an ear of each defeated enemy to count them. To take.
都: 者 阝=town | The town where everyone lives: a metropolis.
和: 禾 口 | Grain for every mouth: peace.
受: 爫 冖 又 | One hand gives, the other takes what is under the cover: to receive.
進: 隹 辶 | A bird on the road never walks backwards: to advance.
指: 扌 旨 | The part of the hand that tastes the delicious sauce: a finger.
向: 冂 口 | A window in the wall of a house: it faces that way.
勝: 月=body 力 | A body with power in it: victory.
反: 厂 又 | A hand pushes against the cliff: against.
所: 戸 斤 | The axe always hangs by the door: that is its place.
次: 冫 欠 | One cold sneeze and then the next.
係: 亻 系 | A person tied to the job with a thread: the one in charge.
感: 咸 心 | All of the heart: a feeling.
投: 扌 殳 | A hand lets the weapon fly: to throw.
打: 扌 丁=nail | A hand hits the nail: to strike.
両: 一 冂 山 | One beam with the same load on each side: both.
式: 弋 工 | The craftsman marks it with a stake, always the same way: a style, a ceremony.
談: 言 炎 | Words around the fire: to discuss.
流: 氵 川 | Water that goes the way of the river: to flow.
局: 尸 句 | A bent body over endless phrases: an office.
放: 方 攵 | With a stick, off in any direction: to set free.
球: 王=jewel 求 | A round jewel that everybody runs after: a ball.
役: 彳 殳 | Pace up and down with a weapon: duty.
由: 田 | Something sprouts from the field, and there is a reason for it.
消: 氵 肖 | Water on the fire: it is put out and disappears.
神: 礻 申=lightning | Lightning seen from the altar: the power of a god.
配: 酉 己 | Everyone gets a sake jar for themselves: to hand out.
育: 亠 厶 月=flesh | A small one puts on flesh: to bring up.
想: 相 心 | Hearts that see each other: to imagine what the other thinks.
助: 且 力 | Add your power on top of mine: to help.
商: 立 冂 口 | A stall, a stander and a loud mouth: trade.
葉: 艹 世 木 | On the tree a new generation of green every year: a leaf.
落: 艹 氵 各 | Each leaf and each drop of water: they fall.
負: 貝 | Bent over the last of the money: to lose, to carry a debt.
守: 宀 寸 | A hand on everything under the roof: to guard.
美: 羊 大 | A big, well-fed sheep: beautiful!
命: 人 一 口 卩 | A mouth gives orders to one kneeling person: a command over life.
福: 礻 畐 | The altar and a full jar: blessing.
横: 木 黄 | The yellow bar of wood lies across the door: sideways.
深: 氵 罙 | Water that covers a whole tree: deep.
申: 日 丨=line | A lightning bolt splits the sky from top to bottom: something announced. Today, to say humbly.
様: 木 羊 水 | Trees, sheep and water: what a fine view, the way things look.
港: 氵 巷 | The street where the water begins: a harbour.
路: 足 各 | Where each foot goes: a path.
他: 亻 也 | That is a person too: another one.
客: 宀 各 | Each one who comes under the roof: a guest.
登: 癶 豆 | Two feet and a footstool: to climb.
速: 束 辶 | Tie up the bundle and take to the road: quick.
号: 口 | A mouth that calls out loud: a signal, a number.
苦: 艹 古 | Old herbs: how bitter, what suffering.
返: 反 辶 | Go against the road you came by: to return.
宿: 宀 亻 百 | A hundred people under one roof: an inn.
薬: 艹 楽 | Herbs that make you comfortable again: medicine.
等: 竹 寺 | The bamboo in the temple garden is all of equal height: equal.
曲: 日 廾 | Bars that go this way and that: a bend, a melody.
庭: 广 廷 | The court beside the building: a garden.
息: 自=nose 心 | From the nose to the heart: a breath.
列: 歹 刂 | A blade lays the bones side by side: a row.
遊: 方 子 辶 | A child on the road with a flag: to play.
君: 尹 口 | The one with the staff and the mouth that orders: a lord, and "you".
酒: 氵 酉 | The liquid in the jar: sake.
悲: 非 心 | The heart says no: sad.
暗: 日 音 | The sun is only a sound now: it is dark.
陽: 阝=mound 昜 | Sunshine on the hill: the sunny side.
歯: 止 米 凵 | Grains of rice stopped in the mouth: teeth.
礼: 礻 乙=bent person | Someone bows before the altar: thanks and good manners.
昔: 廿 日 | Twenty suns and more ago: long ago.
泳: 氵 永 | To stay in the water for an eternity: to swim.
箱: 竹 相 | Bamboo sides facing each other: a box.
寒: 宀 冫 | Ice even under the roof: cold.
議: 言 義 | Words about what is right: a debate.
連: 車 辶 | One cart after another on the road: to take along.
選: 巽 辶 | Offerings laid out along the road: pick one, to choose.
関: 門 关 | A gate everybody has to pass: a barrier, a connection.
戦: 単 戈 | Simply spears: war.
最: 日 取 | Take even the sun: the most of all.
約: 糸 勺 | Tie a thread around it: a promise.
法: 氵 去 | Water always leaves in the same way: a law.
的: 白 勺 | A white disc hit in the middle: a target.
要: 覀 女 | A woman with her hands on her waist: this is what I need.
治: 氵 台 | A platform to keep the water back: to control, to cure.
機: 木 幾 | A wooden thing with many threads: a loom, a machine.
加: 力 口 | Add shouting to your power: to add.
続: 糸 売 | Sell the thread and it never ends: to continue.
初: 衤 刀 | The first cut in the cloth for a new robe: the first time.
産: 立 厂 生 | New life stands up under the cliff: to give birth, to produce.
共: 八 | Two hands carry it from below: together.
参: 厶 大 彡 | A big one with fine hair goes to pay a visit: to take part.
利: 禾 刂 | A blade cuts the grain: profit.
信: 亻 言 | A person who stands by their word: trust.
側: 亻 則 | A person stays by the rules, at the side.
昨: 日 乍 | The sun was suddenly gone: yesterday.
官: 宀 㠯=stacked rooms | Many offices under one roof: government.
変: 亦 夂 | Also the feet go another way: strange, a change.
果: 田 木 | It hangs from the tree like a full field: fruit.
必: 心 丿=a stroke | A stroke right through the heart: it must be.
位: 亻 立 | Where a person stands: a rank.
置: 罒 直 | Set the net up straight: to put in place.
付: 亻 寸 | A hand sticks something on a person: to attach.
説: 言 兌 | Words that untie the knot: to explain.
夫: 二 人 | A grown man with a pin through his hair: a husband.
害: 宀 龶 口 | Weeds grow inside the house and right into the mouth: harm.
席: 广 廿 巾 | Twenty cloths laid out in the building: seats.
残: 歹 戋 | Bones are all that is left over.
念: 今 心 | What is in the heart now: a thought, a wish.
労: 冖 力 | Sparks fly over your power: hard labour.
例: 亻 列 | One person steps out of the row: for example.
然: 月=meat 犬 灬 | Dog's meat over a fire: people once found that natural.
伝: 亻 云 | A person's words drift on like a cloud: to pass on.
働: 亻 動 | A person in motion: to work.
景: 日 京 | The sun over the capital: what scenery.
好: 女 子 | A woman and her child: to be fond of.
失: 丿=a stroke 夫 | The husband dropped something: to lose.
差: 羊 工 | One sheep better than the other: a difference.
末: 一 木 | The long line marks the top of the tree: the end.
未: 一 木 | The top branch is still short: not yet.
種: 禾 重 | The heavy grain is kept for sowing: a seed, a kind.
望: 亡 月=moon 王 | The king looks up at the vanished moon: hope.
観: 隹 見 | See as a bird does, from above: a view.
察: 宀 祭 | A look under the roof during the festival: to guess what goes on.
達: 土 羊 辶 | Lead the sheep over the land to the end of the road: to reach.
満: 氵 艹 両 | Water to the grass on both sides: full.
敗: 貝 攵 | A stick breaks the shell: defeat.
積: 禾 責 | Grain kept to pay what is owed: to pile up.
完: 宀 元 | The roof goes on what was begun: complete.
給: 糸 合 | Give just the thread that fits: to supply.
辞: 舌 辛 | A tongue with spicy words: to resign.
愛: 爫 冖 心 夂 | A hand covers the heart and walks with it slowly: love.
富: 宀 畐 | A full jar under the roof: wealth.
冷: 冫 令 | Ice gives the orders: cold.
類: 米 大 頁 | Sort the rice and the big heads: every kind on its own.
熱: 土 丸 灬 | Round lumps of earth in the fire: hot.
覚: 冖 見 | Sparks above the head, and suddenly you see: to wake up, to remember.
便: 亻 更 | A person changes it until it works: convenient.
努: 奴 力 | A servant uses all his power: to make an effort.
散: 月=meat 攵 | Beat the meat with a stick: it scatters.
静: 青 争 | The fighting ends under the blue sky: quiet.
老: 耂 匕 | An old person leans on a stick: to grow old.
徒: 彳 走 | Steps and a run, no horse: on foot, a follower.
願: 原 頁 | The first thing in your head: a wish.
笑: 竹 夭 | Someone bends like bamboo in the wind: to laugh.
束: 木 口 | A rope around the wood: a bundle.
折: 扌 斤 | A hand with an axe: to break off, to fold.
政: 正 攵 | Make it correct, with a stick if you must: politics.
経: 糸 又 土 | The threads that run from hand to earth on a loom: to pass through.
現: 王=jewel 見 | You see the jewel: it appears.
性: 忄 生 | The heart you are born with: your nature.
制: 牛 巾 刂 | A blade cuts it to a pattern: a system.
務: 矛 攵 力 | A spear, a stick and power: a task to carry out.
支: 十 又 | A hand holds up a branch: to support.
報: 幸=handcuffs 卩 又 | 幸 was once a pair of handcuffs. A hand puts them on a kneeling criminal, the deed is paid back, and the news goes round: to repay, to report.
得: 彳 旦 寸 | Out at daybreak, a coin in the hand: to gain.
解: 角 刀 牛 | A sword takes the horn off the cow: to take apart, to solve.
資: 次 貝 | The money for what comes next: funds.
際: 阝=mound 祭 | The festival takes place at the foot of the hill: the edge, an occasion.
告: 牛 口 | A cow opens its mouth: to announce.
判: 半 刂 | A blade cuts it in half: to judge between the two.
在: 土 | It stands on its own piece of earth: to exist.
件: 亻 牛 | Whose cow is this? A person and a cow make a case.
任: 亻 壬 | A person takes on the load: a duty.
増: 土 曽 | Earth, layer upon layer: to increase.
情: 忄 青 | A heart as deep as the blue sky: feelings.
確: 石 隺 | Even a crane stands firm on this stone: certain.
容: 宀 谷 | Under its roof there is room for a valley: to contain.
演: 氵 寅 | A tiger dives into the water: what a performance.
能: 厶 月=flesh 匕 匕 | A bear has flesh and claws: it is able to do anything.
格: 木 各 | Each tree has its own height: a rank.
過: 咼 辶 | The road went past the turn: to go too far.
常: 尚 巾 | The cloth you wear every day: usual.
状: 丬 犬 | A dog beside the board: what state is it in?
職: 耳 音 戈 | An ear for every sound and a spear at hand: the guard's job.
構: 木 冓 | Beams of wood that cross: to build.
費: 弗 貝 | The dollars and shells are gone: expense.
断: 米 斤 | An axe cuts off the rice: to refuse, to cut off.
規: 夫 見 | A man others look at: the standard.
備: 亻 艹 用 | A person lays in all that is of use: to prepare.
限: 阝=mound 艮 | The hill makes you stop: a limit.
財: 貝 才 | A talent for money: riches.
識: 言 音 戈 | Words and sounds you hold on to: knowledge.
程: 禾 呈 | Hand over just so much grain: extent.
師: 帀=flag | The one who leads the group with a flag: a master.
易: 日=lizard's head 勿=legs | A lizard that changes its colour with ease: easy, and to change.
殺: 乂 木 殳 | A weapon strikes the tree down: to kill.
破: 石 皮 | A stone tears the skin: to rip, to break.
責: 龶 貝 | Money keeps growing on what you owe: blame.
因: 囗 大 | A big thing caught inside: there lies the cause.
適: 啇 辶 | The road that suits you: suitable.
婦: 女 帚 | A woman with a broom: a housewife, in the old view.
寄: 宀 奇 | A strange house: come closer.
険: 阝=mound 㑒 | Everyone stands at the edge of the cliff: danger.
許: 言 午 | At noon the word is given: you may go.
留: 卯 田 | The rabbit stays in the field: to remain.
罪: 罒 非 | Wrongdoers end up in the net: guilt.
精: 米 青 | Rice polished until it shines blue: refined.
喜: 士 豆 口 | The drum beats and the mouth sings: joy.
絶: 糸 色 | The thread loses its colour and breaks: to end.
居: 尸 古 | An old body in its own house: to reside.
雑: 九 木 隹 | Nine sorts of birds in one tree: a mix.
招: 扌 召 | A hand that summons: to invite.
賛: 夫 夫 貝 | Two men put down their money: they approve.
犯: 犭 㔾 | An animal, and someone cowering before it: a crime.
似: 亻 以 | A person measured by means of another: to resemble.
迷: 米 辶 | Roads in all directions, like the strokes of 米: lost.
夢: 艹 罒 冖 夕 | Eyes under the covers in the evening: a dream.
慣: 忄 貫 | It goes right through the heart: you are used to it.
貧: 分 貝 | The money is divided up: poor.
祖: 礻 且 | Generations stacked behind the altar: ancestors.
権: 木 隹 | The bird on top of the tree: it has authority.
済: 氵 斉 | The water is level and calm again: settled, finished.
認: 言 忍 | You bear it and say so: to admit.
論: 言 侖 | Words in good order: an argument.
疑: 匕 矢 疋 | Spoon, arrow or foot? You stop and doubt.
供: 亻 共 | People bring it together: to offer.
割: 害 刂 | Harm done by a blade: to split.
難: 艹 口 夫 隹 | A man with a mouth full of grass cannot catch the bird: difficult.
優: 亻 憂 | A person who feels the sorrow of others: gentle, excellent.
収: 又 | A hand gathers up what is spread out: to take in, income.
宅: 宀 乇 | The roof you lean on: home.
警: 敬 言 | Respect, says the word: a warning.
訪: 言 方 | Go in their direction for a word: to visit.
退: 艮 辶 | Stop, and back down the road: to retreat.
若: 艹 右 | Herbs picked with the right hand while still fresh: young.
呼: 口 乎 | The mouth asks into the distance: to call.
値: 亻 直 | A person sets it straight: the right price.
処: 夂 几 | Slow feet come to rest at the table: to deal with it here.
否: 不 口 | The mouth says not: to deny.
存: 子 | The child is there and stays: to exist.
座: 广 坐 | Where you sit in the building: a seat.
除: 阝=mound 余 | Take what is too much off the heap: to remove.
降: 阝=mound 夂 | Feet come down the hill: to descend.
危: 厂 㔾 | Someone crouches at the edge of a cliff: dangerous.
亡: 亠 | Behind the corner and gone: deceased.
背: 北=back to back 月=flesh | 北 shows two people back to back. Add flesh: the back.
勤: 菫 力 | Power, day after day: diligent.
困: 囗 木 | A tree shut inside walls: trouble.
刻: 亥 刂 | A blade marks the hours: to carve.
欲: 谷 欠 | An open mouth as deep as a valley: desire.
痛: 疒 甬 | A sickness that goes right through you: pain.
探: 扌 罙 | A hand goes into the depth: to search.
閉: 門 才 | A bar behind the gate: closed.
暮: 艹 日 大 日 | The sun sinks into the grass and the day is over: evening.
吸: 口 及 | The mouth reaches out for air: to breathe in.
忘: 亡 心 | It is gone from the heart: to forget.
誤: 言 呉 | Words that went the wrong way: a mistake.
洗: 氵 先 | Water first: to wash.
窓: 穴 厶 心 | A hole in the wall for my own heart to look out of: a window.
腹: 月=flesh 复 | The flesh that fills and empties again and again: the belly.
頂: 丁=nail 頁 | The very head of the nail: the top.
晩: 日 免 | The sun has escaped: evening.
歳: 止 戌 小 | The small steps of time stop: one more year of age.
違: 韋 辶 | They walk around on different roads: to differ.
渡: 氵 度 | Cross the water by degrees: to cross over.
突: 穴 大 | Something big bursts out of the hole: sudden, a thrust.
捕: 扌 甫 | A hand closes around it: to catch.
迎: 卬 辶 | Go out on the road and bow: to welcome.
彼: 彳 皮 | The one walking over there in a fur: he.
込: 入 辶 | Everybody enters the same road: crowded.
頼: 束 頁 | Tie your hopes to another head: to rely on.
途: 余 辶 | There is still plenty of road left: on the way.
抜: 扌 友 | A hand pulls a friend out: to pull out.
婚: 女 昏 | Weddings were held at dusk, when the bride came: marriage.
浮: 氵 孚 | On the water the light things stay on top: to float.
押: 扌 甲 | A hand against the armour: to push.
倒: 亻 到 | The person arrives on the ground: to fall over.
払: 扌 厶 | A hand gives up what is its own: to pay.
遅: 尸 羊 辶 | A sheep dawdles along the road: slow, late.
抱: 扌 包 | Hands wrapped around someone: to hug.
恐: 工 凡 心 | The heart knocks like a hammer: fear.
戻: 戸 大 | The big one is back at the door: to return.
越: 走 戉 | Run and jump over it: to go beyond.
逃: 兆 辶 | A bad omen on the road: escape!
緒: 糸 者 | Someone holds the end of the thread: a beginning, together.
掛: 扌 卦 | A hand puts the sign on the wall: to hang.
到: 至 刂 | You arrive with your sword: arrival.
寝: 宀 丬 冖 又 | A bed under the roof, and a hand pulls up the covers: to lie down.
盗: 次 皿 | Next time you look the dish is gone: to steal.
御: 彳 卸 | Step down and bow: a word of honour.
吹: 口 欠 | A mouth and a big breath: to blow.
娘: 女 良 | A good girl: a daughter.
怒: 奴 心 | The heart of a servant boils: angry.
杯: 木 不 | It is not wood any more: a cup.
疲: 疒 皮 | Sick down to the skin: exhausted.
皆: 比 白 | Side by side, all in white: everyone.
煙: 火 覀 土 | The fire is covered with earth, and what comes out is smoke.
眠: 目 民 | People close their eyes: to sleep.
怖: 忄 布 | The heart hides under the cloth: scared.
髪: 髟 友 | Long hair and its best friend: the hair of the head.
忙: 忄 亡 | So busy that the heart got lost.
靴: 革 化 | Leather that changed its shape: shoes.
恥: 耳 心 | The ears glow with what the heart feels: shame.
偶: 亻 禺 | A person meets a monkey: what a coincidence.
偉: 亻 韋 | A person people walk around in awe: great.
猫: 犭 苗 | The animal named after its cry: 苗 is read ビョウ, close to a cat's meow.
幾: 幺 幺 戍 | Thread after thread: how many are there?
`;

export interface KanjiStory {
  parts: { symbol: string; name?: string }[];
  /** Empty when the picture of the kanji says it. */
  sentence: string;
}

function parseStory(line: string): [string, KanjiStory] {
  const [, symbol, partList, sentence] = line.match(/^(.): (.+?) \|\s*(.*)$/u)!;
  const parts = partList.split(/ (?=.(?: |=|$))/u).map(part => {
    const [partSymbol, name] = part.split('=');

    return name === undefined ? { symbol: partSymbol } : { symbol: partSymbol, name };
  });

  return [symbol, { parts, sentence }];
}

export const KANJI_STORIES = new Map([STORIES_N5, STORIES_N4, STORIES_N3].flatMap(stories => stories.trim().split('\n').map(parseStory)));
