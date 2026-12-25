'use strict';
// Local CPU only. This module sees only the prepared frame (never a name,
// selected gallery id, expected ingredients, user profile or diary).
const path = require('node:path');
const fs = require('node:fs');
const crypto = require('node:crypto');
const classes=128;
const mean=[.485,.456,.406],sd=[.229,.224,.225];
const opts={executionProviders:['cpu'],intraOpNumThreads:3,interOpNumThreads:1,
  graphOptimizationLevel:'all',executionMode:'sequential',logSeverityLevel:3,
  extra:{session:{intra_op:{allow_spinning:'0'},inter_op:{allow_spinning:'0'}}}};
function checked(dir,file,sha) {
  if(typeof file!=='string'||!/^[a-z0-9_-]+\.onnx$/.test(file))throw new Error('invalid asset');
  const data=fs.readFileSync(path.join(dir,file));
  if(crypto.createHash('sha256').update(data).digest('hex')!==sha)throw new Error('ingredient model checksum mismatch');
  return data;
}
async function initialize(dir) {
  if(!path.isAbsolute(dir))throw new Error('expected absolute local model directory');
  const config=JSON.parse(fs.readFileSync(path.join(dir,'model.json'),'utf8'));
  const dims=config.dims??384,width=config.edge??336;
  if(![336,448,518].includes(width))throw new Error('unsupported image resolution');
  if(config.format!=='hsn-dino14-v1'||!Array.isArray(config.heads)||config.heads.length!==3||![384,768].includes(dims))throw new Error('unsupported model version');
  if (new Set(config.heads.map(h=>h.file)).size !== 3) throw new Error('duplicate classifier');
  const ort=require('onnxruntime-node');
  const create=(id,sha,threads=3)=>ort.InferenceSession.create(checked(dir,id,sha),{...opts,intraOpNumThreads:threads});
  const encoder=await create('encoder.onnx',config.encoder);
  const heads=[];
  for(const m of config.heads)heads.push(await create(m.file,m.sha,1));
  let cuisine;
  if(config.cuisine && process.env.HSN_TAIWAN_DISH!=='0'){
    try{
      if(dims!==384 || width!==336 || config.cuisine.file!=='taiwan101.onnx') throw new Error('invalid meal probe');
      cuisine=await create(config.cuisine.file,config.cuisine.sha,1);
    }catch(e){
      if(process.env.HSN_INGREDIENT_STRICT==='1')throw e;
      console.warn('Meal name review unavailable; keeping existing ingredient checks.');
    }
  }
  let cues;
  if(config.cues && process.env.HSN_PRODUCE_CHECK!=='0'){
    try{
      if(dims!==384 || width!==336 || config.cues.file!=='cues.onnx')throw new Error('invalid visual cue probe');
      cues=await create(config.cues.file,config.cues.sha,1);
    }catch(e){
      if(process.env.HSN_INGREDIENT_STRICT==='1')throw e;
      console.warn('Additional produce check unavailable; keeping existing checks.');
    }
  }
  const regions=await require("./foodnet-regions.cjs").load(ort,opts);
  return {ort,encoder,heads,dims,width,cuisine,cues,regions};
}
function summarize(raw,patches=576) {
  if(!Number.isInteger(patches)||patches<=0||raw.length!==patches*classes)throw new Error('invalid class shape');
  const best=new Uint8Array(patches),prob=new Float32Array(patches),n=new Uint16Array(classes);
  const top=new Float32Array(classes*14),sum=new Float32Array(classes);
  for(let i=0;i<patches;i++){
    let id=0,high=-1;
    for(let c=0;c<classes;c++){
      const v=raw[i*classes+c];
      if (!(v>=0 && v<=1.001)) throw new Error('nonfinite or invalid probability');
      if(v>high){id=c;high=v;}
      sum[c]+=v;
      const pos=c*14;
      if(v<=top[pos+13])continue;
      let j=pos+13;
      for(;j>pos&&v>top[j-1];j--)top[j]=top[j-1];
      top[j]=v;
    }
    if(!(high>0&&high<=1.001))throw new Error('invalid scores');
    best[i]=id;prob[i]=high;n[id]++;
  }
  const stats=[];
  for(let c=0;c<classes;c++){
    const a=c*14;
    let m=0;
    for(let k=a;k<a+14;k++)m+=top[k];
    const score=(top[a]+top[a+1]+top[a+2]+top[a+3])/4;
    stats.push({score,peak:top[a],wide:m/14,area:n[c]*576/patches,mass:sum[c]*576/patches});
  }
  return {stats,best,prob};
}
// A dish has one class token and four register tokens. Pool only the
// 24x24 patch tokens. No second image resize or encoder invocation.
function poolMeal(data) {
  const d=384,n=576;
  if(data.length!==(5+n)*d) throw new Error('unexpected meal embedding size');
  const pooled=new Float32Array(d*4);
  pooled.set(data.subarray(0,d));
  const sum=new Float64Array(d),sq=new Float64Array(d);
  pooled.fill(-Infinity,3*d);
  for(let pos=5*d;pos<data.length;pos+=d){
    for(let k=0;k<d;k++){
      const v=data[pos+k];
      sum[k]+=v;sq[k]+=v*v;
      if(v>pooled[3*d+k])pooled[3*d+k]=v;
    }
  }
  for(let k=0;k<d;k++){
    const m=sum[k]/n;
    pooled[d+k]=m;
    pooled[2*d+k]=Math.sqrt(Math.max(0,sq[k]/n-m*m));
  }
  if(!pooled.every(Number.isFinite))throw new Error('invalid meal embedding');
  return pooled;
}
function topMeals(probs,similarity) {
  // Some probes reserve slot 101 for food outside the catalogue. Never relabel it.
  if(![101,102].includes(probs.length) || similarity.length!==probs.length)throw new Error('invalid meal head size');
  const rows=[];let total=0;
  for(let id=0;id<probs.length;id++){
    const p=probs[id],s=similarity[id];
    if(!(p>=0 && p<=1 && s>=-1.0001 && s<=1.0001))throw new Error('invalid meal score');
    total+=p;
    rows.push({id,p,similarity:s});
  }
  if(Math.abs(total-1)>.0001)throw new Error('invalid meal total');
  return rows.sort((a,b)=>b.p-a.p).slice(0,5);
}
// A weakly supervised patch classifier. The three largest logits per head
// are pooled first. Raw coordinates are only corroborating evidence.
function poolCues({hits,indices}){
  if (hits?.dims?.join(',')!=='3,81'||indices?.dims?.join(',')!=='3,81')
    throw new Error('invalid cue shape');
  const sigmoid=x=>1/(1+Math.exp(-x));
  return Array.from({length:27},(_,tag)=>{
    const cells=[],means=[];
    for(let h=0;h<3;h++){
      let sum=0;
      for(let n=0;n<3;n++){
        const index=n*81+h*27+tag;
        const logit=hits.data[index],cell=Number(indices.data[index]);
        if(!Number.isFinite(logit)||!Number.isInteger(cell)||cell<0||cell>=576)throw new Error('invalid cue score');
        sum+=logit;
        if(n===0)cells.push(cell);
      }
      means.push(sum/3);
    }
    return {p:sigmoid((means[0]+means[1]+means[2])/3),
      lo:sigmoid(Math.min(...means)),hi:sigmoid(Math.max(...means)),cells};
  });
}

