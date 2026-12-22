"""Build a self-contained side-impact review from unmodified Unity camera frames."""
from pathlib import Path
import base64
import json
import re

data={}
for side, sign in [('left',-1),('right',1)]:
    data[side]={}
    for role, animal, seat in [('driver','beaver',.43),('navigator','mole',-.38)]:
        path=Path(f'Logs/Side13-{side}-{role}.log')
        log=path.read_text(encoding='utf-8',errors='replace')
        seq=[]
        for line in log.splitlines():
            if not line.startswith('FRAME '): continue
            _,filename,t,body,x,y,down,impulse=line.split()
            image=Path('Builds/SideFrames',filename).read_bytes()
            assert image.startswith(b'\xff\xd8') and len(image)>5000
            seq.append(dict(t=float(t),dx=round((float(body)-seat)*100,1),
                            x=round((float(x)-seat)*100,1),file=filename,
                            src='data:image/jpeg;base64,'+base64.b64encode(image).decode()))
        assert seq and seq[0]['t']<0 and seq[-1]['t']>=1, (path,len(seq))
        peak=max(seq,key=lambda f:sign*f['dx'])
        print(side,animal,len(seq),peak['file'],peak['t'],peak['dx'],peak['x'],seq[-1]['file'])
        data[side][animal]=seq
        assert peak['dx']*sign>1 and abs(seq[-1]['dx'])<1 and sign*float(impulse)>.3
        assert 'Exception' not in log and 'RESET id=0 damage=0 map=False' in log
        assert 'RECOVER id=1 map=False' in log and 'JOINTS count=18 links=16' in log
        assert 'active=0' in log
        assert float(re.search('maxGap=([^ ]+)',log)[1].replace(',','.'))<.025
    def damage(role):
        text=Path(f'Logs/Side13-{side}-{role}.log').read_text(encoding='utf-8')
        return int(re.search(r'CRASH .*?damage=(\d+) map=True .*?penalty=3',text)[1])
    assert damage('driver')==damage('navigator')>0

html="""<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>WrongWay · Боковые столкновения</title>
<style>
*{box-sizing:border-box}body{margin:0 auto;padding:4vw;max-width:1450px;background:#102625;color:#f5efd9;font:16px/1.45 system-ui}
header,.row,figcaption{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap}
h1{font-size:clamp(22px,3vw,40px);margin:8px 0 18px}button,select{cursor:pointer;font:inherit;background:#203e39;color:#fff;border:1px solid #678479;padding:9px 16px;border-radius:9px}
button[aria-pressed=true],#play{background:#f2c75c;color:#152e27;border-color:transparent;font-weight:650}
main{display:grid;grid-template-columns:1fr 1fr;gap:18px}figure{margin:0}img{width:100%;border-radius:12px;display:block;aspect-ratio:3/2}
figcaption{padding:10px 0}span,small,p{color:#bbd0c6}strong{color:#f2c75c}input{width:100%;accent-color:#f2c75c;margin:18px 0}
output,span{font-variant-numeric:tabular-nums}p{max-width:78ch} @media(max-width:720px){main{grid-template-columns:1fr}}
</style>
<small>WRONGWAY &nbsp; / &nbsp; 0.13.0 &nbsp; / &nbsp; FARM LANE</small>
<header><h1>Боковые столкновения</h1><div><button id="left">Левый борт</button> <button id="right">Правый борт</button></div></header>
<main><figure><img id="mole" alt="Крот за рулём"><figcaption><b>Крот · водитель</b><span id="mt"></span></figcaption></figure>
<figure><img id="beaver" alt="Бобёр с картой"><figcaption><b>Бобёр · штурман</b><span id="bt"></span></figcaption></figure></main>
<input type="range" min="-50" max="1100" step="1" value="-50" aria-label="Время относительно удара">
<div class="row"><div><button id="play">Воспроизвести</button> <select aria-label="Скорость"><option value=".2">0,2×</option><option value=".5">0,5×</option><option value="1">1×</option></select></div>
<div><button id="before">До удара</button> <button id="peak">Пик наклона</button> <button id="after">Возврат</button></div></div>
<p><button id="contact">Показать пересечение лап</button> &nbsp; Левый борт · 287 мс. Кисть бобра проходит через область правого локтя крота. Смотрите левый кадр.</p>
<p>Кадры сняты в Unity с места напарника. Под каждым кадром показаны время от удара и боковое смещение корпуса относительно кресла. Клиенты записывали кадры с разной частотой. Для сравнения выбран ближайший кадр каждого клиента.</p>
<script>
const data=DATA, el=id=>document.getElementById(id),bar=document.querySelector('input');
let side='left',playing=false,previous=0;
function draw(){
 for(const name of ['mole','beaver']){
  const t=+bar.value;
  const list=data[side][name];
  const f=t<0?list[0]:list.slice(1).reduce((a,b)=>Math.abs(a.t*1000-t)<Math.abs(b.t*1000-t)?a:b);
  if(el(name).dataset.frame!==f.file){el(name).src=f.src;el(name).dataset.frame=f.file}
  el(name[0]+'t').textContent=f.t<0?'До удара':Math.round(f.t*1000)+' мс · '+(f.dx<0?'← ':f.dx>0?'→ ':'')+Math.abs(f.dx).toFixed(1).replace('.',',')+' см';
 }
}
function stop(){playing=false;el('play').textContent='Воспроизвести';cancelAnimationFrame(previous)}
function jump(n){stop();bar.value=n;draw()}
for(const s of ['left','right'])el(s).onclick=()=>{side=s;for(const x of ['left','right'])el(x).setAttribute('aria-pressed',x===s);jump(-50)};
el('contact').onclick=()=>{el('left').click();jump(287)};
el('before').onclick=()=>jump(-50);el('after').onclick=()=>jump(1100);
el('peak').onclick=()=>jump(1000*data[side].beaver.reduce((a,b)=>Math.abs(a.dx)>Math.abs(b.dx)?a:b).t);
bar.oninput=()=>jump(bar.value);
el('play').onclick=()=>{
 if(playing)return stop();
 if(+bar.value>=1100)bar.value=-50;
 playing=true;el('play').textContent='Пауза';let then=performance.now(),at=+bar.value;
 function tick(now){at+=(now-then)*Number(document.querySelector('select').value);then=now;bar.value=at;draw();
 if(at>=1100)stop();else previous=requestAnimationFrame(tick)}
 previous=requestAnimationFrame(tick)
};el('left').click();
</script></html>"""
Path('Builds/SideReview13.html').write_text(html.replace('DATA',json.dumps(data)),encoding='utf-8')
