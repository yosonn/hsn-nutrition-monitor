'use strict';
// Use this only after the normal passes could not produce a usable meal.
// The identity-bearing field must be corroborated by a distinct visual
// model. Its scores are NEVER embedded in the new prompt.
const entities=[
  [25,/^蘋果$/],[28,/^酪梨$/],[29,/^香蕉$/],[30,/^草莓$/],[31,/^櫻桃$/],
  [32,/^藍莓$/],[33,/^覆盆子$/],[34,/^芒果$/],[36,/^(?:水蜜)?桃$/],
  [37,/^檸檬$/],[38,/^(?:水|西洋)?梨$/],[39,/^無花果$/],
  [40,/^鳳梨$/],[41,/^(?:青|紅|紫|綠)?葡萄$/],[42,/^奇異果$/],
  [43,/^(?:哈密|洋香|甜)瓜$/],[44,/^(?:橘子|柳丁|柳橙|柑橘)$/],
  [45,/^西瓜$/],[70,/^馬鈴薯$/],[73,/^(?:小|櫻桃)?(?:番茄|蕃茄)$/],
  [80,/^(?:美)?生菜$/],[82,/^小黃瓜$/],[84,/^紅蘿蔔$/],
  [87,/^(?:青花菜|花椰菜)$/],[91,/^高麗菜$/],[95,/^四季豆$/],
  [3,/^薯條$/],[4,/^巧克力$/],[5,/^(?:餅乾|馬卡龍|曲奇餅)$/],
  [6,/^爆米花$/],[7,/^(?:雞蛋|焦糖)?布丁$/],
  [8,/^(?:冰淇淋|霜淇淋|優格|優酪乳)$/],[9,/^起司$/],
  [10,/^(?:馬卡龍|(?:杯子|奶油|生日|草莓|巧克力|乳酪)?蛋糕)$/],
  [119,/^(?:(?:杯子|奶油|生日|草莓|巧克力|乳酪)?蛋糕)$/]
];
const milk=/^(?:優格|優酪乳)$/;
function candidates(heads,initial){
  if(heads?.length!==3)return [];
  return entities.filter(([id])=>{
    const list=heads.slice(id>=104?1:0).map(h=>h.stats?.[id]);
    if(list.some(t=>!t||!Number.isFinite(t.score)||!Number.isFinite(t.area)||t.score>1||t.area>576))return false;
    const floor=id===8&&milk.test(initial?.category) ? .7 : .78;
    return list.every(t=>t.score>=floor&&t.area>=8)&&
      list.reduce((s,t)=>s+t.score,0)/list.length >=(floor===.7 ? .78 : .9);
  });
}
function decide(initial,matches,view,normalize) {
 if(!matches?.length||view?.focus!=='single_food'||typeof view.name!=='string'||view.name.length>24)return;
 const name=normalize(view.name.trim()).replace(/^(?:酸奶|優酪)$/,'優格');
 const confirmed=matches.find(([,pattern])=>pattern.test(name));
 if(!confirmed|| (milk.test(name)&&!milk.test(initial?.category)))return;
 // Species or flavour is not implied by the coarse cake/produce class.
 const display=name.endsWith('蛋糕')?'蛋糕':name;
 const weight=initial?.category===display && initial?.estimatedWeightG>0
     ?initial.estimatedWeightG:view.grams;
 return {category:display,ingredients:[display],stapleUnclear:false,
    estimatedWeightG:Number.isInteger(weight)&&weight>=1&&weight<=3000?weight:null};
}
const nameSchema={type:'object',properties:{
  focus:{type:'string',enum:['single_food','drink','meal','not_a_serving']},
  name:{type:'string'},grams:{type:['integer','null']}
},required:['focus','name','grams'],additionalProperties:false};
const itemReview={prompt:'請只依照片判斷主體。主體須是已端上桌或拿在手上的真實食物。單品或重複的同一種食物選 single_food，飲料選 drink，組合餐點選 meal。人物、圖案、擺飾、空餐具、展示櫃或主體不是可食食物都選 not_a_serving。name 只寫一個臺灣繁體中文食品名，不列配料。無法辨認填空字串。不清楚可食重量時 grams 填 null。',maxTokens:54,bestEffort:true,schema:nameSchema};
const amountSchema={type:'object',properties:{
  name:{type:'string'},scope:{type:'string',enum:['one','several','beverage','not_food']},
  grams:{type:'integer',minimum:0,maximum:3000}
},required:['name','scope','grams'],additionalProperties:false};
const amountReview={prompt:'局部食物照片紀錄。先用臺灣繁體中文寫出畫面中央主要可吃的食品名稱，單一品項或同款點心算 one，組合餐點 several，飲料 beverage，其他 not_food。商店展示、包裝圖片、擺飾、人物、空盤或主體不是食物時 name 填空字串並選 not_food。只看照片，不猜口味、內餡、調味或品牌。grams 請依器皿比例和份數估計可見食品總重（公克），不含容器，無法估計時填 0。',schema:amountSchema,maxTokens:54,bestEffort:true};

async function recover(initial,reviewed,heads,reviewPhoto,normalize) {
  if(!initial||initial.ingredients?.length||initial.english?.length||
     !reviewed||reviewed.ingredients?.length>1||initial.stapleUnclear||reviewed.stapleUnclear)return;
  const held=[initial.category,reviewed.category,...(reviewed.ingredients||[])].join('、');
  if(/藥|包裝|酒|牛奶|豆漿|咖啡|飲品|飲料|茶|果汁|柚|魚|肉|蝦|花生|堅果|沙拉|拼盤/.test(held))return;
  const matches=candidates(heads,initial);
  if(!matches.length)return;
  const focus=await reviewPhoto(itemReview);
  const meal=decide(initial,matches,focus,normalize);
  if(!meal||meal.estimatedWeightG!=null)return meal;
  // Do not transfer weight from a conflicting classification or force an
  // assumed portion size. Allow repeated pieces only for the same visible food.
  const estimate=await reviewPhoto(amountReview);
  const same=name=>name.replace(/^(?:小|櫻桃)?蕃茄$/,'番茄').replace(/^(?:小|櫻桃)番茄$/,'番茄');
  if(['one','several'].includes(estimate?.scope)&&typeof estimate.name==='string'&&
      same(normalize(estimate.name))===same(meal.category)&&
      Number.isInteger(estimate.grams)&&estimate.grams>=1&&estimate.grams<=3000)
    return {...meal,estimatedWeightG:estimate.grams};
  return meal;
}
// This veto applies only when both food passes were empty and a third
// pass could not identify a drink. A tiny cropped object at the extreme
// border is not enough to promote a photo of anything else to a beverage.
function clippedDrink(heads) {
  if(heads?.length!==3||heads.some(h=>h.best?.length!==576))return false;
  let peripheral=0;
  for(const head of heads){
    let count=0,left=true,right=true,top=true,bottom=true;
    for(const [i,k] of head.best.entries()){
      if(k<11||k>16)continue;
      count++;
      left&&=i%24<3;right&&=i%24>=21;top&&=i<72;bottom&&=i>=504;
    }
    if(count>14)return false;
    if(count>0&&(left||right||top||bottom))peripheral++;
  }
  return peripheral>=2;
}
module.exports={recover,clippedDrink,candidates,decide};
