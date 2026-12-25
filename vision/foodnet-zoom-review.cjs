'use strict';

// Look at one small, uncertain region while the GPU is doing the first pass.
// This is evidence about a visible side. Never infer a hidden ingredient or
// estimate weight from the number of pixels. The crop stays in memory.
const targets = [59,66,76,77,82,84,87,95,104];
const mean = v => v.reduce((a,b)=>a+b,0)/v.length;
function propose(heads) {
  if (!Array.isArray(heads) || heads.length !== 3 || !heads[0].best) return null;
  const edge = Math.sqrt(heads[0].best.length);
  if (!Number.isInteger(edge) || edge < 10 || heads.some(h=>h.best?.length !== edge * edge)) return null;
  const choices=[];
  for (const id of targets) {
    const active = id>=104 ? heads.slice(1) : heads;
    const stats = active.map(h=>h.stats[id]);
    const score=mean(stats.map(s=>s.score)), peak=Math.max(...stats.map(s=>s.peak));
    const area=mean(stats.map(s=>s.area));
    if (score < .11 || score > (id===82 ? .91 : .83) || peak < .55 || area < .3 || area>24) continue;
    if ((id===66||id===82||id===95) && (score<.30||area<1.5)) continue;
    if (id===84 && [81,94].some(r=>mean(heads.map(h=>h.stats[r].score))>.58)) continue;
    const pts=[];
    for (const h of active) {
      for (let i=0;i<h.best.length;i++)
        if(h.best[i]===id && (!h.prob || h.prob[i]>.16)) pts.push([i%edge,Math.floor(i/edge)]);
    }
    if (pts.length<2) continue;
    let cluster=[];
    for (const [x,y] of pts) {
      const local=pts.filter(([a,b])=>(x-a)**2+(y-b)**2<=(edge/8)**2);
      if(local.length>cluster.length)cluster=local;
    }
    if (cluster.length<2 || cluster.length<pts.length*.38) continue;
    const x=(mean(cluster.map(a=>a[0]))+.5)/edge, y=(mean(cluster.map(a=>a[1]))+.5)/edge;
    choices.push({id,x,y,score,peak,area,priority:peak+(peak-score)*.35});
  }
  return choices.sort((a,b)=>b.priority-a.priority)[0]||null;
}
async function verify(roi,sharp,image,infer,scale=.46) {
  const source=sharp(Buffer.from(image,'base64'),{limitInputPixels:2048*2048});
  const {width:w,height:h}=await source.metadata();
  if (Math.min(w,h)<210 || w/h<.45 || w/h>2.2) return null;
  const width=Math.floor(w*scale),height=Math.floor(h*scale);
  const left=Math.max(0,Math.min(w-width,Math.round(w*roi.x-width/2)));
  const top=Math.max(0,Math.min(h-height,Math.round(h*roi.y-height/2)));
  const crop=(await source.extract({left,top,width,height}).png().toBuffer()).toString('base64');
  const regions=await infer(crop);
  const stats=regions.slice(roi.id>=104 ? 1:0).map(h=>h.stats[roi.id]);
  return {id:roi.id,s:mean(stats.map(z=>z.score)),min:Math.min(...stats.map(z=>z.score)),
    area:mean(stats.map(z=>z.area)),max:Math.max(...stats.map(z=>z.score))};
}
function confirmed(v) {
  return !!v && targets.includes(v.id) && v.s>=.82 && v.min>=.62 && v.area>=5;
}
module.exports={propose,verify,confirmed};
