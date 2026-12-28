namespace ILink;

internal static class SharePage
{
    internal const string Html="""
<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>iLink · Share</title>
<style>
*{box-sizing:border-box}body{background:#f3f4f8;color:#1d1d20;margin:0;font:16px -apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif}
main{margin:auto;padding:28px 18px;max-width:550px}header,form{display:flex;align-items:center;justify-content:space-between;gap:12px}
h1{font-size:30px;letter-spacing:-1px;margin:0}h2{font-size:20px;margin:0 0 12px;letter-spacing:-.4px}
section{margin:18px 0;background:white;padding:20px;border-radius:23px;box-shadow:0 2px 8px #19225206}
small,p{color:#5d5f69;font-size:14px;line-height:1.45}p{margin:10px 0 0}
button,label{cursor:pointer;font:600 16px -apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;display:block;background:#0065da;color:white;border:none;border-radius:26px;text-align:center;padding:13px 20px}
form{padding:12px 0;border-top:1px solid #e5e6ee}form span{overflow-wrap:anywhere;min-width:0;font-weight:500}form button,#copy{color:#0065da;background:#eaf3ff}
textarea{width:100%;resize:vertical;min-height:88px;border:0;border-radius:12px;background:#f3f4f8;color:inherit;font:inherit;padding:11px;display:block;margin:12px 0}
button:disabled{opacity:.5}#copy,#send{width:100%}#state{font-weight:600;color:#167a44}#notice{color:#075fac}
[hidden]{display:none!important}#pick{position:absolute;width:1px;height:1px;opacity:0}small{display:block;font-weight:400}
</style>
<main>
<header><h1>iLink</h1><span id="state" role="status">Connecting…</span></header>
<div id="content" hidden>
<section><h2>From your PC</h2><div id="files"></div>
<div id="incoming" hidden><textarea id="received" aria-label="From PC" readonly></textarea><button id="copy">Copy text</button></div>
<p id="empty">Drop a file onto the iLink window or share text from your PC.</p></section>
<section><h2>Send to PC</h2>
<div id="choose"><input type="file" id="pick"><label for="pick">Choose a photo or file</label></div>
<p id="upload" role="status">One file at a time, up to 256 MB.</p>
<textarea id="draft" placeholder="Paste or type text here" aria-label="Text for your PC"></textarea>
<button id="send">Send text</button>
<p id="notice" role="status"></p></section>
</div>
<p id="help">Use trusted Wi-Fi only. Transfers use local HTTP without encryption. Close Share on your PC to disconnect.</p>
</main><script src="/share.js"></script></html>
""";
    internal const string Script="""
'use strict';
const $=id=>document.getElementById(id);
const key=location.hash.slice(1)||sessionStorage.getItem('key')||'';
history.replaceState(null,'','/');
let last='',sending=false,busy=false,stopped=false,failed=0;
function end(){
  stopped=true;
  sessionStorage.removeItem('key');
  $('state').textContent='Disconnected';
  $('content').hidden=true;
  $('received').value=''; $('draft').value=''; $('files').replaceChildren();
  $('help').textContent='Open Share in iLink on your PC and scan the current QR code.';
}
async function api(route,body,headers={}){
  const r=await fetch('/'+route,{method:body===undefined?'GET':'POST',headers:{'X-iLink':key,...headers},body,cache:'no-store'});
  if(r.status===403||r.status===410)end();
  if(!r.ok)throw new Error('Transfer failed');
  return r;
}
function renderFiles(files){
  const signature=JSON.stringify(files);
  if(last===signature)return;
  last=signature;
  $('files').replaceChildren();
  for(const f of files){
    const form=document.createElement('form');
    form.method='post';form.action='/download';
    for(const [name,value] of Object.entries({session:key,id:f.id})){
      const input=document.createElement('input');
      input.type='hidden';input.name=name;input.value=value;form.append(input);
    }
    const name=document.createElement('span');name.textContent=f.name;
    const size=document.createElement('small');size.textContent=f.bytes.toLocaleString()+' bytes';name.append(size);
    const button=document.createElement('button');button.textContent='Download';
    form.append(name,button);$('files').append(form);
  }
}
async function refresh(){
  if(stopped||busy)return;
  if(!key){end();return;}
  busy=true;
  try{
    const data=await (await api('state')).json();
    failed=0;sessionStorage.setItem('key',key);
    $('content').hidden=false;$('state').textContent='Connected';
    renderFiles(data.files);
    if($('received').value!==data.text){
      $('received').value=data.text;$('copy').textContent='Copy text';
    }
    $('incoming').hidden=!data.text;$('empty').hidden=!!data.text||data.files.length>0;
    $('choose').hidden=sending||data.busy;
    if(!sending)$('upload').textContent=data.busy?'Save or dismiss the file in iLink on your PC.':'One file at a time, up to 256 MB.';
  }catch{
    if(++failed>=6){end();return;}
    if(!stopped)$('state').textContent='Reconnecting…';
  }finally{busy=false;}
}
$('pick').onchange=async e=>{
  const file=e.target.files[0];if(!file)return;
  e.target.value='';
  if(file.size>268435456){$('upload').textContent='Choose a file under 256 MB.';return;}
  sending=true;$('choose').hidden=true;$('upload').textContent='Sending…';
  try{
    await api('upload',file,{'X-File-Name':encodeURIComponent(file.name),'Content-Type':'application/octet-stream'});
    $('notice').textContent='Received on your PC. Choose Save as in iLink.';
  }catch{$('notice').textContent='Could not send this file. Check iLink and try again.';}
  finally{sending=false;refresh();}
};
$('send').onclick=async()=>{
  const text=$('draft').value;
  if(!text)return;
  if(new Blob([text]).size>65536){$('notice').textContent='Text limit is 64 KB.';return;}
  $('send').disabled=true;
  try{
    await api('text',text);$('notice').textContent='Text sent. Select Copy on your PC.';
    if($('draft').value===text)$('draft').value='';
  }catch{$('notice').textContent='Could not send text. Check iLink.';}
  finally{$('send').disabled=false;}
};
$('copy').onclick=()=>{
  const field=$('received');field.focus();field.select();field.setSelectionRange(0,field.value.length);
  let copied=false;
  try{copied=document.execCommand('copy');}catch{}
  $('copy').textContent=copied?'Copied':'Use Copy on the selected text';
};
refresh();
setInterval(()=>{if(!document.hidden)refresh();},1450);
document.addEventListener('visibilitychange',()=>{if(!document.hidden)refresh();});
""";
}
