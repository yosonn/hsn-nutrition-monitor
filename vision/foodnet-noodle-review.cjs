const bowlReview = {
  schema: { type: 'object', properties: {
    category: { type: 'string' }, meat: { type: 'string' }, ingredients: { type: 'array', items: { type: 'string' } },
    noodles: { type: 'string' }, broth: { type: 'boolean' },
  }, required: ['category', 'meat', 'ingredients', 'noodles', 'broth'], additionalProperties: false },
  prompt: '照片是一份可能有肉、有麵條的臺灣餐點。請用臺灣繁體中文辨認實際看到的食物。仔細看碗內及另外的小盤。category 用具體臺灣菜名，meat 填照片中的實際肉品名稱（例如牛腱、雞腿、豬排骨、炸豬排、鴨腿，若不確定寫肉類，沒有寫空字串）。肉塊的斷面、纖維、皮與骨端比湯色和醬色重要。骨頭或筋膜本身無法判斷為禽肉。主料只列看得到的，不根據食譜補入。ingredients 逐個列出看見的食材。noodles 填實際看到的麵種，未見寫空字串，broth 在看到湯汁液面時填 true。只回 JSON。',
  maxTokens: 164, bestEffort: true,
};
const meatCutReview = {
  raw: true, bestEffort: true, maxTokens: 164,
  prompt: 'Examine the most prominent solid protein above or beside the noodles in this photograph. Describe its visible shape, crust or skin, muscle and any bone in one sentence. Classify the main protein independently of the sauce, broth color and garnishes. Then answer with just one of these words on the last line: BEEF (shank/brisket or beef short rib), CHICKEN (poultry drumstick or cut-up chicken joints with thin skin), PORK_RIB (short chopped pork ribs, possibly deep-fried), PORK_CHOP (flat separate cutlet), DUCK (longer flatter duck leg or duck slices with skin and fat), UNSURE (none or not enough visible evidence).',
};
const choppedLegReview = {
  raw: true, bestEffort: true, maxTokens: 164,
  prompt: 'Inspect EACH visible solid piece by the rim and on top of the noodles. Ignore shiitake mushroom caps, egg, tofu, vegetables and broth. On a pale piece inspect for thin wrinkled skin attached to a bend or rounded joint with a small long bone (CHICKEN); a flat sawn cross section, short parallel rib bones or thick grainy fry coating (PORK_RIB), a single flattened broad cooked chop (PORK_CHOP), a slab or several slices of solid shank or brisket with coarse continuous grain or a ring of tendon, or a large beef short rib (BEEF), or a flattened dark leg or slices with a separate fat band (DUCK). Pieces can be chopped; inspect the surfaces actually visible. If you cannot distinguish, use UNSURE. Write one sentence of evidence, then one option only at the end.',
};
const bowlCutReview = {
  schema: { type: 'object', properties: {
    cut: { type: 'string', enum: ['beef_muscle', 'crispy_ribs', 'bare_ribs', 'flat_cutlet', 'poultry_joint', 'duck_skin', 'ground', 'unknown'] },
    surface: { type: 'string' }, pieces: { type: 'string' },
  }, required: ['cut', 'surface', 'pieces'], additionalProperties: false },
  prompt: 'Look at the biggest distinct solid meat pieces inside the bowl. Do not infer from broth color, country, noodles, menu or prior dish labels. Inspect uncoated cut faces for tight continuous pale or dark grain, rough separated long fibers and a pale seam of tendon/fat (beef_muscle). Inspect the perimeter for a coarse continuous bubbled or craggy fried crust wrapping around several separate compact chopped lumps with a squared cross section or hard pale rib ends (crispy_ribs), or directly exposed short squared rib bones (bare_ribs). Ground is separate tiny irregular granules with no large closed contours, not a craggy coat over distinct big chunks. A flat_cutlet is a single large flat slab under breading. A poultry_joint needs thin attached skin on a rounded rounded joint, knuckle or fine shaft. Duck_skin requires thin flat dark slices with a separate continuous fat band. If unsure use unknown. Describe surfaces and the number and shapes of the actual solid pieces in two short phrases. Return JSON only.',
  maxTokens: 171, bestEffort: true,
};
const noodlePreparationReview = {
  raw: true, bestEffort: true, maxTokens: 171,
  prompt: '這碗湯麵最上層的主肉是臺灣小吃常見的紅滷牛腱／清燉牛肉、蒸過的排骨酥、單片炸排骨、雞腿切塊，或是散開的肉燥？先看每一塊肉本身，咬合的紅褐結殼和肉纖維是不同的，排骨酥是多段鋸切短排裹粉炸好才放進湯，所以不一定有乾燥麵衣或看得到骨頭。滷牛肉的切面則有纖維方向，有時一面看出筋膜筋環。只說你在照片實際看到的切面和形狀，不以顏色判定。說完一短句後另起一行，選「牛肉」「排骨酥」「炸豬排」「雞肉」「肉燥」「不確定」。',
};

