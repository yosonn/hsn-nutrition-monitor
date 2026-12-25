'use strict';

const $ = id => document.getElementById(id);
const hide = (id, hidden) => { $(id).hidden = hidden; };
const text = (id, value) => { $(id).textContent = value; };
const svgNS = 'http://www.w3.org/2000/svg';
const units = [
  ['kcal','熱量','kcal'], ['protein','蛋白質','g'], ['carbs','碳水化合物','g'],
  ['fat','脂肪','g'], ['sodium','鈉','mg'], ['fiber','膳食纖維','g']
];
const MB = 1024 * 1024;
const TTL = 10 * 60 * 1000;
const localHttp = location.protocol !== 'https:' && !['127.0.0.1','localhost','[::1]'].includes(location.hostname);
const wait = ms => new Promise(resolve => setTimeout(resolve, ms));
let service = null, configuration = '', statusTimer, statusInFlight = false, statusRetryAt = 0;
let phase = 'input', photo = null, sample = '', generation = 0, expiryAt = 0, expiryTimer;
let job = '', pollAbort, elapsedTimer, cameraStream, cameraVersion = 0;
// Repeated status polls must not re-announce unchanged prompts.
function liveText(id,value){
  if($(id).textContent!==value)text(id,value);
}
let formMessage = '', reconnect = false;
// 429 is a rejected upload, never a pending job. Keep the user's selection
// in this tab and wait for a second, explicit tap. Progress GETs are separate.
let uploadRetry=null, uploadTimer;
function rejectedUpload(retryAfter) {
  const seconds = /^\d+$/.test(retryAfter||'') ? Math.min(60,Math.max(1,Number(retryAfter))) : 0;
  uploadRetry={until:Date.now()+(seconds?seconds*1000:1500),seconds};
  const state=uploadRetry;
  const refresh=()=>{
    if(uploadRetry!==state)return;
    if(Date.now()<state.until){uploadTimer=setTimeout(refresh,Math.min(1000,state.until-Date.now()));syncControls();return;}
    syncControls();status();
  };
  refresh();
}

function element(tag, value, className) {
  const node = document.createElement(tag);
  if (value != null) node.textContent = value;
  if (className) node.className = className;
  return node;
}
function icon(name) {
  const svg = document.createElementNS(svgNS,'svg'), use = document.createElementNS(svgNS,'use');
  svg.classList.add('icon');
  svg.setAttribute('aria-hidden','true');
  use.setAttribute('href','#' + name);
  svg.append(use);
  return svg;
}
function message(value = '', retry = false) {
  formMessage = value;
  reconnect = retry;
  drawNotice();
}
function drawNotice() {
  const editing = screen==='scan'&&(phase === 'input' || phase === 'preparing');
  const paused = editing && service && (!service.ready || !service.accepting);
  const full = editing && !current && service && service.busy >= service.capacity;
  const offline = editing && service === false;
  const throttled = statusRetryAt && (editing || screen !== 'scan');
  const autoMessage = throttled ? '這台裝置查詢較頻繁，稍候會自動更新。' : offline ? '暫時無法連線。請確認仍連著現場 Wi-Fi，或洽工作人員。'
    : paused ? (service.accepting ? '服務準備中，請稍候。' : '此體驗碼已暫停。請洽攤位人員，開放後再掃描新的體驗碼。')
    : full ? '目前已有兩份餐點在處理，請稍候。' : '';
  const hold = editing && uploadRetry && uploadRetry.until > Date.now();
  const queueNote = hold ? (uploadRetry.seconds
    ? '請約 '+uploadRetry.seconds+' 秒後再試。已保留照片。'
    : '目前多人上傳，已保留你的照片。') : '';
  const notice=formMessage || (offline || paused ? autoMessage : queueNote || autoMessage);
  liveText('message', notice);
  hide('notice', !notice);
  hide('retry', formMessage ? !reconnect : !offline);
}
function makeVisit(){
  return Array.from(crypto.getRandomValues(new Uint8Array(16)),n=>n.toString(16).padStart(2,'0')).join('');
}
let visit=makeVisit(), screen='scan', current=null, records=[], selected=['general'];
let editingId='',actionVersion=0;
let busy=false, selectedAtSubmit='general', pendingOptions=null;
const headers=(extra={})=>({'X-HSN':'1','X-HSN-Visit':visit,...extra});
const picks=()=> selected.join(',');
function profileName(p){
  return p.group==='過敏原' && !p.name.endsWith('過敏') ? p.name+'過敏' : p.name;
}
function selectedNames(){
  return (service?.profiles||cachedOptions).filter(p=>selected.includes(p.id)).map(profileName).join('、') || '一般飲食';
}
let cachedOptions=[];
function updateOptions(container,selection){
  for(const input of container.querySelectorAll('input'))input.checked=selection.includes(input.value);
}
function buildOptions(container,values){
  container.replaceChildren();
  for(const group of [...new Set(values.map(x=>x.group))]){
    const row=element('fieldset');
    row.append(element('legend',group));
    for(const item of values.filter(x=>x.group===group)){
      const label=element('label',null,'option'), input=element('input');
      input.type='checkbox';input.name=container.id+'-option';input.value=item.id;
      input.addEventListener('change',()=>{
        const draft=container.id==='other-profiles';
        let next=(draft?pendingOptions:selected).filter(x=>x!=='general'&&x!==item.id);
        if(input.checked&&item.id!=='general')next.push(item.id);
        if(!next.length||item.id==='general')next=['general'];
        if(draft)pendingOptions=next;
        else {selected=next;invalidateViews();}
        updateOptions(container,next);syncControls();
      });
      label.append(input,element('span',item.name));
      row.append(label);
    }
    container.append(row);
  }
  updateOptions(container,selected);
}
function invalidateViews(){
  hide('day-report',true);
  $('day-report').querySelector('details').open=false;
  $('suggestions').replaceChildren();
}
function syncControls() {
  const ready=service&&service.ready&&service.accepting;
  const full=ready&&service.busy>=service.capacity;
  const pending=phase==='pending', result=phase==='result', preparing=phase==='preparing';
  const active=!!photo||preparing||!!expiryAt||!!records.length;
  const scan=screen==='scan', picking=scan&&!result&&!pending&&!photo;
  const editing=scan&&!pending&&!result&&!!photo;
  const comparing=editing&&!!job&&!!current;
  document.body.dataset.state=scan?(result?'result':pending?'waiting':editing?'confirm':'pick'):screen;
  for(const b of document.querySelectorAll('nav button')){
    if(b.dataset.screen===screen)b.setAttribute('aria-current','page');else b.removeAttribute('aria-current');
    b.disabled=pending||preparing||busy;
  }
  text('count',records.length);hide('count',!records.length);
  hide('layout',!scan);hide('day',screen!=='day');hide('recipe',screen!=='recipe');
  hide('options',scan);hide('steps',!scan);
  const step=picking?1:editing?2:3;
  [...$('steps').children].forEach((item,i)=>{
    if(i===step-1)item.setAttribute('aria-current','step');else item.removeAttribute('aria-current');
    item.classList.toggle('passed',i<step-1);
  });
  hide('privacy-copy',!picking||localHttp);
  hide('lan-notice',!localHttp||!(picking||editing));
  $('frame').classList.toggle('has-file',!!photo);
  hide('sources',!picking);
  hide('samples-box',!picking||!$('samples').children.length);
  hide('settings',!editing);hide('back-result',!comparing);
  hide('waiting',!pending);hide('result',!result);
  hide('scanning',!pending);hide('photo-progress',!preparing);hide('preview',!photo);
  hide('finish',!active);hide('expiry',!active);
  hide('remove',!editing);
  text('alias','訪客 '+visit.slice(0,4).toUpperCase()+' ・ ');
  text('selection',selectedNames());
  text('title',screen==='day'?'體驗日誌':screen==='recipe'?'找一餐好搭配':
    result?'辨識結果':pending?'分析中':comparing?'換個情境比較':editing?'照片準備好了':'今天吃什麼？');
  text('photo-label',editing?(sample?'已選範例餐點':'已選餐點照片'):'選擇餐點照片');
  text('intro',screen==='day'?'只顯示你這次記下的餐點。':screen==='recipe'?'依模擬條件挑菜色，看看怎麼煮、怎麼點。':
    result?'套用 '+selectedNames():pending?'':editing?'':'拍照或選範例，查看六項營養與飲食提醒。');
  document.querySelectorAll('#sources button,#samples button').forEach(b=>b.disabled=phase!=='input');
  for(const b of $('samples').children)b.setAttribute('aria-pressed',String(b.dataset.id===sample));
  const waiting = !!uploadRetry && uploadRetry.until>Date.now();
  $('submit').disabled=!editing||!ready||(!comparing&&(full||waiting))||!cachedOptions.length||busy;
  const retryLabel=waiting&&uploadRetry.seconds ? '請稍候 '+Math.max(1,Math.ceil((uploadRetry.until-Date.now())/1000))+' 秒' : '請稍候再送出';
  liveText('submit-label',comparing?'套用設定，更新分析':waiting?retryLabel:full?'目前額滿，請稍候':sample?'開始辨識這份餐點':'上傳並開始辨識');
  liveText('submit-help',comparing?'沿用原本的食材和份量，不必再上傳。':
    statusRetryAt?'稍候會自動更新，請保留照片。':!ready?'等待主機連線…':waiting||full?'按鈕亮起時，請再按一次，不必重選照片。':
    uploadRetry?'可以送出了，請按上方按鈕開始辨識。':
    selected[0]==='general'?'可直接辨識，或先選下方的飲食設定。':'將套用 '+selectedNames());
  liveText('status',statusRetryAt?'稍候更新':service===null?'連線中':!service?'連線中斷':!ready?'暫停收件':full?'忙碌中':'服務正常');
  $('status').className='status'+(ready&&!full?' ready':service!==null?' caution':'');
  $('edit-profile').disabled=!cachedOptions.length||busy;
  $('find').disabled=busy||!service?.accepting;
  $('source').disabled=$('recipe-meal').disabled=$('prefer-meal').disabled=busy;
  $('to-recipes').disabled=busy;
  hide('link-meal',!current?.ingredients?.length);
  $('apply').disabled=$('back-result').disabled=$('remove').disabled=busy;
  for(const el of $('profiles').querySelectorAll('input'))el.disabled=busy;
  $('analyze-day').disabled=busy||!service?.accepting;
  $('compare').disabled=busy;
  $('view-food').disabled=busy;
  $('save').disabled=busy;
  $('leftovers').disabled=busy;
  hide('edit-food',records.some(e=>e.id===job));$('edit-food').disabled=busy;
  for(const b of $('quick-choices').querySelectorAll('button'))b.disabled=busy;
  hide('quick-food',!$('quick-choices').childElementCount||records.some(e=>e.id===job));
  text('save-label',records.some(item=>item.id===job)?'查看日誌':'記入日誌');
  drawNotice();
}
function configure(data) {
  const key = JSON.stringify([data.profiles,data.samples]);
  if (configuration === key) return;
  cachedOptions=data.profiles;
  buildOptions($('profiles'),data.profiles);
  buildOptions($('other-profiles'),data.profiles);
  const samples = [];
  for (const item of data.samples || []) {
    if (!/^\/samples\/[a-zA-Z0-9_-]+\.jpe?g$/i.test(item.url)) continue;
    const button = element('button',null,'sample'), img = element('img');
    button.dataset.id = item.id;
    img.alt = '';
    img.src = item.url;
    button.setAttribute('aria-label',item.name);
    button.append(img,element('span',item.name === '水餃與酸辣湯' ? '水餃配湯' : item.name));
    button.addEventListener('click',() => selectPhoto(async () => {
      const r = await request(item.url,{},12000);
      if (!r.ok) throw new Error('讀取範例失敗，請稍後重試。');
      // Server-prepared gallery JPEGs already omit metadata. Avoid another lossy encode.
      const jpeg = await r.blob();
      if (jpeg.type !== 'image/jpeg' || !jpeg.size || jpeg.size > 4*MB) {
        throw new Error('範例照片無法使用，請換一張照片。');
      }
      return jpeg;
    },item.id));
    samples.push(button);
  }
  $('samples').replaceChildren(...samples);
  hide('samples-box', !samples.length);
  configuration = key;
}
async function request(url, options={}, timeout=8000, controller=new AbortController()) {
  const timer = setTimeout(() => controller.abort(),timeout);
  try {
    return await fetch(url, {cache:'no-store',credentials:'same-origin',redirect:'error',
      ...options,headers:headers(options.headers),signal:controller.signal});
  } finally { clearTimeout(timer); }
}
// Reconnect to the *existing* job. A transient read failure must never
// resubmit a photo or start another inference. Do not retry mutations.
async function readJob(id,valid,controller,inProgress,deadline) {
  let failures=0;
  while(valid() && Date.now()<deadline){
    const cancel=controller();
    try {
      const res=await request('/api/jobs/'+encodeURIComponent(id),{},9000,cancel);
      if(!valid())return null;
      if(res.status===429){
        const seconds=Math.min(60,Math.max(1,Number(res.headers.get('Retry-After'))||4));
        inProgress('主機忙碌中，稍後會自動取得結果，無須重傳。');
        await wait(Math.min(seconds*1000,Math.max(0,deadline-Date.now())));
        continue;
      }
      if(res.status>=500)throw Error();
      return res;
    }catch{
      if(!valid())return null;
      if(++failures>4)throw Error('暫時無法連線，請連回現場 Wi-Fi 再試。');
      inProgress('正在重新連線，照片已送出，不必再次上傳。');
      await wait(2200);
    }
  }
  if(!valid())return null;
  throw Error('等候辨識結果的時間過長，請稍後再試。');
}
async function status() {
  clearTimeout(statusTimer);
  if (statusInFlight || document.hidden) return;
  // Returning from a camera or the app switcher can trigger several status
  // events. Respect the read limit on all of them, independently of uploads.
  const delay=statusRetryAt-Date.now();
  if(delay>0){statusTimer=setTimeout(status,delay);return;}
  statusInFlight = true;
  try {
    const res = await request('/api/status',{},5000);
    if (res.status===429) {
      const seconds=Math.min(60,Math.max(1,Number(res.headers.get('Retry-After'))||4));
      statusRetryAt=Date.now()+seconds*1000;
      service=service?{...service,ready:false,accepting:false}:null;
      return;
    }
    statusRetryAt=0;
    if (!res.ok) throw new Error();
    const data = await res.json();
    if (!Array.isArray(data.profiles) || !data.profiles.length) throw new Error();
    if (phase !== 'result' && phase !== 'pending') configure(data);
    service = data;
  } catch {
    statusRetryAt=0;
    service = false;
  } finally {
    statusInFlight = false;
    syncControls();
    const normal=service && service.ready && service.accepting && !service.busy ? 15000 : 4000;
    statusTimer = setTimeout(status,statusRetryAt?Math.max(0,statusRetryAt-Date.now()):normal);
  }
}

