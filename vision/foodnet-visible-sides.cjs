'use strict';
// Localized evidence refines side dishes. Never infer a hidden filling, a sauce,
// a species of meat, allergens, or an amount from a patch count. No filename,
// gallery id, content hash, model answer key or visitor profile enters this module.
// Class numbers follow FoodSeg103, with independent CMIngre extensions from 104.
const names = new Map([
  [58,['麵包',/麵包|吐司|土司|可頌|三明治|漢堡|法國棒|貝果|餐包|潛艇堡|麵皮|軟法|麵包丁|麵團/]],
  [3,['薯條',/薯條|炸馬鈴薯|薯塊/]], [25,['蘋果',/蘋果/]], [28,['酪梨',/酪梨|牛油果/]],
  [29,['香蕉',/香蕉/]], [30,['草莓',/草莓/]], [31,['櫻桃',/櫻桃|車厘子/]],
  [32,['藍莓',/藍莓/]], [34,['芒果',/芒果/]], [37,['檸檬',/檸檬|萊姆/]],
  [40,['鳳梨',/鳳梨|菠蘿/]], [41,['葡萄',/葡萄(?!酒|柚|乾|汁|糖)/]],
  [42,['奇異果',/奇異果|獼猴桃/]], [43,['甜瓜',/香瓜|哈密瓜|蜜瓜|甜瓜/]], [44,['柳橙',/柳橙|柳丁|橙子|橘子|柑橘/]],
  [45,['西瓜',/西瓜/]], [59,['玉米',/玉米|粟米/]], [66,['白飯',/米飯|白飯|米粒|白米|炒飯|壽司|燉飯|粥|糙米|糯米|飯糰|紫米|飯$|五穀飯/]],
  [69,['茄子',/茄子|茄片|茄塊/]], [70,['馬鈴薯',/馬鈴薯|洋芋|薯泥|土豆|薯條/]],
  [71,['蒜頭',/蒜/]], [73,['番茄',/番茄|蕃茄|西紅柿/]], [76,['蔥花',/(?<!洋)蔥/]],
  [77,['青江菜',/青江菜|小白菜|上海青|油菜|青梗菜/]], [79,['秋葵',/秋葵/]],
  [80,['生菜',/萵苣|生菜|蘿蔓/]], [81,['南瓜',/(?<!夏)南瓜/]],
  [82,['小黃瓜',/黃瓜|小胡瓜|青瓜/]], [84,['紅蘿蔔',/紅蘿蔔|胡蘿蔔/]],
  [85,['蘆筍',/蘆筍/]], [87,['青花菜',/青花菜|花椰菜|綠花菜|西蘭花/]],
  [88,['芹菜',/芹菜|西芹/]], [89,['香菜',/芫荽|香菜|薄荷/]],
  [90,['甜豆',/荷蘭豆|甜豆|豌豆莢/]], [91,['高麗菜',/高麗菜|甘藍|包心菜|捲心菜|包菜/]],
  [92,['豆芽菜',/豆芽|銀芽/]], [93,['洋蔥',/洋蔥/]], [94,['辣椒',/辣椒|紅椒|青椒|彩椒|甜椒|黃椒/]],
  [95,['四季豆',/四季豆|長豆|敏豆|豆角|豇豆|菜豆/]],
  [98,['香菇',/香菇|冬菇|花菇/]], [99,['金針菇',/金針菇/]], [104,['木耳',/(?<!白)木耳|黑木耳|雲耳/]],
  [110,['蓮藕',/蓮藕|藕片|藕塊/]], [112,['大白菜',/大白菜|娃娃菜|山東白菜/]],
  [114,['櫛瓜',/櫛瓜|西葫蘆|夏南瓜/]], [126,['火龍果',/火龍果/]]
]);
const vegetable=/^(?:綠色)?(?:青菜|蔬菜|配菜|綠葉蔬菜|葉菜|綠葉菜|青蔬|綠色菜葉|炒青菜|燙青菜|菜葉|青菜葉)$/;
const genericMushroom=/^(?:菇類|蘑菇|香菇|香菇片|香菇絲|冬菇|菇片|蕈菇|黑菇|菌菇)$/;
const tiny=/^(?:新鮮|切片|燙|涼拌|生|炒|烤)?(?:小黃瓜|黃瓜|青瓜|小胡瓜|番茄|小番茄|蕃茄|聖女番茄|酪梨|牛油果|豆芽|豆芽菜|豆苗|洋蔥|洋蔥絲|青椒|甜椒|彩椒|黃椒|紅椒|紅辣椒|紅蘿蔔|玉米|青江菜|小白菜|四季豆|高麗菜|南瓜|花椰菜|青花菜|蘆筍)(?:條|片|塊|絲|丁|粒|段|碎|角)?$/;
const leafIds=[77,80,91,105,112];
const greenIds=[77,79,80,85,87,88,90,91,95,105,112];
const mushrooms=[97,98,99,100,101,111];
const minAdd = new Map([
  [58,.98],[3,.92],[25,.94],[28,.94],[29,.84],[30,.79],[31,.96],[32,.80],[34,.94],[37,.89],[40,.93],[41,.88],[42,.88],[45,.84],
  [59,.78],[66,.91],[70,.93],[71,.76],[73,.85],[76,.55],[77,.85],[80,.79],[81,.93],
  [82,.85],[84,.71],[85,.87],[87,.71],[88,.94],[89,.89],[91,.82],[92,.82],[93,.88],[94,.82],[95,.77],[99,.87],[104,.87],[110,.94]
]);
function evidence(heads) {
  const scores=[];
  for(let id=0;id<128;id++){
    const a=heads.slice(id>=104?1:0).map(m=>m.stats[id]);
    const mean=k=>a.reduce((v,s)=>v+s[k],0)/a.length;
    scores.push({s:mean('score'),peak:mean('peak'),wide:mean('wide'),area:mean('area'),
      min:Math.min(...a.map(o=>o.score)),max:Math.max(...a.map(o=>o.score))});
  }
  return scores;
}

