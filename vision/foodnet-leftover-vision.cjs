const maxFoodItems = 16;
const componentBatchSize = 8;

const portionInstructions = [
  '左圖是用餐前、右圖是用餐後。仔細看兩邊各自實際可見的食物和份量，寫出名稱和多寡。',
  '想像把右邊可吃的剩食集中在一起，再和左邊整份食物比較。依件數、厚度及在原餐中佔多少，估算右圖還剩原餐幾 %。',
  '餐盒中零散的一層飯粒和幾小塊菜，跟原本成堆的飯、整份主菜、配菜相比通常只剩一小部分。',
  '碗底薄薄的湯汁與湯滿時的份量不同；一整碗飯或仍可見的液體也要算。骨頭、殼、餐具不算。'
].join('');

const portionPrompt = portionInstructions
  + '用臺灣繁體中文，只回三行「左：食物名稱與份量」「右：食物名稱與份量」「剩食：整數%」；嚴重遮住則填「剩食：看不清楚」。';
const alternatePortion = [
  '左圖為餐前，右圖為餐後。請說出兩圖食物的名稱和份量。根據證據比較各種食物的量，先估計各品項還剩原來的幾分之幾，再估整份餐點右圖剩下的總比例。',
  '看飯堆高度、主菜塊數、配菜與飲料液面，排除骨頭與餐具。右圖同時有多個食物時，以原本較大份的影響較大。',
  '只回三行，以「左：」「右：」「剩食：」開頭。剩食填最接近的整數百分比。'
].join('');

const smallPortionCheck = [
  'Left = before the meal, Right = after. Compare the actual edible food volume and quantities by food, excluding bones, shells, spills and utensils.',
  'Briefly describe the visible foods and amounts in both pictures, in Taiwanese Traditional Chinese.',
  'Then for each major visible component from the left photo, give its original share of the meal by edible weight, and how much of that component remains.',
  'Each entry uses the form food|original_share|remaining_fraction, numbers from 0 to 100. Original shares add to 100.',
  'On the last line start "Components:" followed by the entries separated by semicolons. Start the first two lines "左：" and "右：".'
].join(' ');

const verification = [
  'Look at the two photos as independent dishes. Name the predominant prepared food and its staple in each photo.',
  'Do the two photos show two clearly different dishes, judging from the actual food rather than the container, the quantity left, lighting, or camera angle?',
  'A new dish must be a clearly visible substantial serving on the right.',
  'Report three separate lines: Left: [what is visible]\nRight: [what is visible]\nVerdict: DIFFERENT, COMPATIBLE, or UNCERTAIN.'
].join(' ');

const verifyDifferentMain = [
  'Look at the two plates separately. Identify the obvious main protein in the left photo and the right photo.',
  'Only answer DIFFERENT if the right photo visibly has a substantial main protein of a different type that is absent from the left plate. Both photos must show clear main protein evidence.',
  'They can be from the same meal even if the right plate lost its main, has less food, or the color and viewpoint changed.',
  'Report Left: [what is visible]\nRight: [what is visible]\nVerdict: DIFFERENT, COMPATIBLE, or UNCERTAIN.'
].join(' ');

const emptyCheck = [
  'Inspect the right panel. Say what is visibly on it, including the container.',
  'Then write "State: EMPTY" only for a clearly visible empty plate, bowl, or food tray, or one with only bare bones, shells or smears.',
  'Say "State: FOOD" if any meaningful edible portion remains, or "State: UNCLEAR" for an unrelated scene, no container, darkness or a blocked view.',
  'Use two lines: Right: [what you can see]\nState: [EMPTY, FOOD, or UNCLEAR]'
].join(' ');