function removePreview() {
  if (photo) URL.revokeObjectURL($('preview').src);
  $('preview').removeAttribute('src');
  $('preview').alt = '待辨識的餐點';
  photo = null;
  sample = '';
}
function clearResults() {
  clearPoints();
  hide('view-food',true);
  for (const id of ['meal','ingredients','weight','summary','detail','nutrients','feedback']) $(id).replaceChildren();
  $('report').open=false;
  showExamples(null);
  foodBreakdown($('food-breakdown'),null);
  showDeductions($('intake-changes'),null);
  clearBasis();
  text('elapsed','');
  text('progress','');
}
function releaseJob(id,sentVisit=visit) {
  if (!id) return;
  // A request in flight may outlive navigation. The server also expires abandoned jobs.
  fetch('/api/jobs/' + encodeURIComponent(id), {method:'DELETE',headers:headers({'X-HSN-Visit':sentVisit}),keepalive:true,
    credentials:'same-origin',redirect:'error'}).catch(() => {});
}
function reset({keepPhoto=false, keepProfile=false, note=''}={}) {
  clearTimeout(uploadTimer);uploadRetry=null;
  generation++;
  $('handoff').open=false;
  text('pin','');
  $('share').disabled=false;
  clearTimeout(shareTimer);
  stopCamera();
  clearInterval(elapsedTimer);
  pollAbort?.abort();
  pollAbort = null;
  releaseJob(job);
  job = '';current=null;corrections.forget();
  $('prefer-meal').checked=false;text('meal-reference','');
  $('suggestions').replaceChildren();
  clearResults();
  if (!keepPhoto) {

    removePreview();
    $('file').value = $('camera-file').value = '';
  }
  if(!keepProfile){selected=['general'];updateOptions($('profiles'),selected);}
  phase = 'input';
  message(note);
  syncControls();
}
// Only an opaque navigation marker goes in history. The in-memory map has
// no photo, visitor credential, job ID, choice or meal content. A reload or
// the next visitor cannot reconstruct a previous screen from these markers.
const navigation=(()=>{
  const pages=new Map();
  let moving=false, resultGeneration=0;
  function state(){
    return screen!=='scan'?screen:
      phase==='result'||phase==='pending'?'result':
      photo||phase==='preparing'?'confirm':'pick';
  }
  function remember(replace=false){
    if(moving)return;
    try {
      const next=state(),old=pages.get(history.state?.hsnView);
      if(old?.name===next&&old.g===resultGeneration)return;
      const key=makeVisit();
      // No fragment or query parameter is created. If history is unavailable,
      // all ordinary on-screen navigation continues to work.
      if(replace)history.replaceState({hsnView:key},'');
      else history.pushState({hsnView:key},'');
      pages.set(key,{name:next,g:resultGeneration});
      if(pages.size>48)pages.delete(pages.keys().next().value);
    }catch{}
  }
  function clear(){
    pages.clear();resultGeneration++;
    remember(true);
  }
  function move(e){
    const to=pages.get(e.state?.hsnView);
    if(!to)return;
    const wasVisit=visit;expire();
    if(wasVisit!==visit)return;
    const modal=document.querySelector('dialog[open]');
    if(modal||busy){
      if(!busy&&modal)modal.close();
      remember(true);
      return;
    }
    moving=true;
    try{
      if(phase==='pending')reset({keepPhoto:true,keepProfile:true,note:'已取消，本次不會自動重新上傳。'});
      else if(phase==='preparing')reset({keepProfile:true});
      // Old entries cannot select, restore or discard a more recent meal.
      if(to.g!==resultGeneration)return;
      if(to.name==='day'||to.name==='recipe'){switchScreen(to.name);return;}
      screen='scan';
      if(to.name==='pick'){
        if(photo)reset({keepProfile:true});
      }else if(to.name==='confirm'&&photo){
        phase='input';
      }else if(to.name==='result'&&job&&current){
        selected=selectedAtSubmit.split(',');
        updateOptions($('profiles'),selected);phase='result';
      }
      syncControls();goTop();
    }finally{moving=false;}
  }
  try{history.scrollRestoration='manual';}catch{}
  window.addEventListener('popstate',move);
  remember(true);
  return {remember,clear,newMeal(){
    resultGeneration++;
    // The current view is the prior pick screen. Keep its back target
    // associated with the incoming selection even after replacing a meal.
    remember(true);
  }};
})();
function goTop() {
  $('title').focus({preventScroll:true});
  window.scrollTo(0,0);
}
function closeVisit(note=''){
  actionVersion++;busy=false;leftovers.clear();
  if(expiryAt)fetch('/api/visit',{method:'DELETE',keepalive:true,headers:headers(),credentials:'same-origin',redirect:'error'}).catch(()=>{});
  clearTimeout(expiryTimer);expiryAt=0;
  text('time-left','本頁暫存 10 分鐘');
  for(const dialog of document.querySelectorAll('dialog[open]'))dialog.close();
  // If expiry or pagehide races a write, unlock only this outgoing UI.
  // The late response must not modify or re-enable the next visitor's dialog.
  for(const el of document.querySelectorAll('#portion-dialog :disabled,#correction :disabled'))el.disabled=false;
  clearTrial();goal.reset();
  $('breakdown').open=false;hide('breakdown',true);$('nutrient-choice').selectedIndex=0;
  $('contributions').replaceChildren();$('meal-type').selectedIndex=0;
  screen='scan';records=[];pendingOptions=null;editingId='';selectedAtSubmit='general';
  reset({note});
  for(const id of ['items','sliders','totals','day-detail','day-brief','portion-food','saved','portion-error'])$(id).replaceChildren();
  $('source').value='eat_out';$('recipe-meal').value='晚餐';
  updateOptions($('other-profiles'),selected);
  invalidateViews();visit=makeVisit();syncControls();navigation.clear();
}
function finish(note='') {
  closeVisit(note);
  goTop();
  status();
}
function expire() {
  if (expiryAt && Date.now() >= expiryAt) finish('這次體驗已結束，照片與結果已從畫面清除。');
}
function remainingTime() {
  clearTimeout(expiryTimer);
  if(!expiryAt)return;
  const ms=expiryAt-Date.now();
  if(ms<=0){expire();return;}
  const mins=Math.ceil(ms/60000);
  text('time-left',mins>1?'剩約 '+mins+' 分鐘':'即將清除 • 剩 '+Math.ceil(ms/1000)+' 秒');
  const tick=mins>1?60000:1000;
  expiryTimer=setTimeout(remainingTime,(ms%tick||tick)+10);
}
function startExpiry() {
  if (expiryAt) return;
  expiryAt = Date.now()+TTL;
  remainingTime();
}

