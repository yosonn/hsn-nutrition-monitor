'use strict';

// Only for an interrupted first response, failed retry and independent
// cookware/food evidence. The truncated text is never parsed as a prediction.
// Each field is a fresh open answer. No class names are supplied to the VLM.
const areas=['left','center','right','foreground','rear'];
const byArea={
  maxTokens:160,bestEffort:true,
  schema:{
    type:'object',properties:{edible:{type:'boolean'},left:{type:'string'},center:{type:'string'},
      right:{type:'string'},foreground:{type:'string'},rear:{type:'string'},mass:{type:['integer','null']}},
    required:['edible',...areas,'mass'],additionalProperties:false
  },
  prompt:'這是食物盤點。只有明確可見食物實體才選 true。分別看照片左側、正中、右側、下方、上方，每個位置填一樣最明顯可食用的食材。沒拍清楚、看不到、名稱不確定或已寫過的食材填空字串。禁止猜菜名、肉種或內餡。只用臺灣繁體中文，不列餐具、包裝或圖片。最後估整餐可食總重量公克，不確定填 null。'
};
const foods=[
 [106,/^(?:(?:烤|滷|燉|炒|涮)?[牛羊豬雞鴨]?肉(?:串|塊|片|條)?)$/,''],
 [24,/^(?:蛋|雞蛋|水煮蛋|煎蛋|荷包蛋|蛋花)$/,'蛋'],
 [54,/^(?:烤|煎|炸)?魚(?:肉|塊|片)?$/,'魚肉'],
 [55,/^(?:蛤蜊|蚌|文蛤|扇貝|貝類)$/,'貝類'],
 [56,/^(?:蝦|大蝦|白蝦|蝦仁|蝦子)$/,'蝦'],
 [58,/^(?:麵包|吐司|法國麵包)$/,'麵包'],
 [65,/^(?:麵|麵條|拉麵|烏龍麵)$/,'麵條'],
 [66,/^(?:飯|白米飯|米飯|白飯)$/,'米飯'],
 [68,/^(?:豆腐|凍豆腐|豆干|豆乾|油豆腐)$/],
 [80,/^(?:生菜|萵苣|蘿蔓)$/,'生菜'],
 [91,/^(?:高麗菜|甘藍菜|包心菜)$/,'高麗菜'],
 [98,/^(?:香菇|冬菇)$/,'香菇'],
 [99,/^金針菇$/],
 [104,/^(?:黑木耳|木耳)$/,'木耳'],
 [112,/^(?:白菜|大白菜)$/],
 [116,/^(?:豆腐皮|豆皮|腐竹)$/,'豆皮'],
 [117,/^(?:魷魚|炒魷魚|烤魷魚)$/,'魷魚'],
 [120,/^(?:丸子|肉丸子|肉丸)$/,'丸子']
];
function extract(obj,heads,unknown){
 if(obj?.edible!==true || !Array.isArray(heads) || heads.length!==3 ||
    areas.some(k=>typeof obj[k]!=='string' || obj[k].length>18))return null;
 const hits=new Map();
 for(const key of areas){
   const value=obj[key].trim(), row=foods.find(f=>f[1].test(value));
   if(!row)continue;
   const [id,,label]=row;
   const active=id>=104 ? heads.slice(1):heads;
   const votes=active.map(h=>h.stats?.[id]).filter(s=>s?.area>=2&&s.score>=.28);
   if(votes.length<2)continue;
   const strong=votes.filter(x=>x.score>=.65&&x.area>=5).length>=2;
   hits.set(id,{label:id===106?unknown:(label||value),strong});
 }
 const values=[...hits.values()];
 if(values.length<2||values.filter(s=>s.strong).length<(values.length===2?2:1))return null;
 const ingredients=values.map(x=>x.label);
 // Intentionally no species, guessed dish, liquid contents, or default weight.
 return {category:ingredients.map(s=>s===unknown?'肉類':s).slice(0,3).join('、'), ingredients,
   estimatedWeightG:null,stapleUnclear:false};
}
module.exports={byArea,extract};