// Reconcile two names for the same visible side, without merging a
// separate colour, cooking method, sauce or mixed item into a plain food.
const bareProduce = /^(新鮮|生|燙|炒|清炒|烤|涼拌|醃製|蒸|水煮)?(紅蘿蔔|小黃瓜|青花菜|高麗菜|青江菜|四季豆|蘆筍|番茄|洋蔥|玉米|馬鈴薯|青菜)(片|絲|條|段|丁|塊|粒|碎|角)?$/;
function distinctSides(foods) {
  const aliases = /^(新鮮|生|燙|炒|清炒|烤|涼拌|醃製|蒸|水煮)?(綠花椰菜|花椰菜|黃瓜|小胡瓜)(片|絲|條|段|丁|塊|粒|碎|角)?$/;
  const list=foods.map(raw=>raw.replace(aliases,(_,prep,item,cut)=>
    (prep||'')+(item.endsWith('花椰菜')?'青花菜':'小黃瓜')+(cut||'')));
  const keep=new Map();
  list.forEach((term,i)=>{
    const m=bareProduce.exec(term);
    if(!m)return;
    const group=(m[1]||'')+m[2];
    const priority=(m[3]?2:0)+(term===foods[i]?1:0);
    if(!keep.has(group)||keep.get(group).priority<priority)keep.set(group,{i,priority});
  });
  return foods.filter((_,i)=>{
    const m=bareProduce.exec(list[i]);
    return !m || keep.get((m[1]||'')+m[2]).i===i;
  });
}
// Plates can have a separate dish or a fruit basket in the background.
// Restrict *new* side suggestions for unrelated food groups at the edge.
// Never use the location alone to remove a name the VLM actually saw.
function placement(heads,id) {
  const n=Math.sqrt(heads[0]?.best?.length);
  if (!Number.isInteger(n)||n<4||heads.some(h=>h.best?.length!==n*n)) return null;
  const band=Math.floor(n*.25);
  let total=0,center=0,x=0,y=0;
  for(let k=0;k<n*n;k++){
    if(heads.filter(h=>h.best[k]===id).length*2<=heads.length) continue;
    const col=k%n,row=Math.floor(k/n);
    x+=col+.5; y+=row+.5; total++;
    if(col>=band&&row>=band&&col<n-band&&row<n-band)center++;
  }
  if(total===0)return null;
  return {area:total/(n*n),center:center/total,x:x/(total*n),y:y/(total*n)};
}