// Keep compressed image data for small, static JPG/PNG/WebP uploads, as in the
// full HSN site. Remove private metadata on the phone, before the LAN transfer.
// An unsupported container takes the browser's upright canvas fallback instead.
function orientation(exif) {
  const view = new DataView(exif.buffer,exif.byteOffset,exif.length);
  const first = view.getUint16(0), le = first===0x4949;
  if ((!le && first!==0x4d4d) || view.getUint16(2,le)!==42) throw Error();
  const dir = view.getUint32(4,le), count = view.getUint16(dir,le);
  if (dir<8 || dir+2+count*12>view.byteLength) throw Error();
  for(let i=dir+2;i<dir+2+count*12;i+=12) {
    if (view.getUint16(i,le)!==0x0112) continue;
    const rotation=view.getUint16(i+8,le);
    if (view.getUint16(i+2,le)!==3 || view.getUint32(i+4,le)!==1 || rotation<1 || rotation>8) throw Error();
    return rotation;
  }
  return 1;
}
function privateFreeJpeg(bytes) {
  const parts = [bytes.subarray(0,2)];
  let i=2, exifSeen=false, scan=false;
  for (let block=0;i<bytes.length && block<2048;block++) {
    const start=i;
    if(bytes[i++]!==255) return null;
    while(bytes[i]===255)i++;
    const marker=bytes[i++];
    if(marker===217) {
      if (!scan) return null;
      parts.push(bytes.subarray(start,i)); // discard trailers
      return new Blob(parts,{type:'image/jpeg'});
    }
    const length=bytes[i]*256+bytes[i+1], end=i+length;
    if(!(length>=2 && end<=bytes.length)) return null;
    if(marker===225 && bytes[i+2]===69 && bytes[i+3]===120 &&
       bytes[i+4]===105 && bytes[i+5]===102 && !bytes[i+6] && !bytes[i+7]) {
      if(exifSeen)return null;
      exifSeen=true;
      const rotation=orientation(bytes.subarray(i+8,end));
      // Foodnet applies EXIF orientation. Rebuild just that one numeric field,
      // never retaining GPS, camera, thumbnails, author or date from the source.
      if(rotation!==1)parts.push(Uint8Array.of(255,225,0,34,69,120,105,102,0,0,
        73,73,42,0,8,0,0,0,1,0,18,1,3,0,1,0,0,0,rotation,0,0,0,0,0,0,0));
    } else if ((marker>=192 && marker<=196) || marker===218 || marker===219 || marker===221 ||
               (marker===224 && length===16 && !bytes[end-1] && !bytes[end-2]) ||
               (marker===238 && length===14)) {
      parts.push(bytes.subarray(start,end));
    } else if (!(marker>=224 && marker<=239) && marker!==254) return null;
    i=end;
    if(marker!==218)continue;
    scan=true;
    while(i<bytes.length) {
      if(bytes[i]!==255){i++; continue;}
      if(bytes[i+1]===0 || (bytes[i+1]>=208 && bytes[i+1]<=215)){i+=2; continue;}
      break;
    }
    parts.push(bytes.subarray(end,i));
  }
  return null;
}
async function preservedPhoto(file,w,h) {
  if(file.size>4*MB || Math.max(w,h)>6000 || w*h>16777216 || Math.min(w,h)<32) return null;
  const bytes=new Uint8Array(await file.arrayBuffer()), view=new DataView(bytes.buffer);
  const tag=i=>String.fromCharCode(...bytes.subarray(i,i+4));
  if(bytes[0]===255 && bytes[1]===216)return privateFreeJpeg(bytes);
  if (bytes[0]===137 && tag(1)==='PNG\r') {
    const parts=[bytes.subarray(0,8)];
    for(let i=8,block=0;i+12<=bytes.length && block<4096; block++){
      const end=i+12+view.getUint32(i), type=tag(i+4);
      if(end>bytes.length || type==='eXIf' || type==='acTL') return null;
      if(['IHDR','PLTE','IDAT','IEND','tRNS','sRGB','gAMA','cHRM'].includes(type))
        parts.push(bytes.subarray(i,end));
      if(type==='IEND')return new Blob(parts,{type:'image/png'});
      i=end;
    }
  }
  if(tag(0)==='RIFF' && tag(8)==='WEBP' && view.getUint32(4,true)+8===bytes.length) {
    let i=12;
    while(i+8<=bytes.length) {
      const type=tag(i),len=view.getUint32(i+4,true);
      if(!['VP8 ','VP8L','VP8X','ALPH'].includes(type) || (type==='VP8X' && (bytes[i+8]&0x2e)))return null;
      i+=8+len+(len&1);
    }
    if(i===bytes.length)return new Blob([bytes],{type:'image/webp'});
  }
  return null;
}
async function jpeg(source,width,height,edge=1536) {
  if (!width || !height) throw new Error('無法讀取照片，請換一張再試。');
  const scale = Math.min(edge / Math.max(width,height),1);
  if (Math.min(width,height)*scale < 32) throw new Error('照片太小，請選擇尺寸較大的餐點照片。');
  const canvas = element('canvas');
  canvas.width = Math.max(1,Math.round(width*scale));
  canvas.height = Math.max(1,Math.round(height*scale));
  const ctx = canvas.getContext('2d');
  if (!ctx) throw new Error('裝置記憶體不足，請改選較小的照片。');
  ctx.fillStyle = 'white';
  ctx.fillRect(0,0,canvas.width,canvas.height);
  ctx.drawImage(source,0,0,canvas.width,canvas.height);
  try {
    for (const quality of [undefined,.82,.7]) {
      const out = await new Promise(resolve => canvas.toBlob(resolve,'image/jpeg',quality));
      if (out?.type === 'image/jpeg' && out.size && out.size <= 4*MB) return out;
    }
  } finally { canvas.width = canvas.height = 1; }
  throw new Error('照片無法縮小，請重新拍照或改選較小的相片。');
}
async function encodeImage(file) {
  if (!file || file.size > 24*MB) throw new Error('請選擇 24 MB 以下的照片。');
  if (file.type && !/^image\/(jpe?g|png|webp|heic|heif|avif)$/i.test(file.type)) {
    throw new Error('照片格式不支援，請改用 JPG、PNG 或 WebP。');
  }
  const url = URL.createObjectURL(file);
  try {
    const img = new Image();
    img.src = url;
    try { await img.decode(); } catch {
      throw new Error('無法開啟此照片。若是 HEIC，請改用 JPG 或選一張範例。');
    }
    try {
      const clean=await preservedPhoto(file,img.naturalWidth,img.naturalHeight);
      if(clean && clean.size<=4*MB) return clean;
    } catch { /* Unknown metadata layout. Repaint locally without metadata. */ }
    return await jpeg(img,img.naturalWidth,img.naturalHeight,800);
  } finally { URL.revokeObjectURL(url); }
}
async function selectPhoto(read,id='') {
  if (phase !== 'input') return;
  reset({keepProfile:true});
  navigation.newMeal();
  const version = generation;
  phase = 'preparing';
  navigation.remember();
  startExpiry();
  syncControls();
  try {
    const output = await read();
    if (version !== generation) return;
    photo = output;
    sample = id;
    $('preview').src = URL.createObjectURL(photo);
    $('preview').alt = '本次餐點照片';
  } catch (e) {
    if (version !== generation) return;
    reset({keepProfile:true,note:e.name === 'TypeError' || e.name === 'AbortError'
      ? '讀取失敗，請確認連線後重試。' : e.message || '讀取照片失敗，請換一張照片。'});
    goTop();
    return;
  }
  phase = 'input';
  syncControls();
  goTop();
  // Keep the chosen photo and the explicit consent button in view even
  // with enlarged text or a short landscape window. Never submit on select.
  requestAnimationFrame(()=>{
    if (version!==generation || phase!=='input' || screen!=='scan' || !photo || window.scrollY>1) return;
    const btn=$('submit').getBoundingClientRect();
    if (!btn.height || !$('notice').hidden) return;
    const visible=window.visualViewport?.height || window.innerHeight;
    const end=Math.max(btn.bottom,$('lan-notice').getBoundingClientRect().bottom);
    if (end+8<=visible) return;
    const delta=Math.min(btn.top-8,end+20-visible);
    if (delta>0) window.scrollBy(0,Math.ceil(delta));
  });
  if (!service) status();
}
for (const id of ['file','camera-file']) {
  $(id).addEventListener('change',e => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (file) selectPhoto(() => encodeImage(file));
  });
}
$('choose').onclick = () => $('file').click();
$('remove').onclick=()=>{if(!busy){reset({keepProfile:true});navigation.remember(true);goTop();}};
$('frame').ondragover = e => {
  e.preventDefault();
  if (phase === 'input') $('frame').classList.add('over');
};
$('frame').ondragleave = () => $('frame').classList.remove('over');
$('frame').ondrop = e => {
  e.preventDefault();
  $('frame').classList.remove('over');
  const file = e.dataTransfer?.files?.[0];
  if (file) selectPhoto(() => encodeImage(file));
};

function stopCamera() {
  cameraVersion++;
  cameraStream?.getTracks().forEach(track => track.stop());
  cameraStream = null;
  $('video').srcObject = null;
  if ($('viewfinder').open) $('viewfinder').close();
}
$('take').onclick = async () => {
  if (phase !== 'input') return;
  if (localHttp || matchMedia('(pointer: coarse)').matches || !navigator.mediaDevices?.getUserMedia ||
      !$('viewfinder').showModal) {
    $('camera-file').click();
    return;
  }
  const version = ++cameraVersion;
  $('shutter').disabled = true;
  $('viewfinder').showModal();
  try {
    const stream = await navigator.mediaDevices.getUserMedia({audio:false,
      video:{facingMode:{ideal:'environment'},width:{ideal:1920},height:{ideal:1080}}});
    if (version !== cameraVersion) {
      stream.getTracks().forEach(t => t.stop());
      return;
    }
    cameraStream = stream;
    $('video').srcObject = stream;
    await $('video').play();
    if (version === cameraVersion) $('shutter').disabled = false;
  } catch {
    if (version !== cameraVersion) return;
    stopCamera();
    message('無法開啟相機，請確認相機權限，或改從相簿選擇照片。');
    goTop();
  }
};
$('viewfinder').oncancel = stopCamera;
$('stop-camera').onclick = stopCamera;
$('shutter').onclick = () => {
  const video = $('video');
  // jpeg() draws the current frame synchronously before the stream is stopped.
  const frame = jpeg(video,video.videoWidth,video.videoHeight);
  stopCamera();
  selectPhoto(() => frame);
};

// C# keeps portions in decimal. Use the same two-place display rounding for
// arithmetic (e.g. 2.425 g is shown as 2.43 g). Multiplying the binary float
// by 100 before rounding could make a displayed difference off by one unit.
const twoPlaces = new Intl.NumberFormat('en-US',{
  useGrouping:false,minimumFractionDigits:2,maximumFractionDigits:2
});
function hundredths(value) {
  return Number.isFinite(value) ? Number(twoPlaces.format(value).replace('.','')) : NaN;
}
function number(value) {
  return Number.isFinite(value) && value >= 0
    ? value.toLocaleString('zh-TW',{maximumFractionDigits:2}) : '';
}
function renderNutrients(container,values){
  container.replaceChildren(...units.map(([key,name,unit])=>{
    const box=element('div'),amount=number(values?.[key]);
    const label=element('dt',name);
    label.append(element('small',unit));
    const dd=element('dd',amount||'未估出');
    if(amount.length>8)dd.classList.add('wide-value');
    box.append(label,dd);
    return box;
  }));
}
function fillNutrition(id,n){renderNutrients($(id),n);}

// "What if" is arithmetic on the current net column, never an edit or a
// recommendation. Nothing here is sent to the server or copied to the diary.
function portionExperiment(row,food,value,total,nutrient,unit,after){
  const box=element('div',null,'portion-experiment');
  const label=element('span',food+'改為'+(after?'吃下量':'目前份量')+'的');
  const buttons=element('div');
  buttons.setAttribute('role','group');
  buttons.setAttribute('aria-label',label.textContent);
  const answer=element('output');
  answer.setAttribute('aria-live','polite');
  function simulate(part){
    // Round the new amount to the same hundredth used in the chart. The
    // other items are untouched, including when a leftover is already saved.
    const delta=value-Math.round(value*part/4);
    const result=element('strong',number((total-delta)/100)+' '+unit);
    answer.replaceChildren('這餐的'+nutrient+'約 ',result,
      element('span',delta>0?'少 '+number(delta/100)+' '+unit:'差異不足 0.01 '+unit));
    for(const b of buttons.children)b.setAttribute('aria-pressed',String(Number(b.value)===part));
  }
  for(const [i,text] of [[1,'1/4'],[2,'1/2'],[3,'3/4']]){
    const b=element('button',text);
    b.type='button';b.value=String(i);
    b.onclick=()=>simulate(i);
    buttons.append(b);
  }
  simulate(2);
  box.append(label,buttons,answer,element('small','只試算這一項，不改動日誌或警示。'));
  box.hidden=true;
  row.type='button';
  row.setAttribute('aria-expanded','false');
  row.onclick=()=>{
    const close=!box.hidden;
    for(const el of row.parentElement.querySelectorAll('.portion-experiment'))el.hidden=true;
    for(const btn of row.parentElement.querySelectorAll('button.contribution'))btn.setAttribute('aria-expanded','false');
    if(close)return;
    box.hidden=false;
    row.setAttribute('aria-expanded','true');
    if(box.getBoundingClientRect().bottom>innerHeight)box.scrollIntoView({block:'nearest'});
  };
  return box;
}

// Ingredient estimates are read-only. Accept a column only if it explains the
// entire displayed value, including any previously saved leftovers.
function foodBreakdown(container,data){
  container.replaceChildren();container.hidden=true;
  const names=data?.portions,values=data?.perFood;
  if(!Array.isArray(names)||!Array.isArray(values)||names.length<2||
     new Set(names).size!==names.length||names.length!==values.length)return;
  const available=units.filter(([key])=>{
    const total=data.nutrients?.[key];
    return Number.isFinite(total)&&total>0&&values.every(x=>Number.isFinite(x?.[key])&&x[key]>=0)&&
      values.reduce((s,x)=>s+Math.round(100*x[key]),0)===Math.round(total*100);
  });
  if(!available.length)return;
  const details=element('details',null,'food-breakdown');
  const summary=element('summary');
  const label=element('label','看食材占比');
  const choose=element('select');
  for(const [key,name] of available)choose.add(new Option(name,key));
  label.append(choose);
  if(names.some(n=>/湯$/.test(n))&&available.some(([k])=>k==='sodium'))choose.value='sodium';
  const list=element('div',null,'food-rows');
  const trial=Array.isArray(data.alerts)&&data.alerts.length===0&&(!data.profile||data.profile===picks());
  const tip=element('p','點一項食材，試算改變份量的差異。','hint');
  tip.hidden=!trial;
  const eaten=data.left?.some(p=>p>0);
  const note=element('p',(eaten?'已扣掉剩下的部分。':'')+'依常見份量和參考成分分配，實際配方可能不同。','hint');
  function draw(){
    const [key,name,unit]=available.find(([key])=>key===choose.value);
    const total=Math.round(100*data.nutrients[key]);
    const rows=names.map((food,i)=>({food,value:Math.round(100*values[i][key])}))
      .filter(row=>row.value>0).sort((a,b)=>b.value-a.value);
    const pct=v=>v*100<total?'<1%':Math.round(100*v/total)+'%';
    summary.textContent=name+'從哪來？'+rows[0].food+'約占 '+pct(rows[0].value);
    if(trial)summary.append(element('span','試算份量','portion-tag'));
    list.replaceChildren(...rows.flatMap(({food,value})=>{
      const row=element(trial?'button':'div',null,'contribution');
      const bar=element('meter');
      bar.max=total;bar.value=value;
      bar.setAttribute('aria-label',food+'的'+name+'占比');
      bar.setAttribute('aria-valuetext',pct(value));
      row.append(element('span',food),element('b',number(value/100)+' '+unit),bar,element('small',pct(value)));
      if(!trial)return [row];
      row.setAttribute('aria-label',food+'，'+number(value/100)+' '+unit+'，占'+pct(value)+'。試算份量');
      return [row,portionExperiment(row,food,value,total,name,unit,eaten)];
    }));
  }
  choose.onchange=draw;draw();
  details.append(summary,label,tip,list,note);
  container.append(details);container.hidden=false;
}

