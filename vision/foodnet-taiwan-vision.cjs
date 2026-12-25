const { reviewNoodleMeat, unknownMeat } = require('./foodnet-noodle-review.cjs');
const { reviewEggIngredients, reviewPaleIngredient } = require('./foodnet-egg-review.cjs');
const { reviewSoup } = require('./foodnet-soup-review.cjs');

const schema = {
  type: 'object',
  properties: {
    category: { type: 'string', description: '具體臺灣菜名，反映明顯組合，不使用主食、主菜等角色名稱' },
    ingredients: { type: 'array', items: { type: 'string' }, description: '肉、蛋、可見主食和配料等各自的食物名稱' },
    stapleUnclear: { type: 'boolean', description: '照片中明明有疑似主食，但其類型或是否存在仍不確定' },
    estimatedWeightG: { type: ['integer', 'null'], description: '畫面中這份食物的可食用部分約幾公克。看不清份量時填 null' },
  },
  required: ['category', 'ingredients', 'stapleUnclear', 'estimatedWeightG'],
};

const systemPrompt = `你是臺灣的飲食照片標註員。請用臺灣繁體中文辨認照片中的食物。熟食、生鮮水果、飲品和單一食材都應辨認。
先逐區看清容器裡的可食物：底層主食、中央主菜、外圍配菜。再根據看得到的組合命名。category 填具體菜名，不能填「主食」「主菜」等分類詞。ingredients 依主食、肉魚蛋、配菜順序，分開列出能確認的食物。同一塊連骨切件只列一次，不能把同一隻腿的切件另寫成胸肉。看不出菜種時用「青菜」「菇類」等較可靠的名稱。
湯裡也要看主食：連續彎折、堆疊的條帶是麵的線索；規則立方且每塊輪廓分開才像豆腐。品種依肉塊形狀、骨節、斷面與脂肪層判別。帶骨棒腿常見粗圓的下段鼓起、骨頭由窄端露出；窄扁的長腿、薄深色肉搭明顯皮下脂肪層才支持鴨。油亮焦糖色的皮在兩者皆可見，不能單憑顏色說成鴨肉。只看見模糊部位時用「帶骨禽肉」等通用名，勿用食譜猜測看不見的成分。
用鮭魚、番茄、小黃瓜、酪梨等臺灣用語。estimatedWeightG 依畫面可見的份數、相對於餐具或容器的大小，粗估整份可食部分的公克數，四捨五入到約 5 至 10 公克。排除碗盤、骨頭、殼、果皮等不可食部分。辨認不出份數、畫面裁切太多或無從粗估時填 null。勿固定使用一個份量或猜營養值。無可見食物時回空值及空陣列。只輸出 JSON。`;

