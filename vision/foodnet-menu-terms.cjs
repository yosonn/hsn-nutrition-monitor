'use strict';
// The local model can return an English ingredient array twice even with
// Chinese prompts. Translate *only complete food names*. Do not accept prose,
// OCR guesses, a single repeated word or a partially translatable list.
const words=new Map();
for(const [id,name,from] of [
  [24,'雞蛋','egg|eggs'],[24,'炒蛋','scrambled eggs'],[24,'煎蛋','fried egg|fried eggs'],
  [25,'蘋果','apple|apples'],[28,'酪梨','avocado|avocados'],[29,'香蕉','banana|bananas'],
  [30,'草莓','strawberry|strawberries'],[31,'櫻桃','cherry|cherries'],[32,'藍莓','blueberry|blueberries'],
  [33,'覆盆子','raspberry|raspberries'],[34,'芒果','mango|mangoes'],[37,'檸檬','lemon|lemons'],
  [40,'鳳梨','pineapple'],[41,'葡萄','grapes|grape'],[42,'奇異果','kiwifruit|kiwi'],[44,'柳橙','orange|oranges'],
  [45,'西瓜','watermelon'],[46,'牛肉','beef'],[46,'牛排','beef steak'],[47,'豬肉','pork'],
  [48,'雞肉','chicken'],[48,'雞胸肉','chicken breast'],[48,'鴨肉','duck meat'],
  [51,'羊肉','lamb'],[54,'魚','fish'],[54,'鮭魚','salmon'],[56,'蝦','shrimp|prawns|shrimps'],
  [58,'麵包','bread'],[58,'烤吐司','toast'],[58,'印度烤餅','naan|naan bread'],
  [59,'玉米','corn'],[63,'餃子','dumplings'],[65,'麵條','noodles'],[66,'白飯','rice|white rice|steamed rice'],
  [68,'豆腐','tofu'],[69,'茄子','aubergine|eggplant'],[70,'馬鈴薯','potato|potatoes'],
  [71,'蒜頭','garlic'],[72,'白花椰菜','cauliflower'],[73,'番茄','tomato|tomatoes'],
  [76,'青蔥','spring onion|scallions|green onion|green onions'],[78,'薑','ginger'],[80,'生菜','lettuce'],
  [81,'南瓜','pumpkin'],[82,'小黃瓜','cucumber|cucumbers'],[84,'紅蘿蔔','carrot|carrots'],
  [85,'蘆筍','asparagus'],[87,'青花菜','broccoli'],[88,'芹菜','celery'],[89,'香菜','cilantro|coriander leaves'],
  [91,'高麗菜','cabbage'],[93,'洋蔥','onion|onions'],[94,'青椒','green bell pepper|green pepper'],
  [94,'青辣椒','green chili|green chillies|green chilli'],[94,'紅辣椒','red chili|red chilli'],
  [95,'四季豆','green beans'],[0,'菠菜','spinach'],[0,'鷹嘴豆','chickpea|chickpeas'],
  [0,'黑胡椒','black pepper'],[0,'香菇','shiitake mushrooms|shiitake'],[0,'香料','spices']
]){
  for(const term of from.split('|'))words.set(term,{id,name});
}
function recoverEnglish(one,two,heads){
  if(!one||!two||!heads?.length || one.stapleUnclear || two.stapleUnclear ||
     !one.estimatedWeightG || !two.estimatedWeightG ||
     one.category!==two.category || !/^[a-z][a-z -]{2,58}$/i.test(one.category) ||
     /\b(?:no|not|non|food|none|drink|beverage|unknown|uncertain|empty|photo|menu|label)\b/i.test(one.category))return null;
  const a=one.english,b=two.english;
  if(!a||!b||a.length!==b.length||a.length<2||a.length>12||!a.every((key,k)=>b[k]===key&&words.has(key)))return null;
  const list=a.map(k=>words.get(k)),ingredients=[...new Set(list.map(x=>x.name))];
  if(ingredients.length<2||!list.some(({id})=>id&&heads.filter(h=>{
    const o=h.stats?.[id];return o?.score>=.55 && o.area>=8;
  }).length>=2))return null;
  // Preserve the recorded estimate. Never turn a translated dish name
  // into new ingredients. The title lists what both model passes saw.
  return {category:ingredients.slice(0,3).join('、'),ingredients,estimatedWeightG:one.estimatedWeightG,stapleUnclear:false};
}
module.exports={recoverEnglish};