// The positive cues establish prepared foods in both photos. Photographic details such as
// color, container, camera angle and missing ingredients cannot create a different-meal decision.
const fishCue = /鯖魚|秋刀魚|烤魚|煎魚|蒸魚|魚排|魚片|鮭魚|鱈魚|鰻魚|鯛魚|\b(?:fish|mackerel|saury|salmon|cod|eel)\b/i;
const mealFamilies = [
  ['rice', /白飯|米飯|糙米飯|便當|蓋飯|(?:腿|肉|排|滷|魯|雞|鴨|豬|牛)飯|炒飯|飯糰|粥|\b(?:rice|congee)\b/i],
  ['noodles', /麵條|(?:牛肉|陽春|擔仔|雞絲|海鮮|炒|湯|意大利|義大利|寬|烏龍|拉|刀削|乾拌|拌|涼|炸醬)麵|\b(?:noodles?|ramen|pasta|udon|spaghetti)\b/i],
  ['oyster-omelet', /蚵仔煎|蠔仔煎|生蠔煎|牡蠣煎|\boyster omelett?e?\b/i],
  ['egg-wrap', /蛋餅|煎蛋卷|煎蛋捲|蔥抓餅|\b(?:rolled egg|egg wrap|egg omelett?e? roll)\b/i],
  ['fish', fishCue],
  ['dumplings', /水餃|煎餃|蒸餃|鍋貼|小籠包|\b(?:dumplings?|potstickers?)\b/i],
  ['bread', /三明治|漢堡|吐司|麵包|\b(?:sandwich|sandwiches|burger|burgers|toast|bread)\b/i],
  ['pizza', /披薩|比薩|薄餅披薩|\bpizza\b/i],
  ['salad', /沙拉|色拉|\bsalad\b/i]
];
const mainFamilies = [
  ['poultry', /雞腿|雞肉|雞排|烤雞|鴨腿|鴨肉|鴨胸|\b(?:chicken|duck|drumsticks?)\b/i],
  ['fish', fishCue],
  ['red-meat', /牛腱|牛排|牛肉|豬排|豬肉|排骨|\b(?:beef|pork|steak|pork chops?)\b/i],
  ['shellfish', /白蝦|大蝦|\b(?:prawns?|shrimps?)\b/i]
];
const left = /^(?:左(?:圖|邊)?|餐前|left)\s*[：:]\s*/i;
const right = /^(?:右(?:圖|邊)?|餐後|right)\s*[：:]\s*/i;
const amount = /^剩食(?:比例|百分比)?\s*[：:]\s*/;
const emptyText = /^(?:(?:完全|一[個只張])?空(?:盤|碗|盒|餐盒|杯)(?:[、，。,. ]|$)|(?:無|沒有)(?:任何)?(?:可食(?:用)?的?)?食物(?:[、，。,. ]|$)|(?:只有|僅有|只剩|僅剩)(?:餐具|空盤|(?:雞|魚)?骨頭)(?:[。.! ]|$))/;
const smallAmount = /(?:少量|零星|零散)(?:的)?(?:白飯|飯粒|米粒|碎屑)|(?:只|僅)剩一(?:小)?[塊片口]|(?:幾|一兩)[小零]?[塊口]|一小塊/;
const remnant = /(?:雞腿?|魚|豬)?骨頭|雞腿骨|雞骨|魚骨|殘渣|零星|幾粒|\b(?:bones?|shells?|scraps?|crumbs?)\b/i;

function componentPrompt(foods) {
  const list = foods.map((name, index) => (index + 1) + ' ' + name).join('、');
  return '比較原餐左圖、剩食右圖。各自觀察可食用食物的份量或個數。每一個指定食物都要分開比較。項目：' + list
    + '。忽略容器、光影、骨頭、空蝦殼。每項先寫出左圖個數或份量與右圖個數或份量，再估剩餘比例。每項一行，輸出「食物名|原量描述|剩量描述|剩下百分比」。';
}

function indicatedCount(value) {
  const match = value.match(/^(?:[左右圖餐前後：:\s]+)?(\d{1,2})\s*([個个顆颗隻只片朵塊块條条根枚])/);
  return match && !/半|部分|切|碎|帶骨|蝦殼/.test(value) ? { count: Number(match[1]), unit: match[2] } : null;
}