const meatRules = [
  { species: 'beef', label: '牛肉', words: /牛肉|牛腱|牛腩|牛排|牛小排|牛肋|牛筋|牛骨/ },
  { species: 'chicken', label: '雞腿', words: /雞腿(?!菇)|棒棒腿|棒腿/ },
  { species: 'chicken', label: '雞肉', words: /雞肉|雞湯|雞塊|雞排|雞胸/ },
  { species: 'pork', label: '豬排骨', words: /排骨|豬肋/ },
  { species: 'pork', label: '豬排', words: /豬排/ },
  { species: 'pork', label: '豬五花', words: /豬五花|豬腩肉|五花肉|三層肉/ },
  { species: 'pork', label: '豬肉', words: /豬肉|豬骨|紅燒肉|肉燥|肉羹/ },
  { species: 'duck', label: '鴨腿', words: /鴨腿/ },
  { species: 'duck', label: '鴨肉', words: /鴨肉|鴨胸|燒鴨|烤鴨/ },
];
const meat = item => meatRules.find(rule => rule.words.test(item));
const unknownMeat = '肉類（種類未明）';
const disputed = item => /^(?:帶骨)?禽肉(?:塊|片)?$|^(?:肉|肉類|肉塊|帶骨肉|帶骨鴨腿)$/.test(item);
const {noodleWord,riceVermicelli} = require('./foodnet-staples.cjs');
const brothWord = /高湯|湯汁|湯底|湯頭|清湯|^湯$/;

function needsNoodleReview({ category, ingredients }) {
  const title = meat(category);
  const kinds = new Set(ingredients.map(item => meat(item)?.species).filter(Boolean));
  if (kinds.size > 1 || /飯|便當|沙拉|三明治|水餃/.test(category)) return false;
  const hasNoodles = ingredients.some(item => noodleWord.test(item));
  const possiblePorkChopCombo = title?.label === '豬排' && ingredients.some(disputed);
  const isNoodleMeal = hasNoodles || noodleWord.test(category) || (title?.species === 'beef' && category.includes('湯')) || possiblePorkChopCombo;
  // A generic placeholder in an otherwise unnamed noodle dish is a
  // conflict in its own right. Do not skip the cut and container review.
  const unresolved = hasNoodles && ingredients.some(item => /^(?:帶骨)?禽肉(?:塊|片)?$/.test(item));
  return isNoodleMeal && (title || kinds.size || unresolved) && (ingredients.some(disputed) || !title || !kinds.has(title.species)
    || !hasNoodles || !noodleWord.test(category));
}