const firstPass = '辨認畫面中可見的餐點或單品，列出實際看到的食物。若有主食也要列出。';
const reviewPass = '請從頭觀察食物的形狀與組合，說出具體菜名和看得見的食材。注意湯中或被肉遮住的主食。';
const unidentifiedPass = '確認是否有可見的食物或獨立飲品。若只有盤子、杯子、餐具或印花，category 填空字串、ingredients 填空陣列，重量填 null，stapleUnclear 填 false。';
const compactPass = '只看碗盤或杯內的食物。如果有吃的，給出餐名與最多八種有把握的食材，同樣的食材只能列一次。重量無從判斷時填 null。沒有可見食物時，category 填空字串，ingredients 填空陣列，estimatedWeightG 填 null，stapleUnclear 填 false。';
const sceneReview = {
  schema: { type: 'object', properties: {
    scene: { type: 'string', enum: ['soup', 'hotpot', 'none'] },
    meat: { type: 'string', enum: ['slices', 'chunks', 'none'] },
    side: { type: 'string', enum: ['garlic', 'greens', 'tofu', 'none'] },
  }, required: ['scene', 'meat', 'side'], additionalProperties: false },
  prompt: 'Inspect only obvious visual structures in serving containers. If a visible liquid surface contains clearly served food, mark soup. If a cooking pot has liquid and separate trays of raw food for dipping on the same table, mark hotpot. An empty container, shiny plate, condiment packet, reflection or unrelated scene is none. For meat, report slices only for clearly layered thin raw meat in a tray, chunks for solid irregular cut meat pieces inside broth, or none otherwise. In side mark garlic only for distinct tapered, uneven curved cloves with ridges, greens for a clear cluster of leaves, tofu for visibly separate pale blocks with flat cut edges, or none. Leave details out when unsure. Return JSON only.',
  maxTokens: 171, bestEffort: true,
};
const beverageTypes = {
  beer: ['啤酒', 'beer_foam', 'label'],
  alcohol_free_beer: ['無酒精啤酒', 'label'],
  red_wine: ['紅酒', 'wine_bottle', 'label'],
  white_wine: ['白葡萄酒', 'wine_bottle', 'label'],
  alcohol_free_wine: ['無酒精葡萄酒', 'label'],
  coffee: ['咖啡', 'coffee_setting', 'label'],
  black_coffee: ['黑咖啡', 'coffee_setting', 'label'],
  milk: ['牛奶', 'label'],
  soy_milk: ['豆漿', 'label'],
  orange_juice: ['柳橙汁', 'matching_fruit', 'label'],
  grapefruit_juice: ['葡萄柚汁', 'matching_fruit', 'label'],
  apple_juice: ['蘋果汁', 'matching_fruit', 'label'],
  grape_juice: ['葡萄汁', 'label'],
  tea: ['茶', 'tea_leaves', 'label'],
};
const unidentifiedBeverage = '飲品（種類未明）';
const standaloneBeverageReview = {
  schema: {
    type: 'object', properties: {
      scene: { type: 'string', enum: ['served', 'package', 'none'] },
      beverage: { type: 'string', enum: [...Object.keys(beverageTypes), 'unknown'] },
      evidence: { type: 'string', enum: ['label', 'beer_foam', 'wine_bottle', 'coffee_setting', 'matching_fruit', 'tea_leaves', 'color_only', 'none'] },
      labelText: { type: 'string', maxLength: 120 },
    }, required: ['scene', 'beverage', 'evidence', 'labelText'], additionalProperties: false,
  },
  prompt: 'Inspect the photographed drink, including any sealed carton, bottle or portion cups. Return scene package if there is only retail packaging, even if the liquid inside the bottle is visible; served requires a separate cup or glass with actual liquid. Use none for empty vessels, reflection or a drawing. For labelText copy readable product-description or alcohol-status words in their original language, including small text on the front or side. A brand or flavor alone is not a product description. Leave unreadable words blank. Bottle shape and color cannot distinguish juice, alcohol-free drinks and wine. Red or white wine without words needs a wine bottle plus a filled wine glass. Milk, soy milk, grape juice and alcohol-free beer or wine require legible product text. A deep gold drink with thick foam in a beer glass supports beer. Plain dark coffee in a coffee cup with no milk supports black coffee. Cut identifiable fruit next to a glass can help identify orange, grapefruit or apple juice. Unlabelled off-white liquid or a lone glass of red liquid is unknown. Return JSON.',
  maxTokens: 183, bestEffort: true,
};
const beverageLabelReview = {
  schema: { type: 'object', properties: {
    labelText: { type: 'string', maxLength: 120 },
    package: { type: 'boolean' },
  }, required: ['labelText', 'package'], additionalProperties: false },
  prompt: 'Read the SMALL print of the product label in the photo. Transcribe only the words specifying the beverage (or its main supposed ingredient in the same line as the product name) and whether it is alcoholic. Read multiple relevant lines and join them with spaces. Skip big logos, brand, decorative flavor and numbers that do not describe alcohol. Include any printed qualifiers like soy, non-alcoholic or grape juice. Copy exact script and words, do not translate or guess. Return empty labelText if unreadable. Set package true when the only drink is in retail packaging, even when liquid can be seen through the glass bottle. Return JSON.',
  maxTokens: 144, bestEffort: true,
};
const poultrySchema = {
  type: 'object',
  properties: {
    silhouette: { type: 'string' }, cut: { type: 'string' },
    protein: { type: 'string', enum: ['chicken', 'duck', 'pork', 'other', 'uncertain'] },
  },
  required: ['silhouette', 'cut', 'protein'],
};
const poultryReview = {
  schema: poultrySchema,
  prompt: 'Identify the main cooked poultry piece. Start with its actual visible shape and what can be seen of the joint. A full plump drumstick with a bulbous meat end tapering to a narrow leg joint supports chicken even if uncut. A thin, flatter, elongated leg, or dark thin slices with a thick fat band under the skin, supports duck. Bone shape and joint anatomy matter more than browned skin. Say uncertain if the visible shape does not distinguish the two species. Avoid repeating possible alternatives as evidence. Return JSON only.',
  maxTokens: 160, bestEffort: true,
};
const croppedLegReview = {
  schema: poultrySchema,
  prompt: 'Identify the cooked main protein from visual evidence. Describe only the visible silhouette and cut first. Check whether a compact club-shaped drumstick has a long exposed thin bone on one end and a large, meaty, rounded base. Check whether the cut meat is pale white or dense and dark. Check whether there is a continuous, thick white subcutaneous fat strip, a flat wedge of breast, or clear pork chop structure. Poultry species are often indistinguishable from the color of the cooked skin. A clear rounded drumstick with a thin exposed bone and a pale, thick cut is evidence for chicken. Use uncertain if there is not enough independent evidence. Do not use the rice, container, side dishes, dark skin, or regional assumptions to identify the species. Return JSON only.',
  maxTokens: 200, bestEffort: true,
};
const soupReview = {
  schema: { type: 'object', properties: { staple: { type: 'string', enum: ['米粉', '冬粉', '麵條', '不確定'] } },
    required: ['staple'], additionalProperties: false },
  prompt: '只覆核湯中的長條主食。很細、白、不透明、許多無規則細絲聚在一起較像米粉；透光、滑順的圓長條較像冬粉；明顯較粗或扁寬的是麵條。看不清請填不確定。勿參考預想菜名，只回 JSON。',
};
const plateReview = {
  schema: { type: 'object', properties: {
    staple: { type: 'string', enum: ['蛋餅', '蛋捲', '不確定'] },
    drink: { type: 'string', enum: ['有獨立飲品', '沒有獨立飲品'] },
    wrapper: { type: 'boolean' },
  }, required: ['staple', 'drink', 'wrapper'], additionalProperties: false },
  prompt: '查看盤上的食物邊緣或切面。薄麵皮把餡包起來、切成並排的幾段，是臺灣蛋餅的外觀，wrapper 填 true。純蛋捲起沒有外層麵皮是蛋捲。蚵仔煎是一片攤開的軟煎餅，沒有麵皮包餡的切段。切面看不清請填不確定。若旁邊有明顯盛液體的杯子或有封膜的外帶飲料杯，也回報有獨立飲品。勿猜飲品配方。只回 JSON。',
};
const presence = { type: 'string', enum: ['present', 'absent', 'unclear'] };
const visualEvidence = (...checks) => ({ type: 'object', properties: {
  ...Object.fromEntries(checks.map(check => [check, presence])), evidence: { type: 'string' },
}, required: [...checks, 'evidence'], additionalProperties: false });
const visibleParts = (...names) => ({ type: 'object', properties: Object.fromEntries(names.map(name => [name, {
  type: 'object', properties: { state: presence, feature: { type: 'string' } },
  required: ['state', 'feature'], additionalProperties: false,
}])), required: names, additionalProperties: false });
const choppedPoultryReview = {
  schema: visibleParts('paleStrands', 'poultryJoint', 'layeredSlices'),
  prompt: 'Look at the visible cooked protein up close and describe its structure without naming a dish. paleStrands is pale shredded or pulled flesh with many thin fibrous strips and irregular ends, not dark flat meat. poultryJoint is a compact rounded bony joint attached to pale fibrous meat, not glare or dark cooked skin. layeredSlices is several broad dense dark meat slices with a separate thin skin and visible fat band; sauce or color alone do not count. If a property is present give its shape and where you see it. Check each independently; use absent or unclear when the shape is not visible. JSON only.',
  maxTokens: 210, bestEffort: true,
};
const shreddedPoultryReview = {
  schema: { type: 'object', properties: { skinAttached: presence, hasTornFibers: presence, surface: { type: 'string' } },
    required: ['skinAttached', 'hasTornFibers', 'surface'], additionalProperties: false },
  prompt: 'Look at the texture of the meat pieces on the rice. Does a continuous dark glossy flat skin remain attached across two wide, smooth knife-cut faces? Check this before looking for numerous separate ragged strands exposing broken fibers. Skin on a slice counts even if the flesh is pale. Ignore sauce reflections, loose garnish, and off-plate food. Describe the actual cut, color and location in under 15 words. Return JSON.',
  maxTokens: 105, bestEffort: true,
};
const meatReview = {
  schema: visualEvidence('visiblePorkBone', 'separatePoultry'),
  prompt: 'Inspect the visible food for two independent facts. visiblePorkBone needs a distinct hard exposed rib, joint, or bone cross-section attached to pork. Fat bands, cartilage sheen, and sauce reflections are not exposed bone. separatePoultry needs its own independently visible chicken or duck piece, with a recognizable drumstick, poultry skin, or distinct fibrous cut. Fish skin, tofu blocks and small pieces of minced meat do not count. Use present, absent, or unclear. Briefly describe the specific visible finding. Return JSON only.',
  maxTokens: 120, bestEffort: true,
};
const tofuReview = {
  schema: visualEvidence('tofu'),
  prompt: 'Verify only independently visible tofu. Look for separate blocks with flat faces, edges or a bean curd cross-section. Curving strands, folded noodles, fat, egg white and highlights in soup are not tofu. Use present only for a visible distinct block, absent if not seen, unclear if obscured. Explain the shape and location briefly. Return JSON only.',
  maxTokens: 120, bestEffort: true,
};
const eggReview = {
  schema: visualEvidence('egg'),
  prompt: 'Inspect the image for visible cooked egg. Look for a distinct egg white and yolk, softly folded curds, or opaque golden egg with fine irregular cooked texture. Translucent tapioca batter, uniform dough, sauce, and fried crust do not establish egg. Use present only with an identifiable visible egg region, unclear if obscured, absent if missing. Describe the finding and location briefly. Return JSON only.',
  maxTokens: 120, bestEffort: true,
};
const vegetableEvidence = { type: 'object', properties: {
  presence,
  color: { type: 'string', enum: ['orange', 'dark green', 'pale green', 'green', 'other', 'none'] },
  evidence: { type: 'string' },
}, required: ['presence', 'color', 'evidence'], additionalProperties: false };
const vegetableReview = {
  schema: { type: 'object', properties: {
    carrot: vegetableEvidence, cucumber: vegetableEvidence, broccoli: vegetableEvidence, otherLeafyGreens: presence,
  }, required: ['carrot', 'cucumber', 'broccoli', 'otherLeafyGreens'], additionalProperties: false },
  prompt: '只核對照片中的配菜，逐格獨立判斷。紅蘿蔔是實心橘色、圓切面或楔狀塊，區分帶硬皮的南瓜與中空甜椒。小黃瓜須看到深綠外皮配淺色水潤帶籽中心，綠色菜葉或四季豆不算，且可能和紅蘿蔔同時存在。青花菜有密集綠色花蕾與分枝菜梗。otherLeafyGreens 填是否另有葉菜。顏色與輪廓都支持才標 present，未見為 absent，模糊為 unclear。用幾個字填寫實際看到的形狀，只輸出 JSON。',
  maxTokens: 200, bestEffort: true,
};
const mixedProduceReview = {
  schema: visibleParts('warmBellPepper', 'carrot', 'cucumber'),
  prompt: 'Examine only three visible vegetables. warmBellPepper is a red, orange, or yellow glossy curved pepper wall or ribbon with a hollow concave inner face or exposed pale rib. A solid carrot baton, solid squash wedge, seedy tomato, green pepper or whole slender chilli does not count; they can coexist. For carrot find a solid orange baton, disk, cube or shaved slice with a uniform interior, separate from hollow pepper, squash rind or citrus flesh. For cucumber find a pale watery cut face with seeds and attached green skin. For each present item state its actual color, shape and location in a few words. Use absent if not seen, unclear if obscured. JSON only.',
  maxTokens: 220, bestEffort: true,
};
const saladProteinShapeReview = {
  schema: {
    type: 'object', properties: {
      detail: { type: 'string' },
      shape: { type: 'string', enum: ['tapered_fillet', 'thick_fish_or_skin', 'fish_flakes', 'loose_granules',
        'pressed_granular_patty', 'continuous_meat_cut', 'mushroom_cap_or_gills', 'none', 'unknown'] },
      kind: { type: 'string', enum: ['anchovy', 'sardine', 'tuna', 'fish', 'ground_beef', 'ground_pork', 'ground_meat',
        'beef_cut', 'chicken', 'pork_cut', 'mushroom', 'none', 'unknown'] },
    }, required: ['detail', 'shape', 'kind'], additionalProperties: false,
  },
  prompt: 'Look closely at the main solid topping among the vegetables. Describe its actual edge and internal texture in under 15 words. Small fish can be thin split fillets with a tapered end, reflective skin traces or fine parallel flakes and a narrow central seam. Sardines tend to be thick-bodied with broad silver skin; tuna can flake into pale chunky flakes. Ground meat shows small irregular agglomerated granules even when pressed into a single patty. Look along any exposed edge under a pale topping. An intact chicken, steak, or pork cut has continuous fibers; mushrooms can have rounded cap edges or gills. Do not infer by brown color, dressing, or the vegetables. Select the observed shape before naming the food. If the kind of fish or ground meat is unclear, use the generic form. Only JSON.',
  maxTokens: 180, bestEffort: true,
};
const saladFishSpeciesReview = {
  schema: { type: 'object', properties: { appearance: { type: 'string', maxLength: 105 },
    label: { type: 'string', enum: ['anchovy', 'sardine', 'herring', 'tuna', 'small_fish', 'other_fish', 'meat', 'unknown'] } },
    required: ['appearance', 'label'], additionalProperties: false },
  prompt: 'Identify the elongated or flattened protein on the plate. First describe its visible width, taper, skin or center seam. Slim flat split fillets with narrow ends and a lengthwise seam suggest anchovies. Stockier whole fish or thick fillets with broad skin favor sardines or herring. Tough cuts of meat show continuous muscle and lack a split fish contour. A close skin sheen by itself is insufficient. Treat shape and appearance independently of the salad, use small_fish when species is unclear, and do not call a pale fibrous meat cut fish without distinct fish features. Only JSON.',
  maxTokens: 160, bestEffort: true,
};
const smallFishLabelReview = {
  schema: { type: 'object', properties: { appearance: { type: 'string', maxLength: 105 },
    label: { type: 'string', maxLength: 105 } }, required: ['appearance', 'label'], additionalProperties: false },
  prompt: 'Name the most likely fish or meat among the vegetables. For dark brown pieces look at the silhouette, underside if exposed, and taper before judging color. Is each piece a thin pointed or split oily fish fillet, a broad thick fish fillet, or a solid cut with bone or fibers? Fish can be cooked dark brown. Describe the evidence actually visible in a few words, then give the most specific single accurate label, generic when species is unclear. Return JSON only.',
  maxTokens: 160, bestEffort: true,
};
const saladMincedTextureReview = {
  schema: { type: 'object', properties: { texture: { type: 'string', maxLength: 100 },
    visible: { type: 'string', maxLength: 32 } }, required: ['texture', 'visible'], additionalProperties: false },
  prompt: 'Inspect the exposed surface of the main non-vegetable topping. Does the exposed brown area look like multiple joined crumbles throughout, or a continuous slab of muscle or fish? Consider a browned pressed ground meat patty as well as loose mince. Use a short texture phrase describing only the observed region. In visible write only one word or short phrase: ground meat, chicken, beef, fish, mushroom, or uncertain. Do not restate the question. Return JSON only.',
  maxTokens: 180, bestEffort: true,
};
const saladBeefTextureReview = {
  schema: { type: 'object', properties: { texture: { type: 'string', maxLength: 105 },
    form: { type: 'string', enum: ['minced', 'solid', 'breaded', 'fish', 'uncertain'] },
    source: { type: 'string', enum: ['beef', 'pork', 'chicken', 'unknown'] } },
    required: ['texture', 'form', 'source'], additionalProperties: false },
  prompt: 'Inspect the brown or pale main ingredient. For a cream-topped piece inspect the exposed underside and edge. Does the visible part have many small joined meat grains forming a crumbly patty, loose minced meat, or a continuous cut? Do not count breading on individual nuggets or separate garnish as mince. texture is an actual detail of grain color, size and position in under ten words. If minced flesh is clearly visible, choose beef or pork only if color and texture support it. Otherwise the source is unknown. JSON only.',
  maxTokens: 160, bestEffort: true,
};
const boxedSideReview = {
  schema: visibleParts('divider', 'edibleLeafyGreens', 'carrot', 'cucumber', 'broccoli'),
  prompt: 'Inspect the side dishes and the edges between them. A divider is a sheet of smooth manufactured green plastic with evenly spaced identical serrated points. Edible leafy greens have irregular folds or leaf veins and can be elsewhere even when a divider exists. Carrot is a solid orange cut root. Cucumber needs a pale watery cut face with seeds and green peel. Broccoli needs clustered green buds or branching stems. For each item report the independently visible location and shape or absent/unclear. JSON only.',
  maxTokens: 240, bestEffort: true,
};
const dividerReview = {
  schema: visualEvidence('divider', 'otherGreens'),
  prompt: 'In the meal box look for the green serrated plastic divider used between foods. It has evenly spaced repeated points, uniform unbroken coloring and smooth manufactured film. Independently look for edible green vegetables away from it. A folded vegetable has organic irregular edges or veins and is not a liner. Report present, absent or unclear for each and name the appearance and location briefly. Return JSON only.',
  maxTokens: 125, bestEffort: true,
};
// Convert only cooking-related forms. Keep ambiguous words (e.g. 面, 干, 里)
// intact unless the entire ingredient phrase below is unambiguous.
const foodChars = {
  虾:'蝦',龙:'龍',贝:'貝',鸡:'雞',鸭:'鴨',猪:'豬',鱼:'魚',鲭:'鯖',鲑:'鮭',鲈:'鱸',鳕:'鱈',鲷:'鯛',鲔:'鮪',鳀:'鯷',鲳:'鯧',
  鹌:'鵪',鹑:'鶉',鲜:'鮮',麦:'麥',烧:'燒',葱:'蔥',饺:'餃',汤:'湯',饭:'飯',饼:'餅',团:'團',丝:'絲',馅:'餡',肠:'腸',
  红:'紅',黄:'黃',绿:'綠',蓝:'藍',叶:'葉',东:'東',农:'農',盐:'鹽',锅:'鍋',炖:'燉',与:'與',风:'風',酱:'醬',条:'條',层:'層',
  无:'無',凤:'鳳',笋:'筍',芦:'蘆',浆:'漿',烩:'燴',烫:'燙',凉:'涼',柠:'檸',饮:'飲',绞:'絞',
  鸟:'鳥',烟:'煙',兰:'蘭',绵:'綿',姜:'薑',枣:'棗',冻:'凍',馒:'饅',馄:'餛',饨:'飩'
};
const variants = new RegExp('['+Object.keys(foodChars).join('')+']','gu');
const terms = new Map([
  ['油炸圈餅','甜甜圈'],['飯團','飯糰'],['粉絲','冬粉'],['萝卜','蘿蔔'],['蘿卜','蘿蔔'],
  ['大青瓜','大黃瓜'],['小青瓜','小黃瓜'],['意大利麵','義大利麵'],
  ['紫甘藍','紫高麗菜'],['西藍花','青花菜'],['卤','滷'],
  ['西葫蘆', '櫛瓜'], ['西葫芦', '櫛瓜'], ['栉瓜', '櫛瓜'], ['抱子甘藍','球芽甘藍'], ['蘸醬','沾醬'],
  ['三文鱼', '鮭魚'], ['三文魚', '鮭魚'], ['鲑鱼', '鮭魚'], ['西红柿', '番茄'], ['西紅柿', '番茄'],
  ['土豆', '馬鈴薯'], ['马铃薯', '馬鈴薯'], ['牛油果', '酪梨'], ['西兰花', '青花菜'], ['西蘭花', '青花菜'],
  ['菜花', '花椰菜'], ['凤梨', '鳳梨'], ['菠蘿', '鳳梨'], ['菠萝', '鳳梨'], ['包心菜', '高麗菜'],
  ['卷心菜', '高麗菜'], ['洋白菜', '高麗菜'], ['青瓜', '小黃瓜'], ['黄瓜', '黃瓜'], ['蚝仔', '蚵仔'], ['蠔仔', '蚵仔'],
  ['面条', '麵條'], ['面條', '麵條'], ['牛肉面', '牛肉麵'], ['滷肉饭', '滷肉飯'], ['卤肉饭', '滷肉飯'], ['卤肉', '滷肉'],
  ['葱花', '蔥花'], ['鸡肉', '雞肉'], ['鸡蛋', '雞蛋'], ['鸡腿', '雞腿'], ['鸭肉', '鴨肉'], ['鸭腿', '鴨腿'], ['猪肉', '豬肉'],
  ['卤蛋', '滷蛋'], ['卤鸡', '滷雞'], ['卤味', '滷味'], ['豆腐干', '豆腐乾'],
  ['芦笋', '蘆筍'], ['芦筍', '蘆筍'], ['蘆笋', '蘆筍'], ['胡萝蔔', '紅蘿蔔'], ['胡蘿卜', '紅蘿蔔'], ['苹果', '蘋果'], ['海带', '海帶'], ['豆干', '豆乾'],
  ['橙子汁', '柳橙汁'], ['橙汁', '柳橙汁'], ['橙子', '柳橙'],
  ['胡蘿蔔', '紅蘿蔔'], ['胡萝卜', '紅蘿蔔'], ['綠豆莕', '豆芽菜'],
  ['蛤仔', '蛤蜊'], ['米线', '米線'], ['湯面', '湯麵'], ['豆浆', '豆漿'], ['刨冰', '剉冰'],
  ['藍紋奶酪', '藍紋起司'], ['蓝纹奶酪', '藍紋起司'], ['绞肉', '絞肉'], ['鳀鱼', '鯷魚'], ['鳀魚', '鯷魚'],
  ['芝士', '起司'], ['起士', '起司'], ['咖喱', '咖哩'], ['咖厘', '咖哩'],
  ['甜薯', '地瓜'], ['紅薯', '地瓜'], ['红薯', '地瓜'], ['甘薯', '地瓜'],
  ['義大利面', '義大利麵'], ['意大利面', '義大利麵'], ['意大利麵', '義大利麵'],
]);
const placeholderFood = /^(主食|主菜|配料|配菜|肉魚蛋|餐點|食物|食材|食品|菜名|菜色|其他|未知|不確定|無法辨識)$/;

