'use strict';
// An independent, example-free prompt is used only if the localized classifier
// strongly disagrees with the generic placeholder. It never sets portions,
// invents a filling, clears an allergy or overwrites a named meat on its own.
const neutralPrompt = `你是臺灣餐點影像紀錄員。觀察整張照片的每個盤、碗、餐盒和杯子，包含旁邊的副食與下層主食。用臺灣繁體中文回傳 JSON。
category 用具體菜名稱呼整份餐點，有兩道就一起寫。ingredients 按主食、主菜、配菜分列看得見的食物，每種只列一次。看形狀、表面和切面，不靠顏色或菜名猜配料。看不清品種寫較通用的名稱。不要由菜名推測內餡、調味料、烹調用油或被遮住的食材。生鮮單品和飲料也可單獨列出。
stapleUnclear 只有疑似主食但類型不明時才填 true。estimatedWeightG 依容器大小、份數和體積粗估全部可食重量（公克），排除餐具、骨、殼與果皮。看不出份量就填 null。沒有可見食物就填空菜名、空陣列及 null 重量。`;

const uncertain = '帶骨禽肉';
const specific = /雞(?!蛋|精|粉|尾酒|汁|湯塊|豆)|鴨(?!蛋|血)|鵝(?!蛋)|火雞/;
const types = [
  {id:46, name:'牛肉', match:/牛肉|牛排|牛腱|牛肋|牛腩|牛筋|牛片|肥牛|牛絞肉|牛五花/},
  {id:47, name:'豬肉', match:/豬肉|豬腳|豬肋|豬排|豬五花|豬蹄|豚肉|里肌|控肉|東坡肉|五花肉|(?<!牛|羊)排骨/},
  {id:51, name:'羊肉', match:/羊肉|羊排|羊腿/},
  {id:54, name:'魚肉', match:/(?<!魷|墨|章|鮑)魚(?!露|香|丸|餃|板|餅|漿|子|卵)/}
];
const multiple = dish=>dish.ingredients.some(f=>types.some(t=>t.match.test(f))) ||
  /拼盤|多拼|雙拼|火鍋|涮涮鍋/.test(dish.category);
const confirm = (heads,t)=>heads.filter(h=>h.stats[t.id].area>=5 && h.stats[t.id].score>=.46 &&
    h.stats[t.id].score>h.stats[48].score+.2).length>=2;