function readComponents(raw, foods) {
  const result = foods.map(() => null);
  for (const line of raw.split(/\r?\n/)) {
    const columns = line.trim().replaceAll('｜', '|').split('|').map(field => field.trim());
    if (columns.length !== 4) continue;
    const [label, before, after, quantity] = columns;
    const index = label.match(/^\s*(\d{1,2})(?:\s|[.)、：:]|$)/)?.[1];
    const slot = index ? Number(index) - 1 : foods.findIndex(food => label.includes(food));
    if (slot < 0 || slot >= foods.length || result[slot]) continue;
    const beforeCount = indicatedCount(before);
    const afterCount = indicatedCount(after);
    const number = quantity.match(/(\d+(?:\.\d+)?)\s*[%％]/)?.[1];
    let percent = number === undefined ? null : Number(number);
    const discrete = /水餃|蛋餅|蛋$|小番茄|青花菜|紅蘿蔔|豆腐|豆乾|地瓜/.test(foods[slot]);
    let observed = discrete && beforeCount && afterCount && beforeCount.count > 0
        && beforeCount.unit === afterCount.unit && afterCount.count <= beforeCount.count;
    if (observed)
      percent = Math.round(100 * afterCount.count / beforeCount.count);
    const afterText = after.replace(/^右圖\s*[：:]?\s*/, '').replace(/[。！.!]+$/, '');
    const noFood = ['無', '沒有', '已無'].some(word => afterText === word + foods[slot]);
    if (noFood || /^(?:右圖[：:]?)?\s*(?:無|沒有|已吃完|已吃光|0[個片塊]?)(?:[。！.! ]|$)/.test(after)
        || /^(?:僅|只)剩(?:空|(?:雞|魚)?骨頭)(?!.*(?:肉|可吃))/.test(after)) {
      percent = 0;
      observed = true;
    }
    if (percent === 0 && /完整|半碗|約一半|未動/.test(after) && !/(?:無|沒有|已吃)/.test(after)) percent = null;
    result[slot] = { percent: percent !== null && percent >= 0 && percent <= 100 ? percent : null, after, observed };
  }
  return result;
}

// A generic side can cover more than one pile of food. Do not infer a portion from
// a vague adjective, or replace a directly counted quantity with a visual guess.
const groupedGreens = /^(?:炒|燙|水煮|清炒)?(?:青菜|蔬菜|時蔬|綠葉蔬菜|混合蔬菜|綜合蔬菜|葉菜|青蔬)$/u;

function focusedPercent(text) {
  const token = text.trim().match(/^([0-9]{1,3}(?:\.[0-9]+)?)\s*[%％]?[。.！!]?$/u);
  if (!token) return null;
  const value = Number(token[1]);
  return value <= 100 ? value : null;
}

async function reviewLooseSides(foods, readings, percents, infer, image) {
  const reviewed = new Set();
  for (const [index, name] of foods.entries()) {
    const row = readings[index];
    if (!groupedGreens.test(name) || reviewed.has(name) || reviewed.size >= 2 ||
        !row || row.observed || row.percent === null || row.percent === 0 ||
        /(?:[0-9]+\s*\/\s*[1-9]|一半|半份|未動|完整保留|看不清|無法判斷)/u.test(row.after)) continue;
    reviewed.add(name);
    // Two independently worded checks see the same pair without the initial answer.
    // Keep the original if a check is ambiguous or the checks disagree.
    const english = 'The left image is before eating, right is after. Focus ONLY on the ' + name
      + ' (cooked vegetables). Compare the total volume of the same vegetables: count pieces and compare mound area times thickness. Disregard empty spaces, bones, sauce or shadows. As a fraction of the original amount of those vegetables, what percentage is left? Reply with only a percent, or ? if obscured.';
    const chinese = '只估「' + name + '」可吃的剩量。左圖是餐前，右圖是餐後。先找出原本屬於這項的蔬菜，若有多種就合在一起估。比對看得到的片數、鋪開的面積與堆疊厚度，勿把菜汁、空隙及其他配菜算入。右圖剩下左圖這項的百分之幾？只輸出最接近的百分比，看不清楚填？。';
    const a = focusedPercent(await infer(english, 24, image));
    if (a === null || a === 0 || a === 100) continue;
    const b = focusedPercent(await infer(chinese, 24, image));
    if (b !== null && b > 0 && b < 100 && Math.abs(a - b) <= 10)
      percents[index] = Math.round((a + b) / 2);
  }
}

