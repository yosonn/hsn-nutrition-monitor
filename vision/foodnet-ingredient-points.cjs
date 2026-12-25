'use strict';
// Optional location hints. Match only an *entire* already accepted food term,
// then find one interior cell; a patch cannot be used to add a new food.
// No coordinates or locations are supplied to Qwen or nutrition/safety rules.
const foods=new Map();
function add(ids,terms){
  for(const t of terms.split(' ')) {
    if(foods.has(t))throw Error('ambiguous visual term');
    foods.set(t,ids);
  }
}
add([3],'薯條');add([5],'餅乾 曲奇餅乾');add([10],'蛋糕');
add([24],'蛋 荷包蛋 煎蛋 茶葉蛋 炒蛋 雞蛋 滷蛋 水煮蛋 溏心蛋');
add([25],'蘋果');add([28],'酪梨');add([29],'香蕉');add([30],'草莓');
add([31],'櫻桃');add([32],'藍莓');add([33],'覆盆子');add([34],'芒果');add([37],'檸檬');
add([39],'無花果');add([40],'鳳梨');add([41],'葡萄 青葡萄 紅葡萄 紫葡萄');
add([42],'奇異果');add([43],'哈密瓜 香瓜');add([44],'柳橙 柳丁');add([45],'西瓜');
add([46,107],'牛肉 牛腩 牛排 牛腱 牛肋 牛肋排 牛腩肉 牛小排 牛五花');
add([47],'豬肉 五花肉 豬排 豬排骨 排骨 叉燒');add([48],'雞胸肉 雞腿肉 雞腿 雞排 雞肉 鴨腿 鴨肉 雞翅');
add([49],'香腸 熱狗');add([54],'魚 魚肉 魚排 鮭魚 鯖魚 秋刀魚 鱈魚 鯛魚 鱸魚');
add([56],'蝦 蝦子 蝦仁 鮮蝦 草蝦');add([58],'麵包 吐司 土司 印度烤餅');
add([59],'玉米');add([60],'漢堡');add([61],'披薩');add([62],'包子 肉包 饅頭');
add([63],'水餃 餃子 蒸餃 煎餃 鍋貼 餛飩');add([64,65],'麵 麵條 拉麵 烏龍麵 蕎麥麵 義大利麵 義大利直麵');
add([66],'白飯 米飯 糙米飯 白米飯 飯 糯米飯');add([68],'豆腐 板豆腐 嫩豆腐');
add([69],'茄子');add([70],'馬鈴薯');add([71],'蒜頭 大蒜 蒜瓣');
add([72],'白花椰菜');add([73],'番茄 小番茄 紅番茄 聖女番茄 櫻桃番茄');
add([76],'青蔥 蔥花 蔥');add([77],'青江菜 油菜');add([79],'秋葵');add([80],'生菜 萵苣');
add([81],'南瓜');add([82],'黃瓜 小黃瓜 小胡瓜');add([83],'白蘿蔔');add([84],'紅蘿蔔');
add([85],'蘆筍');add([87],'綠花椰菜 青花菜');add([87,72],'花椰菜');
add([88],'芹菜');add([90],'荷蘭豆 豌豆莢');add([91],'高麗菜');add([92],'豆芽菜 豆芽');
add([93],'洋蔥');add([94],'甜椒 青椒 彩椒');add([95,96],'四季豆 敏豆');
add([98],'香菇');add([99],'金針菇');add([104],'木耳 黑木耳');add([110],'蓮藕');
add([112],'大白菜 白菜');add([114],'櫛瓜');add([126],'火龍果');
function classes(term) {
  if(typeof term!=='string')return null;
  return foods.get(term)??foods.get(term
    .replace(/^(?:水煮|香煎|乾煎|蒜炒|清炒|清蒸|燒烤|紅燒|醬燒|鹽烤|新鮮|油炸|切片|涼拌|生|滷|烤|煎|炒|蒸|炸|燙)/u,'')
    .replace(/(?:片|條|塊|絲|丁|粒|段|角|球|半顆)$/u,''))??null;
}
function candidate(heads, ids){
  const n=576,m=24,score=new Float32Array(n);
  let size=0;
  for(let pos=0;pos<n;pos++){
    let p=0,votes=0;
    for(const h of heads){
      if(!ids.includes(h.best[pos]))continue;
      const q=h.prob[pos];
      if(!(q>=.22&&q<=1.001)) continue;
      p+=q;votes++;
    }
    if(votes===3){score[pos]=p/3;size++;}
    else if(votes===2)score[pos]=p*.42;
  }
  if(size<4)return null;
  let result=null;
  for(let pos=0;pos<n;pos++){
    if(score[pos]<.5 || !heads.every(h=>ids.includes(h.best[pos])&&h.prob[pos]>=.22&&h.prob[pos]<=1.001))continue;
    const y=Math.floor(pos/m),x=pos%m;
    let near=0,support=0,strength=0;
    for(let r=Math.max(0,y-2);r<=Math.min(y+2,m-1);r++){
      for(let c=Math.max(0,x-2);c<=Math.min(x+2,m-1);c++){
        const q=score[r*m+c];if(!q)continue;
        if(Math.max(Math.abs(r-y),Math.abs(c-x))<2){near++;support+=q;}
        strength+=q;
      }
    }
    const quality=score[pos]*.53+support/9*.32+strength/25*.15;
    if(result===null||quality>result.quality)
      result={quality,near,pos,size,confidence:score[pos]};
  }
  return result;
}
function mark(ingredients,heads) {
  if(!Array.isArray(ingredients)||!Array.isArray(heads)||heads.length!==3||
     heads.some(h=>h?.best?.length!==576||h?.prob?.length!==576))return [];
  const groups=ingredients.map(classes),output=[];
  for(let index=0;index<groups.length;index++){
    const ids=groups[index];
    if(!ids || groups.some((other,i)=>i!==index&&other?.some(k=>ids.includes(k))))continue;
    const p=candidate(heads,ids);
    if(!p || p.quality<.77 || p.near<6 || p.confidence<.8)continue;
    output.push({index,cell:p.pos});
  }
  return output;
}
module.exports={mark,candidate,classes};