// A colour veto only for the generic word "青菜" on a well exposed meal.
// Never assign a species from colour. Low light, casts and small frames
// abstain. Reuse the exact sRGB buffer already prepared for the encoder.
function noVisibleGreen(pixels){
  if (pixels?.length!==336*336*3) return false;
  let green=0,lime=0,lit=0,mid=0;
  for(let i=0;i<pixels.length;i+=3){
    const r=pixels[i],g=pixels[i+1],b=pixels[i+2];
    if(r>120&&g>120&&b>100)lit++;
    if(g>=75)mid++;
    if(g<24||g-b<15)continue;
    if(r<=g-3 && ++green>34)return false;
    if(r<=g+.18*(g-b) && ++lime>168)return false;
  }
  return lit>=11290 && mid>=39514;
}
async function extract(engine,sharp,image,whole=true) {
  const {ort,encoder,heads,dims,width}=engine;
  const patches=(width/14)**2;
  const pixels=await sharp(Buffer.from(image,'base64'),{limitInputPixels:2048*2048})
    .resize(width,width,{fit:'fill',kernel:sharp.kernel.lanczos3}).removeAlpha().toColourspace('srgb').raw().toBuffer();
  const count=width*width;
  if(pixels.length!==count*3)throw new Error('invalid input');
  const input=new Float32Array(count*3);
  for(let k=0;k<3;k++){
    const offset=k*count;
    for(let j=0;j<count;j++)input[offset+j]=(pixels[3*j+k]/255-mean[k])/sd[k];
  }
  const output=await encoder.run({pixel_values:new ort.Tensor('float32',input,[1,3,width,width])});
  const embedding=output[encoder.outputNames[0]];
  if(embedding.dims.join(',')!==[1,patches+5,dims].join(','))throw new Error('invalid feature grid');
  // Skip CLS and four register tokens. The remaining image patches are row-major.
  const x=new ort.Tensor('float32',embedding.data.subarray(5*dims),[patches,dims]);
  const predictions=[];
  for(const head of heads)predictions.push(summarize((await head.run({patches:x})).probs.data,patches));
  if(whole)predictions.noGreen=noVisibleGreen(pixels);
  if(whole && engine.cuisine){
    try{
      const summary=new ort.Tensor('float32',poolMeal(embedding.data),[1,1536]);
      const {probs,similarity}=await engine.cuisine.run({summary});
      predictions.cuisine=topMeals(probs.data,similarity.data);
    }catch(e){
      if(process.env.HSN_INGREDIENT_STRICT==='1')throw e;
      engine.cuisine=null;
      console.warn('Meal name checks paused; using verified ingredient stages.');
    }
  }
  if(whole && engine.cues){
    try{
      predictions.cues=poolCues(await engine.cues.run({patches:x}));
    }catch(e){
      if(process.env.HSN_INGREDIENT_STRICT==='1')throw e;
      engine.cues=null;
      console.warn('Additional produce check paused; keeping existing ingredient stages.');
    }
  }
  if(whole && engine.regions) predictions.regions=await require("./foodnet-regions.cjs").assess(engine.regions,x);
  return predictions;
}