function volumePrompt(food) {
  if (/魚/.test(food)) {
    return 'Compare only edible fish flesh. Left is before eating; right is after. Compare the area and thickness of the flesh, even if both have one piece. Bare bones and skin count as zero. How much of the original fish flesh is still edible on the right? Reply with just one percentage (0–100%) or ? if you cannot see it.';
  }
  return '只比較「' + food + '」：同一餐左圖是餐前，右圖是餐後。先看兩張圖實際食物堆高度或湯、飲料的液面有多深。空碗壁、空盒底、杯的外緣都不算食物。'
    + '請比對右圖相對左圖減少了多少體積，而不是有沒有這項食物。若兩邊的食物高度確實相同才填100%；無法看到則填?。最後一行只寫剩食百分比。';
}

const shrimpRemainsPrompt = 'Look at the cooked shrimp remains. Look at the cut openings in the curved shrimp bodies. If the orange tubes are visibly hollow with no opaque white meat, answer EMPTY_SHELLS. If an edible solid body with flesh is visible, answer MEAT_VISIBLE. If the interior cannot be seen, answer UNCLEAR. One label only.';
const remainingScene = 'Inspect this ONE after-meal photo. Look across all bowls, plates, cups or compartments. A small piece of food or a visible pool of soup in any container counts as food still present. Ignore bare bones, hollow shells and smears. Answer with exactly one word: EMPTY for clearly empty container(s) without edible food or drink, FOOD if any part still has edible food or drink, or UNCLEAR if you cannot inspect it.';
const countableSides = {
  '紅蘿蔔': ['CARROT', 'separated orange carrot disks or pieces'],
  '青花菜': ['BROCCOLI', 'green broccoli florets'],
  '小番茄': ['TOMATO', 'red cherry tomato pieces'],
  '地瓜': ['SWEET_POTATO', 'separate pieces of sweet potato']
};
const containerFoods = {
  '白飯': 'white rice', '糙米飯': 'brown rice', '高麗菜': 'cooked cabbage', '酸辣湯': 'hot and sour soup',
  '高湯': 'broth', '飲品': 'liquid in the drinking glass', '豆漿': 'pale liquid in the drinking glass',
  '無糖豆漿': 'pale liquid in the drinking glass', '全脂鮮乳': 'pale liquid in the drinking glass'
};
const fillLevels = new Map([['EMPTY', 0], ['QUARTER', 25], ['HALF', 50], ['THREE_QUARTERS', 75], ['FULL', 100]]);

