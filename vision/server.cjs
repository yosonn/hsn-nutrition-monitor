'use strict';
const http = require('node:http');
const {timingSafeEqual} = require('node:crypto');
const sharp = require('sharp');
const Busboy = require('busboy');
const {prepareImage, recognizeUpload} = require('./foodnet-taiwan-vision.cjs');
const {compareLeftover, maxFoodItems} = require('./foodnet-leftover-vision.cjs');
const {createVisionQueue} = require('./foodnet-request-queue.cjs');
const enqueue = createVisionQueue();
const model = 'qwen3-vl:4b-instruct';
const secret = Buffer.from(process.env.QWENVLM_API_KEY || '');
if (secret.length < 32) throw new Error('Missing local service key');
const base = new URL(process.env.HSN_OLLAMA_URL || 'http://127.0.0.1:11434');
if (base.hostname !== '127.0.0.1' || base.protocol !== 'http:') throw new Error('Local Ollama required');
const limit = 12 * 1024 * 1024;
const invalid = status => Object.assign(new Error('Invalid upload'), {status});
function receive(req, pair) {
  const fields = pair ? ['before','after'] : ['image'];
  if (Number(req.headers['content-length']) > limit*fields.length + 65536) throw invalid(413);
  return new Promise((resolve, reject) => {
    const data = Object.create(null);
    let problem = 0;
    let form;
    try { form=Busboy({headers:req.headers,limits:{files:fields.length, fields:pair?1:0, fileSize:limit+1, fieldSize:8192}}); } catch { reject(invalid(400)); return; }
    for (const name of ['fieldsLimit','filesLimit']) form.on(name,()=>{problem=400});
    form.on('file',(key,stream)=>{
      if (!fields.includes(key) || data[key]) {problem=400;stream.resume();return}
      const blocks=[];
      data[key]=blocks;
      stream.on('data',chunk=>blocks.push(chunk));
      stream.on('error',()=>reject(invalid(400)));
      stream.on('end',()=>{
        if(stream.truncated || stream.bytesRead>limit)problem=413;
        data[key]=Buffer.concat(blocks);
        if(data[key].length>limit)problem=413;
      });
    });
    form.on('field',(key,value,info)=>{
      if (key!=='foods'||info.valueTruncated)problem=400;
      else data.foods=value;
    });
    req.once('aborted',()=>reject(invalid(400)));
    form.on('error',()=>reject(invalid(400)));
    form.once('close',()=>{
      if (problem || fields.some(k=>!Buffer.isBuffer(data[k]) || !data[k].length)) return reject(invalid(problem||400));
      resolve(data);
    });
    req.pipe(form);
  });
}
async function validate(buffer){
  const {width,height,format}=await sharp(buffer,{limitInputPixels:35e6}).metadata().catch(()=>({}));
  if(!['jpeg','png','webp'].includes(format) || !width || !height || width*height>35e6) throw invalid(415);
}
async function predict(input,pair,signal){
  const post = async body=>{
    const response=await fetch(new URL('/api/chat',base),{method:'POST',signal,redirect:'error',
      headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
    if(!response.ok) throw new Error('Local model HTTP '+response.status);
    return response.json();
  };
  if (pair) {
    let foods;
    try {foods=JSON.parse(input.foods??'[]')}catch{throw invalid(400)}
    if(!Array.isArray(foods)||foods.length>maxFoodItems||foods.some(x=>typeof x!=='string'|| !x.trim() || x.length>32))throw invalid(400);
    await validate(input.before);
    await validate(input.after);
    return compareLeftover({...input,foods,sharp,model,post});
  }
  await validate(input.image);
  const jpeg=await prepareImage(input.image,sharp,768);
  if(!jpeg)throw invalid(415);
  return recognizeUpload({image:jpeg.toString('base64'),model,post,sharp});
}
let jobs=0;
const server=http.createServer(async(req,res)=>{
  function reply(status,data){
    if(!res.destroyed)res.writeHead(status,{'Content-Type':'application/json; charset=utf-8','Cache-Control':'no-store'}).end(JSON.stringify(data));
  }
  if(req.url==='/health' && req.method==='GET')return reply(200,{ok:true,model,localReview:!!process.env.HSN_INGREDIENT_MODEL});
  const token=Buffer.from(req.headers['x-api-key']||'');
  if(token.length!==secret.length||!timingSafeEqual(token,secret))return reply(401,{error:'unauthorized'});
  const pair=req.url==='/predict-leftover';
  if(req.method!=='POST'||(!pair&&req.url!=='/predict'))return reply(404,{error:'route'});
  if(jobs>=3)return reply(429,{error:'busy'});
  if(!/^multipart\/form-data;/i.test(req.headers['content-type']||''))return reply(400,{error:'multipart'});
  const cancel=new AbortController();
  const signal=AbortSignal.any([cancel.signal,AbortSignal.timeout(270000)]);
  res.on('close',()=>{if(!res.writableEnded)cancel.abort()});
  jobs++;
  try{
    const input=await receive(req,pair);
    const result=await enqueue(()=>predict(input,pair,signal),signal);
    reply(200,result);
  }catch(e){
    const status=e.code==='NO_FOOD'?422:([400,413,415].includes(e.status)?e.status:503);
    console.warn(new Date().toISOString(),req.url,status,e.name,String(e.code||'').slice(0,25));
    reply(status,{error:status===422?'no_food':'recognition_unavailable'});
  }finally{jobs--}
});
// Limit the time a stalled uploader can hold the only inference slot.
server.requestTimeout=45000;
server.headersTimeout=12000;
async function start(){
  const weights=process.env.HSN_INGREDIENT_MODEL;
  if(weights){
    process.env.HSN_INGREDIENT_STRICT='1';
    const {warmup}=require('./foodnet-ingredient-evidence.cjs');
    await warmup(weights);
  }
  const names=await (await fetch(new URL('/api/tags',base),{signal:AbortSignal.timeout(5000),redirect:'error'})).json();
  if(!names.models.some(m=>m.name===model))throw new Error('Pull '+model+' first');
  server.listen(Number(process.env.HSN_VISION_PORT || 18081),'127.0.0.1',()=>console.log('HSN vision ready',model));
}
start().catch(e=>{console.error(e.message);process.exitCode=1});