function readMeatCut(text, proposed) {
  const ending = text?.match(/\b(BEEF|CHICKEN|PORK_RIB|PORK_CHOP|DUCK)\b[.\s*_]*$/i);
  if (!ending) return null;
  const evidence = text.slice(0, ending.index);
  switch (ending[1].toUpperCase()) {
    case 'CHICKEN':
      if (/drumstick|(?:rounded|narrow) joint|bone attachment|small (?:long )?bone|skin-coated.*leg/i.test(evidence)) return meat('雞腿');
      if (/wrinkled.*pale|pale.*wrinkled/i.test(evidence) && /joint|bend|bone/i.test(evidence)) return meat('雞腿');
      if (/chicken/i.test(evidence) && /pale|fibrous|plump/i.test(evidence)) return meat('雞肉');
      return null;
    case 'DUCK':
      return /duck/i.test(evidence) && /leg|flat|fat band|skin/i.test(evidence) ? meat('鴨腿') : null;
    case 'PORK_RIB':
      return /rib|cut bone|cross-cut|crispy/i.test(evidence) &&
        !/likely pork or beef|not clearly identifiable/i.test(evidence) ? meat('豬排骨') : null;
    case 'PORK_CHOP':
      if (proposed?.label === '豬五花' && /\bslice\b/i.test(evidence) && /\bpork\b/i.test(evidence) &&
          /no (?:visible )?bone|boneless|without (?:a )?bone/i.test(evidence)) return proposed;
      return /flattened|flat|cutlet/i.test(evidence) && /crust|breaded|deep.fried|crispy/i.test(evidence) ? meat('豬排') : null;
    case 'BEEF':
      return /meat|muscle|tendon|rib|beef/i.test(evidence) && /fibrous|grain|fiber|tendon|brisket|shank/i.test(evidence) &&
        !/pork or beef|insufficient|indistinct/i.test(evidence) ? meat('牛肉') : null;
  }
}

function noodleName(item) {
  if (!noodleWord.test(item)) return null;
  return ['麵線', '米粉', '冬粉'].find(name => name==='米粉'?riceVermicelli.test(item):item.includes(name)) ?? '麵條';
}

async function reviewConflictingCuts(reviewPhoto, prior, proposed, visibleName, oppositeView) {
  const shape = await reviewPhoto(bowlCutReview);
  const surface = shape?.surface ?? '';
  const pieces = shape?.pieces ?? '';
  const species = new Set([prior?.species, proposed?.species]);
  if (shape?.cut === 'beef_muscle' && species.has('beef') && /continuous grain|continuous muscle|tendon seam/i.test(surface)
      && /pieces|chunks|slices/i.test(pieces) && !/pork or beef|unidentifiable/i.test(surface)) return meat('牛肉');
  if ((shape?.cut === 'crispy_ribs' || shape?.cut === 'bare_ribs') && species.has('pork')
      && /rib ends|rib bone|squared cross section/i.test(surface) && /chunks|lumps|pieces/i.test(pieces)) return meat('豬排骨');
  if (shape?.cut === 'flat_cutlet' && proposed?.label === '豬排' && /seared|visible grain/i.test(surface)
      && /single slab|single piece|flat slice/i.test(pieces)) return meat('豬肉');

  if (proposed?.species !== 'pork' || !/肉燥|豬肉末/.test(visibleName)) return null;
  const preparation = await reviewPhoto(noodlePreparationReview, await oppositeView?.());
  if (/\n+肉燥[。\s]*$/.test(preparation ?? '') && /不規則塊狀|表面有|纖維方向|肉末/.test(preparation))
    return meat('豬肉');
  return null;
}

// A small side bowl in a multi-dish photograph must not get to rename the
// entire meal. Require both full-scene readings to agree on a non-noodle
// main course. This does not import extra garnishes from a speculative pass.
const sharedPot = /(?:火|麻辣|涮涮|鴛鴦|昆布|豆腐|泡菜|海鮮|酸菜|番茄|牛奶|壽喜|石頭|藥膳|沙茶|羊肉|酸白菜|蔬菜|雞肉)鍋(?!貼|巴)|鍋物/;
function sharedDish(first, second) {
  if (!first || !second || noodleWord.test(first) || noodleWord.test(second)) return false;
  const families = [/壽司/, sharedPot, /定食/, /烤肉|燒肉/, /拼盤/, /合菜/, /餐盒|便當/];
  return families.some(f => f.test(first) && f.test(second));
}

function nonMeatCut(raw, original, review, heads) {
  if (!heads?.length || !raw || !/\bUNSURE[.\s*_]*$/i.test(raw)) return false;
  if (!/(?:no (?:visible )?bone|without (?:any )?(?:visible )?(?:bone|muscle)|no (?:visible )?muscle)/i.test(raw)
      || /possibly|might|pork|beef|chicken|duck|lamb|drumstick|meatball|probably/i.test(raw)) return false;
  if (heads.some(h => (h.stats?.[48]?.score ?? 1) >= .30)) return false;
  const alternatives = [
    [/\btofu\b/i, /豆腐/, 68],
    [/\bfish\b/i, /(?<!魷|墨|章|鮑)魚(?!丸|板|香|露)/, 54]
  ];
  return alternatives.some(([description, food, id]) => description.test(raw)
    && original.some(x => food.test(x)) && review.some(x => food.test(x))
    && heads.filter(h => h.stats?.[id]?.score >= .5 && h.stats[id].area >= 5).length >= 2);
}