// Compare like units only. The bars use the total net intake as denominator.
// Missing values must not turn into an apparently complete daily percentage.
for(const [key,name] of units)$('nutrient-choice').add(new Option(name,key));
function compareMeals(){
  const list=$('contributions');
  list.replaceChildren();
  hide('breakdown',records.length<2&&!records.some(e=>e.left.some(Boolean)));
  if($('breakdown').hidden)return;
  const [key,name,unit]=units.find(([key])=>key===$('nutrient-choice').value);
  if(!records.every(e=>Number.isFinite(e.nutrients[key]))){
    list.append(element('p','有餐點缺少'+name+'數值，暫時無法比較。','hint'));
    return;
  }
  const meals=records.map(e=>({label:e.meal+' · '+e.name, value:Math.round(e.nutrients[key]*100),
    before:Number.isFinite(e.original?.[key])?Math.round(e.original[key]*100):null}));
  const total=meals.reduce((n,m)=>n+m.value,0);
  if(!total){
    list.append(element('p','這次記錄的'+name+'攝取量為 0 '+unit+'。','hint'));
    return;
  }
  for(const meal of meals){
    const row=element('div',null,'contribution');
    const amount=number(meal.value/100)+' '+unit;
    row.append(element('span',meal.label),element('b',amount));
    const share=element('meter');
    share.max=total;share.value=meal.value;
    share.setAttribute('aria-label',meal.label+'的'+name+'占比');
    const ratio=number(Math.round(1000*meal.value/total)/10)+'%';
    share.setAttribute('aria-valuetext',ratio);
    row.append(share,element('small',ratio));
    list.append(row);
  }
  if(meals.every(e=>e.before!==null)){
    const delta=meals.reduce((n,m)=>n+m.before,0)-total;
    if(delta>0)list.append(element('p','已從整份餐點扣除剩食中的'+name+' '+number(delta/100)+' '+unit+'。','hint'));
  }
}
$('nutrient-choice').onchange=compareMeals;
function alertBlocks(node,alerts){
  node.replaceChildren();
  for(const warning of alerts||[]){
    const box=element('div',null,'warning'+(warning.level===3?' severe':''));
    const title=element('h3',warning.title);title.prepend(icon('alert'));
    box.append(title,element('p',warning.text));
    if(warning.source){
      if(warning.sourceUrl?.startsWith('https://')){
        const source=element('a',warning.source+' ↗');source.href=warning.sourceUrl;
        source.target='_blank';source.rel='noopener noreferrer';box.append(source);
      }else box.append(element('small',warning.source));
    }
    node.append(box);
  }
}
// Example alerts are separate from the selected profile. A tap here never
// submits a health condition, changes the saved analysis or calls the VLM.
function showExamples(result){
  const group=$('what-options'),panel=$('what-response');
  group.replaceChildren();panel.replaceChildren();hide('what-note',true);
  const choices=service?.profiles||cachedOptions;
  for(const option of result?.scenarios||[]){
    const definition=choices.find(p=>p.id===option.id);
    if(!definition||selected.includes(option.id)||!option.alerts?.length)continue;
    const button=element('button',profileName(definition),'scenario');
    button.setAttribute('aria-controls',panel.id);button.setAttribute('aria-pressed','false');
    button.addEventListener('click',()=>{
      const open=button.getAttribute('aria-pressed')!=='true';
      for(const b of group.children)b.setAttribute('aria-pressed',String(open&&b===button));
      alertBlocks(panel,open?option.alerts:[]);
      hide('what-note',!open);
    });
    group.append(button);
  }
  hide('what-if',!group.children.length);
}

// Values for all three columns come from the same server calculation.
// In particular, an absent sodium or fibre amount is never treated as zero.
function showDeductions(holder,item){
  holder.replaceChildren();holder.hidden=true;
  if(!item?.remaining||!item.left?.some(v=>v>0)||!item.original||!item.nutrients)return;
  const details=element('details',null,'deductions');
  details.append(element('summary','餐前、剩下和吃下各多少？'));
  const table=element('table');
  table.setAttribute('aria-label',item.name+'的餐前、剩食與攝取估算');
  const head=table.createTHead().insertRow();
  for(const title of ['營養素','餐前','剩下','吃下']){
    const cell=element('th',title);cell.scope='col';head.append(cell);
  }
  const body=table.createTBody();
  for(const [key,title,unit] of units){
    const row=body.insertRow();
    const name=element('th',title);name.scope='row';name.append(element('small',unit));row.append(name);
    for(const amounts of [item.original,item.remaining,item.nutrients]){
      row.append(element('td',number(amounts[key])||'缺資料'));
    }
  }
  details.append(table,element('p','各食材分開估算，日誌只計入吃下的部分。','hint'));
  holder.append(details);holder.hidden=false;
}

