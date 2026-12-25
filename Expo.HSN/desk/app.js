'use strict';
const $=id=>document.getElementById(id);
const header={'X-HSN':'1'};
let data=null, stamp=null, wurl='';
function state(id,content,ok){$(id).textContent=content;$(id).className=ok?'ok':'alert'}
function linkOff(){ $('poster').close();$('join').hidden=true;$('standby').hidden=false;$('large').disabled=true;stamp=null;for(const id of ['join','joinBig'])$(id).removeAttribute('src'); }
let requestNo=0;
async function refresh(){
 const n=++requestNo;
 try{
    const r=await fetch('/desk/status',{cache:'no-store',signal:AbortSignal.timeout(4000)});if(!r.ok)throw Error();
    const d=await r.json();if(n!==requestNo)return;data=d;
    if([5095,15905].includes(d.deskPort)){
      const operator='http://127.0.0.1:'+d.deskPort;
      $('import').href=operator+'/recognition';$('full').href=operator+'/';
    }
    const q=d.queue,ok=d.ready&&d.full&&d.ddm&&d.api&&d.model;
    state('status',ok?'本機服務已就緒':d.ready?'一餐體驗可用 · 請檢查完整站':'等待本機辨識服務',ok);
    state('mode',d.address?(d.accepting?'開放掃碼':'暫停收件'):'本機模式',d.accepting||!d.address);
    state('busy',q.busy>=2?'已額滿':q.busy?'辨識中':'可開始辨識',q.busy<2&&d.ready);
    $('running').textContent=+!!q.busy;$('waiting').textContent=Math.max(q.busy-1,0);$('done').textContent=q.completed;
    $('timing').textContent=q.lastMs?(q.lastMs/1000).toFixed(1)+' s':'—';
    $('failed').textContent=q.failed?'本次啟動後未完成的辨識共 '+q.failed+' 次。':'';
    $('check').textContent=d.time?'更新於 '+new Date(d.time).toLocaleTimeString('zh-TW',{hour12:false}):'檢查中';
    $('services').replaceChildren();
    for(const [key,name] of Object.entries({ready:'影像辨識',model:'Ollama',studio:'Dify（選用）',full:'HSN 取件頁',ddm:'DDM',api:'核心 API'})){
       const div=document.createElement('div'),b=document.createElement('b');
       b.textContent=d[key]?'正常':key==='studio'?'未連線':'檢查中';div.className=d[key]?'ok':key==='studio'?'':'alert';div.append(name,b);$('services').append(div)
    }
    const lan=!!d.address;
    $('address').textContent=lan?'展場入口　'+d.address:'';$('controls').hidden=!lan;$('warning').hidden=!lan||d.encrypted;
    $('toggle').textContent=d.accepting?'暫停收件':'開放掃碼';$('toggle').disabled=!d.accepting&&!d.ready;$('clear').hidden=!lan;
    if(!d.accepting){linkOff();
      $('state').textContent=lan?'尚未開放手機連線':'桌機可直接使用';
      $('desc').textContent=lan?'按下「開放掃碼」，產生本次手機體驗碼。':'接上 AX12 後，雙擊「HSN 1219 發表啟動」。';
    }else if(stamp!==d.code){
       stamp=d.code;$('join').src='/desk/qr.png?v='+encodeURIComponent(stamp);
       $('standby').hidden=true;$('join').hidden=false;$('large').disabled=false;
    }
 }catch{ if(n!==requestNo)return;linkOff();state('status','與控制台中斷，請重新啟動展場版。',false);$('controls').hidden=true;$('clear').hidden=true;$('state').textContent='等待重新連線';$('desc').textContent='';$('services').replaceChildren();}
}
async function action(a){
 try{const r=await fetch('/desk/'+a,{method:'POST',headers:header});if(!r.ok)throw Error();$('msg').textContent=''}
 catch{$('msg').textContent='無法變更收件狀態，請檢查展場網路。'}
 await refresh()
}
$('toggle').onclick=()=>action(data?.accepting?'pause':'open');
$('clear').onclick=()=>{if(confirm('將結束所有手機辨識、清除暫存結果並停用舊碼。繼續嗎？'))action('clear')};
$('close').onclick=()=>$('poster').close();
$('large').onclick=()=>{$('joinBig').src=$('join').src;$('first').hidden=!wurl;if(wurl)$('wifiBig').src=wurl;$('last').textContent=wurl?'② 開啟體驗頁':'連上展示 Wi-Fi 後掃碼';$('poster').showModal()};
function erase(){if(wurl)URL.revokeObjectURL(wurl);wurl='';$('pass').value='';$('ssid').value='';$('wifiqr').hidden=true;for(const id of ['wifiqr','wifiBig'])$(id).removeAttribute('src')}
$('erase').onclick=erase;
$('make').onclick=async()=>{
 const body=JSON.stringify({name:$('ssid').value,pass:$('pass').value});erase();
 try{const r=await fetch('/desk/wifi/qr',{method:'POST',headers:{...header,'Content-Type':'application/json'},body});
 if(!r.ok)throw Error();wurl=URL.createObjectURL(await r.blob());$('wifiqr').src=wurl;$('wifiqr').hidden=false;$('msg').textContent=''}
 catch{$('msg').textContent='請確認展示 Wi-Fi 名稱及 8 至 63 字的臨時密碼。'}
};
window.addEventListener('pagehide',erase);
refresh();setInterval(refresh,3500);