function containerReview(foods, percents, estimated, readings) {
  if (!(estimated !== null && estimated <= 75)) return;
  const contradictoryZero = i => percents[i] === 0 && !readings[i]?.observed &&
    /(?:[1-9]|一|兩|半|小)\s*(?:碗|杯|盤|盒|份)/u.test(readings[i]?.after ?? '') &&
    !/空|吃完|喝完|見底|沒有|無|只剩醬/u.test(readings[i].after);
  const items = foods.flatMap((food, index) => Object.hasOwn(containerFoods, food) &&
    ((percents[index] ?? 100) >= 80 || contradictoryZero(index))
    ? [{ index, name: containerFoods[food] }] : []);
  if (!items.length) return;
  const labels = items.map(item => item.name).join(' and ');
  const prompt = 'Inspect just the ' + labels + ' in this photo. How full is each container based on the visible depth of the contents? '
    + 'Put full at the interior rim, empty at the bottom, and leave unknown if you cannot see the interior. '
    + 'The presence of a bowl or glass does not mean full. For every named food give the level as EMPTY, QUARTER, HALF, THREE_QUARTERS, FULL, or UNKNOWN. Write food: level only.';
  const levels = text => text.toLowerCase().split(/\r?\n/);
  return { prompt, tokens: 85, apply(before, after) {
    const original = levels(before);
    const remaining = levels(after);
    const read = (lines, name) => {
      const row = items.length === 1 && lines.length === 1 ? lines[0] : lines.find(line => line.includes(name));
      return fillLevels.get(row?.match(/\b(empty|quarter|half|three_quarters|full)[.!]?\s*$/)?.[1]?.toUpperCase());
    };
    for (const { index, name } of items) {
      const from = read(original, name);
      const to = read(remaining, name);
      if (from > to && to > 0) percents[index] = Math.round(100 * to / from);
    }
  } };
}

function countReview(foods, percents, observed, estimated) {
  if (!(estimated !== null && estimated <= 75) && !observed.some((seen, index) => seen && percents[index] === 0)) return;
  const items = Object.entries(countableSides).flatMap(([food, [key, description]]) => {
    const index = foods.indexOf(food);
    return index >= 0 && percents[index] > 0 ? [{ index, key, description }] : [];
  });
  if (!items.some(item => percents[item.index] >= 85)) return;

  const prompt = 'Count the ' + items.map(item => item.description).join(' and count the ')
    + ' in this single photo. Count only the visible edible pieces. If a food is hidden, output ?. Reply with '
    + items.map(item => item.key + ': integer or ?').join(', ') + ', one per line.';
  return { prompt, tokens: 80, apply(before, after) {
    const original = fields(before);
    const remaining = fields(after);
    for (const { index, key } of items) {
      const label = new RegExp('^' + key + '\\s*[:：]\\s*', 'i');
      const leftCount = original(label).match(/^\d{1,2}$/)?.[0];
      const rightCount = remaining(label).match(/^\d{1,2}$/)?.[0];
      if (Number(leftCount) >= Number(rightCount) && Number(rightCount) > 0) {
        percents[index] = Math.round(100 * Number(rightCount) / Number(leftCount));
        observed[index] = true;
      }
    }
  } };
}

function fields(raw) {
  const lines = raw.replace(/\*\*/g, '').split(/\r?\n|\s+\/\s+/).map(line => line.trim());
  return prefix => lines.find(line => prefix.test(line))?.replace(prefix, '').trim() ?? '';
}

function portion(raw) {
  const field = fields(raw);
  const beforeMeal = field(left);
  const afterMeal = field(right);
  const match = field(amount).match(/^(\d{1,3})\s*[%％]?[。.]?$/);
  const percent = match ? Number(match[1]) : NaN;
  const usable = beforeMeal && afterMeal && !/^(?:食物名稱與份量|看不清楚|無法判斷)$/.test(afterMeal)
    && !emptyText.test(beforeMeal);
  return { beforeMeal, afterMeal, percent: usable && percent <= 100 ? percent : NaN };
}

function families(description, cues) {
  return cues.filter(([, cue]) => cue.test(description)).map(([family]) => family);
}

function possibleMismatch({ beforeMeal, afterMeal }, cues = mealFamilies) {
  if (emptyText.test(afterMeal)) return null;
  const before = families(beforeMeal, cues);
  const after = families(afterMeal, cues);
  return before.length && after.length && !before.some(family => after.includes(family)) ? { before, after } : null;
}

function verifiedMismatch(candidate, raw, cues) {
  const field = fields(raw);
  if (!/^DIFFERENT[.!]?$/i.test(field(/^verdict\s*[:：]\s*/i))) return false;
  const afterMeal = field(right);
  if (remnant.test(afterMeal)) return false;
  const independent = possibleMismatch({ beforeMeal: field(left), afterMeal }, cues);
  return independent && independent.before.some(family => candidate.before.includes(family))
    && independent.after.some(family => candidate.after.includes(family));
}