function queryNeeded(dish,heads) {
  if (!dish?.ingredients?.includes(uncertain) || specific.test(dish.category) ||
      dish.ingredients.some(f=>specific.test(f))) return false;
  const supports = heads.map(h=>h.stats[48].score);
  // No second answer can change the meal when a mixed plate / missing
  // visual confirmation prevents species replacement and the poultry vote
  // prevents switching to a cautious generic label. Save a serial GPU call.
  if(supports.filter(s=>s<.32).length<2 && (multiple(dish)||!types.some(t=>confirm(heads,t))))return false;
  const poultry = supports.reduce((a,b)=>a+b,0)/supports.length;
  return poultry < .34 || types.some(t=>t.match.test(dish.category) &&
    heads.filter(h=>h.stats[t.id].score>=.65 && h.stats[t.id].area>=8).length>=2);
}
// Only rescue an unresolved cut when an unprompted second description
// and the visual cues agree. A protein class is never a cut prediction.
function supportedCut(foods, cues) {
  if (cues?.length!==27 || !foods?.length || foods.some(v=>/素肉|植物肉|素魚|肉鬆|火腿|香腸|培根醬|魚漿|魚丸|魚餃|素食/.test(v)))return;
  const protein=[
    {id:21,re:/^(?:煎|烤|滷|紅燒|炒|燉|水煮|涮)?(?:牛肉|牛肉片|牛肉塊|牛排|牛腩|牛腱)$/},
    {id:22,re:/^(?:香煎|煎|烤|滷|炒|燉|水煮|涮)?(?:豬肉|豬肉片|豬肉塊|豬排|豬五花|培根|培根片)$/},
    {id:24,re:/^(?:煎|烤|蒸|水煮|清蒸)?(?:魚|魚塊|魚片|魚肉)$/}
  ];
  const candidates=protein.flatMap(p=>foods.filter(f=>p.re.test(f)).map(f=>({...p,f})));
  if(candidates.length!==1)return;
  const {id,f}=candidates[0], own=cues[id];
  const rival=Math.max(...[21,22,23,24].filter(n=>n!==id).map(n=>cues[n].p));
  if(own.p>=.60 && own.lo>=.45 && own.p-rival>=.22) return f;
}
function reconcile(dish, independent, heads, unknownMeat) {
  if (!independent?.ingredients?.length || !queryNeeded(dish,heads)) return dish;
  const visible = independent.ingredients.join('、');
  if (specific.test(visible) || /禽肉/.test(visible) || specific.test(independent.category)) return dish;
  // A separate piece of bone in soup is not a new meat identification.
  if (/(雞|鴨|鵝|骨)/.test(visible) && !/(牛|豬|羊|豚|排骨|里肌)/.test(visible)) return dish;
  const title=dish.category;
  const named=types.filter(t=>t.match.test(title));
  const proposed=types.filter(t=>t.match.test(visible));
  // Multiple proteins may occupy separate parts of a single hotpot or bento.
  // Do not relabel a visible cut by a species inferred from a nearby dish.
  const several=multiple(dish);
  const confirms=t=>confirm(heads,t);
  let next;
  // The steak and beef patch models were trained on distinct food vocabularies.
  // Two observers must agree on the cut and two localizers must support it.
  const steak = !several && named.length===1 && named[0].id===46 && /牛排/.test(title) &&
    /牛排/.test(independent.category) && proposed.length===1 && proposed[0].id===46 &&
    independent.ingredients.some(v=>/^(?:(?:香煎|炙燒|煎|烤|鐵板))?牛排$/.test(v)) &&
    !/素|仿肉|植物肉|合成|醬/.test(title+visible) &&
    heads.filter(h=>h.stats[48]?.score<.42 && [46,107].some(id=>h.stats[id]?.score>=.65 && h.stats[id]?.area>=5)).length>=2;
  if(steak){
    next='牛排';
  } else if(!several && proposed.length===1 && (!named.length || named[0]===proposed[0]) && confirms(proposed[0])) {
    next=proposed[0].name;
  } else if(!several && named.length===1 && !proposed.length && confirms(named[0]) &&
      /肉|漢堡|排骨|排餐/.test(visible)) {
    next=named[0].name;
  } else if(heads.filter(h=>h.stats[48].score<.32).length>=2 &&
      (/(?:肉|排骨|火腿|培根|肉片|烤串)/.test(visible) || /(?:烤肉|鍋|肉片|肉捲|燒肉|夾饃)/.test(title))) {
    next=unknownMeat;
  }
  if (!several && (!next || next===unknownMeat) && !named.length && !/拼盤|火鍋|烤串|湯/.test(title)
      && heads.filter(h=>h.stats[48].score<.32).length>=2) {
    const cut=supportedCut(independent.ingredients,heads.cues);
    if(cut)next=cut;
  }
  if (!next) return dish;
  return {...dish, category:title.replaceAll(uncertain,next===unknownMeat?'肉類':next),
    ingredients:[...new Set(dish.ingredients.map(f=>f===uncertain?next:f))]};
}
const outline={type:'object',properties:{visible:{type:'array',maxItems:6,items:{type:'string'}}},required:['visible'],additionalProperties:false};
const listCheck={schema:outline,prompt:'Write a very short English list of the visible meat or seafood items in this image. Inspect each plate, bowl or cup. No other ingredients, no sauces, no inferred fillings, no cooking terms. If you see none, output an empty array.',maxTokens:48,bestEffort:true};
const boneAbsent=/沙拉|冷盤|生菜|蔬菜盤/;
const poultryWord=/禽肉|雞(?!蛋|精|粉|尾酒|汁|湯塊|豆)|鴨(?!蛋|血)|鵝(?!蛋)|火雞/;
const animalPlate=/蝦|蟹|貝|香腸|豬血|牛筋|肉乾|培根|火腿|腸仔|臘肉|魚丸|魚餃|魚露|素肉|素雞|素魚|雞排|牛排|排骨|炸物拼|雙主菜|雙拼|海鮮/;
const strictMeat={
 46:/^(?:(?:roast(?:ed)?|fried|grilled|sliced|cooked|ground|steamed|braised|raw) )?(?:beef(?: (?:slices?|chunks?|pieces?|steak|cubes?|ribs?))?|brisket|sirloin)$/,
 47:/^(?:(?:roast(?:ed)?|fried|grilled|sliced|cooked|ground|steamed|braised|raw) )?pork(?: (?:slices?|chops?|pieces?|belly|ribs?))?$/,
 54:/^(?:(?:small|fried|grilled|sliced|cooked|steamed|roasted|raw) )?(?:fish|salmon|sardines?|mackerel|tuna|anchov(?:y|ies)|herring)(?: (?:slices?|fillets?|pieces?))?$/
};
// A single cropped score does not identify an animal. Ask an independent
// short question only for an unresolved placeholder and a real conflict.
// No single product, image ID, nutrition label or profile is an input.
function conflict(dish,second,heads) {
 if(!dish?.ingredients?.includes(uncertain)||!Array.isArray(heads)|| heads.length!==3||heads.cues?.length!==27)return;
 const scene=dish.category+'、'+dish.ingredients.join('、');
 if(multiple(dish)||animalPlate.test(scene)||specific.test(scene)||types.some(t=>t.match.test(dish.category))||
    /(?:湯|麵|鍋|粥|濃湯|包餡|包子|壽司|骨茶|拼盤|水餃|燒臘|燒賣|羹|炸物)/.test(dish.category))return;
 const alt=Array.isArray(second?.ingredients)?second.ingredients.join('、'):'';
 if(animalPlate.test(alt))return;
 const cues=heads.cues.slice(21,25);
 const support=k=>heads.map(h=>h.stats[k].score);
 const weak=support(48).filter(s=>s<.32).length>=2;
 const other=types.filter(t=>t.match.test(alt));
 if(weak&&!poultryWord.test(alt)&&other.length===1&&other[0].id===54&&
    heads.filter(h=>h.stats[54].score>=.3&&h.stats[54].area>=5&&h.stats[54].score>h.stats[48].score).length>=2)
   return {id:54, corroborated:second.ingredients};
 if(!other.length&&!poultryWord.test(alt)&&cues[2].p<.46&&support(48).filter(s=>s<.53).length>=2){
   for (const [id,n] of [[46,0],[47,1]]) {
     const high=cues[n];
     if(high.p>=.8&&high.lo>=.60&&high.p>Math.max(...cues.filter(c=>c!==high).map(c=>c.p))+.25&&
        (heads.filter(h=>h.stats[id].area>=3&&h.stats[id].score>=.22).length>=2||
         (support(id).every(x=>x>=.22)&&heads.some(h=>h.stats[id].score>=.48&&h.stats[id].area>=12))))return {id,corroborated:second?.ingredients};
   }
 }
 if(alt&&boneAbsent.test(dish.category)&&!other.length&&!/骨|腿|翅|棒棒|爪|關節|軟骨/.test(alt)&&
    Math.max(...cues.map(c=>c.p))<.1&&[46,47,48,51,54].every(k=>Math.max(...support(k))<.15))return {covered:true};
}
function applyCheck(meal,query,result,unknownMeat){
 const a=result?.visible;
 if(!query||!Array.isArray(a)||a.length>6||a.some(x=>typeof x!=='string'||!x.trim()||x.length>40))return meal;
 let next;
 if(query.covered&&a.length===0)next=unknownMeat;
 // Never count a side as proof of a meat. It may only be set aside if
 // both complete lists had already identified it separately.
 const sides=[[/^(?:boiled |fried )?eggs?$/,/^(?:水煮|荷包|煮|炒|煎|雞|熟|滷)?蛋$/],
   [/^tomato(?:es)?$/,/^(?:小|大)?番茄$/],[/^rice$/,/^(?:白|糙|白米)?飯$/],
   [/^broccoli$/,/^(?:青花菜|綠?花椰菜)$/],[/^carrots?$/,/^(?:紅|胡)蘿蔔$/]];
 const names=a.filter(x=>!sides.some(([en,tw])=>en.test(x.trim().toLowerCase())&&
   meal.ingredients.some(n=>tw.test(n))&&query.corroborated?.some(n=>tw.test(n))));
 if(names.length>0&&strictMeat[query.id]&&names.every(x=>strictMeat[query.id].test(x.trim().toLowerCase())))
    next=types.find(t=>t.id===query.id)?.name;
 if(!next)return meal;
 return {...meal,category:meal.category.replaceAll(uncertain,next===unknownMeat?'肉類':next),
   ingredients:[...new Set(meal.ingredients.map(f=>f===uncertain?next:f))]};
}
module.exports={neutralPrompt,queryNeeded,reconcile,supportedCut,listCheck,conflict,applyCheck};
