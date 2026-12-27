namespace Volleyball.Phone
{
    /// <summary>The page a phone opens. The left thumb steers anywhere on the left half. The right thumb has the buttons.</summary>
    static class PhonePage
    {
        public const string Html = @"<!doctype html>
<html lang='en'><head><meta charset='utf-8'><title>Volleyball controller</title>
<meta name='viewport' content='width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no,viewport-fit=cover'>
<meta name='apple-mobile-web-app-capable' content='yes'><meta name='theme-color' content='#07182b'>
<style>
*{box-sizing:border-box;-webkit-user-select:none;user-select:none;-webkit-touch-callout:none;-webkit-tap-highlight-color:transparent;touch-action:none}
html,body{margin:0;height:100%;overflow:hidden;background:#07182b;color:#fff;font:600 18px -apple-system,system-ui,sans-serif;position:fixed;inset:0}
#left{position:absolute;inset:0 50% 0 0}
#ring{position:absolute;width:150px;height:150px;margin:-75px;border-radius:50%;border:3px solid #35597b;background:#0e2740;left:50%;top:58%}
#knob{position:absolute;width:70px;height:70px;left:37px;top:37px;border-radius:50%;background:#ffc83d}
.b{position:absolute;border-radius:50%;display:flex;align-items:center;justify-content:center;text-align:center;width:23vh;height:23vh;min-width:76px;min-height:76px;max-width:120px;max-height:120px;transform:translate(50%,50%);font-size:19px;color:#fff}
.b.on{filter:brightness(1.5);transform:translate(50%,50%) scale(.93)}
#p1{background:#2f62c9;right:24vh;bottom:18vh}#p2{background:#c93434;right:48vh;bottom:42vh}
#p4{background:#17845c;right:15vh;bottom:46vh}#p8{background:#9a6a00;right:39vh;bottom:70vh}
#p17{background:#35597b;right:54vh;bottom:14vh}
.s{position:absolute;top:max(10px,env(safe-area-inset-top));height:44px;padding:0 18px;border-radius:22px;background:#1b3b5a;display:flex;align-items:center;font-size:16px}
.s.on{background:#35597b}
#p64{left:max(12px,env(safe-area-inset-left))}#p32{left:calc(max(12px,env(safe-area-inset-left)) + 106px)}
#say{position:absolute;left:50%;top:max(10px,env(safe-area-inset-top));height:44px;transform:translateX(-50%);display:flex;align-items:center;gap:10px;font-size:17px;white-space:nowrap}
#dot{width:14px;height:14px;border-radius:50%;background:#e5503c}
#turn{display:none;position:absolute;inset:0;background:#07182b;align-items:center;justify-content:center;text-align:center;font-size:24px;padding:40px}
@media (orientation:portrait){#turn{display:flex}}
</style></head><body>
<div id='left'><div id='ring'><div id='knob'></div></div></div>
<div class='b' id='p1'>Pass<br>Set</div><div class='b' id='p2'>Hit<br>Block</div><div class='b' id='p4'>Soft</div><div class='b' id='p8'>Dive</div><div class='b' id='p17'>Quick<br>set</div>
<div class='s' id='p64'>Pause</div><div class='s' id='p32'>Switch</div>
<div id='say'><div id='dot'></div><span id='text'>Connecting</span></div>
<div id='turn'>Turn your phone sideways to play</div>
<script>
'use strict';
const $=i=>document.getElementById(i),left=$('left'),ring=$('ring'),knob=$('knob'),R=62;
let socket,x=0,y=0,sent='',at=0,stickId=null,cx=0,cy=0;const held=new Map();
function connect(){
  socket=new WebSocket('ws://'+location.host+'/play'+location.search);
  socket.onopen=()=>{sent=''};
  socket.onmessage=e=>{const i=e.data.indexOf(' ');$('dot').style.background=e.data.slice(0,i);$('text').textContent=e.data.slice(i+1)};
  socket.onclose=()=>{$('dot').style.background='#e5503c';$('text').textContent='Reconnecting';setTimeout(connect,1000)};
}
function send(){
  let bits=0;for(const b of held.values())bits|=b;
  const m=Math.round(x*100)+' '+Math.round(y*100)+' '+bits,now=performance.now();
  if(!socket||socket.readyState!==1||(m===sent&&now-at<500))return;
  socket.send(m);sent=m;at=now;
}
function buttonAt(t){const e=document.elementFromPoint(t.clientX,t.clientY);const b=e&&e.closest('.b,.s');return b?+b.id.slice(1):0}
function paint(){let bits=0;for(const b of held.values())bits|=b;for(const b of [1,2,4,8,17,32,64])$('p'+b).classList.toggle('on',(bits&b)===b&&(b!==1||!(bits&16)))}
function steer(t){
  let dx=t.clientX-cx,dy=t.clientY-cy;const d=Math.hypot(dx,dy);
  if(d>R){dx*=R/d;dy*=R/d}
  x=dx/R;y=-dy/R;knob.style.transform='translate('+dx+'px,'+dy+'px)';
}
function start(e){
  e.preventDefault();
  for(const t of e.changedTouches){
    const b=buttonAt(t);
    if(b)held.set(t.identifier,b);
    else if(stickId===null&&t.clientX<innerWidth/2){
      stickId=t.identifier;cx=t.clientX;cy=t.clientY;ring.style.left=cx+'px';ring.style.top=cy+'px';steer(t);
    }
  }
  paint();send();
}
function move(e){
  e.preventDefault();
  for(const t of e.changedTouches){
    if(t.identifier===stickId)steer(t);
  }
  send();
}
function end(e){
  e.preventDefault();
  for(const t of e.changedTouches){
    held.delete(t.identifier);
    if(t.identifier===stickId){stickId=null;x=y=0;knob.style.transform='';ring.style.left='50%';ring.style.top='58%'}
  }
  paint();send();
}
document.addEventListener('touchstart',start,{passive:false});document.addEventListener('touchmove',move,{passive:false});
document.addEventListener('touchend',end,{passive:false});document.addEventListener('touchcancel',end,{passive:false});
document.addEventListener('gesturestart',e=>e.preventDefault());
document.addEventListener('visibilitychange',()=>{if(document.hidden){held.clear();stickId=null;x=y=0;paint();send()}});
let awake;async function stayAwake(){try{awake=await navigator.wakeLock.request('screen')}catch(e){}}
document.addEventListener('touchend',()=>{if(!awake)stayAwake()});
setInterval(send,16);connect();
</script></body></html>";
    }
}