function taiwanTerm(text) {
  if (typeof text !== 'string') return '';
  let value = text.normalize('NFKC').trim().replace(variants,c=>foodChars[c])
    .replace(/(?<=蛋|肉|菜|魚|蟹|腿|餅|糕|麵包|海苔|巧克力|墨西哥)卷(?!心菜)/gu,'捲');
  for (const [alias, canonical] of terms) {
    // Avoid rewriting neighbouring words such as 韭菜花, 柳橙汁 and 新西蘭花生.
    if (alias === '菜花') value = value.replace(/^(蒸|炒|燙|水煮|清炒)?菜花$/u, (_, prep) => (prep ?? '') + canonical);
    else if (alias === '青瓜') value = value.replace(/(?<![大細小])青瓜/gu, canonical);
    else if (alias === '橙汁') value = value.replace(/(?<!柳)橙汁/gu, canonical);
    else if (alias === '西蘭花' || alias === '西兰花' || alias === '西藍花') value = value.replace(/(?<!新)西[蘭兰藍]花/gu, canonical);
    else if (alias === '土豆') value = value.replace(/土豆(?!仁|油|粉圓|糖|醬)/gu, canonical);
    else value = value.replaceAll(alias, canonical);
  }
  // Only change a food suffix. 表面、切面 and 面積 describe presentation.
  return value.replace(/(?<=蛋|牛|肉|海鮮|排骨|雞絲|刀削|擔擔|拉|乾拌|拌|餛飩|烏龍|炒|炸醬|陽春|麻醬|豚骨|泡)面(?=$|[條線湯配、和])/gu,'麵');
}

function parsePrediction(raw, captureTerms=false) {
  const data = JSON.parse(raw);
  if (!data || typeof data.category !== 'string' || !Array.isArray(data.ingredients) || typeof data.stapleUnclear !== 'boolean') {
    throw new Error('Vision response does not match the food schema');
  }
  const english=captureTerms && data.ingredients.length<=12 && data.ingredients.every(n=>typeof n==='string'&&/^[a-z -]{2,38}$/i.test(n))
    ? data.ingredients.map(n=>n.trim().toLowerCase().replace(/ +/g,' ')) : undefined;
  return {
    ...(english ? {english}:{}),
    category: taiwanTerm(data.category).slice(0, 60),
    ingredients: [...new Set(data.ingredients.map(taiwanTerm)
      .filter(name => /\p{Script=Han}/u.test(name) && !placeholderFood.test(name) && name.length <= 24))].slice(0, 16),
    stapleUnclear: data.stapleUnclear,
    estimatedWeightG: Number.isInteger(data.estimatedWeightG) && data.estimatedWeightG >= 1 && data.estimatedWeightG <= 3000
      ? data.estimatedWeightG : null,
  };
}

function usable(prediction) {
  return /\p{Script=Han}/u.test(prediction.category) && prediction.ingredients.length > 0 &&
    !placeholderFood.test(prediction.category);
}