// A long guess about seasoning can exhaust the bowl review. Do not parse a
// prefix as a valid answer. Retry only a disputed cut in a single noodle dish
// without sending the prior title or a guessed species to the verifier.
const shortBowl = {
  schema:{type:'object', properties:{
    meat:{type:'string',enum:['牛肉','雞腿','雞肉','豬排骨','豬排','豬肉','鴨腿','鴨肉','不明','無']},
    noodles:{type:'boolean'}},required:['meat','noodles'],additionalProperties:false},
  prompt:'依畫面判斷主碗最明顯的肉塊是哪一類。看形狀、骨頭和斷面，不用湯色或背景猜。看不清填不明，沒有肉填無。看見麵條時 noodles 才為 true。',
  maxTokens:40,bestEffort:true
};
function singleConflict(dish){
  const title=meat(dish.category);
  return title && noodleWord.test(dish.category) && !/配|拼|雙|套餐|鍋|兩|炒飯|素食|素肉|素雞|素鴨/.test(dish.category) &&
    dish.ingredients.some(x=>noodleWord.test(x)) && dish.ingredients.filter(disputed).length===1 &&
    !dish.ingredients.some(x=>meat(x)||/海鮮|蝦|魚|素肉|素雞|素鴨|植物肉|仿肉|素牛/.test(x));
}
function resolveShort(dish,check,grid){
  if(!check || check.noodles!==true || !shortBowl.schema.properties.meat.enum.includes(check.meat)) return dish;
  const prior=meat(dish.category),cut=meat(check.meat);
  if(!prior||!singleConflict(dish))return dish;
  // When the title and the broad protein disagree, a complete but uncertain
  // second opinion and very little support for poultry can only lower
  // specificity. Keep the original title for restrictions and review.
  if(['不明','無'].includes(check.meat) && !/chicken|duck/.test(prior.species) &&
    grid?.length===3 && grid.every(h=>h.stats?.[48]?.score<.22) &&
    dish.ingredients.some(x=>/禽肉/.test(x)))
    return {...dish,ingredients:dish.ingredients.map(x=>disputed(x)?unknownMeat:x)};
  if(!cut||cut.species!==prior.species)return dish;
  const isBird=/chicken|duck/.test(cut.species);
  if (!isBird && (!grid?.length || grid.filter(h=>h.stats?.[48]?.score<.32).length<2)) return dish;
  // Never upgrade a broad chicken/pork identification to a particular cut unless both views agreed.
  const label=cut.label===prior.label ? cut.label : ({chicken:'雞肉',duck:'鴨肉',beef:'牛肉',pork:'豬肉'})[prior.species];
  if(!label)return dish;
  return {...dish,ingredients:dish.ingredients.map(item=>disputed(item)?label:item)};
}