async function warmup(dir) {
  model = initialize(dir);
  await model;
}

let model,disabledUntil=0;
async function inspect(sharp,image,allowZoom=true) {
  const dir=process.env.HSN_INGREDIENT_MODEL;
  if(!dir||!sharp||typeof image!=='string'||!image.length||Date.now()<disabledUntil)return null;
  try{
    if(!model){
      if(require('node:os').freemem()<2400*1024*1024)throw new Error('not enough available memory');
      model=initialize(dir).then(engine=>{
        console.info('Ingredient review ready: local CPU / '+engine.width+' px / '+engine.dims+' features.');
        return engine;
      }).catch(error=>{model=undefined;throw error;});
    }
    const engine=await model;
    const full=await extract(engine,sharp,image,allowZoom);
    if (allowZoom && require('node:os').freemem()>3400*1024*1024) {
      const {propose,verify}=require('./foodnet-zoom-review.cjs');
      const roi=propose(full);
      if(roi) full.zoom=await verify(roi,sharp,image,crop=>extract(engine,sharp,crop,false));
    }
    return full;
  }catch(e){
    if(process.env.HSN_INGREDIENT_STRICT==='1')throw e;
    // Fail back to the existing Qwen reviews. No image, account or file path in the log.
    console.warn('Ingredient review temporarily unavailable; continuing with local vision.');
    disabledUntil=Date.now()+60000;
    return null;
  }
}
module.exports={warmup,noVisibleGreen,inspect,extract,initialize,summarize,poolMeal,topMeals,poolCues};