function refine(prediction, heads) {
  if(!Array.isArray(heads)||heads.length<2||!prediction?.ingredients?.length)return prediction;
  const title=prediction.category||'', input=prediction.ingredients;
  const liquid=/^(?!.*肉骨茶)[^、套餐配與和+]*(?:飲品|飲料|果汁|葡萄柚汁|西柚汁|橙汁|葡萄汁|蘋果汁|芭樂汁|檸檬汁|西瓜汁|番茄汁|蔬菜汁|鮮榨汁|果昔|冰沙|鮮奶|牛奶|鮮乳|豆漿|豆奶|豆乳|燕麥奶|奶昔|酒|咖啡|拿鐵|茶|可樂|汽水|飲用水|氣泡水|礦泉水|開水)(?:[（(][^）)]*[）)])?$/;
  if (input.every(x=>liquid.test(x)) || (liquid.test(title) && input.length<3)) return prediction;
  const scores=evidence(heads), s=id=>scores[id].s;
  const match=(n,id)=>names.get(id)[1].test(n);
  const strongest=ids=>Math.max(...ids.map(s));
  const usable= scores.some((o,id)=>id!==0&&id!==103&&id!==96&&o.s>.65&&o.area>=5);
  // An out-of-distribution image should not trigger elimination by silence.
  if(!usable)return {...prediction,ingredients:distinctSides(input)};
  const has=id=>input.some(t=>match(t,id));
  const rivals=new Map([[82,[79,85,87,90,95,114]],[77,[80,91,112]],[91,[77,80,112]],[92,[85,95]],[81,[84,70]],[84,[81]],[94,[73,84]]]);
  const ids=[...names.keys()];
  const mixed=input.length>=3;
  const context=[title,...input].join(' ');
  // A ripe melon and corn, sliced fruit and garnish, or olives and
  // avocado can have almost identical colours in a few patches.
  const fruitPlate=input.every(t=>/水果|芒果|蘋果|香蕉|草莓|鳳梨|黑莓|橘|瓜|柳橙|藍莓|櫻桃|奇異果|葡萄|火龍果/.test(t)) &&
    input.some(t=>/水果|芒果|蘋果|香蕉|草莓|鳳梨|黑莓|橘|西瓜|甜瓜|蜜瓜|哈密瓜|香瓜|柳橙|藍莓|櫻桃|奇異果|葡萄|火龍果/.test(t));
  const protectedByTitle=id=>match(title,id);
  const removed=new Set();
  let out=input.filter(food=>{
    if(!tiny.test(food))return true;
    // With only one side, require both clear evidence of a replacement
    // and negligible support for the label. Never remove the only food.
    const single=input.length===2 && match(food,82) && !protectedByTitle(82) &&
      s(37)>.93 && scores[37].area>=8 && scores[82].s<.075 && scores[82].max<.2;
    if(!mixed&&!single)return true;
    const cls=ids.find(id=>match(food,id));
    if(!cls||protectedByTitle(cls))return true;
    const z=scores[cls],alt=strongest(rivals.get(cls)||[]);
    // In a crowded plate a small item can be a few pixels. Do not use mere
    // absence to discard it when an encoder sees even a plausible partial cue.
    if (input.length >= 7 && z.max >= .10 && alt < .65) return true;
    const unsupported=z.max<([28,73,82,87,92].includes(cls) ? .095 : .05)&&z.area<1;
    const incidental=cls===82&&z.max<.32&&z.area<2.5&&input.length<6&&
      !/鍋|沙拉|拼盤|自助|涼拌|生菜/.test(title)&&strongest([37,84,85,87,95])>.82;
    const dominated=alt>=.72&&z.s<.32&&z.area<4&&z.min<.20;
    const unlikely=z.s<.086&&z.area<1&&[28,73,82,87,92].includes(cls)&&!(/鍋|拼盤|自助|多種|生菜|沙拉/.test(title)&&z.max>.095);
    if(incidental||unsupported||dominated||unlikely){removed.add(cls);return false;}
    return true;
  });
  // Fruit drinks sometimes carry real garnishes. Discard only unsupported
  // incidental guesses above, never add food to a stand-alone drink.
  if (liquid.test(title)) return out.length&&out.length!==input.length ? {...prediction,ingredients:out} : prediction;
  const checkMushrooms=out.some(x=>genericMushroom.test(x));
  if(checkMushrooms&&s(104)>.46&&scores[104].area>=2&&strongest(mushrooms)<.2&&!/香菇|蘑菇|冬菇/.test(title)){
    out=out.map(x=>genericMushroom.test(x)?'木耳':x);
  }
  const generic=out.some(x=>vegetable.test(x));
  const additions=[];
  for(const [id,normal] of minAdd){
    if(has(id)||removed.has(id)||out.some(n=>match(n,id)))continue;
    const z=scores[id];
    let threshold=normal;
    const leafRefinement=generic&&leafIds.includes(id)&&z.area>10&&z.min>.26&&z.wide>.40;
    if(leafRefinement)threshold=id===91 ? .52 : .73;
    const closeup=heads.zoom?.id===id && require('./foodnet-zoom-review.cjs').confirmed(heads.zoom);
    if (fruitPlate && !(id>=25&&id<=45) && id!==82) continue;
    if(id===58){
      // Bread slices share the same colour and porous texture as cake,
      // crusted proteins and fried dough. Require support from every head.
      if(z.min<.93||z.wide<.93||z.area<24||
        /麵包|吐司|土司|可頌|三明治|漢堡|貝果|熱狗堡|餐包|麵粉|麵皮|派|糕|餅乾|餅皮|餡餅|塔|饅頭|包子|油條|酥餅|布丁|披薩|鬆餅|甜點|巧克力|司康|冰淇淋|麵線|麵條|炸物|裹粉|炸排/.test(context)) continue;
      const pos=placement(heads,id);
      if(!pos||pos.area<.04||pos.center<.09)continue;
      if(!/火腿|肉|雞|魚|蛋|乳酪|起司|奶油|培根|湯|沙拉|炒|烤|起士|洋蔥|早餐|馬鈴薯/.test(context))continue;
    }
    if(id>=25&&id<46&&!fruitPlate&&/湯|羹|鍋物|水餃|蒸餃|餛飩|牛排|麵食|拉麵|濃湯|炒飯/.test(title)
        && !/沙拉|水果|果盤|果汁|果昔|早餐|套餐|拼盤/.test(context)){
      const loc=placement(heads,id);
      if(loc&&loc.center<.12&&Math.min(loc.x,loc.y,1-loc.x,1-loc.y)<.20)continue;
    }
    if (id===28&&!/酪梨|生菜|沙拉|吐司|三明治|壽司|捲餅|墨西哥|漢堡|麵包|果盤|早餐/.test(context)) continue;
    if (id===89&&/羅勒|九層塔|薄荷|香草/.test(context)) continue;
    if (id===66 && (/粥|燕麥|飯|米粉|壽司|穀物|拌麵|義大利|麵包|吐司|水餃|蒸餃|白米|糙米|糯米|甜點|米糕|切片水果/.test(input.join(' ')) ||
         !/飯|便當|套餐|餐盒|蔬菜|咖哩|雞|魚|肉|滷|排|家常|自助|日式|燴/.test(context) ||
         (closeup?z.s<.58||heads.zoom.s<.92:z.area<10 || z.min<.68))) continue;
    const directCucumber = id===82 && z.s>=.85 && z.min>=.66 && z.area>=8;
    const detailedCucumber = id===82 && closeup && z.s>=.50 && heads.zoom.min>=.80;
    if (id===82 && !(directCucumber || detailedCucumber)) continue;
    if (id===95 && closeup && (z.s<.4 || heads.zoom.s<.89)) continue;
    if (!closeup && (z.s<threshold||z.area<3||z.min<(leafRefinement ? .26 : .38)||z.wide<.25)) continue;
    if (closeup && id===104 && (heads.zoom.s<.85 || z.s<.4)) continue;
    if(id>=25&&id<46&&!/水果|沙拉|果盤|甜|優格|格鬆餅|吐司|蛋糕|莓|果昔|冰淇淋|鬆餅|果醬|早餐|燕麥|飲品/.test([title,...input].join(''))&&z.s<.97)continue;
    if(id===104&&(checkMushrooms||!/湯|羹|煮|炒|滷|素|蔬菜|涼拌|小菜|便當|什錦|鍋/.test(title)))continue;
    if (id === 73 && (has(94) || s(94) > .65) && (z.s < .97 || z.area < 20)) continue;
    if (id === 82 && (has(77) || has(87) || has(91) || has(95)) && z.min < .97 && !detailedCucumber && !(z.min>.79&&z.area>16&&/沙拉|拼盤/.test(title))) continue;
    if (id === 84 && (has(81) || has(94)) && (z.area < 10 || z.min < .82)) continue;
    if (id === 95 && input.some(t => /青豆|豌豆|毛豆/.test(t))) continue;
    // Preserve established roots and pickled vegetables. Similar pale
    // cut surfaces can occupy the same region of a cooked dish.
    if (id === 70 && /芋頭|山藥|地瓜|薯條|冬瓜|白蘿蔔|大根|滷蘿蔔|蘿蔔塊/.test(context)) continue;
    if (id === 3 && /薯|洋芋/.test(input.join(' ')))continue;
    if(id===80&&!/沙拉|生菜|冷盤|三明治|漢堡|麵包|捲餅|蔬菜盤/.test(title)&&!(generic&&z.s>.85&&z.area>=14))continue;
    if(id===88&&has(82))continue;
    if(id===89&&/甜點|奶油|蛋糕|果|披薩|飲|茶|咖啡|西餐|冰/.test(title))continue;
    if(id===94&&(!/辣|椒|火鍋|炒|川|麻|肉絲|泡菜/.test(title)||/甜椒|彩椒|黃椒/.test(input.join(''))))continue;
    if(id===93&&input.some(x=>/紅蔥頭|蔥頭/.test(x)))continue;
    if(id===99&&out.some(x=>genericMushroom.test(x)))continue;
    if(id===76&&input.some(x=>/洋蔥|青蒜|韭菜/.test(x))&&z.s<.87)continue;
    if(id===71&&/洋蔥|香蒜/.test(title))continue;
    if(id===80&&out.some(x=>/高麗菜|白菜|青江菜/.test(x))&&z.s<.94)continue;
    if(id===82&&!detailedCucumber&&strongest([85,90,95,114])>.6&&z.area<7)continue;
    if(id===95&&has(90)&&s(90)>.35)continue;
    if(id===95&&out.some(t=>/鮮豆|豆莢|豆仁|空心菜|芥藍菜|蒜苔|蒜苗|蘆筍|芹菜/.test(t)))continue;
    if(id===77&&out.some(x=>/白菜|高麗菜/.test(x))&&z.s<.95)continue;
    additions.push(id);
  }
  additions.sort((a,b)=>s(b)-s(a));
  const insert=additions.slice(0,Math.max(0,Math.min(3,16-out.length)));
  const specific=insert.some(id=>leafIds.includes(id));
  if (heads.noGreen===true && out.length>=2 && out.includes('青菜') &&
      !/青菜|葉菜|蔬菜|涼拌|泡菜|酸菜|醃|青江菜|白菜|菜捲|素食|高麗菜|沙拉|青醬|菜湯|菜飯|火鍋|海帶/.test(title) &&
      strongest(greenIds)<.28 && greenIds.every(id=>scores[id].area<14))
    out=out.filter(x=>x!=='青菜');
  if(generic&&(mixed||specific)){
    const noLeaf=strongest(leafIds)<.095&&strongest([85,87,95])<.17;
    const greenDetail=out.some(t=>/青花菜|花椰菜|四季豆|高麗菜|青江菜|蘆筍|生菜|蘿蔓|荷蘭豆/.test(t));
    const garnish=strongest([76,89])>.57&&input.some(t=>/蔥|香菜|芫荽/.test(t));
    const hasGreenSide=greenDetail||insert.some(id=>greenIds.includes(id));
    const covered=hasGreenSide&&strongest(leafIds)<.28&&leafIds.every(id=>scores[id].area<4);
    const noGreenEvidence=strongest(greenIds)<.098&&greenIds.every(id=>scores[id].area<1);
    const onlyGarnish=strongest([76,89])>.72&&strongest(leafIds)<.22&&leafIds.every(id=>scores[id].area<3);
    if(specific||covered||onlyGarnish||(noGreenEvidence&&out.length>=4)||noLeaf&&(/湯|羹|粥|鍋|水果|甜心|奶昔|甜點/.test(title)||greenDetail||garnish||insert.some(id=>greenIds.includes(id))))out=out.filter(x=>!vegetable.test(x));
  }
  for(const id of insert){
    if(id===58&&out.includes('酥皮'))out=out.map(t=>t==='酥皮'?'酥皮麵包':t);
    else out.push(names.get(id)[0]);
  }
  out=distinctSides([...new Set(out)]);
  if(!out.length)return prediction;
  return {...prediction,ingredients:out};
}
// Example words in a long caption prompt sometimes occupy the only ingredient
// even when the category and localized evidence both say otherwise. Prefer a
// second independent observation, with no suggested foods, over a blind swap.
function fruitConflict(dish,heads) {
  if (!Array.isArray(heads) || heads.length!==3 || dish?.ingredients?.length!==1) return null;
  const term=dish.ingredients[0];
  if(!/^(?:切片|切塊|新鮮)?(?:小黃瓜|黃瓜|小胡瓜|青瓜|紅蘿蔔|番茄|小番茄|南瓜|青椒|酪梨|芒果|西瓜|鳳梨|蘋果|草莓|奇異果|香蕉|火龍果)(?:片|條|塊)?$/.test(term))return null;
  if(/飲料|咖啡|果汁|冰沙|牛奶|奶昔|酒|果醬|蔬果汁|果昔|甜點|麵|飯|沙拉|蛋糕|葡萄柚|西柚|文旦|柚子/.test(dish.category))return null;
  const known=[...names].find(([,x])=>x[1].test(term))?.[0];
  if(!known||heads.some(h=>h.stats[known].score>.22 || h.stats[known].area>4))return null;
  const credible=[];
  for(const [k,[name,re]] of names) {
    if (k===known || !((k>=25&&k<=45&&k!==37&&k!==41)||k===126))continue;
    if(heads.filter(h=>h.stats[k].score>=.76&&h.stats[k].area>=14).length>=2)
      credible.push({name,re});
  }
  if(credible.length===1)return credible[0];
  // Closely related melons can both score highly. Only let an independent
  // observation choose between the supported candidates; never list both.
  return credible.length===2 && credible.every(a=>/瓜/.test(a.name))
    ? {options:credible} : null;
}
function mergeFruit(dish,other,candidate) {
  if(candidate?.options && other?.ingredients?.length===1) {
    const match=candidate.options.filter(a=>a.re.test(other.ingredients[0]));
    if(match.length!==1)return dish;
    candidate=match[0];
  }
  if(!candidate||other?.ingredients?.length!==1||!candidate.re.test(other.ingredients[0])||
     /果醬|果汁|奶|乾|餅|糕|葡萄柚|西柚|文旦|柚子/.test(other.ingredients[0]+other.category))return dish;
  if(!candidate.re.test(other.category)&&!/^(?:(?:鮮甜|生鮮|新鮮|時令|切片|綜合|切塊)?水果|水果切盤|水果盤)$/.test(other.category))return dish;
  return {...dish,category:candidate.name,ingredients:[candidate.name]};
}
// A meal named soup may still list only the solids. Keep a separate
// liquid serving only when the image contains a sizeable broth region.
// "湯汁" does not claim chicken stock, bones, salt or any hidden contents.
function visibleBroth(prediction, heads) {
  if(!prediction?.ingredients?.length || prediction.ingredients.length>=16 ||
     !Array.isArray(heads)||heads.length!==3||!heads.some(h=>h.stats?.[57]?.score>=.78 && h.stats[57].area>=8))return prediction;
  const {category,ingredients}=prediction;
  if(!/湯$/.test(category)||/濃湯|奶油|味噌|乳|奶|甜|冰|果|糖|可可|咖啡|紅豆|綠豆|花生|銀耳|芋|桂圓|芝麻糊|粉圓|湯圓|紅棗|調理包|粉包/.test(category)||
     ingredients.some(x=>/湯|羹|湯底|水餃|餛飩|小籠包|餃子|飲料|飲品|豆漿|果汁|牛奶|咖啡|紅茶|綠茶|甜品|椰漿|冰糖/.test(x)))return prediction;
  if(!/魚|肉|鴨|雞|禽|蛋|海鮮|蝦|蛤|蘿蔔|豆腐|番茄|蔬菜|青菜|麵條|絲瓜|酸辣|排骨|香菇/.test([category,...ingredients].join(' ')))return prediction;
  return {...prediction,ingredients:[...ingredients,'湯汁']};
}
// Terms in the long caption can reappear together even on a single dish.
// When *all* learned views give little support, ask once without examples.
// Use that result only as corroboration. Never erase a specific vegetable,
// any suspected meat, egg, milk, nut, soy or other safety term.
const alternatePrompt="你是臺灣飲食照片標註員。依可見特徵辨識整張照片，用臺灣繁體中文輸出單一 JSON。\n先逐一看畫面中的每盤、每碗、每杯，不漏後方的餐點和下層的主食。確認可食部分再命名。category 用常見具體菜名，多道可用「配」連接。ingredients 由主食、主菜到配菜分開列出，切片或分塊的同一食物只列一次。單品、水果和飲品也算食物。\n蔬菜要看葉脈、切面、表皮和長寬，肉類要看骨節、紋理和脂肪層，湯汁裡要辨別成束的條狀物和塊狀物。只列出照片能支持的食材。不要照食譜補寫醬料、包餡、調味或烹調用油。看不清品種，寫可靠的上層名稱，不用列出猜測。\nstapleUnclear 只在疑有被遮擋的主食、無法確定種類或有無時為 true。estimatedWeightG 依份數、餐具比例和體積粗估可食重量（公克），不計骨、殼、容器。無依據則 null。沒有可辨識食物時回空名稱、空陣列、false 和 null。";
const broadChecks = [
 {word:'青菜',ids:greenIds,mentions:/青菜|蔬菜|葉菜|菜葉|蔬食|生菜|菜心|野菜|菜梗|青江|豆苗|豆芽|芥藍|韭菜|青蔥|蔥段|香菜|菠菜|白菜|萵苣|油菜|小松菜|茼蒿|空心菜|甘藍|高麗|蘿蔓|菜花|花椰菜|四季豆|長豆|青花|青梗|芹菜|蘆筍|青椒|蘿蔔葉/},
 {word:'菇類',ids:mushrooms,mentions:/菇|蕈|耳|菌|松茸|松露/}
];
function challenge(meal,heads) {
 // Dense spreads, soups, hot pots and indistinct plates have lots of small,
 // overlapped items. Absence in a second description is weak evidence.
 if(!meal?.ingredients?.length || meal.ingredients.length<3 || meal.ingredients.length>7 ||
     meal.stapleUnclear || heads?.length!==3 ||
     /未明|未命名|素食|全素|蔬食|素餐|養生|拼盤|自助餐|套餐|便當|鍋|涮涮|麻辣燙|湯|羹|粥|沙拉/.test(meal.category))return [];
 if(meal.ingredients.filter(v=>!broadChecks.some(h=>h.word===v)).length<2)return [];
 if(!broadChecks.some(h=>meal.ingredients.includes(h.word)))return [];
 const scores=evidence(heads);
 return broadChecks.filter(r=>meal.ingredients.includes(r.word)&&!r.mentions.test(meal.category)
  && r.ids.every(i=>scores[i].s<.22 && scores[i].max<.49 && scores[i].area<9));
}
function verifyBroad(meal,other,checks) {
 if(!other?.category||!Array.isArray(other.ingredients)||!other.ingredients.length||
   other.stapleUnclear||meal.stapleUnclear||other.ingredients.length>12||!checks?.length)return meal;
 const strip=s=>s.replace(/^(?:燙|烤|煎|紅燒|滷|炸|炒|水煮|清蒸|涼拌)/,'').replace(/(?:片|塊|丁|碎|絲)$/,'');
 const shared=meal.ingredients.filter(x=>x.length>=2&&!/高湯|湯汁|菜類|醬汁|醬料|配菜|帶骨禽肉|青菜|菇類|湯底|肉類/.test(x)&&
     other.ingredients.some(f=>strip(f)===strip(x)));
 if(!shared.length&&meal.category!==other.category)return meal;
 const second=[other.category,...other.ingredients].join('、');
 const ingredients=meal.ingredients.filter(x=>!checks.some(check=>check.word===x&&!check.mentions.test(second)));
 return ingredients.length<2||ingredients.length===meal.ingredients.length?meal:{...meal,ingredients};
}
module.exports={alternatePrompt,challenge,verifyBroad,visibleBroth,refine,distinctSides,fruitConflict,mergeFruit};