async function reviewNoodleMeat(prediction, reviewPhoto, taiwanTerm, oppositeView, grid) {
  if (!needsNoodleReview(prediction)) return prediction;
  const canRecover=grid?.length && singleConflict(prediction);
  const bowl = await reviewPhoto(canRecover ? {...bowlReview,reportLimit:true} : bowlReview);
  if(canRecover && bowl?.outputLimit===true)
    return resolveShort(prediction,await reviewPhoto(shortBowl),grid);
  if (!bowl || typeof bowl.meat !== 'string' || !Array.isArray(bowl.ingredients)) return prediction;

  const visibleName = taiwanTerm(bowl.meat);
  const proposed = /[骨湯]$/.test(visibleName) && !visibleName.endsWith('排骨') ? null : meat(visibleName);
  const prior = meat(prediction.category);
  const bowlFoods = bowl.ingredients.map(taiwanTerm);
  const separate = !!grid?.length && sharedDish(prediction.category, typeof bowl.category==='string' ? taiwanTerm(bowl.category) : '');
  const precise = prediction.ingredients.find(item => /^(?:烏龍麵|蕎麥麵|泡麵|意麵|拉麵|刀削麵|米粉|冬粉|麵線)$/.test(item)
    && (bowlFoods.includes(item) || taiwanTerm(bowl.noodles) === item));
  const candidateStaple = (separate ? precise : undefined) ?? [...prediction.ingredients, ...bowlFoods, taiwanTerm(bowl.noodles)].map(noodleName).find(Boolean)
    ?? noodleName(prediction.category);
  // A tentative single 麵 in a list of shared plates does not outweigh
  // two non-noodle titles, an independent negative view and all patch heads.
  const rejectedStaple = separate && sharedPot.test(prediction.category) && prediction.stapleUnclear &&
    candidateStaple==='麵條' && prediction.ingredients.length>=5 &&
    prediction.ingredients.filter(f=>noodleWord.test(f)).every(f=>/^(?:麵|麵條)$/.test(f)) &&
    !bowlFoods.some(f=>noodleWord.test(f)) && !taiwanTerm(bowl.noodles) &&
    grid.length>=3 && grid.every(h=>h.stats?.[65]?.area===0 && h.stats[65].score<.10);
  const staple = rejectedStaple ? null : candidateStaple;
  const hasConflict = proposed?.species !== prior?.species || prior?.species === 'duck';
  let main = proposed, observed = '';
  if (hasConflict || !main) {
    const species = proposed?.species ?? prior?.species;
    const likelyPoultry = species === 'duck' || species === 'chicken';
    observed = await reviewPhoto(likelyPoultry ? choppedLegReview : meatCutReview);
    const cut = readMeatCut(observed, proposed);
    if (cut && (cut.species === proposed?.species || cut.species === prior?.species ||
        (likelyPoultry && cut.label === '雞腿'))) main = cut;
    else if (!proposed || proposed.species !== prior?.species || proposed.species === 'duck') main = null;
    if (!main && staple && prior?.species === 'beef' && proposed?.species === 'pork')
      main = await reviewConflictingCuts(reviewPhoto, prior, proposed, visibleName, oppositeView);
  }
  if (main?.label === '豬肉' && prior?.label === '豬排骨') {
    const cut = readMeatCut(await reviewPhoto(meatCutReview));
    if (cut?.species === 'pork') main = cut;
  }

  const isSide = item => item && !meat(item) && !disputed(item) && !noodleWord.test(item) && !brothWord.test(item);
  const firstSides = prediction.ingredients.filter(isSide);
  const sides = firstSides.length ? firstSides : bowlFoods.filter(isSide);
  const broth = bowl.broth === true || prediction.ingredients.some(item => brothWord.test(item));
  const hasMeat = visibleName || prediction.ingredients.some(item => meat(item) || disputed(item));
  // A low-confidence poultry placeholder can be a block of tofu. Require
  // an independent cut description, the second full-bowl reading *and* patch
  // support. Never erase a positively identified meat or a second protein.
  const misread = !main && !prior && !visibleName.trim() && !prediction.ingredients.some(meat)
    && prediction.ingredients.filter(disputed).length===1 && prediction.ingredients.includes('帶骨禽肉')
    && !bowlFoods.some(x=>meat(x)||disputed(x)||/肉|禽|骨|火腿|培根|雞|鴨|豬|牛/.test(x))
    && nonMeatCut(observed, prediction.ingredients, bowlFoods, grid);
  const protein = main?.label ?? (hasMeat && !misread ? unknownMeat : null);
  const ingredients = [...new Set([staple, protein, ...sides, broth ? '高湯' : null].filter(Boolean))].slice(0, 16);
  if (!ingredients.length) return prediction;
  const title = main?.label === '豬排骨' ? '排骨' : main?.label;
  const noodleSuffix = staple === '麵條' ? (broth && main?.species !== 'beef' ? '湯麵' : '麵') : staple;
  const category = separate ? prediction.category : title ? title + (noodleSuffix ?? (broth ? '湯' : ''))
    : staple ? (broth ? '湯麵' : '麵食') : '湯品';
  return { ...prediction, category, ingredients, stapleUnclear: prediction.stapleUnclear && !staple };
}

module.exports = { reviewNoodleMeat, unknownMeat };