function validPercent(result) {
  return Number.isInteger(result.percent) && (result.percent === 0) === emptyText.test(result.afterMeal);
}

function verifiedEmpty(raw) {
  const field = fields(raw);
  const scene = field(right);
  const seenFood = /\b(?:dumplings?|rice|noodles?|broth|soup|vegetables|meat)\b/i.test(scene)
    && !/\b(?:without|no|free of|absent)\b/i.test(scene);
  return !seenFood && /^EMPTY[.!]?$/i.test(field(/^state\s*[:：]\s*/i))
    && /\b(?:plate|bowl|dish|tray|container|box|bones?|shells?)\b/i.test(scene);
}

function weightedPortion(raw) {
  // A model can wrap a semicolon list at a newline. Only consume the
  // explicitly labelled section, never infer missing entries from a draft.
  const sections = raw.replace(/\*\*/g, '').split(/^\s*components\s*[:：]\s*/im);
  if (sections.length !== 2) return null;
  const parts = sections[1].split(/[;；\r\n]/).map(part => part.trim()).filter(Boolean);
  if (!parts.length || parts.length > 8) return null;
  let totalShare = 0;
  let weighted = 0;
  const foods = new Set();
  for (const part of parts) {
    const entry = part.match(/^([^|]{1,24})\|\s*(\d{1,3})\s*\|\s*(\d{1,3})[。.]?$/);
    if (!entry) return null;
    const [, food, shareText, remainingText] = entry;
    const share = Number(shareText);
    const remaining = Number(remainingText);
    if (share > 100 || remaining > 100 || foods.has(food.trim())) return null;
    foods.add(food.trim());
    totalShare += share;
    weighted += share * remaining;
  }
  return totalShare >= 95 && totalShare <= 105 ? weighted / totalShare : null;
}

async function pairImage(before, after, sharp) {
  const width = 510;
  const height = 480;
  const gap = 20;
  const panels = await Promise.all([before, after].map(async input => {
    const source = sharp(input, { limitInputPixels: 35_000_000 }).rotate();
    const thumbnail = await source.clone().resize(48, 48, { fit: 'fill' })
      .flatten({ background: '#ffffff' }).greyscale().raw().toBuffer();
    thumbnail.sort();
    // A blank frame cannot show either a serving or an empty plate. Ignore isolated pixels.
    const tail = Math.ceil(thumbnail.length * .02);
    if (thumbnail.at(-1 - tail) - thumbnail[tail] <= 3) return null;
    const image = await source
      .resize({ width, height, fit: 'contain', background: '#ffffff' })
      .flatten({ background: '#ffffff' }).png().toBuffer();
    return { image, highlight: thumbnail[Math.floor(.94 * thumbnail.length)] };
  }));
  if (panels.some(panel => panel === null)) return null;
  const image = await sharp({ create: { width: 2 * width + gap, height, channels: 3, background: '#ffffff' } })
    .composite([{ input: panels[0].image, left: 0, top: 0 }, { input: panels[1].image, left: width + gap, top: 0 }])
    .jpeg({ quality: 86 }).toBuffer();
  return { image: image.toString('base64'), highlights: panels.map(panel => panel.highlight) };
}

async function amountImage(before, after, paired, sharp) {
  const [first, second] = paired.highlights;
  const dark = Math.min(first, second);
  const bright = Math.max(first, second);
  // Use the original exposures for dish identity. Lift visible detail only for large exposure gaps.
  if (dark < 65 || dark >= bright * .78 || bright - dark < 30) return paired.image;
  const lift = photo => sharp(photo, { limitInputPixels: 35_000_000 }).rotate()
    .normalise({ lower: 2, upper: 98 }).jpeg({ quality: 92 }).toBuffer();
  const adjusted = first < second ? await pairImage(await lift(before), after, sharp)
    : await pairImage(before, await lift(after), sharp);
  return adjusted?.image ?? paired.image;
}

