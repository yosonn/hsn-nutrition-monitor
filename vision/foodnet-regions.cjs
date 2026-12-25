'use strict';
// Additional evidence from spatially coherent areas. No names, visit IDs, ground truth or stored meals.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const rule=JSON.parse(fs.readFileSync(path.join(__dirname,'region-config.json'),'utf8'));
const terms=rule.terms.map(row=>row.map(s=>s.normalize('NFKC')));
async function load(ort,opts){
 const content=fs.readFileSync(path.join(__dirname,'regions.onnx'));
 if(crypto.createHash('sha256').update(content).digest('hex')!==rule.hash)throw Error('Additional regions fingerprint mismatch');
 return ort.InferenceSession.create(content,{...opts,intraOpNumThreads:1});
}
function pool(v,idx){
 const out=Array(126).fill(0);
 for(let c=0;c<126;c++){
  if(v[c]<.16)continue;
  const x=Math.floor(idx[c]/24),y=idx[c]%24;
  let adjacent=0,all=0,m=0;
  for(let j=0;j<12;j++){
   const k=c+126*j;
   if(j<5)all+=v[k];
   if(m<4&&Math.max(Math.abs(Math.floor(idx[k]/24)-x),Math.abs(idx[k]%24-y))<=2){
    m++;adjacent+=v[k];
   }
  }
  if(m>=3)out[c]=(all/5+adjacent/4)*.5;
 }
 return out;
}
async function assess(session,tensor){
 const {values,indices}=await session.run({patches:tensor});
 return pool(values.data,Array.from(indices.data,Number));
}
const has=(text,c)=>terms[c].some(x=>text.includes(x));
const strong=(s,c)=>typeof rule.thresholds[c]==='number'&&s[c]>=rule.thresholds[c];
function refine(p,s){
 if(!s||!p||!Array.isArray(p.ingredients)||!p.ingredients.length||!p.category||
     /飲品|果汁|紅茶|奶茶|豆漿|牛奶|咖啡|果醬|調味料|包裝|營養標示|酒類|紅酒/.test(p.category))return p;
 let a=p.ingredients.slice(),n=p.category.normalize('NFKC'),all=a.join('|').normalize('NFKC'),changed=0;
 const score=c=>s[c]||0;
 // Do not infer a particular meat when there are competing species.
 const replace=(i,t)=>{if(i>=0&&!all.includes(t)){a[i]=t;all=a.join('|');changed++}};
 const hasOne=(set)=>Math.max(...set.map(score));
 const ambiguous=/^帶骨禽肉$|^肉類[（(]種類未明[)）]$|^肉末$|^肉片$|^肉絲$|^肉塊$|^絞肉$|^肉類$/;
 const unknown=a.findIndex(x=>ambiguous.test(x));
 if(unknown>=0&&!/牛|豬|雞|鴨|鵝|羊|魚|蝦|蟹|香腸|火腿|培根|肉丸|牛排|排骨|丸子|百頁|素食|素肉|植物肉/.test(n+all)){
  const poultry=a[unknown]==='帶骨禽肉';
  for(const [c,other,word] of [[30,[94,18,59,2,55,112],'雞肉'],[94,[30,18,2,59,56,112],'豬肉'],[18,[30,94,2,59,56,55],'牛肉']]){
   if((!poultry||c===30)&&((poultry&&c===30&&score(c)>=.90&&hasOne(other)<.18)||(strong(s,c)&&hasOne(other)<.38))){
     const term=poultry?'帶骨雞肉':word+(/^(?:肉末|肉片|肉絲|肉塊)$/.test(a[unknown])?a[unknown].slice(1):'');
     replace(unknown,term);
     n=n.replace(poultry?'帶骨禽肉':/肉類[（(]種類未明[)）]|肉末|肉片|肉絲|肉塊|絞肉/,term);
     break;
   }
  }
 }
 // Avoid duplicate generic greens. Replace only when there is spatial support for the specific vegetable.
 const greens=a.findIndex(x=>/^(?:青菜|綠葉菜|綠色蔬菜|綠葉蔬菜|蔬菜|葉菜類)$/.test(x));
 const greenChoice=[24,71,62,23,7,79].filter(c=>strong(s,c)&&!has(all,c)).sort((a,b)=>s[b]-s[a]);
 if(greens>=0&&greenChoice.length&&score(63)<.52){
   const c=greenChoice[0];
   if(c!==7||!has(all,41))replace(greens,terms[c][0]);
 }
 // Cucumber frequently competes with other green sides. Never infer absence from one weak patch alone.
 const cu=a.findIndex(x=>/^(?:烤|煎|炒)?(?:小黃瓜|黃瓜|青瓜)(?:片|絲|塊)?$/.test(x));
 if(cu>=0&&a.length>=3&&!/黃瓜|青瓜|瓜片|涼拌瓜|醃瓜/.test(n)&&score(41)<.15){
  if((strong(s,7)||score(7)>=.87)&&!has(all,7))replace(cu,terms[7][0]);
  else if(a.length>=4&&score(41)<.05&&([24,71,62,23,79,116,63].some(c=>score(c)>.75&&has(all,c))||[7,62,79].some(c=>score(c)>.86))){
    a.splice(cu,1);changed++;all=a.join('|');
  }
 }
 const candidates=rule.add.filter(c=>strong(s,c)).sort((x,y)=>s[y]-s[x]);
 for(const c of candidates){
  if(changed>=2||a.length>=9)break;
  if(has(all,c))continue;
  if(c===7&&/瓜/.test(all)||c===27&&/蘿蔔/.test(all)||c===116&&/椒/.test(all)||c===24&&/白菜|萵苣/.test(all))continue;
  if(c===46&&/玉子|白煮蛋|鵪鶉|蛋|雞卵/.test(all))continue;
  if(c===119&&/豆皮|豆腐|豆乾|豆包/.test(all))continue;
  if(c===12&&/^(?:玉米|玉米段)$/.test(a.find(x=>/玉米/.test(x))||'')){replace(a.findIndex(x=>/玉米/.test(x)),terms[c][0]);continue;}
  if(c===38&&/玉米/.test(all)||c===12&&/玉米/.test(all))continue;
  if(c===22&&/堡|三明治|吐司|漢堡|餅乾|蛋糕|可頌|比薩|披薩|麵包|土司|餐包|麵衣|麵粉|派|燒餅|牛角|油條/.test(n+all))continue;
  if(c===78&&/麵|粄條|河粉|通粉|粉絲|水餃|餛飩|冬粉|拉麵/.test(n+all))continue;
  if(c===108&&/蝦|蟹|花枝|干貝|生魚片/.test(n+all))continue;
  if(c===62&&/豆角|長豆|四季豆|毛豆|豌豆|敏豆/.test(all))continue;
  if(c===23&&/花椰|花菜/.test(all))continue;
  if(c===120&&/番茄醬|蕃茄醬/.test(all))continue;
  if(c===124&&/菇|香菇/.test(all)&&score(77)>.6)continue;
  if(c===124&&a.includes('菇類')){replace(a.indexOf('菇類'),terms[c][0]);continue;}
  if([21,60,91,92].includes(c)&&score(c)<.997)continue;
  if([9,15,21,26,60,64,69,74,83,91,92,114,123].includes(c)&&!/水果|果盤|果沙拉|生菜|沙拉|莓|瓜|鳳梨|香蕉|奇異|莓果|優格|冰|甜點|蛋糕|鬆餅|蘋果|蜂蜜|燕麥|葡萄|水果碗|果肉/.test(n+all))continue;
  a.push(terms[c][0]);changed++;all=a.join('|');
 }
 if(!changed)return p;
 return {...p,category:n,ingredients:a};
}
module.exports={load,assess,pool,refine};
