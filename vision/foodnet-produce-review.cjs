'use strict';
// These are visual cues from supervised patches, never a recipe lookup.
// A model example can surface as a stand-alone ingredient on an unrelated
// plate. Preserve the explicit first judgement unless another view supports
// the competing interpretation. Do not reinterpret prepared drinks.
const cuke= /^(?:切片|切塊|新鮮|生|烤|炒|清炒|燙|水煮|涼拌)?(?:小黃瓜|黃瓜|小胡瓜|青瓜)(?:片|條|塊|丁|絲|段)?$/;
const namedCuke=/(?:小黃瓜|黃瓜|小胡瓜|青瓜)/;
const unsafe=/飲料|汁|冰沙|飲品|果昔|奶|酒|茶飲|咖啡|氣泡水|飲用水|果醬|葡萄柚|西柚|文旦|柚子|罐頭|酸黃瓜|醃|漬|優格|果乾|葡萄乾|黃瓜醬|泡菜/;
const choices=[
  {code:2, name:'葡萄', matches:/^(?:新鮮|無籽)?(?:紫|青|紅|綠|黑)?葡萄(?:粒)?$/},
  {code:3, name:'甜瓜', matches:/^(?:新鮮|切片|切塊)?(?:哈密瓜|哈蜜瓜|香瓜|甜瓜|蜜瓜|洋香瓜|美濃瓜|橙肉瓜)(?:塊|片|丁)?$/},
  {code:6, name:'紅蘿蔔', matches:/^(?:切片|切塊|新鮮|生|烤|炒|熟|水煮|清炒|蒸|燙)?(?:紅蘿蔔|胡蘿蔔)(?:塊|片|丁|段|條)?$/},
  {code:1, name:'櫛瓜', matches:/^(?:新鮮|切片|切塊|蒸|生|燙|炒|煎|烤|水煮|清炒)?(?:櫛瓜|夏南瓜|西葫蘆)(?:片|條|塊|段|丁)?$/},
  {code:4, name:'四季豆', matches:/^(?:蒜炒|乾煸|燙|炒|清炒|水煮|川燙)?(?:四季豆|菜豆|敏豆|長豆|豇豆|長豆角)(?:段)?$/},
  {code:0, name:'小黃瓜', matches:cuke}
];
function nearby(a,b,range){
  return a.cells.some(u=>b.cells.some(v=>
    Math.max(Math.abs(Math.floor(u/24)-Math.floor(v/24)),Math.abs(u%24-v%24))<=range));
}
function proposed(dish,heads){
  const cues=heads?.cues;
  if(!Array.isArray(cues)||cues.length!==27||!dish?.ingredients?.length)return null;
  const title=dish.category??'';
  const text=[title,...dish.ingredients].join('、');
  if(unsafe.test(text) || /小黃瓜|小胡瓜|黃瓜/.test(title)&&!cuke.test(title))return null;
  const each=heads.map(h=>h.stats[82]),nativePeak=Math.max(...each.map(a=>a.score));
  const evidence=cues[0];
  if(!dish.ingredients.some(t=>cuke.test(t))){
    // Small discs in leafy salads are often hidden by other leaves. Do not
    // add them on weak evidence or when another green vegetable competes.
    const salad=/沙拉|萵苣|生菜|蘿蔓|綜合蔬菜/.test(text) || cues[10].p>=.50;
    if(salad && !/瓜|醬|飲|麵包|三明治|壽司|飯糰|漢堡|湯|甜點/.test(text) &&
       dish.ingredients.length>=2 && dish.ingredients.length<12 && evidence.p>.45 && evidence.lo>.32 && cues[1].p<.4 &&
       (nativePeak>.05 || evidence.lo>.6))return {target:choices[5],add:true};
    return null;
  }
  const one=dish.ingredients.length===1||cuke.test(title);
  if(one && evidence.hi<.10 && nativePeak<.52){
    const allowed=choices.slice(0,3).filter(t=>cues[t.code].p>=.90&&cues[t.code].lo>.74);
    // A generic fruit title and an incompatible sole vegetable. Use the
    // original title only as a family check. Require all three classifiers
    // to support a single distinct fruit, with no competing produce.
    if(allowed.length===1 && allowed[0].code<=3 && /^(?:新鮮|生鮮|切塊|時令)?水果$/.test(title) &&
       cues[allowed[0].code].lo>=.92 && cues.every((z,k)=>k===allowed[0].code||z.p<.25))
      return {target:allowed[0],solo:true,inspectWhole:true};
    if(allowed.length===1 && (/^(?:(?:鮮甜|生鮮|新鮮|時令|切片|綜合|切塊)?水果|水果切盤|水果盤|蔬菜|時蔬|蔬果|青菜)$/.test(title)||cuke.test(title)))
      return {target:allowed[0],solo:true};
  }
  if(one||namedCuke.test(title))return null;
  const squash=cues[1];
  // Ambiguous green slices on two sides of a plate can be two distinct vegetables.
  if(squash.p>=.80 && squash.lo>.25 && nearby(evidence,squash,4) &&
      !/櫛瓜|西葫蘆|夏南瓜/.test(text))return {target:choices[3]};
  const podVotes=heads.filter(h=>Math.max(h.stats[95]?.score??0,h.stats[96]?.score??0)>.4).length;
  if(cues[4].lo>=.80 && podVotes>=2 && evidence.hi<.55 && nativePeak<.30 &&
     !/鍋|壽司|漢堡|飯捲|三明治|沙拉/.test(text))return {target:choices[4]};
  if(evidence.hi<.065&&!/鍋|壽司|三明治|潛艇堡|飯捲|漢堡/.test(text)){
    const others=choices.slice(0,3).filter(t=>cues[t.code].p>=.94 && cues[t.code].lo>.80);
    if(others.length===1 && nativePeak<.70 && nearby(evidence,cues[others[0].code],3))
      return {target:others[0]};
    if(nativePeak<.30 && others.length && dish.ingredients.length>=3 &&
        others.some(t=>dish.ingredients.some(f=>t.matches.test(f))))return {remove:true};
  }
  // On a crowded scene keep even a small positive patch. Only drop a
  // free-standing garnish when both models lack evidence in every head.
  if(dish.ingredients.length>=5 && nativePeak<.40 && each.length>=3 &&
     evidence.hi<.05 && evidence.p<.035 && !/壽司|三明治|潛艇堡|飯捲|漢堡|沙拉|涼拌/.test(text))
    return {remove:true};
  return null;
}
const inspect={
  prompt:'Name only the visible fruits and vegetables on this plate. Check the shape, skin, cut surface and seeds. Give a short list of their common names. Do not infer a recipe or list hidden seasonings. If none are visible, return an empty list.',
  schema:{type:'object',required:['produce'],properties:{produce:{type:'array',maxItems:10,items:{type:'string'}}}},
  maxTokens:110,bestEffort:true
};
function focus(target,cues,share=.52){
  const cells=cues?.[target?.code]?.cells;
  if(!Array.isArray(cells)||cells.length!==3||cells.some(n=>!Number.isInteger(n)||n<0||n>=576))return null;
  const med=ns=>ns.sort((x,y)=>x-y)[1];
  const axis=vec=>Math.max(0,Math.min(1-share,(med(vec)+.5)/24-share/2));
  return [axis(cells.map(x=>x%24)),axis(cells.map(x=>Math.floor(x/24))),share,share];
}
const examples=[
  /^(?:(?:small|purple|red|green|black|seedless|fresh) )*grapes?$/i,
  /^(?:(?:orange|fresh|sliced|diced|green) )*(?:melon|cantaloupe|muskmelon|honeydew|honeydew melon)(?: chunks?| slices?| pieces?| cubes?)?$/i,
  /^(?:(?:boiled|steamed|sliced|roasted|raw|baby|chopped|diced|fresh) )*carrots?(?: chunks?| slices?| sticks?| pieces?)?$/i,
  /^(?:(?:sliced|grilled|roasted|cooked|green|sauteed|chopped|fresh) )*(?:zucchini|courgettes?)(?: slices?| chunks?| wedges?| pieces?)?$/i,
  /^(?:(?:green|chopped|boiled|stir.fried|cooked) )*(?:green|french|string|yardlong|long|snap) beans?(?: pods?)?$/i,
  /^(?:(?:green|fresh|sliced|chopped|baby|diced|raw|small) )*cucumbers?(?: slices?| chunks?| pieces?| cubes?)?$/i
];
function apply(dish,proposal,second) {
  if(!proposal)return dish;
  if(proposal.remove) {
    const kept=dish.ingredients.filter(v=>!cuke.test(v));
    return kept.length ? {...dish,ingredients:kept}:dish;
  }
  const items=second?.produce;
  if(proposal.add){
    if(!Array.isArray(items)||!items.length||items.length>6||items.some(t=>typeof t!=='string'||t.length>45)||
       !items.some(t=>cuke.test(t.trim())||examples[5].test(t.trim()))||
       items.some(t=>/squash|pickle|zucchini|melon|courgette|胡瓜|南瓜|櫛瓜|涼拌醬/i.test(t)))return dish;
    return {...dish,ingredients:[...dish.ingredients,proposal.target.name]};
  }
  if(!Array.isArray(items)||items.length<1||items.length>10||items.some(x=>typeof x!=='string'||x.length>50||
      /cucumb|gherkin|pickle|黃瓜|青瓜|胡瓜|黄瓜|grapefruit|pomelo|juice/i.test(x)))return dish;
  const t=proposal.target;
  const found=items.filter(v=>t.matches.test(v.trim()) || examples[choices.indexOf(t)].test(v.trim()));
  if(!found.length||proposal.solo && items.length!==found.length)return dish;
  const already=dish.ingredients.some(v=>t.matches.test(v));
  const ingredients=[...new Set(dish.ingredients.flatMap(v=>!cuke.test(v)?[v]:already?[]:[t.name]))];
  if(!ingredients.length)return dish;
  return {...dish,category:proposal.solo?t.name:dish.category,ingredients};
}
const wholeInspect={...inspect,
  prompt:'Identify the actual food in the image using the color, texture, shape, exposed surface and skin of the pieces, including any cut fruit or vegetables. Use common English names. Leave the list empty if unsure.'};
module.exports={proposed,apply,inspect,focus,wholeInspect};
