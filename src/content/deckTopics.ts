/**
 * The topics built-in decks are made of. A kanji joins a topic's deck when one of its own English
 * meanings, as a whole, is among the topic's keywords: membership comes from the content, never
 * from a hand-made list. Tags and related words only help search find the topic; adding a topic, a
 * keyword or a related word here and running `npm run decks` is all it takes to extend the library.
 */
export interface DeckTopic {
  id: string;
  name: string;
  description: string;
  /** Meanings that put a kanji in this topic. Lower case, without "to ". */
  keywords: string[];
  /** Words a learner may search for that the topic is about, whether or not a kanji means them. */
  related: string[];
}

export const DECK_TOPICS: DeckTopic[] = [
  {
    id: 'nature',
    name: 'Nature',
    description: 'Mountains, rivers, sea, stone and the land',
    keywords: ['mountain', 'river', 'stream', 'sea', 'ocean', 'lake', 'pond', 'forest', 'woods', 'grove', 'field', 'rice field', 'stone', 'rock', 'sand', 'soil', 'earth', 'island', 'valley', 'hill', 'beach', 'shore', 'coast', 'bay', 'wave', 'waves', 'spring', 'swamp', 'marsh', 'cliff', 'peak', 'cave', 'fire', 'water', 'sun', 'moon', 'star', 'sky', 'ground', 'shade', 'light'],
    related: ['landscape', 'outdoors', 'environment', 'geography', 'wilderness', 'scenery'],
  },
  {
    id: 'weather',
    name: 'Weather and Seasons',
    description: 'Rain, snow, wind and the turning of the year',
    keywords: ['rain', 'snow', 'wind', 'cloud', 'clouds', 'thunder', 'lightning', 'storm', 'fog', 'mist', 'frost', 'dew', 'ice', 'hail', 'weather', 'spring', 'summer', 'autumn', 'fall', 'winter', 'season', 'cold', 'hot', 'warm', 'cool', 'clear up', 'sunny'],
    related: ['climate', 'forecast', 'temperature', 'seasons'],
  },
  {
    id: 'animals',
    name: 'Animals',
    description: 'Beasts, birds, fish and insects',
    keywords: ['animal', 'beast', 'dog', 'cat', 'horse', 'cow', 'cattle', 'ox', 'sheep', 'pig', 'boar', 'bird', 'chicken', 'fowl', 'crane', 'crow', 'sparrow', 'swallow', 'fish', 'shellfish', 'insect', 'bug', 'worm', 'snake', 'serpent', 'tiger', 'bear', 'deer', 'monkey', 'rabbit', 'hare', 'rat', 'mouse', 'fox', 'wolf', 'elephant', 'turtle', 'tortoise', 'whale', 'frog', 'butterfly', 'bee', 'feather', 'wing', 'tail', 'claw', 'horn', 'nest', 'pet', 'livestock'],
    related: ['zoo', 'wildlife', 'creature', 'creatures', 'fauna'],
  },
  {
    id: 'plants',
    name: 'Plants',
    description: 'Trees, flowers, grass and grain',
    keywords: ['tree', 'wood', 'flower', 'blossom', 'grass', 'leaf', 'leaves', 'root', 'branch', 'seed', 'bud', 'bamboo', 'pine', 'cherry', 'plum', 'willow', 'cedar', 'moss', 'rice plant', 'grain', 'wheat', 'barley', 'bean', 'beans', 'fruit', 'plant', 'stem', 'reed', 'chrysanthemum', 'lotus', 'mulberry', 'oak', 'tea'],
    related: ['garden', 'botany', 'gardening', 'flora', 'vegetation'],
  },
  {
    id: 'food',
    name: 'Food and Drink',
    description: 'Eating, drinking, cooking and tastes',
    keywords: ['eat', 'food', 'meal', 'drink', 'rice', 'cooked rice', 'meat', 'fish', 'vegetable', 'fruit', 'tea', 'sake', 'alcohol', 'wine', 'salt', 'sugar', 'sweet', 'bitter', 'sour', 'spicy', 'taste', 'flavor', 'cook', 'boil', 'bake', 'roast', 'fry', 'soup', 'oil', 'egg', 'noodles', 'bread', 'cake', 'milk', 'bean', 'beans', 'hungry', 'thirsty', 'feast', 'dish', 'bowl', 'chopsticks', 'cup'],
    related: ['cooking', 'cuisine', 'restaurant', 'kitchen', 'dinner', 'lunch', 'breakfast', 'eating'],
  },
  {
    id: 'body',
    name: 'Body and Health',
    description: 'Parts of the body, illness and healing',
    keywords: ['body', 'head', 'face', 'eye', 'eyes', 'ear', 'mouth', 'nose', 'tooth', 'teeth', 'tongue', 'neck', 'throat', 'hand', 'arm', 'finger', 'leg', 'foot', 'feet', 'heart', 'chest', 'stomach', 'belly', 'back', 'skin', 'hair', 'bone', 'blood', 'flesh', 'muscle', 'brain', 'lungs', 'liver', 'shoulder', 'knee', 'waist', 'hip', 'sick', 'illness', 'disease', 'ill', 'pain', 'ache', 'wound', 'injury', 'cure', 'heal', 'medicine', 'doctor', 'health', 'healthy', 'breath', 'breathe', 'sleep', 'fatigue', 'tired'],
    related: ['anatomy', 'medical', 'hospital', 'fitness', 'wellbeing'],
  },
  {
    id: 'people',
    name: 'People and Family',
    description: 'Family, friends and who people are',
    keywords: ['person', 'people', 'man', 'woman', 'child', 'children', 'baby', 'boy', 'girl', 'mother', 'father', 'parent', 'parents', 'older brother', 'younger brother', 'older sister', 'younger sister', 'brother', 'sister', 'son', 'daughter', 'husband', 'wife', 'family', 'relatives', 'ancestor', 'grandchild', 'grandchildren', 'friend', 'companion', 'guest', 'host', 'master', 'servant', 'old man', 'elder', 'youth', 'young', 'old', 'marriage', 'marry', 'birth', 'born', 'life', 'death', 'die', 'name'],
    related: ['relationship', 'relationships', 'household', 'relatives', 'kin'],
  },
  {
    id: 'emotions',
    name: 'Emotions and Mind',
    description: 'Feelings, thought and character',
    keywords: ['love', 'like', 'hate', 'joy', 'happy', 'happiness', 'glad', 'delight', 'pleasure', 'sad', 'sorrow', 'grief', 'anger', 'angry', 'fear', 'afraid', 'fright', 'anxiety', 'worry', 'shame', 'embarrassed', 'pride', 'hope', 'wish', 'desire', 'regret', 'surprise', 'lonely', 'loneliness', 'pity', 'feeling', 'feelings', 'emotion', 'mind', 'heart', 'spirit', 'think', 'thought', 'idea', 'remember', 'forget', 'believe', 'doubt', 'patience', 'endure', 'courage', 'brave', 'kind', 'kindness', 'gentle', 'cruel', 'mercy', 'laugh', 'cry', 'weep', 'smile', 'tears', 'favor', 'grudge', 'envy', 'jealousy'],
    related: ['mood', 'psychology', 'feelings', 'mental', 'personality'],
  },
  {
    id: 'work',
    name: 'Work and Jobs',
    description: 'Working, duties, offices and the workplace',
    keywords: ['work', 'labor', 'job', 'occupation', 'profession', 'duty', 'duties', 'service', 'serve', 'employ', 'employment', 'hire', 'office', 'official', 'clerk', 'staff', 'worker', 'workman', 'craftsman', 'artisan', 'task', 'business', 'manage', 'management', 'charge', 'in charge', 'post', 'position', 'rank', 'retire', 'resign', 'overtime', 'factory', 'industry', 'career', 'busy', 'effort', 'toil'],
    related: ['workplace', 'company', 'career', 'jobs', 'employment', 'office'],
  },
  {
    id: 'business',
    name: 'Business and Money',
    description: 'Buying, selling, trade and money',
    keywords: ['money', 'gold', 'silver', 'coin', 'price', 'value', 'cost', 'expense', 'expenses', 'fee', 'pay', 'payment', 'wage', 'salary', 'tax', 'debt', 'loan', 'borrow', 'lend', 'buy', 'sell', 'sale', 'trade', 'commerce', 'merchant', 'shop', 'store', 'market', 'company', 'firm', 'profit', 'gain', 'loss', 'investment', 'finance', 'economy', 'goods', 'product', 'products', 'contract', 'deal', 'account', 'bank', 'budget', 'rent', 'rich', 'wealth', 'poor', 'poverty', 'cheap', 'expensive', 'savings', 'deposit', 'bill', 'stock', 'shares', 'customer', 'manufacture'],
    related: ['finance', 'shopping', 'economics', 'office', 'corporate', 'commerce', 'employment', 'work'],
  },
  {
    id: 'education',
    name: 'Education and Learning',
    description: 'School, study, books and knowledge',
    keywords: ['study', 'learn', 'learning', 'school', 'teach', 'teacher', 'student', 'pupil', 'lesson', 'lecture', 'class', 'examination', 'exam', 'test', 'question', 'answer', 'book', 'books', 'read', 'write', 'writing', 'letter', 'character', 'word', 'words', 'language', 'knowledge', 'know', 'wisdom', 'wise', 'research', 'science', 'scholar', 'academic', 'university', 'education', 'practice', 'drill', 'train', 'training', 'explain', 'meaning', 'library', 'paper', 'pen', 'brush', 'ink', 'diploma', 'degree'],
    related: ['school', 'university', 'academy', 'classroom', 'studying'],
  },
  {
    id: 'technology',
    name: 'Technology and Science',
    description: 'Machines, electricity, tools and measuring',
    keywords: ['machine', 'machinery', 'electricity', 'electric', 'electron', 'engine', 'device', 'tool', 'tools', 'instrument', 'technique', 'technology', 'skill', 'science', 'chemistry', 'physics', 'experiment', 'calculate', 'calculation', 'measure', 'measurement', 'metal', 'iron', 'steel', 'copper', 'wire', 'gear', 'mechanism', 'computer', 'information', 'data', 'signal', 'telephone', 'radio', 'photograph', 'image', 'atom', 'element', 'gas', 'liquid', 'invent', 'invention', 'build', 'construct', 'construction', 'design', 'system', 'method', 'theory'],
    related: ['tech', 'engineering', 'computing', 'electronics', 'digital', 'internet', 'software', 'robot'],
  },
  {
    id: 'transportation',
    name: 'Transportation and Travel',
    description: 'Roads, vehicles, journeys and arriving',
    keywords: ['car', 'vehicle', 'wheel', 'train', 'railway', 'rail', 'station', 'road', 'street', 'path', 'way', 'route', 'bridge', 'ship', 'boat', 'vessel', 'port', 'harbor', 'harbour', 'airport', 'fly', 'flight', 'travel', 'trip', 'journey', 'tour', 'go', 'come', 'return', 'arrive', 'arrival', 'depart', 'departure', 'leave', 'cross', 'pass', 'pass through', 'transport', 'carry', 'convey', 'traffic', 'drive', 'ride', 'walk', 'run', 'stop', 'sail', 'voyage', 'map', 'distance', 'baggage', 'luggage', 'passenger'],
    related: ['transport', 'commute', 'travel', 'vehicles', 'journey', 'tourism', 'trip'],
  },
  {
    id: 'places',
    name: 'Towns and Buildings',
    description: 'Cities, homes, rooms and gates',
    keywords: ['city', 'town', 'village', 'capital', 'country', 'countryside', 'prefecture', 'district', 'ward', 'house', 'home', 'household', 'building', 'hall', 'room', 'gate', 'door', 'window', 'wall', 'roof', 'floor', 'stairs', 'garden', 'yard', 'castle', 'palace', 'tower', 'warehouse', 'storehouse', 'shop', 'inn', 'hotel', 'hospital', 'temple', 'shrine', 'church', 'market', 'park', 'place', 'location', 'site', 'residence', 'dwell', 'live', 'reside', 'neighborhood', 'block', 'quarter', 'east', 'west', 'south', 'north', 'inside', 'outside', 'left', 'right', 'above', 'below', 'front', 'behind', 'near', 'far'],
    related: ['architecture', 'urban', 'neighbourhood', 'directions', 'geography'],
  },
  {
    id: 'time',
    name: 'Time and Numbers',
    description: 'Counting, dates, days and hours',
    keywords: ['one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten', 'hundred', 'thousand', 'ten thousand', 'number', 'count', 'counter', 'half', 'time', 'hour', 'minute', 'second', 'day', 'days', 'week', 'month', 'year', 'years', 'age', 'morning', 'noon', 'afternoon', 'evening', 'night', 'today', 'yesterday', 'tomorrow', 'now', 'past', 'future', 'before', 'after', 'early', 'late', 'era', 'period', 'generation', 'century', 'eternity', 'always', 'sometimes', 'often', 'calendar', 'date', 'previous', 'next', 'first', 'last', 'every', 'each'],
    related: ['dates', 'clock', 'schedule', 'counting', 'math', 'mathematics', 'numbers'],
  },
  {
    id: 'culture',
    name: 'Japanese Culture',
    description: 'Shrines, temples, arts, festivals and tradition',
    keywords: ['shrine', 'temple', 'buddha', 'buddhism', 'buddhist', 'shinto', 'god', 'gods', 'deity', 'priest', 'monk', 'festival', 'ceremony', 'ritual', 'worship', 'pray', 'prayer', 'offering', 'samurai', 'warrior', 'sword', 'emperor', 'imperial', 'court', 'noble', 'tea ceremony', 'art', 'arts', 'music', 'song', 'sing', 'dance', 'play', 'drama', 'poem', 'poetry', 'verse', 'picture', 'painting', 'calligraphy', 'brush', 'kimono', 'clothes', 'clothing', 'silk', 'custom', 'customs', 'tradition', 'manners', 'etiquette', 'courtesy', 'bow', 'gift', 'celebrate', 'celebration', 'japan', 'japanese', 'yen', 'tatami', 'shogi', 'zen', 'fan', 'lantern'],
    related: ['tradition', 'traditional', 'religion', 'heritage', 'history', 'festival', 'arts', 'culture'],
  },
  {
    id: 'society',
    name: 'Society and Government',
    description: 'Law, politics, nations and the public',
    keywords: ['society', 'social', 'public', 'citizen', 'citizens', 'nation', 'national', 'country', 'state', 'government', 'govern', 'politics', 'political', 'administration', 'law', 'laws', 'rule', 'rules', 'regulation', 'order', 'court', 'judge', 'judgment', 'trial', 'crime', 'criminal', 'guilt', 'punishment', 'prison', 'police', 'right', 'rights', 'duty', 'vote', 'election', 'elect', 'minister', 'king', 'queen', 'lord', 'ruler', 'official', 'bureau', 'department', 'organization', 'association', 'party', 'group', 'union', 'alliance', 'treaty', 'peace', 'war', 'army', 'military', 'soldier', 'troops', 'weapon', 'battle', 'fight', 'attack', 'defend', 'defense', 'protect', 'enemy', 'victory', 'defeat', 'freedom', 'liberty', 'equal', 'justice', 'policy', 'diplomacy', 'foreign', 'international', 'world', 'people'],
    related: ['politics', 'legal', 'community', 'civic', 'history', 'war', 'military', 'law'],
  },
  {
    id: 'legend',
    name: 'Myth and Legend',
    description: 'Dragons, spirits, demons and the heavens',
    keywords: ['dragon', 'phoenix', 'demon', 'devil', 'ogre', 'ghost', 'spirit', 'spirits', 'soul', 'god', 'gods', 'deity', 'divine', 'heaven', 'heavens', 'hell', 'immortal', 'hermit', 'wizard', 'magic', 'mystery', 'mysterious', 'miracle', 'fairy', 'goblin', 'monster', 'legend', 'myth', 'fortune', 'omen', 'curse', 'dream', 'unicorn', 'giraffe'],
    related: ['mythology', 'legendary', 'creatures', 'fantasy', 'folklore', 'supernatural', 'magic', 'mythical'],
  },
  {
    id: 'colors',
    name: 'Colors and Shapes',
    description: 'Colors, light, shapes and sizes',
    keywords: ['color', 'colour', 'red', 'blue', 'green', 'yellow', 'white', 'black', 'purple', 'crimson', 'scarlet', 'vermilion', 'indigo', 'gray', 'grey', 'brown', 'dark', 'bright', 'light', 'shine', 'shape', 'form', 'circle', 'round', 'square', 'angle', 'corner', 'line', 'dot', 'point', 'big', 'large', 'small', 'little', 'long', 'short', 'high', 'tall', 'low', 'wide', 'broad', 'narrow', 'thick', 'thin', 'heavy', 'light weight'],
    related: ['colours', 'colors', 'appearance', 'design', 'size', 'geometry'],
  },
];

/** Fewer kanji than this make no deck of their own in a level. */
export const SMALLEST_DECK = 4;
/** A topic with more kanji than this in a level is split into parts. */
export const LARGEST_DECK = 24;