async function recoverMealScene(reviewPhoto, interruptedHeads) {
  const evidence = await reviewPhoto(sceneReview);
  const soup = evidence?.scene === 'soup' && evidence.meat === 'chunks';
  const hotpot = evidence?.scene === 'hotpot' && evidence.meat === 'slices';
  if (!soup && !hotpot) {
    if(!interruptedHeads || !['soup','hotpot'].includes(evidence?.scene))return null;
    const {byArea,extract}=require('./foodnet-region-recovery.cjs');
    return extract(await reviewPhoto(byArea),interruptedHeads,unknownMeat);
  }
  const side = soup ? await reviewPaleIngredient(reviewPhoto) : null;
  const knownSide = side ?? { greens: '青菜', tofu: '豆腐' }[evidence.side];
  return { category: soup ? '湯品' : '火鍋', ingredients: ['高湯', unknownMeat, knownSide].filter(Boolean),
    stapleUnclear: false, estimatedWeightG: null };
}

function needsBeverageReview(prediction) {
  if (!prediction) return false;
  const { category, ingredients } = prediction;
  const drink = /^(飲品|飲料|果汁)$|啤酒|葡萄酒|紅酒|白酒|[牛鮮]奶|鮮乳|豆[漿乳奶]|葡萄汁/;
  return (drink.test(category) || (!usable(prediction) && /咖啡|果汁|[橙橘柚]汁|^茶$/.test(category)))
    && ingredients.every(item => item === category || drink.test(item));
}