// No free-form medical data. The server resolves only original item indices and
// curated choices. A correction never changes what is sent for desktop pickup.
const corrections=(()=>{
  let initial=null, chosen=[], choices=[], all=[];
  const search=$('find-food');
  // This filter is entirely local. Submit only the food codes returned by
  // this server. An alias can help find a choice, never change an ingredient.
  const aliases=new Map([
    ['花椰菜','青花菜 綠花椰菜 西蘭花'],['紅蘿蔔','胡蘿蔔'],['小黃瓜','小胡瓜 青瓜'],
    ['櫛瓜','西葫蘆 綠櫛瓜'],['青江菜','小白菜'],['高麗菜','甘藍 包心菜'],
    ['球芽甘藍','抱子甘藍'],['小番茄','小蕃茄 聖女番茄'],['酪梨','牛油果'],
    ['葡萄柚','西柚'],['柳橙','柳丁'],['甜瓜','洋香瓜 哈密瓜 香瓜'],
    ['鳳梨','菠蘿'],['奇異果','獼猴桃'],['鮭魚','三文魚'],['鯖魚','青花魚'],
    ['豆漿','豆奶'],['無糖豆漿','無糖豆奶'],['無糖黑咖啡','美式咖啡'],
    ['牛奶','鮮奶 鮮乳'],['雞腿','雞腿肉'],['煎蛋','荷包蛋 雞蛋'],['水煮蛋','白煮蛋 雞蛋'],
    ['麵條','麵食'],['白飯','白米飯 米飯'],['地瓜','甘藷'],['馬鈴薯','洋芋']
  ]);
  const normalize=x=>x.normalize('NFKC').trim().toLowerCase();
  function clearSearch(){
    search.value='';hide('food-matches',true);text('food-matches','');
  }
  function forget(){
    text('replacement','');hide('replacement',true);
    initial=null;choices=[];chosen=[];all=[];clearSearch();
    $('grams').value='';text('edit-error','');
    for(const id of ['chosen','food-pool','add-group'])$(id).replaceChildren();
  }
  function raise(info){
    text('edit-error',info);hide('edit-error',!info);
    if(info && $('correction').open) $('edit-error').scrollIntoView({block:'nearest'});
  }
  function render(){
    const q=normalize(search.value);
    const selected=item=>chosen.some(y=>item.label===y.label);
    const pool=all.filter(x=>q?normalize(x.label+' '+(aliases.get(x.label)||'')).includes(q):x.group===$('add-group').value);
    const available=pool.filter(x=>!selected(x));
    if(q)available.sort((a,b)=>Number(normalize(b.label)===q)-Number(normalize(a.label)===q));
    const automatic=item=>(item.group==='飲品'||['雞腿','雞胸肉','鴨肉','牛肉','豬肉','排骨'].includes(item.label))
      ? chosen.find(x=>replacementGroup(x.label)===item.group):null;
    const names=[...new Set(available.map(automatic).filter(Boolean).map(x=>x.label))];
    const offer=names.length>0;
    text('replacement',offer?'點選「換成」可取代「'+names.join('、')+'」。':'');
    hide('food-matches',!q || !pool.length);
    text('food-matches',q && pool.length?'找到 '+pool.length+' 項，其中已選 '+(pool.length-available.length)+' 項。':'');
    hide('replacement',!offer);
    $('chosen').replaceChildren(...chosen.map(item=>{
      const b=element('button',item.label+' ×');
      b.setAttribute('aria-label','移除'+item.label);
      b.onclick=()=>{if(busy)return;chosen=chosen.filter(t=>t!==item);raise('');render();};
      return b;
    }));
    if(!chosen.length)$('chosen').append(element('p','請從下方選擇食材。','hint'));
    $('food-pool').replaceChildren(...available.map(item=>{
      const replace=automatic(item);
      const b=element('button',(replace?'換成 ':'＋ ')+item.label);
      b.setAttribute('aria-label',(replace?'換成':'加入')+item.label);
      b.onclick=()=>{
        if(busy)return;
        if(replace){
          chosen=chosen.map(t=>t===replace?item:t);
          raise('');render();return;
        }
        if(chosen.length>=16){raise('一次最多選 16 項。');return;}
        chosen.push(item);raise('');render();
      };
      return b;
    }));
    if(!available.length)$('food-pool').append(element('p',!q?'這個類別的食材都選好了。':
      pool.length?'符合的食材都選好了。':'找不到相符的食材。換個名稱或清除搜尋再選。','hint'));
  }
  function catalog(){
    choices=service?.foods||choices;
    const pool=initial.ingredients.map((label,i)=>({label,code:'o'+i,group:'原始辨識'}));
    choices.forEach(({text:label,group},i)=>{if(!pool.some(x=>x.label===label))pool.push({label,code:'a'+i,group});});
    return pool;
  }
  // Only an explicit tap may change an unresolved item. No new job, guessed
  // ingredient or change in weight. The same server revalidates and recalculates.
  function quick(r){
    if(!initial||!Number.isInteger(r.weightG)||r.weightG<1||r.weightG>3000||
        Number.isFinite(r.nutrients.kcal)||r.ingredients.length>16)return false;
    const at=r.ingredients.findIndex(t=>/^(肉類|飲品|飲料)\(種類未明\)$/.test(t.normalize('NFKC')));
    if(at<0)return false;
    const drink=replacementGroup(r.ingredients[at])==='飲品';
    const pool=catalog();
    const terms=r.ingredients.map(t=>pool.find(x=>x.label===t));
    if(terms.some(x=>!x))return false;
    const labels=drink?['牛奶','無糖豆漿','無糖紅茶','無糖綠茶']:['雞腿','雞胸肉','豬肉','牛肉','排骨'];
    const options=labels.map(t=>pool.find(x=>x.label===t)).filter(item=>item&&!terms.includes(item));
    if(!options.length)return false;
    if(terms.length>1)options.push(null);
    text('quick-prompt',drink?'喝的是哪一種飲品？':'這餐有哪一種肉？');
    for(const item of options){
      const b=element('button',item?item.label:'沒有這項');
      b.type='button';
      b.onclick=()=>{
        if(busy||current!==r||phase!=='result'||records.some(e=>e.id===job))return;
        const selected=terms.flatMap((t,i)=>i===at?(item?[item]:[]):[t]);
        update(selected.map(x=>x.code).join(','),String(r.weightG),true);
      };
      $('quick-choices').append(b);
    }
    hide('quick-food',false);
    return true;
  }
  function show(){
    if(!initial||!current||busy||records.some(e=>e.id===job))return;
    clearSearch();
    $('grams').value=number(current.weightG)?String(Math.round(current.weightG)):'';
    all=catalog();
    chosen=current.ingredients.map(t=>all.find(x=>x.label===t)).filter(Boolean);
    const groups=[...new Set(all.map(x=>x.group))];
    $('add-group').replaceChildren(...groups.map(key=>element('option',key)));
    $('add-group').value=chosen.map(x=>replacementGroup(x.label)).find(group=>groups.includes(group))
      ||groups.find(k=>k==='蔬菜')||groups[0];
    raise('');render();
    $('correction').showModal();$('edit-body').scrollTop=0;
  }
  function submit(restore){
    if(!restore&&!$('grams').reportValidity())return;
    if(!restore&&!chosen.length){raise('請至少選一項食材。');return;}
    const items=restore?'restore':chosen.map(x=>x.code).join(',');
    update(items,restore?'':$('grams').value,false);
  }
  function update(items,grams,instant){
    operate(async valid=>{
      const buttons=$('correction').querySelectorAll('button,input,select');
      for(const b of buttons)b.disabled=true;
      try{
        const res=await request('/api/visit/revise?id='+encodeURIComponent(job),{method:'POST',
          headers:{'X-HSN-Profile':picks(),'X-HSN-Items':items,'X-HSN-Grams':grams}});
        const data=await res.json().catch(()=>null);
        if(!valid())return;
        if(!data||!res.ok)throw Error(data?.message||'目前無法試算。');
        if(!instant)$('correction').close();
        showResult(data);
      }finally{if(valid())for(const b of buttons)b.disabled=false;}
    },instant?undefined:err=>raise(errorText(err)));
  }
  $('correction').oncancel=e=>{if(busy)e.preventDefault();};
  $('add-group').onchange=()=>{clearSearch();render();};
  search.oninput=render;
  search.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing){e.preventDefault();search.blur();}};
  $('correction').addEventListener('close',()=>{if(!$('correction').open)clearSearch();});
  $('edit-food').onclick=show;
  $('close-edit').onclick=()=>$('correction').close();
  $('restore-food').onclick=()=>submit(true);
  $('apply-food').onclick=()=>submit(false);
  return {remember(r){if(!initial)initial=r;},forget,quick};
})();
function replacementGroup(value){
  const s=value.normalize('NFKC');
  if(/^肉類\(種類未明\)$|^帶骨禽肉$|^禽肉絲$/.test(s))return '豆魚蛋肉';
  if(/^飲(?:品|料)(?:\(種類未明\))?$/.test(s))return '飲品';
  return null;
}
function clearBasis(){
  hide('basis',true);$('basis').open=false;
  hide('missing-help',true);hide('quick-food',true);
  $('quick-choices').replaceChildren();text('quick-prompt','');
  for(const id of ['basis-list','basis-note','basis-method','missing-text'])$(id).replaceChildren();
}
function showBasis(r,entry){
  clearBasis();
  const hasCalories=Number.isFinite(r.nutrients.kcal);
  const unknown=r.ingredients.map(replacementGroup).find(Boolean);
  const quick=!entry&&corrections.quick(r);
  const help=entry||quick ? '' : !Number.isFinite(r.weightG) ? '請按「修正食材與份量」補上重量，才能換算營養。'
    :!hasCalories && unknown ? '點「修正食材與份量」，選實際的'+(unknown==='飲品'?'飲品':'肉品')+'重新試算。'
    :!hasCalories ? '目前資料不足。可按「修正食材與份量」，改選實際食材再試算。' : '';
  text('missing-text',help);hide('missing-text',!help);hide('missing-help',!quick&&!help);
  if(!r.basis?.method)return;
  text('basis-method',r.basis.method);
  if(r.basis.sources?.length){
    const list=element('ul');
    for(const src of r.basis.sources)list.append(element('li',src));
    $('basis-list').append(list);
  }
  const note=[];
  if(r.basis.sources?.length)note.push('參考品項用於換算，配方可能與實物不同。');
  if(entry?.left?.some(x=>x>0))note.push('再扣除這餐記錄的剩食。');
  text('basis-note',note.join(''));hide('basis-note',!note.length);
  hide('basis',false);
}
// Display only a server-supplied point on this browser's existing photo.
function locationList(r){
  if(!r?.ingredients?.length||!Array.isArray(r.points))return [];
  const terms=new Set(),cells=new Set();
  for(const p of r.points){
    if(!p||!Number.isInteger(p.index)||!Number.isInteger(p.cell)||p.cell<0||p.cell>=576||
       p.index<0||p.index>=r.ingredients.length||terms.has(p.index)||cells.has(p.cell))return [];
    terms.add(p.index);cells.add(p.cell);
  }
  return r.points;
}
function clearPoints(){
  $('point-photo').removeAttribute('src');
  $('point-layer').setAttribute('data-empty','');
  $('point-options').replaceChildren();
  text('point-label','');text('point-help','');
}
$('view-food').onclick=()=>{
  if(!photo||busy||!current||phase!=='result'||!$('preview').hasAttribute('src'))return;
  const marks=locationList(current), modal=$('point-dialog'),layer=$('point-layer'),box=$('point-options');
  clearPoints();
  $('point-photo').src=$('preview').src;
  text('point-title',marks.length?'食材位置':'餐點照片');
  text('point-help',marks.length>1?'點選下方食材，看 AI 估計的位置。':marks.length?'圈選位置由 AI 估計。':'請對照餐點照片和食材名稱。');
  hide('point-edit',$('edit-food').hidden);
  hide('point-options',!marks.length);
  for(const mark of marks){
    const food=current.ingredients[mark.index];
    const button=element('button',food);
    button.setAttribute('aria-pressed','false');
    button.onclick=()=>{
      for(const el of box.children)el.setAttribute('aria-pressed',String(el===button));
      const x=mark.cell%24, y=Math.floor(mark.cell/24);
      for(const dot of layer.children){
        dot.setAttribute('cx',((x+.5)/24*100)+'%');
        dot.setAttribute('cy',((y+.5)/24*100)+'%');
      }
      layer.removeAttribute('data-empty');
      const area=[['左上方','上方','右上方'],['左側','中央','右側'],['左下方','下方','右下方']][Math.floor(y/8)][Math.floor(x/8)];
      text('point-label',food+'　照片'+area);
    };
    box.append(button);
  }
  if(marks.length)box.firstElementChild.click();
  else text('point-label',current.ingredients.join('、'));
  modal.showModal();modal.scrollTop=0;
};
$('point-dialog').addEventListener('close',()=>{if(!$('point-dialog').open)clearPoints();});
$('close-point').onclick=()=>$('point-dialog').close();
$('point-edit').onclick=()=>{
  $('point-dialog').close();
  if(!$('edit-food').hidden)$('edit-food').click();
};
function showResult(r,entry){
  if(!r?.name||!r.nutrients||!Array.isArray(r.ingredients))throw new Error('資料不完整，請再試一次。');
  if(!current||current.name!==r.name||JSON.stringify(r.ingredients)!==JSON.stringify(current.ingredients))
    $('suggestions').replaceChildren();
  current=r; selectedAtSubmit=picks(); corrections.remember(r);
  text('meal-reference','參考餐點　'+r.name);
  hide('user-adjusted',!r.isAdjusted);
  text('meal',r.name);
  const consumed=entry?.left?.some(x=>x>0);
  const grams=consumed ? (Number.isFinite(r.weightG)&&Number.isFinite(entry.leftover)?r.weightG-entry.leftover:null) : r.weightG;
  text('weight',number(grams)?(consumed?'吃下約 ':'約 ')+number(grams)+' g':'重量未估出');
  $('ingredients').replaceChildren(...r.ingredients.map((food,i)=>
    element('span',food+(i<r.ingredients.length-1?'、':''))));
  if(!r.ingredients.length)text('ingredients','未辨識出個別食材');
  text('view-food',locationList(r).length?'看食材位置':'放大照片');
  hide('view-food',!photo);
  text('intake-label',consumed?'扣除剩食後':'整份餐點');
  fillNutrition('nutrients',entry?.nutrients||r.nutrients);
  foodBreakdown($('food-breakdown'),entry||r);
  showBasis(r,entry);
  showDeductions($('intake-changes'),entry);
  showExamples(r);
  text('summary',entry?.brief||r.summary||'');
  text('detail',entry?.detail||r.detail||'');
  hide('report',!$('detail').textContent);$('report').open=false;
  alertBlocks($('feedback'),entry?.alerts||r.alerts);
  hide('saved',!entry);
  if(entry)text('saved','已記入'+entry.meal+'，可在體驗日誌調整。');
  phase='result';clearInterval(elapsedTimer);navigation.remember(true);
  message();syncControls();goTop();
}
async function action(name,params={},profile=picks()){
  const url='/api/visit/'+name+'?'+new URLSearchParams(params);
  const res=await request(url,{method:'POST',headers:{'X-HSN-Profile':profile}});
  const data=await res.json().catch(()=>null);
  if(!res.ok||!data)throw new Error(data?.message||'暫時無法完成，請稍後再試。');
  return data;
}
function errorText(e){
  return e instanceof TypeError||e?.name==='AbortError'?'連線中斷，請連回現場 Wi-Fi 再試。':e?.message||'請稍後再試。';
}
async function operate(work,report=error=>{ message(errorText(error),true);goTop(); }){
  const previous=visit;expire();if(visit!==previous||busy||phase==='pending'||phase==='preparing')return;
  const ver=++actionVersion, page=visit;
  busy=true;message();syncControls();
  const valid=()=>page===visit&&ver===actionVersion;
  try{await work(valid);}
  catch(e){if(valid())report(e);}
  finally{if(valid()){busy=false;syncControls();}}
}
function recordData(data){
  if(!data?.items?.[0]||!data.totals)throw new Error('這餐的營養資料不完整，請重試。');
  return {...data.items[0],brief:data.brief,detail:data.detail,profile:picks()};
}
function recordParams(item){return {id:item.id,meal:item.meal,left:item.left.join(',')};}
async function refreshComparison(valid){
  const data=await action('compare',{id:job});
  if(!valid())return;
  const i=records.findIndex(x=>x.id===job);
  if(i>=0){
    const updated=await action('preview',recordParams(records[i]));
    if(!valid())return;
    records[i]=recordData(updated);
  }
  showResult(data,records[i]);
}
function switchScreen(name){
  if(phase==='pending'||phase==='preparing')return;
  if(screen==='scan'&&phase==='input'&&job&&current&&name!=='scan'){
    selected=selectedAtSubmit.split(',');updateOptions($('profiles'),selected);
    phase='result';
  }
  screen=name;
  if(screen!=='scan')startExpiry();
  if(screen==='day')drawDiary();
  message();syncControls();goTop();navigation.remember();
}
function dashboard(){
  if(phase==='result'||photo)reset({keepProfile:true});
  switchScreen('scan');status();
}

