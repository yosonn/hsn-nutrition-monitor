'use strict';

// A second dish is often at a different scale. Look only when independent
// shape evidence found another bowl and the name is still generic.
// Fixed coordinates or the contents of a gallery are never used.
const detail = {
  schema:{type:'object',properties:{appearance:{type:'string'},foods:{type:'array',items:{type:'string'}},dish:{type:'string'}},
    required:['appearance','foods','dish'],additionalProperties:false},
  bestEffort:true, maxTokens:145,
  prompt:'先辨識碗內湯色、清澈或勾芡，再依臺灣常見湯品外觀選最接近的菜名。appearance 只形容湯色濃稠度，foods 列出明確看得到的食材。湯名 dish 參考：清淡湯底飄蛋絲是蛋花湯，深色薄葉像紫菜湯，有圓丸看貢丸湯，白黃稠湯有玉米看玉米濃湯，棕橙色勾芡帶多種切絲配料看酸辣湯，濁湯細懸浮物看味噌湯，紅色有番茄塊看番茄湯，有白色根莖大塊看蘿蔔湯。也可填其他湯名。不清楚填湯品；不是湯填無。不依搭配的主食猜菜名，也不猜味道或調味料。用繁體中文回覆。'
};
function locateBowl(heads){
  if(!Array.isArray(heads) || heads.length!==3||!heads.every(h=>h?.best?.length))return null;
  const side=Math.sqrt(heads[0].best.length);
  if(!Number.isInteger(side)||side<10||heads.some(h=>h.best.length!==side*side))return null;
  const seen=new Set(),chunks=[];
  const votes=(p,cls)=>heads.filter(h=>cls.includes(h.best[p]) && (!h.prob || h.prob[p]>.16)).length;
  for(let p=0;p<side*side;p++){
    if(seen.has(p)||votes(p,[57,68,104])<2)continue;
    const nodes=[p];seen.add(p);
    let seeds=0;
    for(let i=0;i<nodes.length;i++){
      const c=nodes[i],left=c%side,top=Math.floor(c/side);
      if(votes(c,[57,68,104])>=2)seeds++;
      for(let y=Math.max(0,top-1);y<=Math.min(top+1,side-1);y++)for(let x=Math.max(0,left-1);x<=Math.min(left+1,side-1);x++){
        const k=y*side+x;
        if(seen.has(k)||votes(k,[57,68,104])<1||votes(k,[63])>=2)continue;
        nodes.push(k); seen.add(k);
      }
    }
    if(seeds>=3)chunks.push({nodes,seeds});
  }
  if(!chunks.length)return null;
  const {nodes}=chunks.sort((a,b)=>b.seeds-a.seeds)[0];
  const xs=nodes.map(k=>k%side),ys=nodes.map(k=>Math.floor(k/side));
  const x=Math.min(...xs),y=Math.min(...ys),w=Math.max(...xs)-x+1,h=Math.max(...ys)-y+1;
  if(w*h>side*side*.50 || w<2 || h<2 || Math.max(w/h,h/w)>3)return null;
  const dim=Math.max(w,h)+4;
  const left=Math.max(0, x+(w-dim)/2),top=Math.max(0,y+(h-dim)/2);
  return [left/side,top/side,Math.min(dim,side-left)/side,Math.min(dim,side-top)/side];
}
function applyBowl(proposal,ingredients,grid,local){
  if (!proposal || typeof proposal.dish !== 'string' || proposal.dish.length > 24 ||
      !Array.isArray(proposal.foods) || !Array.isArray(grid) || grid.length !== 3 ||
      typeof proposal.appearance !== 'string' || !Array.isArray(ingredients) ||
      !ingredients.includes('高湯')) return ingredients;
  if (!/湯|汤|羹/.test(proposal.dish??'') || /不明|無法|可能|不是|不確|沒有|疑似|^非.*湯|醬/.test(proposal.dish))return ingredients;
  const labels=proposal.foods.filter(f=>typeof f==='string'&&f.length<18&&!/可能|不確定|未見|無|不含|沒有|疑似|看不清|不是/.test(f)).join('、');
  const agrees=(k,score)=>grid.filter(h=>h?.stats?.[k]?.score>=score&&h.stats[k].area>=1).length>=2;
  const nearby=(k,score)=>Array.isArray(local) && local.filter(h=>h?.stats?.[k]?.score>=score && h.stats[k].area>=3).length>=2;
  const add=[];
  if(/豆腐/.test(labels)&&(agrees(68,.34)||(agrees(68,.2)&&nearby(68,.76)))&&!ingredients.some(q=>/豆腐|豆製品/.test(q)))add.push('豆腐');
  // Mushroom strips are hard to distinguish at meal scale. Confirm the
  // close-up with the full grid before using a more specific visible name.
  const fungus = /香菇|菇類|菌菇/.test(labels) && agrees(104,.4) && nearby(104,.69)
    && !nearby(98,.3) && !agrees(98,.3);
  if(((/木耳/.test(labels)&&agrees(104,.34))||fungus)&&!ingredients.some(q=>/木耳|菇/.test(q)))add.push('木耳');
  if(/(?:紅|胡)[蘿萝][蔔卜]/.test(labels)&&agrees(84,.07)&&nearby(84,.72)
     && !nearby(81,.4)&&!nearby(94,.45)&&!ingredients.some(q=>/紅蘿蔔|胡蘿蔔|南瓜/.test(q)))add.push('紅蘿蔔');
  if(/(?:青蔥|蔥花|香蔥)/.test(labels)&&agrees(76,.56)&&!ingredients.some(q=>/蔥|韭菜/.test(q)))add.push('蔥花');
  const merged=[...new Set([...ingredients,...add])];
  const solids=merged.some(x=>/豆腐|木耳/.test(x));
  if(/^蛋花[湯汤]$/.test(proposal.dish) && /清澈|透明|清湯|清淡|clear|transparent/i.test(proposal.appearance)
     && !/濃|稠|褐|勾芡|不透明|not clear|opaque|thick|brown/i.test(proposal.appearance) && /蛋(花|絲)/.test(labels)
     && merged.some(x=>/蛋花|蛋絲/.test(x))) return merged.map(x=>x==='高湯'?'蛋花湯':x);
  if(!solids || !/酸辣[湯汤]/.test(proposal.dish??'') || !/濃|稠|褐|棕|橘|紅|勾芡|琥珀|橙|thick|amber|brown|orange|reddish|viscous/i.test(proposal.appearance)) return merged;
  if(!merged.some(x=>/蛋花|紅蘿蔔|木耳/.test(x))&&!/蛋花|紅蘿蔔|木耳|胡蘿蔔/.test(labels)) return merged;
  return merged.map(x=>x==='高湯'?'酸辣湯':x);
}
module.exports={detail,locateBowl,applyBowl};