function beverageFromLabel(value) {
  const label = typeof value === 'string' ? value.normalize('NFKC').slice(0, 240).toLowerCase() : '';
  const alcoholFree = /non[\s\p{Pd}]*alcoholic|alcohol[\s\p{Pd}]*free|\b0(?:[.,]0+)?\s*%[\s-]*(?:alc|abv)|無酒精|零酒精|不含酒精|去酒精/u.test(label);
  if (/\bgrape[\s\p{Pd}]*fruit\s+juice\b|葡萄柚(?:果)?汁|西柚汁/u.test(label)) return 'grapefruit_juice';
  if (/\bgrapes?\s+juice\b|\bjus\s+de\s+raisins?\b|\bjugo\s+(?:de\s+)?uvas?\b|\bsumo\s+de\s+uvas?\b|葡萄(?:果)?汁/u.test(label))
    return 'grape_juice';
  if (/\b(?:soy(?:a)?(?:\s*beans?)?|soja)[\s\p{Pd}]*?(?:milk|drink|beverage)\b|\bboisson\s+au\s+soja\b|豆[漿浆奶乳]|นมถั่วเหลือง/u.test(label))
    return 'soy_milk';
  if (/\b(?:oat|almond|coconut|rice|goat|sheep|plant|pea)[\s\p{Pd}]*(?:milk|drink)\b|\b(?:non[\s\p{Pd}]*dairy|dairy[\s\p{Pd}]*free)\b|不含(?:牛奶|乳製品)|植物[性奶乳]/u.test(label))
    return 'unknown';
  if (/\b(?:whole|skim(?:med)?|fresh|cow['’]s|uht|dairy)?\s*milk\b(?!\s+powder)|\bleite\s+(?:seleccionado|selecionado|magro|integral|uht)\b|牛奶|牛乳|鮮乳|鮮奶/u.test(label))
    return 'milk';
  if (/\borange\s+juice\b|[柳橙橘](?:果)?汁|柳橙果汁/.test(label)) return 'orange_juice';
  if (/\bapple\s+juice\b|蘋果(?:果)?汁/.test(label)) return 'apple_juice';
  if (/\b(?:beer|lager|stout|pilsner)\b|啤酒/.test(label)) return alcoholFree ? 'alcohol_free_beer' : 'beer';
  if (alcoholFree) return /\bwine\b|葡萄酒|紅酒|白酒/.test(label) ? 'alcohol_free_wine' : 'unknown';
  if (/\bred\s+wine\b|\bvin\s+rouge\b|\bvino\s+tinto\b|\b(?:merlot|pinot noir|cabernet sauvignon|shiraz|malbec)\b|紅葡萄酒|紅酒/.test(label)) return 'red_wine';
  if (/\bwhite\s+wine\b|\bvin\s+blanc\b|\bvino\s+blanco\b|白葡萄酒/.test(label)) return 'white_wine';
  if (/\b(?:black\s+coffee|espresso|americano)\b|黑咖啡/.test(label)) return 'black_coffee';
  if (/\bcoffee\b|咖啡/.test(label)) return 'coffee';
  if (/\btea\b|[紅綠烏龍普洱]茶/.test(label)) return 'tea';
  return null;
}

function beveragePrediction(prediction, review) {
  if (!['served', 'package'].includes(review?.scene)) return null;
  const labelType = beverageFromLabel(review.labelText);
  const [name, ...cues] = Object.hasOwn(beverageTypes, review.beverage) ? beverageTypes[review.beverage] : [];
  const fromView = review.scene === 'served' && review.evidence !== 'label' && cues.includes(review.evidence) ? name : null;
  let category = labelType ? beverageTypes[labelType]?.[0] ?? unidentifiedBeverage : fromView ?? unidentifiedBeverage;
  if (review.scene === 'package' && category === unidentifiedBeverage && !needsBeverageReview(prediction)) return null;
  if (labelType === 'milk' && /\bwhole\s+milk\b|全脂(?:牛奶|鮮乳|鮮奶)/i.test(review.labelText)) category = '全脂鮮乳';
  return { category, ingredients: [category], stapleUnclear: false,
    estimatedWeightG: review.scene === 'served' ? prediction.estimatedWeightG : null };
}

function needsPoultryReview(prediction) {
  const foods = [prediction.category, ...prediction.ingredients].join('、');
  return /鴨腿|鴨胸/.test(foods) && (/飯|便當/.test(foods) ||
    (prediction.category.includes('鴨腿') && prediction.ingredients.some(genericPoultry)));
}

function additionalReview(prediction) {
  if (needsPoultryReview(prediction)) return poultryReview;
  if (/海鮮|蛤蜊|魚片|鮮蝦/.test(prediction.category) && /湯[麵面]|麵湯/.test(prediction.category)
      && prediction.ingredients.some(food => /^(細麵|米線)$/.test(food))) return soupReview;
  if ((/蛋[餅卷捲]/.test(prediction.category) ||
      (/^蚵仔煎$/.test(prediction.category) && prediction.ingredients.length === 1 && prediction.ingredients[0] === prediction.category))
      && !prediction.ingredients.some(food => /豆漿|牛奶|飲品|飲料|茶|果汁|咖啡/.test(food))) return plateReview;
  const { category, ingredients: foods } = prediction;
  if ((category.includes('鴨') && !/雞|鴨腿/.test(category) && /飯|便當|煲|[烤燒]鴨|^鴨肉$/.test(category) &&
      foods.some(disputedPoultry)) ||
      (chickenRice(category) && foods.some(genericPoultry)) ||
      (chickenCut(category) && foods.some(chickenCut) && foods.some(genericPoultry))) return choppedPoultryReview;
  if (unverifiedBone(category) || foods.some(unverifiedBone) ||
      (nonPoultryMain(category) && foods.some(genericPoultry))) return meatReview;
  if (/湯麵|麵湯|牛肉麵|拉麵/.test(category) && !category.includes('豆腐') &&
      foods.some(tofuLabel) && foods.some(food => food.includes('麵'))) return tofuReview;
  if (/蚵仔煎|蚵煎|蛋炒飯|炒蛋|煎蛋|蒸蛋|蛋花湯/.test(category) && !foods.some(food => food.includes('蛋')))
    return eggReview;
  const unclearSides = foods.some(genericGreens) && !foods.some(food => /紅蘿蔔|青花菜|綠花椰菜/.test(food));
  if (/便當|餐盒|飯|糙米/.test(category) && foods.length >= 3) {
    if (foods.some(cucumberLabel)) return vegetableReview;
    if (unclearSides) return /便當|餐盒/.test(category) ? boxedSideReview : vegetableReview;
  }
  if (/沙拉|蔬菜拼盤|炒雜蔬|炒蔬菜|[配佐]蔬菜|蔬菜.*麵|豆腐炒麵/.test(category) && foods.length >= 3 &&
      (foods.some(cucumberLabel) || foods.some(food => /椒|紅蘿蔔/.test(food)))) return mixedProduceReview;
  return null;
}

const genericGreens = food => /^(青菜|綠色蔬菜|葉菜|綠葉菜|蔬菜)$/.test(food);
const cucumberLabel = food => /小黃瓜|黃瓜|小胡瓜/.test(food);
const unverifiedBone = food => /帶骨(?:(?:滷|烤|炸|煎|紅燒)?豬肉|五花肉)/.test(food);
const genericPoultry = food => /^(?:帶骨)?禽肉$/.test(food);
const disputedPoultry = food => genericPoultry(food) || /帶骨鴨(?:肉|塊)/.test(food);
const conflictingDuckCuts = foods => foods.some(food => food.includes('鴨腿')) && foods.some(food => food.includes('鴨胸'));
const chickenCut = food => /雞排|雞胸/.test(food);
const chickenRice = food => /雞(?:肉|絲|片)飯$/.test(food);
const nonPoultryMain = food => /魚|豆腐|豬|牛|排骨/.test(food) && !/禽|雞|鴨/.test(food);
const tofuLabel = food => /^(?:(?:白|嫩|板|傳統|小方|煎|炸|滷|炒|老)?豆腐(?:塊|片|丁)?)$/.test(food);
const seen = (part, shape) => part?.state === 'present' && typeof part.feature === 'string' && shape.test(part.feature);

function mergeVegetableReview(prediction, review) {
  const supported = (part, color, shape) => part?.presence === 'present' && color.test(part.color)
    && typeof part.evidence === 'string' && shape.test(part.evidence);
  const carrot = supported(review?.carrot, /^orange$/, /切|楔|圓|實心|根|棒|塊|slice|wedg|solid|root|round|baton/i);
  const cucumber = supported(review?.cucumber, /green$/, /籽|種子|seed/i);
  const broccoli = supported(review?.broccoli, /green$/, /花蕾|花苞|花球|分枝|菜梗|bud|floret|branch|stem/i);
  const replaceCucumber = carrot && review?.cucumber?.presence === 'absent';
  const ingredients = prediction.ingredients.map(food => {
    if (replaceCucumber && cucumberLabel(food)) return '紅蘿蔔';
    if (broccoli && review.otherLeafyGreens === 'absent' && genericGreens(food)) return '青花菜';
    return food;
  });
  if (carrot && !ingredients.some(food => food.includes('紅蘿蔔'))) ingredients.push('紅蘿蔔');
  if (broccoli && !ingredients.some(food => /青花菜|綠花椰菜/.test(food))) ingredients.push('青花菜');
  if (cucumber && !ingredients.some(cucumberLabel)) ingredients.push('小黃瓜');
  const category = replaceCucumber ? prediction.category.replace(/小黃瓜|黃瓜|小胡瓜/g, '紅蘿蔔') : prediction.category;
  return { ...prediction, category, ingredients: [...new Set(ingredients)].slice(0, 16) };
}

function mergeMixedProduce(prediction, review) {
  const carrot = seen(review?.carrot, /solid orange|uniform interior/i);
  const bellPepper = seen(review?.warmBellPepper, /hollow|concave|cavity|curved wall/i) &&
    seen(review?.warmBellPepper, /\b(?:red|orange|yellow)\b/i);
  // Pale noodles and thin root ribbons can look like a second colored ingredient.
  const newPepperAllowed = !prediction.category.includes('麵') || prediction.category.includes('炒') ||
    prediction.ingredients.some(food => /青椒|綠椒|甜椒|彩椒|燈籠椒|[紅黃橙]椒/.test(food));
  const replaceCucumber = carrot && review?.cucumber?.state === 'absent';
  const ingredients = prediction.ingredients.map(food => {
    if (replaceCucumber && cucumberLabel(food)) return '紅蘿蔔';
    return food;
  });
  if (carrot && !ingredients.some(food => food.includes('紅蘿蔔'))) ingredients.push('紅蘿蔔');
  if (newPepperAllowed && bellPepper && !ingredients.some(food => /甜椒|彩椒|燈籠椒|[紅黃橙]椒/.test(food))) ingredients.push('甜椒');
  const category = replaceCucumber ? prediction.category.replace(/小黃瓜|黃瓜|小胡瓜/g, '紅蘿蔔') : prediction.category;
  return { ...prediction, category, ingredients: [...new Set(ingredients)].slice(0, 16) };
}

// The shape checks describe one main protein. Leave dishes with multiple proteins as initially reported.
const saladAnimalProtein = /禽肉|雞(?:胸|肉|腿|排|塊)|[豬牛鴨羊](?:肉|絞肉|排|胸|腿)|絞肉|碎肉|肉末|魚(?!露|汁|醬|腥草)/;
const saladFishCandidate = /^(?:烤|煎|燉|煙燻)?(?:帶骨禽肉|小魚|魚片|魚肉)$/;
const saladMinceCandidate = /^(?:烤|煎|水煮)?雞胸(?:肉)?$/;

async function reviewSaladProtein(prediction, image, sharp, reviewPhoto) {
  const vegetablePlate = /沙拉|[配佐](?:蔬菜|青花菜|綠花椰菜|四季豆|生菜)/.test(prediction.category) &&
    prediction.ingredients.length >= 3;
  const possibleHerring = prediction.ingredients.some(food => food.includes('鯡魚'));
  if (!vegetablePlate && !possibleHerring) return prediction;
  const proteins = prediction.ingredients.filter(food => saladAnimalProtein.test(food) && !food.includes('腿菇'));
  if (proteins.length !== 1) return prediction;
  const [protein] = proteins;
  let replacement;
  if (possibleHerring || saladFishCandidate.test(protein)) {
    const evidence = await reviewPhoto(saladProteinShapeReview);
    const detail = evidence?.detail ?? '';
    if (evidence?.shape === 'tapered_fillet' && /^(?:fish|anchovy)$/.test(evidence.kind) &&
        /taper/i.test(detail) && /thin|split|narrow/i.test(detail) &&
        /skin|seam|parallel flakes/i.test(detail)) {
      if (possibleHerring || protein === '小魚') {
        const species = await reviewPhoto(smallFishLabelReview);
        const appearance = species?.appearance ?? '';
        if (typeof species?.label === 'string' && /^anchov(?:y|ies)$/i.test(species.label.trim()) &&
            /thin|slim/i.test(appearance) &&
            /taper|point|split/i.test(appearance) && /fish|fillet|skin|seam/i.test(appearance)) replacement = '鯷魚';
        else if (!possibleHerring) replacement = '小型魚片';
      } else {
        const species = await reviewPhoto(saladFishSpeciesReview);
        replacement = species?.label === 'anchovy' && /slim|thin/i.test(species.appearance ?? '') &&
          /split|seam/i.test(species.appearance ?? '') ? '鯷魚' : '小型魚片';
      }
    }
  } else if (sharp && saladMinceCandidate.test(protein) && prediction.ingredients.some(food => /起司|醬/.test(food))) {
    const looksMinced = result => /^ground meat$/i.test(result?.visible ?? '') &&
      /ground meat|crumbles?|grains?|granul/i.test(result?.texture ?? '');
    if (looksMinced(await reviewPhoto(saladMincedTextureReview))) {
      const closer = await cropRegion(image, sharp, .21, .21, .58, .58, true);
      if (closer !== image && looksMinced(await reviewPhoto(saladMincedTextureReview, closer))) replacement = '絞肉';
    }
  } else if (protein === '牛肉') {
    const detail = await reviewPhoto(saladBeefTextureReview);
    // The first pass already named beef. The independent pass must see mince and must not identify a conflicting meat.
    if (detail?.form === 'minced' && ['beef', 'unknown'].includes(detail.source) &&
        /grain|granul|crumbl/i.test(detail.texture ?? '')) replacement = '牛絞肉';
  }
  if (!replacement) return prediction;
  const ingredients = prediction.ingredients.map(food => food === protein ? replacement : food);
  const category = prediction.category.includes(protein) ? prediction.category.replace(protein, replacement) :
    prediction.category.includes('沙拉') ? `${replacement}沙拉` : prediction.category;
  return { ...prediction, category, ingredients };
}

function mergeBoxedSides(prediction, review) {
  const dividerOnly = review?.edibleLeafyGreens?.state === 'absent' &&
    seen(review?.divider, /serrated|evenly spaced/i) && seen(review?.divider, /plastic|film/i);
  const ingredients = dividerOnly ? prediction.ingredients.filter(food => !genericGreens(food)) : prediction.ingredients;
  const part = (field, color, shape) => seen(field, shape) ? { presence: 'present', color, evidence: field.feature } : null;
  return mergeVegetableReview({ ...prediction, ingredients }, {
    carrot: part(review?.carrot, 'orange', /orange.*(?:slice|wedg|disk|baton|dice|strip)/i),
    cucumber: part(review?.cucumber, 'green', /green.*seed|seed.*green/i),
    broccoli: part(review?.broccoli, 'green', /clustered.*bud|branching.*stem/i),
    otherLeafyGreens: review?.edibleLeafyGreens?.state,
  });
}

function mergeCookedPoultry(prediction, review) {
  const { paleStrands, poultryJoint, layeredSlices } = review ?? {};
  if (!paleStrands || !poultryJoint || !layeredSlices) return prediction;
  if (chickenCut(prediction.category)) {
    const noSecondPiece = [paleStrands, poultryJoint, layeredSlices].every(part => part.state === 'absent');
    return noSecondPiece ? { ...prediction, ingredients: prediction.ingredients.filter(food => !genericPoultry(food)) } : prediction;
  }
  const hasSlices = seen(layeredSlices, /fat (?:band|layer|strip)/i) && seen(layeredSlices, /skin|slices/i);
  const hasJoint = seen(poultryJoint, /joint/i) && seen(poultryJoint, /pale|white/i) && seen(poultryJoint, /fibrous|fiber/i);
  const hasShreds = seen(paleStrands, /pale|white/i) && seen(paleStrands, /shred|fibrous strip/i);
  if (hasShreds && poultryJoint.state === 'absent' && layeredSlices.state === 'absent') {
    const withBroth = { ...prediction, ingredients: prediction.ingredients.map(food => food === '鴨肉湯' ? '湯品（種類未明）' : food) };
    const shredded = labelPoultry(withBroth, '禽肉絲', '禽肉絲');
    return { ...shredded, category: /飯|便當/.test(prediction.category) ? '禽肉絲飯' : shredded.category };
  }
  if (chickenRice(prediction.category)) return prediction;
  if (hasSlices && !hasJoint && !hasShreds) return { ...prediction,
    ingredients: [...new Set(prediction.ingredients.map(food => disputedPoultry(food) ? '鴨肉' : food))] };
  if (hasJoint && !hasSlices) return labelPoultry(prediction, '雞肉', '雞肉');
  if (!hasJoint && !hasShreds && !hasSlices && !prediction.ingredients.some(food => /帶骨鴨(?:肉|塊)/.test(food)))
    return prediction;
  return labelPoultry(prediction, '帶骨禽肉', '帶骨禽肉');
}

function mergeAdditionalReview(prediction, kind, review) {
  if (kind === poultryReview) return mergePoultryReview(prediction, review);
  if (kind === choppedPoultryReview) return mergeCookedPoultry(prediction, review);
  if (kind === mixedProduceReview) return mergeMixedProduce(prediction, review);
  if (kind === boxedSideReview) return mergeBoxedSides(prediction, review);
  if (kind === vegetableReview) return mergeVegetableReview(prediction, review);
  if (kind === dividerReview && review?.divider === 'present' && review.otherGreens === 'absent' &&
      typeof review.evidence === 'string' && /serrated|evenly spaced|鋸齒|尖齒/i.test(review.evidence) &&
      /plastic|separator|divider|film|塑膠|隔片|薄膜/i.test(review.evidence))
    return { ...prediction, ingredients: prediction.ingredients.filter(food => !genericGreens(food)) };
  if (kind === meatReview) {
    const withoutUnseenBone = food => unverifiedBone(food) && ['absent', 'unclear'].includes(review?.visiblePorkBone)
      ? food.replace('帶骨', '') : food;
    const removePoultry = nonPoultryMain(prediction.category) && review?.separatePoultry === 'absent' &&
      prediction.ingredients.some(nonPoultryMain);
    const verifiedRibs = /豬肋排|豬肋骨|豬排骨/.test(prediction.category) && review?.visiblePorkBone === 'present' &&
      review.separatePoultry === 'absent' && /rib bones|rib bone|肋骨|肋排/i.test(review.evidence);
    const ingredients = prediction.ingredients
      .filter(food => verifiedRibs || !removePoultry || !genericPoultry(food))
      .map(food => verifiedRibs && genericPoultry(food) ? '豬肋排' : withoutUnseenBone(food));
    return { ...prediction, category: withoutUnseenBone(prediction.category), ingredients: [...new Set(ingredients)] };
  }
  if (kind === tofuReview && review?.tofu === 'absent')
    return { ...prediction, ingredients: prediction.ingredients.filter(food => !tofuLabel(food)) };
  if (kind === eggReview && review?.egg === 'present' &&
      typeof review.evidence === 'string' && /egg white|yolk|curd|folded egg|egg layer|蛋白|蛋黃|蛋花|蛋層/i.test(review.evidence))
    return { ...prediction, ingredients: [...prediction.ingredients, '蛋'].slice(0, 16) };
  if (kind === soupReview && ['米粉', '冬粉'].includes(review?.staple)) {
    const prefix = prediction.ingredients.includes('蛤蜊') ? '蛤蜊' : prediction.category.replace(/湯[麵面]|麵湯/, '');
    return { ...prediction, category: `${prefix}${review.staple}湯`,
      ingredients: prediction.ingredients.map(food => /^(細麵|米線)$/.test(food) ? review.staple : food) };
  }
  if (kind === plateReview) {
    let { category, ingredients } = prediction;
    if (review?.staple === '蛋餅' && (/蛋[卷捲]/.test(category) || (category === '蚵仔煎' && review.wrapper))) {
      category = '蛋餅';
      ingredients = ingredients.map(food => /蛋[卷捲]|^蚵仔煎$/.test(food) ? '蛋餅' : food);
    }
    if (review?.drink === '有獨立飲品') {
      ingredients = [...ingredients, '飲品（種類未明）'];
      category += '＋飲品';
    }
    return { ...prediction, category, ingredients };
  }
  return prediction;
}

function mergePoultryReview(prediction, review) {
  const outline = typeof review?.silhouette === 'string' ? review.silhouette : '';
  const cut = typeof review?.cut === 'string' ? review.cut : '';
  const duckShape = /flat|elongated/i.test(outline) && /elongated|leg|slice|breast/i.test(outline);
  const duckCut = /dark thin slices|fat (?:layer|band|strip)|thin dark (?:cuts|slices)/i.test(outline + ' ' + cut);
  if (review?.protein === 'duck' && !conflictingDuckCuts(prediction.ingredients) && (duckShape || duckCut) &&
      !/bulbous|plump drumstick|not visible|uncertain|no clear/i.test(outline + ' ' + cut)) {
    return prediction.category.includes('鴨腿') ? { ...prediction,
      ingredients: [...new Set(prediction.ingredients.map(food => genericPoultry(food) ? '鴨腿' : food))] } : prediction;
  }
  const chicken = review?.protein === 'chicken' && /drumstick|rounded leg/i.test(outline)
    && /bone|(?:narrow|thin)\s+(?:leg\s+)?joint/i.test(outline) && !/supports duck|could be either/i.test(outline);
  if (!chicken && prediction.category.includes('鴨腿') && !/飯|便當/.test(prediction.category)) return prediction;
  return labelPoultry(prediction, chicken ? '雞腿' : '帶骨禽肉', chicken ? '雞腿' : '帶骨禽肉');
}

function labelPoultry(prediction, ingredient, title) {
  // Only replace the main cut. A duck egg, blood curd, garnish or king
  // oyster mushroom must not disappear when the meat label is changed.
  const retained = prediction.ingredients.filter(food =>
    !/鴨(?!蛋|血|油|肝|腸)|雞腿(?!菇)|禽肉/.test(food) || /蛋|花生|蝦|豆腐|牛奶|芝麻/.test(food));
  const firstSide = retained.findIndex(food => /飯|米/.test(food)) + 1;
  retained.splice(firstSide, 0, ingredient);
  const category = /飯|便當/.test(prediction.category) ? `${title}便當` : prediction.category.includes('煲') ? `${title}煲` : title;
  return { ...prediction, category, ingredients: [...new Set(retained)] };
}

async function cropRegion(image, sharp, x, y, horizontalShare, verticalShare, zoom = false) {
  if (!sharp) return image;
  try {
    const source = sharp(Buffer.from(image, 'base64'));
    const { width, height } = await source.metadata();
    const left = Math.floor(width * x);
    const regionWidth = zoom ? Math.floor(width * horizontalShare) : width - left * 2;
    let region = source.extract({ left, top: Math.floor(height * y), width: regionWidth,
      height: Math.floor(height * verticalShare) });
    if (zoom) region = region.resize({ width, height, fit: 'inside' });
    const crop = await region.jpeg({ quality: 72, mozjpeg: true }).toBuffer();
    return crop.toString('base64');
  } catch {
    return image;
  }
}

const outlineChoice = (...values) => ({
  type: 'object', properties: { shape: { type: 'string', enum: values } },
  required: ['shape'], additionalProperties: false,
});
const fishShapeReview = {
  structured: outlineChoice('WEDGE','STICK','UNKNOWN'),
  raw: true, bestEffort: true, maxTokens: 10,
  prompt: 'The photo shows cooked fish. Trace only the outline of one fish, end to end. Is it a wide flat wedge fillet with a deep belly edge, or a narrow fairly uniform tube/taper where the whole fish looks like a stick? Do not combine two adjacent fish. Reply with one word only: WEDGE, STICK or UNKNOWN.'
};
const fishOutlineReview = {
  structured: outlineChoice('寬片','細長','看不清'),
  raw: true, bestEffort: true, maxTokens: 16,
  prompt: '只看照片中的一塊烤魚，判斷魚肉的外輪廓。它是橢圓楔形的寬魚片，或是很細很長、像一條棍子的魚身？如果有兩條，只看其中一條的長度與寬度。不用說魚種。回答：寬片、細長、看不清。'
};
const fishSkinReview = {
  raw: true, bestEffort: true, maxTokens: 110,
  prompt: 'Identify this cooked fish. Observe the skin and outline before naming it. Does the photo show a broad tapered cut fish fillet with repeated natural dark wavy markings or a very slim fish with mostly smooth skin and round scorch marks? Use one final line with MACKEREL, SAURY or UNSURE.'
};
const pointedFishHeadReview = {
  raw: true, bestEffort: true, maxTokens: 55,
  prompt: 'Focus on a single cooked fish. Describe its actual head and skin, if visible. Look for a very pointed narrow beak, short blunt snout, or a cut fillet with no head. Describe color and presence of stripes. End on one line with only POINTED_HEAD, SHORT_HEAD, HEAD_OFF, or UNCLEAR.'
};
const wholeFishReview = {
  raw: true, bestEffort: true, maxTokens: 110,
  prompt: 'Describe the largest cooked fish by purely visible appearance, without naming the species. Say whether it has a visible eye and head, a skin-covered detached fillet, or a whole long fish. Describe whether the back skin has repeated narrow dark wavy stripes, broad grill marks, or a plain back. Give plain English in one compact sentence. Do not assume stripes from the grill, from a charred surface, or because the skin is shiny.'
};

function relabelFish(prediction, from, to) {
  const replace = food => food.replaceAll(from, to);
  return { ...prediction, category: replace(prediction.category),
    ingredients: [...new Set(prediction.ingredients.map(replace))] };
}

async function reviewFishSpecies(prediction, image, sharp, reviewPhoto, grid) {
  const labels = [prediction.category, ...prediction.ingredients].join('、');
  if (!sharp || !/鯖魚|秋刀魚/.test(labels)) return prediction;
  const silhouette = await reviewPhoto(fishOutlineReview) ?? '';
  if (/^細長[。.!]?$/.test(silhouette) && labels.includes('鯖魚')) {
    const head = await reviewPhoto(pointedFishHeadReview);
    if (!/(?:^|\n)POINTED_HEAD[.!]?\s*$/i.test(head ?? '')) return prediction;
    const appearance = await reviewPhoto(wholeFishReview);
    let region;
    if (grid && !labels.includes('秋刀魚')) {
      try { region = await require('./foodnet-ingredient-shape.cjs').fishRegion(grid, sharp, image); }
      catch { /* Use the original independent shape/skin checks. */ }
    }
    // A reliably wide piece contradicts the textual "long whole fish" claim.
    if (region && region.ratio < 3.5 && region.share >= .08) return prediction;
    if (/whole long fish.*visible head.*plain back/i.test(appearance ?? ''))
      return relabelFish(prediction, '鯖魚', '秋刀魚');
    // A charred skin can hide the markings. Require a separately detected,
    // long, coherent fish region, a pointed head and an intact body.
    if (grid && !labels.includes('秋刀魚') && /\bwhole\b/i.test(appearance ?? '') &&
        /\b(?:visible|intact)\s+(?:pointed\s+)?head\b|\bhead (?:is )?(?:clearly )?visible\b/i.test(appearance ?? '') &&
        !/\b(?:wavy|striped?|stripes|mottled|fillet|headless|without|no|not)\b/i.test(appearance ?? '')) {
      if (region && region.ratio >= 4 && region.share >= .08)
        return relabelFish(prediction, '鯖魚', '秋刀魚');
    }
    return prediction;
  }
  if (!labels.includes('秋刀魚')) return prediction;
  if (!/^寬片[。.!]?$/.test(silhouette)) {
    // If the language and image models disagree about a narrow fish, look
    // at the localized region. Two further cues are required to relabel it.
    if (!grid || labels.includes('鯖魚')) return prediction;
    let region;
    try {
      region = await require('./foodnet-ingredient-shape.cjs').fishRegion(grid, sharp, image);
    } catch { return prediction; }
    // A distant, small fish needs a close-up before trusting the apparent width.
    if (!region || region.share < .05 || (region.share >= .08 && region.ratio > 3.7)) return prediction;
    const cut = await cropRegion(image, sharp, ...region.box, true);
    if (cut === image || !/^WEDGE\b/i.test(await reviewPhoto(fishShapeReview, cut) ?? '')) return prediction;
    const skin = await reviewPhoto(fishSkinReview, cut);
    return /(?:^|\n)MACKEREL[.!]?\s*$/i.test(skin ?? '') ? relabelFish(prediction, '秋刀魚', '鯖魚') : prediction;
  }
  const outline = await reviewPhoto(fishShapeReview);
  if (!/^WEDGE\b/i.test(outline ?? '')) return prediction;

  const photo = await cropRegion(image, sharp, .055, .32, .89, .64);
  const evidence = await reviewPhoto(fishSkinReview, photo);
  if (!/(?:^|\n)MACKEREL[.!]?\s*$/i.test(evidence ?? '')) return prediction;
  return relabelFish(prediction, '秋刀魚', '鯖魚');
}

const incompleteReview = new WeakSet();
const os = require('node:os');
// Resist repeated cold starts during an active meal session. Under pressure
// keep the original timeout, and always leave the host pressure guard in charge.
const residency = () => os.freemem() > 5 * 1024 ** 3 ? '4m' : '2m';

async function recognize({ image, model, post, sharp, temperature = 0, retry = true }) {
  let reencoded = 0, degraded = false;
  const alternativeImages = new Map();
  const postImage = async body => {
    const message = body.messages.at(-1);
    const original = message.images[0];
    if (alternativeImages.has(original)) message.images = [alternativeImages.get(original)];
    try {
      return await post(body);
    } catch (error) {
      if (!sharp || alternativeImages.has(original) || !/HTTP 400.*Failed to load image or audio file/i.test(error.message)) throw error;
      const repaired = (await sharp(Buffer.from(original, 'base64')).jpeg({ quality: 78 }).toBuffer()).toString('base64');
      alternativeImages.set(original, repaired);
      message.images = [repaired];
      reencoded++;
      return post(body);
    }
  };
  let interrupted=false;
  const predict = async (content, instructions=systemPrompt) => {
    const result = await postImage({ model, stream: false, format: schema, think: false, keep_alive: residency(),
      messages: [{ role: 'system', content: instructions }, { role: 'user', content, images: [image] }],
      options: { temperature, num_ctx: 4096, num_predict: 256, seed: 235 } });
    try { return parsePrediction(result.message?.content,addEvidence); } catch (error) {
      degraded = true;
      if (content===firstPass && result.done_reason==='length' && error instanceof SyntaxError)
        interrupted=true;
      if (error instanceof SyntaxError || error.message === 'Vision response does not match the food schema') return null;
      throw error;
    }
  };

  const empty = value => value?.category === '' && value.ingredients.length === 0
    && value.estimatedWeightG === null && !value.stapleUnclear;
  // Start the local CPU side-dish review alongside Qwen. It has no access to
  // meal ids, visitor settings or answers. A failed first pass still rejects.
  const addEvidence = Boolean(process.env.HSN_INGREDIENT_MODEL && sharp && retry);
  const strict = process.env.HSN_INGREDIENT_STRICT === '1';
  const inspect = async () => {
    if (!addEvidence) return null;
    try {
      return await require('./foodnet-ingredient-evidence.cjs').inspect(sharp, image);
    } catch (e) {
      if (strict) throw e;
      console.warn('Optional side-dish review failed to load. Keeping the original vision checks.');
      return null;
    }
  };
  const [first, evidence] = await Promise.all([predict(firstPass), inspect()]);
  if (addEvidence && !evidence) degraded = true;
  let prediction = first;
  let confirmedEmpty = false;
  let passes = 1;
  // Preserve the full first-pass image prefix only along the vegetable/fillet
  // route. The model can reuse image tokens and still answer each check independently.
  let reuseInitialContext = false;
  const reviewPhoto = async (check, photo = image) => {
    passes++;
    if (check === vegetableReview) reuseInitialContext = true;
    const shared = reuseInitialContext && (check === vegetableReview || check.structured);
    const send = (context, format, prompt, maxTokens) => postImage({
      model, stream: false, format, think: false, keep_alive: residency(),
      messages: [...context, { role: 'user', content: prompt, images: [photo] }],
      options: { temperature, num_ctx: 4096, num_predict: maxTokens, seed: 235 }
    });
    const context = shared ? [{ role: 'system', content: systemPrompt }] : [];
    try {
      // The initial system message requires JSON. Never mix that prefix with
      // an unconstrained one-word answer: some runners produce truncated JSON.
      if (shared && check.structured) {
        const { structured } = check;
        const reply = await send(context, structured, check.prompt, 32);
        let choice;
        try { choice = JSON.parse(reply.message?.content)?.shape; } catch { /* retry without the prefix */ }
        if (structured.properties.shape.enum.includes(choice) && reply.done_reason !== 'length') return choice;
        degraded = true;
        passes++;
        reuseInitialContext = false;
      }
      const result = await send(reuseInitialContext ? context : [], check.schema, check.prompt, check.maxTokens ?? 80);
      if (check.reportLimit && result.done_reason === 'length') {
        degraded = true;
        return { outputLimit:true };
      }
      const value = check.raw ? result.message?.content?.trim() : JSON.parse(result.message?.content);
      if (!value || (check.schema?.required && check.schema.required.some(key => value[key] == null))) degraded = true;
      return value;
    } catch (error) {
      degraded = true;
      if (!(error instanceof SyntaxError) && !check.bestEffort) throw error;
      return null;
    }
  };
  const oppositeView = async () => sharp
    ? (await sharp(Buffer.from(image, 'base64')).flop().jpeg({ quality: 85 }).toBuffer()).toString('base64')
    : image;
  const reviewNoodles = candidate => reviewNoodleMeat(candidate, reviewPhoto, taiwanTerm, oppositeView, evidence);
  const reviewBeverage = async candidate => {
    let review = await reviewPhoto(standaloneBeverageReview);
    const labelType = beverageFromLabel(review?.labelText);
    if ((!labelType || labelType === 'unknown') && (review?.scene === 'package'
        || (review?.scene === 'served' && review.labelText && review.evidence !== 'wine_bottle'))) {
      const closeup = await cropRegion(image, sharp, .035, .40, .93, .59, true);
      const text = await reviewPhoto(beverageLabelReview, closeup);
      if (text?.labelText) {
        review = { ...review, labelText: [review.labelText, text.labelText].filter(Boolean).join(' '),
          scene: text.package ? 'package' : review.scene };
      }
    }
    return beveragePrediction(candidate, review);
  };
  const beverageCandidate = retry && needsBeverageReview(prediction);
  if (beverageCandidate) {
    prediction = await reviewBeverage(prediction) ?? prediction;
  }
  if (retry && (!prediction || !usable(prediction) || prediction.stapleUnclear)) {
    const reviewed = await predict(!prediction ? compactPass : usable(prediction) ? reviewPass : unidentifiedPass);
    passes++;
    confirmedEmpty = empty(prediction) && empty(reviewed);
    if (reviewed && usable(reviewed) && (!prediction || !usable(prediction) || !reviewed.stapleUnclear)) prediction = reviewed;
    if (evidence && !beverageCandidate && prediction?.english && reviewed?.english && !usable(prediction))
      prediction=require('./foodnet-menu-terms.cjs').recoverEnglish(prediction,reviewed,evidence) ?? prediction;
    if (!beverageCandidate && confirmedEmpty) {
      const beverage = await reviewBeverage(prediction);
      if (beverage && !(evidence && beverage.category===unidentifiedBeverage &&
          require('./foodnet-single-serving.cjs').clippedDrink(evidence))) prediction=beverage;
    }
    if (evidence && !beverageCandidate && prediction && !usable(prediction) &&
        !prediction.ingredients?.length && reviewed && passes<=3) {
      const single=require('./foodnet-single-serving.cjs');
      reuseInitialContext=false;
      prediction=await single.recover(prediction,reviewed,evidence,reviewPhoto,taiwanTerm) ?? prediction;
    }
    if (!prediction) prediction = await recoverMealScene(reviewPhoto, interrupted && empty(reviewed) ? evidence : null);
    if (prediction && usable(prediction)) prediction = await reviewNoodles(prediction);
  }
  else if (retry) {
    prediction = await reviewNoodles(prediction);
    const review = additionalReview(prediction);
    if (review) {
      const evidence = await reviewPhoto(review);
      const firstResult = prediction;
      prediction = mergeAdditionalReview(prediction, review, evidence);
      if (review === plateReview && firstResult.category === '蚵仔煎' && prediction.category.startsWith('蚵仔煎')) {
        prediction = mergeAdditionalReview(prediction, eggReview, await reviewPhoto(eggReview));
      } else if (review === poultryReview && prediction.category.includes('帶骨禽肉') && conflictingDuckCuts(firstResult.ingredients)) {
        const cropped = await cropRegion(image, sharp, .045, .23, .91, .69);
        prediction = mergePoultryReview(firstResult, await reviewPhoto(croppedLegReview, cropped));
      } else if (review === choppedPoultryReview && firstResult.category.includes('鴨') && prediction.ingredients.includes('禽肉絲')) {
        const cut = await reviewPhoto(shreddedPoultryReview);
        if (cut?.skinAttached !== 'absent' || cut.hasTornFibers !== 'present' ||
            !/ragged|shred|loose|irregular|broken fiber/i.test(cut.surface ?? '')) prediction = firstResult;
      } else if (review === vegetableReview && evidence?.otherLeafyGreens === 'absent' &&
          /便當|餐盒/.test(prediction.category) && prediction.ingredients.some(genericGreens))
        prediction = mergeAdditionalReview(prediction, dividerReview, await reviewPhoto(dividerReview));
    }
    prediction = await reviewSaladProtein(prediction, image, sharp, reviewPhoto);
  }
  if (evidence && prediction?.category?.includes('帶骨禽肉') && prediction.ingredients?.includes('帶骨禽肉')
      && !prediction.ingredients.some(f=>/豬肉|牛肉|羊肉|排骨|燒臘|雞腿|雞胸|鴨胸|鴨腿|鴨肉/.test(f)) && passes<4) {
    // Generic poultry is not a species. Only resolve a disputed, single cut
    // when independent foreground masks agree and the close-up is informative.
    let region;
    try { region = await require('./foodnet-ingredient-shape.cjs').poultryRegion(evidence, sharp, image); }
    catch { /* Keep the broader label. */ }
    if (region && region.share >= .07) {
      const cutout = await cropRegion(image, sharp, ...region.box, true);
      if (cutout!==image) {
        const detail = await reviewPhoto({...croppedLegReview,bestEffort:true},cutout);
        if (detail?.protein==='chicken' && detail.cut && !/uncertain|could be either|not visible|unclear|unknown|supports duck/i.test(detail.cut+' '+detail.silhouette))
          prediction = mergePoultryReview(prediction,detail);
      }
    }
  }
  if (retry && prediction?.ingredients.length) prediction = await reviewFishSpecies(prediction, image, sharp, reviewPhoto, evidence);
  if (retry && prediction?.ingredients.length) prediction = await reviewEggIngredients(prediction, reviewPhoto);
  if (retry && prediction?.ingredients.length) prediction = await reviewSoup(prediction, reviewPhoto, evidence, async box => {
    if(!sharp || passes>=6) return null;
    const cut=await cropRegion(image,sharp,...box,true);
    return cut===image?null:cut;
  }, async photo => {
    if (!addEvidence || require('node:os').freemem()<3400*1024*1024) return null;
    const local = await require('./foodnet-ingredient-evidence.cjs').inspect(sharp,photo,false);
    if(!local) degraded=true;
    return local;
  });
  if (!prediction?.ingredients.length) {
    const error = new Error(confirmedEmpty ? 'No visible food' : 'Unable to identify enough visible food for a preview');
    if (confirmedEmpty) error.code = 'NO_FOOD';
    throw error;
  }
  if (evidence) {
    try {
      const {refine,visibleBroth,fruitConflict,mergeFruit}=require('./foodnet-visible-sides.cjs');
      const protein=require('./foodnet-protein-conflict.cjs');
      // Normalize split-language fruit names only on the already-recognized result.
      const clean=name=>name.replace(/^水\s*melon(?=片|塊|丁|$)/i,'西瓜').replace(/^奇異\s*fruit$/i,'奇異果')
        .replace(/^藍\s*berr(?:y|ies)$/i,'藍莓').replace(/^紅\s*grapes?$/i,'紅葡萄').replace(/^青\s*grapes?$/i,'青葡萄');
      prediction={...prediction,category:clean(prediction.category),ingredients:[...new Set(prediction.ingredients.map(clean))]};
      const disputed=fruitConflict(prediction,evidence);
      if (disputed && passes<4) {
        passes++;
        prediction=mergeFruit(prediction, await predict(firstPass, protein.neutralPrompt),disputed);
      }
      prediction=refine(prediction,evidence);
      let independent;
      if (passes < 5 && protein.queryNeeded(prediction, evidence)) {
        // Recheck without the original poultry examples. Keep every
        // previously verified ingredient and the initial weight estimate.
        passes++;
        independent = await predict(firstPass, protein.neutralPrompt);
        prediction = protein.reconcile(prediction, independent, evidence, unknownMeat);
      }
      if (passes < 5 && retry) {
        const disputedCut = protein.conflict(prediction,independent,evidence);
        if (disputedCut) {
          const seen = await reviewPhoto(protein.listCheck);
          prediction=protein.applyCheck(prediction,disputedCut,seen,unknownMeat);
        }
      }
      if (evidence.cues) {
        const produce = require('./foodnet-produce-review.cjs');
        const alt = produce.proposed(prediction, evidence);
        if (alt?.remove) prediction=produce.apply(prediction,alt);
        else if (alt && passes < 5 && sharp) {
          const window=produce.focus(alt.target,evidence.cues);
          const crop=window ? await cropRegion(image,sharp,...window,true) : image;
          const original=prediction;
          if(crop!==image) {
            reuseInitialContext=false;
            prediction=produce.apply(original,alt,await reviewPhoto(produce.inspect,crop));
          }
          // For a strong single-produce disagreement only, a crop can hide
          // the outline. Use the scene as a tie-breaker, never as a new guess.
          if(alt.inspectWhole && prediction===original && passes<5) {
            reuseInitialContext=false;
            prediction=produce.apply(original,alt,await reviewPhoto(produce.wholeInspect,image));
          }
        }
      }
      if (retry && passes<4 && !degraded) {
        const {challenge,verifyBroad,alternatePrompt}=require('./foodnet-visible-sides.cjs');
        const broad=challenge(prediction,evidence);
        if(broad.length){
          if(!independent){passes++;independent=await predict(firstPass,alternatePrompt);}
          prediction=verifyBroad(prediction,independent,broad);
        }
      }
      prediction=visibleBroth(prediction,evidence);
      if (evidence.cuisine && usable(prediction))
        prediction=require('./foodnet-dish-review.cjs').refine(prediction,evidence.cuisine);
    } catch (e) {
      if (strict || e?.name === 'AbortError' || e?.code === 'ABORT_ERR') throw e;
      degraded = true;
      console.warn('Optional ingredient recheck incomplete. Keeping the available vision results.');
    }
  }
  if (!usable(prediction)) prediction.category = prediction.ingredients.slice(0, 3).join('、');
  else if (evidence?.regions) prediction=require('./foodnet-regions.cjs').refine(prediction,evidence.regions);

  const warnings = [prediction.estimatedWeightG === null
    ? '照片無法粗估可食重量。知道重量時可在儲存前輸入。'
    : '重量由照片粗估，如有秤重請以實測值修正。'];
  if (prediction.stapleUnclear) warnings.push('部分主食受遮蔽或無法確認，請核對食材。');
  if (prediction.category === unidentifiedBeverage) warnings.push('可以確認有飲品。請依包裝或點餐內容補上名稱。');
  if (prediction.category.includes('帶骨禽肉')) warnings.push('照片中的肉品為帶骨禽肉，種類待確認。');
  if (prediction.category.includes('禽肉絲')) warnings.push('照片可辨出禽肉絲，種類待確認。');
  if (prediction.ingredients.includes(unknownMeat)) warnings.push('照片中的肉類種類待確認。');
  const result = {
    foodName: prediction.category,
    category: prediction.category,
    ingredients: prediction.ingredients,
    weight: prediction.estimatedWeightG,
    nutrition: { calories: null, protein: null, carbs: null, fat: null, sodium: null, fiber: null },
    warnings,
    needsManualReview: true,
    passes,
    reencoded,
  };
  // Position is optional, derived exclusively from the un-cropped image.
  // Never send these annotations to the model, nutrient calculator or diary.
  if(evidence && process.env.HSN_FOOD_POINTS!=='0'){
    try{
      const points=require('./foodnet-ingredient-points.cjs').mark(result.ingredients,evidence);
      if(points.length)result.points=points;
    }catch(e){
      if(strict)throw e;
      console.warn('Ingredient positions omitted.');
    }
  }
  if (degraded) incompleteReview.add(result);
  return result;
}

async function prepareImage(bytes, sharp, edge) {
  const encode = input => sharp(input).rotate()
    .resize({ width: edge, height: edge, fit: 'inside', withoutEnlargement: true })
    .jpeg({ quality: 72, mozjpeg: true }).toBuffer();
  try {
    return await encode(bytes);
  } catch (error) {
    // Some cameras or transfers omit the final marker of an otherwise complete JPEG.
    // Keep strict decoding on the retry so missing scan data still fails.
    if (bytes[0] !== 0xff || bytes[1] !== 0xd8 ||
        !/premature end of JPEG image/i.test(error.message) ||
        (bytes.at(-2) === 0xff && bytes.at(-1) === 0xd9)) return null;
    return encode(Buffer.concat([bytes, Buffer.from([0xff, 0xd9])])).catch(() => null);
  }
}

// This runs *inside* the authenticated, serial Foodnet queue. Cache only
// model observations, never image bytes, profile checks, diary edits or DDM estimates.
const { createHmac, randomBytes } = require('node:crypto');
function createRecognitionCache({ ttl = 120_000, limit = 24, now = () => performance.now() } = {}) {
  const recent = new Map();
  const secret = randomBytes(32);
  function drop(key) {
    clearTimeout(recent.get(key)?.timer);
    recent.delete(key);
  }
  // Keep timer closures outside the request scope to avoid retaining base64 photos.
  function expiry(key) {
    return setTimeout(() => drop(key), ttl).unref();
  }
  return async function recognizeUpload(input) {
    if ((input.temperature ?? 0) !== 0 || input.retry === false || !input.image || !input.model)
      return recognize(input);
    const key = createHmac('sha256', secret).update(JSON.stringify([input.model, !!input.sharp, process.env.HSN_INGREDIENT_MODEL || null, process.env.HSN_FOOD_POINTS!=='0']))
      .update('\0').update(input.image).digest('hex');
    const hit = recent.get(key);
    if (hit?.until > now()) return structuredClone(hit.value);
    if (hit) drop(key);

    let complete = true;
    const result = await recognize({ ...input, post: async body => {
      try {
        const reply = await input.post(body);
        if (!reply?.message?.content?.trim() || reply.done === false || reply.done_reason === 'length')
          complete = false;
        return reply;
      } catch (error) {
        complete = false;
        throw error;
      }
    }});
    if (complete && !incompleteReview.has(result) && !result.reencoded && result.weight > 0 &&
        result.warnings.length === 1 && result.ingredients.length > 0) {
      if (recent.size >= limit) drop(recent.keys().next().value);
      recent.set(key, { value: structuredClone(result), until: now() + ttl, timer: expiry(key) });
    }
    return result;
  };
}
module.exports = { recognize, recognizeUpload: createRecognitionCache(), createRecognitionCache, parsePrediction, taiwanTerm, prepareImage };