// A visitor can compare one hypothetical daily amount with the diary and a
// possible next plate. These numbers never become policy or stored advice.
const goal=(()=>{
  const key=$('goal-key'),entry=$('goal-value'),box=$('goal-result');
  for(const [id,name] of units)key.add(new Option(name,id));
  const choice=()=>units.find(([id])=>key.value===id);
  function value(){
    const raw=entry.value.normalize('NFKC').trim();
    if(!/^(?:\d{1,5}|[1-9]\d?,\d{3})(?:\.\d{1,2})?$/.test(raw))return null;
    const n=Math.round(Number(raw.replace(',',''))*100);
    return n>0&&n<=9999999?n:null;
  }
  function difference(container,totals,projected=false){
    const target=value();
    if(!target||!records.length)return;
    const [k,name,unit]=choice();
    const label=projected?'含下一餐':'日誌';
    if(!Number.isFinite(totals?.[k])){
      container.append(element('p',label+'缺少'+name+'數值，暫時無法比較。','hint'));
      return;
    }
    const actual=hundredths(totals[k]);
    const line=element('div',null,'goal-meter');
    const labelText=label+'的'+name+'估算';
    const delta=actual-target;
    const qty=n=>number(n/100)+' '+unit;
    const diff=delta===0?'剛好等於試算目標':(delta<0?'低於':'高於')+'試算目標 '+qty(Math.abs(delta));
    const bar=element('meter');
    bar.min=0;bar.max=target;bar.value=Math.min(actual,target);
    bar.setAttribute('aria-label',labelText);
    bar.setAttribute('aria-valuetext',qty(actual)+'，'+diff);
    line.append(element('b',labelText),element('span',qty(actual)+' / '+qty(target)),bar,element('p',diff));
    container.append(line);
  }
  function draw(){
    const [k,name,unit]=choice(),target=value();
    text('goal-label','每日目標（'+unit+'）');
    const bad=!!entry.value.trim()&&!target;
    entry.setAttribute('aria-invalid',String(bad));
    text('goal-warning',bad?'請填大於 0 的數字，整數最多 5 位、小數最多 2 位。':'');
    hide('goal-warning',!bad);
    box.replaceChildren();hide('goal-actions',!target||!records.length);
    text('goal-summary',target?'每日'+name+'目標試算 · '+number(target/100)+' '+unit:'試算每日目標');
    if(!target||!records.length)return;
    const amounts=records.map(e=>e.nutrients[k]);
    const total=amounts.every(Number.isFinite)?amounts.reduce((sum,x)=>sum+Math.round(x*100),0)/100:null;
    difference(box,{[k]:total});
  }
  function reset(){
    key.selectedIndex=0;entry.value='';$('day-goal').open=false;draw();
  }
  key.onchange=()=>{entry.value='';draw();};
  entry.oninput=draw;
  entry.onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();if(value())entry.blur();}};
  $('goal-clear').onclick=()=>{entry.value='';draw();entry.focus();};
  $('goal-recipes').onclick=()=>{
    if(busy||!value()||!records.length)return;
    switchScreen('recipe');
    if(!$('find').disabled)$('find').click();
  };
  reset();
  return {draw,reset,difference,tracked:k=>!!value()&&!!records.length&&key.value===k};
})();

function drawDiary(){
  if(records.length)goal.draw();else goal.reset();
  hide('empty',!!records.length);hide('entries',!records.length);
  text('log-size',records.length+' / 8 餐');
  const totals={};
  for(const [key] of units){
    const amounts=records.map(e=>e.nutrients[key]);
    totals[key]=amounts.length&&amounts.every(Number.isFinite)?amounts.reduce((s,x)=>s+Math.round(x*100),0)/100:null;
  }
  fillNutrition('totals',totals);compareMeals();
  text('total-note',Object.values(totals).some(x=>x===null)?'有餐點缺少數值，該項未列總量。':'已依每一餐的剩餘比例計算。');
  $('items').replaceChildren(...records.map(item=>{
    const section=element('article',null,'panel entry');
    const top=element('div',null,'section-title');
    const kcal=number(item.nutrients.kcal);
    top.append(element('small',item.meal,'tag'),element('b',kcal?kcal+' kcal':'熱量未估出'));
    section.append(top,element('h3',item.name));
    const left=item.portions.map((x,i)=>{
      if(!item.left[i])return '';
      const grams=number(item.remainingGrams?.[i]);
      return x+' 剩 '+item.left[i]+'%'+(grams?'（約 '+grams+' g）':'');
    }).filter(Boolean);
    section.append(element('p',left.join('、')||'全部吃完','hint'));
    const details=element('details');
    details.append(element('summary','本餐營養與分析'));
    const list=element('dl',null,'nutrients');
    renderNutrients(list,item.nutrients);
    const warnings=element('div');alertBlocks(warnings,item.alerts);
    const sources=element('div');foodBreakdown(sources,item);
    details.append(list,sources);
    if(item.profile!==picks())details.append(element('p','以下為記錄時的情境。整日分析會套用目前的設定。','hint'));
    details.append(warnings,element('p',item.detail,'report'),element('p','AI 估算可能有誤，有疑問請諮詢醫師或營養師。','hint'));
    const edit=element('button','調整剩食','quiet'),remove=element('button','移除','quiet remove');
    edit.onclick=()=>portion(item.id);
    remove.onclick=()=>{
      if(busy)return;
      if(!remove.dataset.sure){remove.dataset.sure='yes';remove.textContent='確定移除？';
        setTimeout(()=>{delete remove.dataset.sure;remove.textContent='移除';},3500);return;}
      operate(async valid=>{
        const res=await request('/api/visit/entries/'+item.id,{method:'DELETE'});
        if(!valid())return;
        if(!res.ok&&res.status!==404)throw new Error('移除失敗，請重試。');
        records=records.filter(e=>e.id!==item.id);
        if(item.id===job&&current)showResult(current);
        invalidateViews();drawDiary();
      });
    };
    const buttons=element('div',null,'entry-buttons');buttons.append(remove,edit);
    const changes=element('div');
    showDeductions(changes,item);
    section.append(changes,details,buttons);return section;
  }));
}
// The original stays on this page. A comparison sends it again only when requested.
// The server validates the original against this visit's completed ticket before queuing it.
const leftovers=(()=>{
  let revision=0, previewRevision=0, later, selectedAfter=null, afterUrl='', mode='manual', running='', cancel;
  let base=[], endpointVisit='', previewAt=0;
  const sliders=()=>[...$('sliders').querySelectorAll('input')];
  const active=()=>editingId===job && current && photo;
  const values=()=>sliders().map(s=>Number(s.value));
  function release(){
    cancel?.abort();cancel=null;
    if(running)releaseJob(running,endpointVisit);
    running='';
    if(afterUrl)URL.revokeObjectURL(afterUrl);
    afterUrl='';selectedAfter=null;
    for(const id of ['before-image','after-image'])$(id).removeAttribute('src');
    $('after-camera').value=$('after-file').value='';
  }
  function pending(){return !['manual','reviewed'].includes(mode);}
  function controls(state,status=''){
    mode=state;
    hide('after-sources',state!=='manual');
    hide('after-help',state!=='manual');
    hide('photo-pair',!$('after-image').hasAttribute('src'));
    hide('start-after',state!=='selected');
    hide('cancel-after',state!=='sending');
    hide('manual-left',state==='manual'||state==='sending');
    hide('replace-after',!['blocked','reviewed','failed'].includes(state));
    hide('after-status',!status);text('after-status',status);
    $('after-status').classList.toggle('error',['failed','blocked'].includes(state));
    $('all-eaten').disabled=$('store-entry').disabled=pending();
    if(pending())hide('left-preview',true);
    for(const s of sliders())s.disabled=pending();
  }
  function clear(){
    ++revision;++previewRevision;clearTimeout(later);
    release();controls('manual');hide('left-preview',true);text('left-preview','');
    base=[];
  }
  function fill(next){
    sliders().forEach((s,i)=>{s.value=String(next[i]);s.oninput();});
  }
  function preview(){
    clearTimeout(later);
    const serial=++previewRevision, id=editingId;
    hide('left-preview',true);
    if(pending()||!$('portion-dialog').open||!values().some(Boolean))return;
    const delay=Math.max(300,Date.now()<previewAt?previewAt-Date.now():0);
    later=setTimeout(async ()=>{
      previewAt=Date.now()+2500;
      try{
        const out=await action('preview',{id,meal:$('meal-type').value,left:values().join(',')});
        if(serial!==previewRevision||!$('portion-dialog').open||id!==editingId||pending())return;
        const r=out.items[0],t=r.nutrients;
        const line=[t.kcal!=null?'實際攝取約 '+number(t.kcal)+' kcal':'',
          t.protein!=null?'蛋白質 '+number(t.protein)+' g':'', r.leftover!=null?'剩 '+number(r.leftover)+' g':''].filter(Boolean).join(' · ');
        text('left-preview',line);hide('left-preview',!line);
      }catch{ /* An estimate is optional. Saving always asks the server for a fresh calculation. */ }
    },delay);
  }
  function reset(){
    clear();
    hide('photo-check',!active());
    hide('example-after',!(active()&&sample&&service?.samples?.some(x=>x.id===sample&&x.after)));
    preview();
  }
  function restore(){
    const old=base;reset();if(old.length)fill(old);
  }
  function pair(src){
    $('before-image').src=$('preview').src;
    $('after-image').src=src;
  }
  async function choose(file){
    if(!active()||busy||mode!=='manual')return;
    const token=++revision;base=values();
    controls('preparing','正在整理餐後照片…');
    try{
      const image=await encodeImage(file);
      if(token!==revision)return;
      selectedAfter=image;afterUrl=URL.createObjectURL(image);pair(afterUrl);
      controls('selected','請確認是同一份餐點。');
    }catch(e){if(token===revision)controls('failed',errorText(e));}
  }
  async function send(example){
    if(!active()||busy||!(example?mode==='manual'&&sample:mode==='selected'&&selectedAfter))return;
    const token=++revision;
    endpointVisit=visit;
    if(example){
      const choice=service?.samples?.find(x=>x.id===sample);
      if(!choice?.after)return;
      base=values();pair(choice.after);
    }
    const oldVisit=visit,meal=job,valid=()=>token===revision&&meal===job&&oldVisit===visit&&$('portion-dialog').open;
    const params=new URLSearchParams();
    if(sample)params.set('sample',sample);
    if(example)params.set('example','1');
    const blob=example?null:new Blob(sample?[selectedAfter]:[photo,selectedAfter],{type:'application/octet-stream'});
    controls('sending','正在送出兩張照片…');
    const limit=Date.now()+215000;
    try{
      cancel=new AbortController();
      let res=await request('/api/jobs/'+encodeURIComponent(meal)+'/leftover?'+params,{
        method:'POST',headers:{'Content-Type':'application/octet-stream','X-HSN-Before-Size':String(sample?0:photo.size)},body:blob
      },30000,cancel);
      for(;;){
        const data=await res.json().catch(()=>({}));
        if(!valid()){if(res.ok&&data.id)releaseJob(data.id,oldVisit);return;}
        if(!res.ok||data.status==='error'||!data.id)throw Error(data.message||'比對暫時無法完成。');
        running=data.id;
        if(data.status==='done'){
          const reply=data.comparison;
          if(reply?.status==='different'){
            controls('blocked','兩張照片的餐點不同。請選同一餐的餐後照。');
            return;
          }
          if(reply?.status!=='estimated'||!Array.isArray(reply.left)||reply.left.length!==sliders().length||
             reply.left.some(x=>!Number.isInteger(x)||x<0||x>100)){
            controls('blocked','看不清各項剩量，請重拍或改用手動調整。');
            return;
          }
          controls('reviewed','已帶入各項剩餘比例，可滑動修正後儲存。');
          fill(reply.left);
          return;
        }
        if(Date.now()>limit)throw Error('比對等候過久，請重新選擇照片。');
        controls('sending',data.status==='queued'?'正在排隊，請保留此頁。':'正在比對餐前與餐後份量…');
        await wait(950);
        if(!valid())return;
        res=await readJob(running,valid,()=>cancel=new AbortController(),
          note=>controls('sending',note),limit);
        if(!res||!valid())return;
      }
    }catch(e){
      if(valid())controls('failed',errorText(e));
    }finally{
      if(token===revision&&running){releaseJob(running,oldVisit);running='';}
    }
  }
  $('pick-after').onclick=()=>$('after-file').click();
  $('take-after').onclick=()=>$('after-camera').click();
  for(const k of ['after-camera','after-file'])$(k).onchange=()=>{
    const file=$(k).files?.[0];$(k).value='';if(file)choose(file);
  };
  $('example-after').onclick=()=>send(true);
  $('start-after').onclick=()=>send(false);
  $('cancel-after').onclick=$('manual-left').onclick=$('replace-after').onclick=restore;
  $('portion-dialog').addEventListener('close',()=>{if(!$('portion-dialog').open)clear();});
  return {clear,reset,pending,preview};
})();
function portion(id){
  if(busy)return;
  const old=records.find(item=>item.id===id);
  const data=old||(id===job?current:null);if(!data)return;
  editingId=id;
  text('portion-title',old?'調整這一餐':'記入體驗日誌');
  text('portion-food',data.name);
  const h=new Date().getHours();
  $('meal-type').value=old?.meal||(h<10?'早餐':h<14?'午餐':h<17?'點心':h<21?'晚餐':'宵夜');
  text('portion-help',data.portions[0]==='整份餐點'?'這餐只能估整份比例。0% 代表吃完了。':'只調整沒吃完的食材。0% 代表吃完了。');
  $('sliders').replaceChildren(...data.portions.map((food,i)=>{
    const label=element('label'),name=element('span',food),slider=element('input');
    slider.type='range';slider.min='0';slider.max='100';slider.step='1';slider.value=String(old?.left[i]||0);
    slider.setAttribute('aria-label',food+'剩餘比例');
    const value=element('output');
    slider.oninput=()=>{value.textContent=slider.value==='0'?'已吃完':'剩 '+slider.value+'%';slider.setAttribute('aria-valuetext',value.textContent);leftovers.preview();};
    slider.oninput();label.append(name,value,slider);return label;
  }));
  hide('portion-error',true);text('store-entry',old?'更新日誌':'儲存這一餐');
  $('portion-dialog').showModal();$('portion-dialog').scrollTop=0;leftovers.reset();
}
$('all-eaten').onclick=()=>{for(const s of $('sliders').querySelectorAll('input')){s.value=0;s.oninput();}};
$('close-portion').onclick=()=>{if(!busy)$('portion-dialog').close();};
$('portion-dialog').oncancel=e=>{if(busy)e.preventDefault();};
$('store-entry').onclick=()=>operate(async valid=>{
  if(leftovers.pending())return;
  const id=editingId, left=[...$('sliders').querySelectorAll('input')].map(s=>Number(s.value));
  const button=$('store-entry');button.disabled=true;
  const editing=$('portion-dialog').querySelectorAll('button:not(#store-entry),input,select');for(const el of editing)el.disabled=true;
  try{
    const data=await action('save',{id,meal:$('meal-type').value,left:left.join(',')});
    if(!valid())return;
    const row=recordData(data);
    const pos=records.findIndex(r=>r.id===id);
    if(pos<0)records.push(row);else records[pos]=row;
    $('portion-dialog').close();invalidateViews();
    if(job===id&&current)showResult(current,row);
    if(screen==='day')drawDiary();
  }finally{if(valid()){button.disabled=false;for(const el of editing)el.disabled=false;}}
},e=>{text('portion-error',errorText(e));hide('portion-error',false);});
$('analyze-day').onclick=()=>operate(async valid=>{
  hide('day-report',true);
  const d=await action('day');if(!valid())return;
  if(d.items.length!==records.length||d.items.some((r,i)=>r.id!==records[i].id))throw new Error('日誌紀錄已更新，請重新確認餐點。');
  fillNutrition('totals',d.totals);
  text('day-brief',d.brief);text('day-detail',d.detail);
  hide('day-report',false);$('day-report').scrollIntoView({block:'nearest'});
});
// Local display only. The portion selector never changes calculated intake
// and has no effect on which foods passed the server's safety checks.
function clearTrial(){
  $('trial-data').open=false;
  text('trial-title','食譜營養試算');
  hide('trial-mode',true);hide('trial-reference',true);
  for (const id of ['trial-mode','trial-reference','trial-choices','trial-values','trial-note','trial-inputs']) $(id).replaceChildren();
}
$('close-trial').onclick=()=>$('trial-dialog').close();
$('trial-dialog').onclose=()=>{if(!$('trial-dialog').open)clearTrial();};

