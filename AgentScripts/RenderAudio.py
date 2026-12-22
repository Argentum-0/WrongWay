"""Render original mono loops for the car and the two dashboard stations."""
from pathlib import Path
import numpy as np
import wave

rate = 24000
rng = np.random.default_rng(42)
tau = 2*np.pi
def save(name, signal):
    with wave.open(str(Path(__file__).resolve().parents[1]/'Assets'/'Resources'/(name+'.wav')), 'wb') as f:
        f.setparams((1,2,rate,0,'NONE',''))
        f.writeframes((signal*28500/max(abs(signal))).astype('<i2').tobytes())

t = np.arange(2*rate)/rate
def band(center,width):
    freq=np.fft.rfftfreq(len(t),1/rate)
    x=np.fft.irfft(np.fft.rfft(rng.normal(size=len(t)))*np.exp(-((freq-center)/width)**2))
    return x/x.std()

p=tau*80*t+.11*np.sin(tau*4*t)+.06*np.sin(tau*13*t)
motor=sum(np.sin(i*p+.3*i*i)/i**.8 for i in range(1,16))
save('RallyMotor',np.tanh(.75*motor+.23*np.sin(p/2)+.16*band(240,190)+.045*band(850,380)))
save('TyreSlip',(.8+.12*np.sin(tau*7*t)+.07*np.sin(tau*23*t))*(
    band(990,90)+.55*band(1750,280)+.46*band(440,320)+1.4*np.sin(tau*925*t+4*np.sin(tau*11*t))))

def station(name,bpm,roots,bright):
    beat=60/bpm
    mix=np.zeros(round(rate*beat*64))
    def note(at,length,key,amp,kind):
        u=np.arange(round(rate*length*beat))/rate
        phase=tau*440*2**((key-69)/12)*u
        if kind=='kick': x=np.sin(tau*(52*u+2*(1-np.exp(-42*u))))*np.exp(-15*u)
        elif kind=='hat': x=np.diff(rng.normal(size=len(u)+1))*np.exp(-36*u)
        elif kind=='snare': x=(rng.normal(size=len(u))+.7*np.sin(tau*185*u))*np.exp(-20*u)
        else:
            x=np.sin(phase+.6*np.sin(phase*2)*np.exp(-6*u))+.28*np.sin(phase*2)+.11*np.sin(phase*3)
            x*=np.exp(-(2 if kind=='bass' else 5)*u)
        x*=amp*np.minimum(1,160*u)*np.minimum(1,50*(u[-1]-u))
        mix[(round(at*beat*rate)+np.arange(len(u)))%len(mix)]+=x
    for bar,root in enumerate(roots*2):
        chord=[0,3 if root in (45,40,38) else 4,7,12,14,19]
        for b in range(4):
            a=bar*4+b
            if bright or b%2==0: note(a,.6,0,.68,'kick')
            if b%2: note(a,.4,0,.24,'snare')
            note(a+.5,.25,0,.10,'hat')
            note(a,.91,root-12+(7 if b==2 else 0),.48,'bass')
            for n in chord[:3]: note(a+(.5 if bright else .06),.46,root+12+n,.13,'chord')
            for j in range(2):
                k=2*b+j
                if k in ((3,6) if bright else (1,4,7)): continue
                degree=([3,4,5,2,3,2,1,0] if bar%2 else [0,2,3,4,5,3,2,1])[(k+bar//4)%8]
                note(a+j*.5,.75,root+12+chord[degree],.24,'lead')
    save(name,mix+.14*np.roll(mix,round(rate*beat*.75)))

if __name__=='__main__':
    station('OrchardFM',96,[41,43,48,45,41,43,40,45],False)
    station('RidgeFM',128,[45,41,48,43,45,38,41,40],True)