async function compareLeftover({ before, after, foods = [], sharp, model, post }) {
  const uncertain = { status: 'uncertain', remainingPercent: null };
  const paired = await pairImage(before, after, sharp);
  if (!paired) return uncertain;
  if (before.equals(after)) return { status: 'estimated', remainingPercent: 100, componentPercents: foods.map(() => 100) };

  const image = paired.image;
  const infer = async (prompt, numPredict = 155, photo = image) => {
    const reply = await post({
      model, stream: false, think: false, keep_alive: '2m',
      messages: [{ role: 'user', content: prompt, images: [photo] }],
      options: { temperature: 0, seed: 235, num_ctx: 4096, num_predict: numPredict }
    });
    return typeof reply.message?.content === 'string' ? reply.message.content : '';
  };

  let result = portion(await infer(portionPrompt));
  let candidate = possibleMismatch(result);
  let usedAlternate = false;
  if (!candidate && !validPercent(result)) {
    result = portion(await infer(alternatePortion));
    candidate = possibleMismatch(result);
    usedAlternate = true;
  }
  if (candidate) {
    if (remnant.test(result.afterMeal)) return uncertain;
    const review = await infer(verification);
    return verifiedMismatch(candidate, review) ? { status: 'different', remainingPercent: null } : uncertain;
  }
  const newMain = !remnant.test(result.afterMeal) && possibleMismatch(result, mainFamilies);
  if (newMain && verifiedMismatch(newMain, await infer(verifyDifferentMain), mainFamilies))
    return { status: 'different', remainingPercent: null };
  const knownOverall = validPercent(result);
  const singleImages = new Map();
  const singleImage = side => {
    if (!singleImages.has(side)) {
      singleImages.set(side, sharp(side === 'before' ? before : after).rotate()
        .resize(620, 620, { fit: 'inside', withoutEnlargement: true })
        .jpeg({ quality: 85 }).toBuffer().then(buffer => buffer.toString('base64')));
    }
    return singleImages.get(side);
  };

  let estimated = knownOverall ? result.percent : null;
  if (estimated === 0) {
    if (verifiedEmpty(await infer(emptyCheck)) &&
        /^EMPTY[.!]?$/i.test((await infer(remainingScene, 24, await singleImage('after'))).trim())) {
      return { status: 'estimated', remainingPercent: 0, componentPercents: foods.map(() => 0) };
    }
    estimated = null;
  }
  if (!usedAlternate && estimated >= 20 && smallAmount.test(result.afterMeal)) {
    const refined = weightedPortion(await infer(smallPortionCheck, 315));
    if (refined !== null && refined > 0 && refined <= estimated) {
      // With a single composite dish, there is no downstream item-by-item
      // reconciliation. Break large disagreements with a blinded scale check.
      if (foods.length === 1 && estimated - refined >= 15) {
        const scale = focusedPercent(await infer(
          'Compare the amount of edible food remaining on the right with the original meal on the left. Estimate occupied plate area and thickness. Ignore smears of sauce, bones, shells and utensils. Give just the percentage left, or ? if unclear.', 24));
        estimated = scale > 0 && scale < 100 ? Math.max(refined, Math.min(estimated, scale)) : refined;
      } else estimated = refined;
    }
  }
  const remainingPercent = estimated === null ? null : Math.max(5, Math.round(estimated / 5) * 5);
  if (foods.length < 2) return remainingPercent === null ? uncertain
    : { status: 'estimated', remainingPercent, componentPercents: foods.map(() => remainingPercent) };

  const componentImage = await amountImage(before, after, paired, sharp);
  const readings = [];
  for (let offset = 0; offset < foods.length; offset += componentBatchSize) {
    const batch = foods.slice(offset, offset + componentBatchSize);
    readings.push(...readComponents(await infer(componentPrompt(batch), 340, componentImage), batch));
  }
  const percents = readings.map(row => row?.percent ?? null);
  const observed = readings.map(row => row?.observed === true);
  const bonesOnly = /雞腿骨|雞骨|(?:只|僅)剩骨/.test(result.afterMeal) && !/(?:雞腿|雞)肉|咬剩的肉/.test(result.afterMeal);
  for (const [index, food] of foods.entries()) {
    if (bonesOnly && food === '雞腿') {
      percents[index] = 0;
      observed[index] = true;
    } else if (/飯|湯|飲品|豆漿|鮮乳|魚/.test(food)
        && ((percents[index] ?? 100) >= 80 || (percents[index] === 0 && readings[index]?.after.includes('碗')))) {
      const check = await infer(volumePrompt(food), 85, componentImage);
      const value = check.trim().split(/\r?\n/).at(-1)?.match(/(\d+(?:\.\d+)?)\s*[%％]/)?.[1];
      if (value !== undefined && Number(value) <= 100) percents[index] = Number(value);
    } else if (food === '白蝦' && percents[index] !== 0) {
      if (/^EMPTY_SHELLS[.!]?$/i.test((await infer(shrimpRemainsPrompt, 36, await singleImage('after'))).trim())) {
        percents[index] = 0;
        observed[index] = true;
      }
    }
  }
  if (knownOverall) await reviewLooseSides(foods, readings, percents, infer, componentImage);
  // The count and fill-level checks cover disjoint foods. Finish every check on a
  // panel before switching photos so a single GPU slot can reuse the vision tokens.
  const reviews = [
    countReview(foods, percents, observed, remainingPercent),
    containerReview(foods, percents, remainingPercent, readings)
  ].filter(Boolean);
  if (reviews.length) {
    const order = singleImages.has('after') ? ['after', 'before'] : ['before', 'after'];
    for (const side of order) {
      const photo = await singleImage(side);
      for (const task of reviews) task[side] = await infer(task.prompt, task.tokens, photo);
    }
    for (const task of reviews) task.apply(task.before, task.after);
  }
  return { status: remainingPercent === null ? 'uncertain' : 'estimated', remainingPercent,
    componentPercents: percents, observedComponents: observed };
}