// Only amounts from the previously screened recipe are shown. Changing
// portions uses the four server calculations and never posts to the diary.
function servingValue(value,key){
  const digits=goal.tracked(key)?2:(key==='kcal'||key==='sodium')?0:1;
  return Number.isFinite(value)&&value>=0
    ? value.toLocaleString('zh-TW',{maximumFractionDigits:digits}) : '缺資料';
}
function tryServing(card,recorded){
  const modal=$('trial-dialog');
  if(modal.open||busy||!card.trial)return;
  const {portions,inputs}=card.trial;
  clearTrial();
  text('trial-title',card.title);
  for(const [i,source] of inputs.entries()){
    const item=element('li',card.ingredients[i]+'　'+number(source.grams)+' 公克');
    item.append(element('small',source.source));
    $('trial-inputs').append(item);
  }
  const choices=$('trial-choices'),modes=$('trial-mode');
  const saved=records.find(e=>e.id===job);
  const original=saved?saved.nutrients:current?.nutrients;
  let compare=false,portion=portions.find(x=>x.factor===1);
  const show=(row)=>{
    portion=row;
    for(const b of modes.children)b.setAttribute('aria-pressed',String(compare===(b.value==='swap')));
    hide('trial-reference',!compare);
    text('trial-reference',compare?'照片餐點　'+current.name+(saved?.left?.some(x=>x>0)?'（已扣除剩食）':''):'');
    for(const b of choices.children)b.setAttribute('aria-pressed',String(Number(b.value)===row.factor));
    const table=element('table');
    table.setAttribute('aria-label',card.title+' '+number(row.factor)+' 份的營養估算');
    const head=table.createTHead().insertRow();
    const labels=compare?['營養素','食譜','照片這餐']:row.projected?['營養素','這份餐點','含日誌合計']:['營養素','這份餐點'];
    for(const name of labels){
      const th=element('th',name);
      th.scope='col';head.append(th);
    }
    const data=table.createTBody();
    for(const [key,name,unit] of units){
      const line=data.insertRow();
      const label=element('th',name);label.scope='row';label.append(element('small',unit));line.append(label);
      if(compare){
        const recipe=row.nutrients?.[key],before=original?.[key];
        const value=element('td',number(recipe)||'缺資料');
        if(number(recipe)&&number(before)){
          const diff=hundredths(recipe)-hundredths(before);
          value.append(element('small',diff===0?'相同':(diff>0?'多 ':'少 ')+number(Math.abs(diff)/100)));
        }
        line.append(value,element('td',number(before)||'缺資料'));
      }else{
        for(const n of (row.projected?[row.nutrients,row.projected]:[row.nutrients])){
          line.append(element('td',servingValue(n?.[key],key)));
        }
      }
    }
    $('trial-values').replaceChildren(table);
    if(compare){
      text('trial-note','多或少是指食譜與照片這餐的差額，兩餐不相加，也不會改動日誌。');
      return;
    }
    if(row.projected)goal.difference($('trial-values'),row.projected,true);
    text('trial-note',(row.projected?'合計包含日誌的 '+recorded+' 餐，已扣除剩食。':'')+'試算不會寫入日誌。');
  };
  for(const row of portions){
    const b=element('button',row.factor===.5?'半份':number(row.factor)+' 份');
    b.value=String(row.factor);b.onclick=()=>show(row);choices.append(b);
  }
  if($('prefer-meal').checked&&current?.ingredients?.length&&original&&units.some(([key])=>number(original[key]))){
    for(const [key,label] of [['trial','食譜試算'],['swap','跟照片比']]){
      const b=element('button',label);
      b.value=key;b.onclick=()=>{compare=key==='swap';show(portion);};
      modes.append(b);
    }
    hide('trial-mode',false);
  }
  show(portion);
  modal.showModal();
  modal.scrollTop=0;
}

function cookingAmounts(card) {
  if(!card.measures?.length || card.measures.length!==card.ingredients.length)return null;
  const box=element('div',null,'prep');
  const row=element('label','備料示例');
  const count=element('select');
  count.setAttribute('aria-label',card.title+' 的備餐人數');
  for(const people of [1,2,3,4]){
    const opt=element('option',people+' 人份');
    opt.value=String(people);
    count.append(opt);
  }
  const amounts=element('dl');
  amounts.setAttribute('aria-live','polite');
  amounts.setAttribute('aria-atomic','true');
  const update=()=>{
    const parts=[];
    for(const [i,measure] of card.measures.entries()){
      const value=measure.amount*Number(count.value);
      parts.push(element('dt',card.ingredients[i]),element('dd',value+' '+measure.unit));
    }
    amounts.replaceChildren(...parts);
  };
  count.onchange=update;
  row.append(count);
  box.append(row,amounts);
  update();
  return box;
}

// This local preference can only reorder the dish cards already admitted by
// the server. Display labels are never copied into a recipe or passed to a model.
function relatedDishes(cards,source) {
  const aliases=new Map([
    ['煎蛋','雞蛋'],['荷包蛋','雞蛋'],['水煮蛋','雞蛋'],['炒蛋','雞蛋'],['蛋花','雞蛋'],['雞蛋絲','雞蛋'],
    ['米飯','白飯'],['白米飯','白飯'],['胡蘿蔔','紅蘿蔔'],['綠花椰菜','花椰菜'],['青花菜','花椰菜'],
    ['雞胸','雞胸肉'],['蔥花','青蔥'],['蔥','青蔥'],['番茄片','番茄'],['蕃茄','番茄'],
    ['豆腐','板豆腐'],['玉米粒','玉米'],['甘藷','地瓜']
  ]);
  const plain=value=>{
    const label=value.trim().replace(/^(?:清炒|清蒸|川燙|水煮|香煎|煎烤|烤|炒|燙)(?=.{2})/,'');
    return aliases.get(value.trim())||aliases.get(label)||label;
  };
  const foods=new Set(source.map(plain));
  return cards.map(card=>{
    const matches=card.ingredients.filter(item=>foods.has(plain(item)));
    const score=matches.reduce((sum,item)=>sum+(['白飯','麵條','米粉','青蔥'].includes(item)?1:3),0);
    return {card,matches,score};
  }).sort((a,b)=>b.score-a.score||b.matches.length-a.matches.length);
}

// Compare only candidates already screened for the current visit. Use the
// exact same one-portion row as the calculator, never a second recipe lookup.
function compareRecipes(list,ordered,recorded){
  const rows=ordered.map(({card})=>({
    card,one:card.trial?.portions?.find(p=>p.factor===1)?.nutrients
  }));
  if(rows.length<2||rows.some(r=>!r.one))return;
  const columns=units.filter(([id])=>rows.every(r=>Number.isFinite(r.one[id])&&r.one[id]>=0));
  if(!columns.length)return;
  const block=element('details',null,'menu-compare');
  block.append(element('summary','比較 '+rows.length+' 道餐點的營養'));
  const label=element('label','每份含量');
  const select=element('select');
  for(const [key,name] of columns)select.add(new Option(name,key));
  const tracked=columns.find(([id])=>goal.tracked(id));
  if(tracked)select.value=tracked[0];
  else if(selected.includes('bp')&&columns.some(([k])=>k==='sodium'))select.value='sodium';
  label.append(select);
  const note=element('p','依自煮一份的食材估算，未加計額外的油和調味料。外食與包裝餐點會有差異。','hint');
  const order=element('button','由少到多','quiet');
  order.type='button';
  const header=element('div',null,'compare-title');
  header.append(element('span','點餐名試算份量'),order);
  const rack=element('div',null,'compare-items');
  const message=element('span',null,'compare-caption');
  message.setAttribute('role','status');
  let descending=false;
  function draw(){
    const [key,name,unit]=columns.find(([k])=>select.value===k);
    const sorted=rows.slice().sort((a,b)=>(a.one[key]-b.one[key])*(descending?-1:1));
    const high=Math.max(...rows.map(r=>r.one[key]));
    order.textContent=descending?'由多到少 ↓':'由少到多 ↑';
    const direction=descending?'由多到少':'由少到多';
    order.setAttribute('aria-label',name+'目前'+direction+'，切換順序');
    message.textContent=rows.length+' 道餐點依'+name+direction+'排列';
    rack.replaceChildren(...sorted.map(({card,one})=>{
      const btn=element('button',null,'compare-item');
      btn.type='button';btn.setAttribute('aria-haspopup','dialog');
      const value=servingValue(one[key],key)+' '+unit;
      btn.setAttribute('aria-label',card.title+'，每份'+name+' '+value+'，試算份量');
      btn.append(element('span',card.title),element('b',value));
      if(high>0){
        const bar=element('meter');bar.max=high;bar.value=one[key];
        bar.setAttribute('aria-hidden','true');btn.append(bar);
      }
      btn.onclick=()=>tryServing(card,recorded);
      return btn;
    }));
  }
  order.onclick=()=>{descending=!descending;draw();};
  select.onchange=draw;
  draw();
  block.append(label,note,header,message,rack);
  list.append(block);
}

