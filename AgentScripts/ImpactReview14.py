"""Check both LAN logs per impact and create a paired, offline Unity frame viewer."""
import base64
import json
from pathlib import Path
import re

cases = dict(left='Слева', right='Справа', diagL='Косой слева', diagR='Косой справа', roof='На крыше', roll='На колёсах')
data = {}
for mode, title in cases.items():
    expected = None
    data[mode] = {'title': title}
    for role, name, center in [('driver', 'beaver', .43), ('navigator', 'mole', -.38)]:
        path = Path(f'Logs/Impact14-{mode}-{role}.log')
        log = path.read_text(encoding='utf-8', errors='replace')
        assert not re.search('Exception|Unexpected arm|^Error', log, re.M), path

        def fields(tag):
            lines = [line for line in log.splitlines() if line.startswith(tag+' ')]
            assert len(lines)==1, (path, tag)
            return dict(re.findall(r'(\w+)=([^ ]+)', lines[0].replace(',', '.')))

        result = fields('FINAL')
        assert result['map']=='False' and result['mode']==mode
        assert 'RESET id=0 damage=0 map=False cap=60 torque=560 penalty=0' in log, path
        key = tuple(result[k] for k in ('hits','damage','state'))
        assert expected is None or expected==key, path
        expected = key
        if mode in ('roll','roof'):
            assert float(result['minUp'])<-.95
        if mode=='roof':
            assert result['state']=='Lost' and 'reason=CAR OVERTURNED' in log
            assert float(result['up'])<-.95
        else:
            assert result['state']=='Running' and float(result['up'])>.95
        if mode!='roll':
            assert int(result['hits'])==1 and 0 < float(result['clearance']) < 1, path
            hit, joints = fields('CRASH'), fields('JOINTS')
            assert hit['penalty']=='3' and hit['map']=='True' and hit['damage']==result['damage']
            assert fields('RECOVER')['map']=='False'
            assert joints['count']=='18' and joints['links']=='16' and joints['active']=='0'
            assert float(joints['maxGap'])<.025
            kick = re.search(r'kick=\(([^)]+)\)',log)[1]
            x,y,z = map(float,kick.split(', '))
            if mode=='roof':
                assert y>.3
            else:
                assert x*(-1 if mode in ('left','diagL') else 1)>.25
                if mode.startswith('diag'): assert z>.25
        print(mode,role,key,'gap(m)',result['clearance'] if mode!='roll' else 'n/a')
        frames=[]
        for line in log.splitlines():
            if not line.startswith('FRAME '): continue
            _,file,t,pos,*_=line.split()
            image = Path('Builds/ImpactFrames14',file).read_bytes()
            assert image.startswith(b'\xff\xd8') and len(image)>5000
            frames.append(dict(t=round(float(t)*1000),x=round((float(pos)-center)*100,1),
                src='data:image/jpeg;base64,'+base64.b64encode(image).decode()))
        if mode!='roll':
            assert frames[0]['t']<0 and frames[-1]['t']>1000 and abs(frames[-1]['x'])<1
            data[mode][name]=frames
        data[mode]['damage']=result['damage']

html="""<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>WrongWay · Проверка столкновений</title>
<style>
body{background:#102625;color:#fff4d9;font:16px/1.5 system-ui;max-width:1460px;margin:auto;padding:3vw}
h1{font-size:clamp(23px,3vw,40px);margin:.3em 0}main{display:grid;grid-template-columns:1fr 1fr;gap:16px}
img{width:100%;border-radius:12px;display:block}figure{margin:0}span{float:right}small,p,span{color:#c4dfd2}
button{color:inherit;background:#23463d;border:1px solid #618379;border-radius:8px;font:inherit;padding:8px 14px;cursor:pointer;margin:4px}
button.active,#play{background:#f2c75c;color:#14251e}nav{margin:10px 0 18px}input{width:100%;accent-color:#f2c75c;margin:18px 0}
@media(max-width:700px){main{grid-template-columns:1fr}span{float:none;display:block}}
</style>
<small>WRONGWAY &nbsp; / &nbsp; 0.14.0 &nbsp; / &nbsp; FARM LANE</small>
<h1>Проверка столкновений</h1><nav></nav>
<main><figure><img id="mole" alt="Крот"><b>Крот</b><span id="mt"></span></figure>
<figure><img id="beaver" alt="Бобёр"><b>Бобёр</b><span id="bt"></span></figure></main>
<input type="range" min="-50" max="1100" value="-50" aria-label="Время относительно столкновения">
<button id="play">Смотреть ×0,2</button><button id="before">До удара</button><button id="contact">287 мс</button><button id="after">Возврат</button>
<p id="info"></p><p>Камеры смотрят с места напарника. Под кадром указаны время от удара и боковое смещение корпуса. Каждому моменту соответствует ближайший кадр своего клиента. При перекате на колёса сильного удара не было, поэтому для него доступны только данные журналов.</p>
<script>
const data=DATA, el=id=>document.getElementById(id),bar=document.querySelector('input');
let side='left',timer=0;
function draw(){
 for(const id of ['mole','beaver']){
  const seq=data[side][id], t=Number(bar.value);
  const f=t<0?seq[0]:seq.slice(1).reduce((a,b)=>Math.abs(a.t-t)<Math.abs(b.t-t)?a:b);
  if(el(id).frame!==f){el(id).src=f.src;el(id).frame=f}
  el(id[0]+'t').textContent=f.t<0?'До удара':f.t+' мс · '+(f.x<0?'← ':f.x>0?'→ ':'')+Math.abs(f.x).toFixed(1)+' см';
 }
}
function jump(t){cancelAnimationFrame(timer);timer=0;el('play').textContent='Смотреть ×0,2';bar.value=t;draw()}
for(const [id,d] of Object.entries(data)){
 if(!d.mole)continue;
 const btn=document.createElement('button');btn.textContent=d.title;
 btn.onclick=()=>{side=id;document.querySelectorAll('nav button').forEach(b=>b.classList.toggle('active',b===btn));
 el('info').textContent='Урон '+d.damage+'% · Штраф 3 с · '+(id==='roof'?'Машина осталась на крыше, заезд завершён.':'Экипаж продолжил заезд.');jump(-50)};
 document.querySelector('nav').append(btn);
}
bar.oninput=()=>jump(bar.value);
el('before').onclick=()=>jump(-50);el('contact').onclick=()=>jump(287);el('after').onclick=()=>jump(1100);
el('play').onclick=()=>{
 if(timer)return jump(bar.value);
 if(+bar.value>=1100)bar.value=-50;
 el('play').textContent='Пауза';let then=performance.now(),at=+bar.value;
 function tick(now){at+=(now-then)*.2;then=now;bar.value=at;draw();
 if(at>=1100)jump(1100);else timer=requestAnimationFrame(tick)}
 timer=requestAnimationFrame(tick)
};document.querySelector('nav button').click();
</script></html>"""
Path('Builds/ImpactReview14.html').write_text(html.replace('DATA',json.dumps(data)),encoding='utf-8')