// Foodnet is stateless about users. Cache only the generic image ratios inside the
// authenticated, serialized inference queue. No image, label, ticket, gram amount,
// nutrition value, account or log identifier is kept. DDM always recomputes them.
function createComparisonCache(infer, { now = () => performance.now(), ttl = 90_000, limit = 24 } = {}) {
  const { createHmac, randomBytes } = require('node:crypto');
  const secret = randomBytes(32);
  const recent = new Map();
  function expire(key, deadline) {
    setTimeout(() => {
      if (recent.get(key)?.expires === deadline) recent.delete(key);
    }, ttl).unref();
  }
  return async input => {
    const { model, foods = [], before, after } = input;
    const mac = createHmac('sha256', secret);
    mac.update(JSON.stringify([model, foods, before.length, after.length]));
    const key = mac.update(before).update(after).digest('hex');
    const time = now();
    for (const [id, entry] of recent) if (entry.expires <= time) recent.delete(id);
    const hit = recent.get(key);
    if (hit) return structuredClone(hit.ratios);

    const result = await infer(input);
    const valid = n => Number.isFinite(n) && n >= 0 && n <= 100;
    if (result.status === 'estimated' && valid(result.remainingPercent) &&
        result.componentPercents?.length === foods.length && result.componentPercents.every(valid)) {
      if (recent.size >= limit) recent.delete(recent.keys().next().value);
      const { status, remainingPercent, componentPercents, observedComponents } = result;
      const ratios = structuredClone({ status, remainingPercent, componentPercents });
      if (observedComponents) ratios.observedComponents = [...observedComponents];
      const entry = { ratios, expires: now() + ttl };
      recent.set(key, entry);
      expire(key, entry.expires);
    }
    return result;
  };
}

module.exports = { compareLeftover: createComparisonCache(compareLeftover), createComparisonCache, maxFoodItems };