// Row-major positions in our offline menu image. These are illustrations only.
// Use a title lookup so filtering, reranking and serving changes never swap dishes.
const illustratedDishes=["雞肉高麗菜飯","香菇豆腐飯","鮭魚花椰菜飯","番茄炒蛋燴飯","南瓜香菇炊飯","高麗菜炒米粉","雞絲青江菜湯麵","洋蔥鮮菇蒸地瓜","烤地瓜配無糖豆漿","南瓜豆腐粥","高麗菜煎蛋飯糰","南瓜雞肉粥","玉米香菇蔬菜粥","蒸地瓜佐南瓜泥"];
function dishHeader(title,foods){
  const head=element('div',null,'dish-head');
  const i=illustratedDishes.indexOf(title);
  if(i>=0){
    const art=element('span',null,'dish-art tile-'+i);
    art.setAttribute('aria-hidden','true');
    head.append(art);
  }
  const info=element('div',null,'dish-caption');
  info.append(element('h3',title),foods);
  head.append(info);
  return head;
}
$('find').onclick=()=>operate(async valid=>{
  $('suggestions').replaceChildren(element('p','正在比對飲食設定…','hint'));
  try{
    const data=await action('recipes',{meal:$('recipe-meal').value,source:$('source').value});
    if(!valid())return;
    const list=$('suggestions'), heading=element('h2',data.title);
    const bar=element('div',null,'section-title menu-heading');
    const change=element('button','改條件','quiet');
    change.id='change-search';
    change.setAttribute('aria-label','回到食譜搜尋條件');
    change.onclick=()=>{
      if(busy)return;
      $('recipe-meal').focus({preventScroll:true});
      $('recipe-meal').scrollIntoView({block:'center'});
    };
    heading.tabIndex=-1;
    const headingText=element('div',null,'dish-label');
    headingText.append(heading);
    if(data.cards?.some(card=>illustratedDishes.includes(card.title)))
      headingText.append(element('small','餐點圖片為 AI 示意'));
    bar.append(headingText,change);
    list.replaceChildren(bar);
    if(!data.cards?.length)list.append(element('p','目前沒有符合這組設定的菜色。','notice'));
    if(data.note)list.append(element('p',data.note,'hint'));
    const more=element('button','','secondary more-dishes');
    more.id='more-dishes';
    const menu=[];
    const reference=$('prefer-meal').checked && current?.ingredients?.length ? current.ingredients : [];
    const ordered=relatedDishes(data.cards||[],reference);
    if(reference.length&&ordered.length){
      const count=ordered.filter(x=>x.score).length;
      list.append(element('p',count?count+' 道有相同食材，已打勾標示。':
        '這個餐別沒有用到相同食材，以下依飲食設定推薦。','pair-note'));
    }
    compareRecipes(list,ordered,data.recorded);
    for(const {card,matches} of ordered){
      const article=element('article',null,'panel dish');
      const foods=element('ul',null,'chips');
      foods.append(...card.ingredients.map(f=>{
        const item=element('li',f);
        if(matches.includes(f)){item.className='shared-food';item.setAttribute('aria-label','共用食材 '+f);}
        return item;
      }));
      const steps=element('ol');
      steps.append(...card.steps.map(s=>element('li',s)));
      article.append(dishHeader(card.title,foods),steps);
      const energy=card.trial?.portions?.find(x=>x.factor===1)?.nutrients?.kcal;
      if(Number.isFinite(energy)){
        const trial=element('button',null,'try-serving');
        const label=reference.length&&units.some(([key])=>number(current.nutrients?.[key]))?'試算與比較':'試算營養';
        trial.setAttribute('aria-label',card.title+'，'+label);
        trial.append(icon('portion'),element('span',label),element('small','自煮每份約 '+servingValue(energy,'kcal')+' kcal'));
        trial.onclick=()=>tryServing(card,data.recorded);
        article.append(trial);
      }
      const prep=cookingAmounts(card);
      if(card.cooking?.length||prep){
        const instructions=element('details');
        instructions.append(element('summary',card.cooking?.length?'在家怎麼做':'查看備料份量'));
        if(prep)instructions.append(prep);
        if(card.cooking?.length){
          const method=element('ol');
          method.append(...card.cooking.map(step=>element('li',step)));
          instructions.append(method);
        }
        article.append(instructions);
      }
      article.hidden=menu.length>=3;
      menu.push(article);
      list.append(article);
    }
    if(menu.length>3){
      const label=()=>{more.textContent='再看 '+Math.min(3,menu.filter(card=>card.hidden).length)+' 道搭配';};
      label();
      more.onclick=()=>{
        const next=menu.filter(card=>card.hidden).slice(0,3);
        for(const card of next)card.hidden=false;
        if(menu.some(card=>card.hidden))label();else more.remove();
        const heading=next[0]?.querySelector('h3');
        if(heading){heading.tabIndex=-1;heading.focus({preventScroll:true});heading.scrollIntoView({block:'start'});}
      };
      list.append(more);
    }
    list.append(element('p','食材搭配依模擬設定建議，過敏與用藥問題請諮詢醫師或營養師。','hint'));
    // Short landscape displays and a tall profile can push all the cards below
    // the button. Reveal the first dish without moving a page that already fits.
    if(screen==='recipe'){
      heading.focus({preventScroll:true});
      const first=(menu[0]?.querySelector('ol li')||list.lastElementChild).getBoundingClientRect();
      if(first.bottom>innerHeight-32 || bar.getBoundingClientRect().top<0)
        bar.scrollIntoView({block:'start'});
    }
  }catch(e){if(valid())$('suggestions').replaceChildren();throw e;}
});
for(const id of ['recipe-meal','source','prefer-meal'])$(id).onchange=()=>$('suggestions').replaceChildren();
$('edit-profile').onclick=()=>{
  if(busy)return;
  pendingOptions=[...selected];
  updateOptions($('other-profiles'),pendingOptions);
  $('visitor-options').showModal();$('visitor-options').scrollTop=0;
};
$('close-options').onclick=()=>$('visitor-options').close();
$('apply').onclick=()=>{
  const before=selected;
  selected=pendingOptions;pendingOptions=null;
  updateOptions($('profiles'),selected);$('visitor-options').close();
  if(picks()===before.join(','))return;
  invalidateViews();
  if(current&&job)operate(async valid=>{
    try{await refreshComparison(valid);}
    catch(e){if(valid()){selected=before;updateOptions($('profiles'),selected);}throw e;}
    if(screen==='day'&&valid())drawDiary();
  });
  else {if(screen==='day')drawDiary();syncControls();}
};
$('leftovers').onclick=()=>portion(job);
$('save').onclick=()=>records.some(x=>x.id===job)?switchScreen('day'):portion(job);
$('first').onclick=$('add').onclick=dashboard;
$('to-recipes').onclick=()=>{
  if(!current||busy)return;
  $('prefer-meal').checked=!!current.ingredients?.length;
  $('suggestions').replaceChildren();
  switchScreen('recipe');
  if(!$('find').disabled)$('find').click();
};
for(const b of document.querySelectorAll('nav button'))b.onclick=()=>switchScreen(b.dataset.screen);
function stage(data) {
  const queued = data.status === 'queued';
  text('stage',queued ? '已加入等候' : '正在辨識餐點');
  text('progress',queued ? (data.position > 1 ? '前面還有 ' + (data.position-1) + ' 份餐點。' : '即將開始處理，請保留這個頁面。')
    : '正在辨識食材、估算份量與營養，請稍候。');
}
async function startJob() {
  expire();
  if (phase !== 'input' || !photo || $('submit').disabled) return;
  if(job&&current){await operate(refreshComparison);return;}
  clearTimeout(uploadTimer);uploadRetry=null;
  const scenario=picks(),sentVisit=visit;
  const version = ++generation;
  phase = 'pending';
  navigation.remember();
  message();
  syncControls();
  goTop();
  text('stage','正在送出照片');
  text('progress','請保留這個頁面。');
  const started = Date.now();
  elapsedTimer = setInterval(() => text('elapsed','已等候 ' + Math.floor((Date.now()-started)/1000) + ' 秒'),1000);

  const deadline=started+260000;
  try {
    let response;
    try {
      const preset = sample ? '?sample=' + encodeURIComponent(sample) : '';
      response = await request('/api/jobs' + preset, {
        method:'POST',headers:{'Content-Type':photo.type,'X-HSN':'1','X-HSN-Profile':scenario},body:sample ? null : photo
      },20000);
    } catch {
      throw new Error('未收到上傳回覆，請確認連線，稍候再試。');
    }
    while (true) {
      const data = await response.json().catch(() => ({}));
      if (version !== generation) {
        if (response.ok && data?.id && !job) releaseJob(data.id, sentVisit);
        return;
      }
      if (!response.ok) {
        if (response.status===429 && !job) {
          reset({keepPhoto:true,keepProfile:true});
          navigation.remember(true);
          rejectedUpload(response.headers.get('Retry-After'));
          status(); goTop(); return;
        }
        if (response.status === 403) { finish(data.message || '請重新整理體驗頁，或洽攤位人員。'); return; }
        if (response.status === 404 && job) { finish('體驗已過期，請重新選擇照片。'); return; }
        throw new Error(data.message || '未能處理這份餐點，請稍後重試。');
      }
      if (!job && data.id) job = data.id;
      if (!job || !['queued','running','done','error'].includes(data.status)) {
        throw new Error('未取得完整的辨識進度，請稍後重試。');
      }
      if (data.status === 'done') { showResult(data.result); return; }
      if (data.status === 'error') throw new Error(data.message || '暫時無法辨識，請換一張照片或稍後重試。');
      stage(data);
      await wait(1000);
      const valid=()=>version===generation;
      response=await readJob(job,valid,()=>pollAbort=new AbortController(),
        note=>{text('stage','等候辨識結果');text('progress',note);},deadline);
      if(!response||!valid())return;
    }
  } catch (error) {
    if (version !== generation) return;
    reset({keepPhoto:true,keepProfile:true,note:error.message || '無法完成辨識，請再試一次。'});navigation.remember(true);
    status();
    goTop();
  }
}

$('submit').onclick = startJob;
let shareTimer;
$('share').onclick=async()=>{
  if(!photo || !job || phase!=='result')return;
  const ver=generation;
  $('share').disabled=true;
  text('pin','正在準備取件碼…');
  try{
    const preset = sample ? '?sample=' + encodeURIComponent(sample) : '';
    const r=await request('/api/jobs/'+encodeURIComponent(job)+'/share'+preset,{
      method:'POST',headers:{'X-HSN':'1','Content-Type':photo.type},body:sample ? null : photo
    },21000);
    const data=await r.json();
    if(ver!==generation)return;
    if(!r.ok||!data.pin)throw new Error();
    const remaining=Math.max(0,Math.min(120000,expiryAt-Date.now()));
    text('pin','取件碼　'+data.pin+'　請在 '+Math.floor(remaining/1000)+' 秒內交給組員。取件前請保留這一頁，結束體驗會取消未取件的照片。');
    shareTimer=setTimeout(()=>{if(ver===generation){text('pin','取件碼已到期。');$('share').disabled=false}},remaining);
  }catch{if(ver===generation){text('pin','暫時無法交接，請確認連線及展場是否開放。');$('share').disabled=false;}}
};
$('cancel').onclick = () => { reset({keepPhoto:true,keepProfile:true}); navigation.remember(true); status(); goTop(); };
$('again').onclick=dashboard;
$('compare').onclick=()=>{if(!busy){phase='input';message();syncControls();goTop();navigation.remember();}};
$('back-result').onclick=()=>{
  if(busy)return;
  selected=selectedAtSubmit.split(',');updateOptions($('profiles'),selected);
  phase='result';message();syncControls();goTop();navigation.remember(true);
};
$('finish').onclick = () => finish();
$('retry').onclick = () => { message(); status(); };
document.addEventListener('visibilitychange',() => {
  if (document.hidden) { stopCamera(); clearTimeout(statusTimer); }
  else { remainingTime(); status(); }
});
window.addEventListener('pagehide',() => { clearTimeout(statusTimer);closeVisit(); });
window.addEventListener('pageshow',() => { expire(); status(); });
window.addEventListener('online',status);
// The AX12 has no WAN. Internet reachability does not indicate that HSN is offline.
window.addEventListener('offline',status);
status();

