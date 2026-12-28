"""HIGHWATER • an original synth score for Pie-Rat. Python 3, numpy, scipy, ffmpeg.
144 BPM / F minor / 56 bars, 4/4. All voices generated from oscillators and noise.
Run python3 highwater.py. Output is 44.1 kHz 16-bit stereo, sample accurate loop.
"""
from pathlib import Path
import subprocess,re,time,json
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.ndimage import maximum_filter1d,uniform_filter1d
from scipy.io.wavfile import write
from functools import lru_cache
start=time.time()
out=Path(__file__).parent
R=44100; beat=18375; bar=73500; N=56*bar
rng=np.random.default_rng(812711)
tau=2*np.pi
def vec(n):return np.arange(int(n),dtype='f')/R
def tm(d):return vec(round(d*R))
def alt(x):return np.sin(tau*x)
def exp(t,k):return np.exp(-t*k)
def soft(t,d):return np.clip(t/d,0,1)
def noise(t):return rng.standard_normal(len(t),dtype=np.float32)
def hz(n):return 440*2**((n-69)/12)
def st(l,r=None):return np.stack([l,l if r is None else r],axis=1).astype('f')
def filt(x,f,typ='lowpass',order=2):
    return sosfilt(butter(order,f,btype=typ,fs=R,output='sos'),x,axis=0).astype('f')
def hp(x,f):
    if len(x)==N:
        return filt(np.concatenate((x[-R:],x)),f,'highpass')[R:]
    return filt(x,f,'highpass')
def bp(x,a,b):return filt(x,[a,b],'bandpass')
def tap(x,d,lr=0):
    return np.roll(x,round(d*beat),axis=0)[:,::-1] if lr else np.roll(x,round(d*beat),axis=0)
def at(bus,pos,x,v=1,pan=0):
    j=round(pos*beat)%N;k=min(N-j,len(x))
    if x.ndim==1:x=x[:,None]
    gain=v if pan==0 else np.array([1-pan,1+pan],dtype='f')*v
    bus[j:j+k]+=x[:k]*gain
    if k<len(x):bus[:len(x)-k]+=x[k:]*gain
def rev(x,tail,cut=200):
    t=tm(tail); res=[]
    for c in range(2):
        ir=bp(noise(t),cut,7700)*exp(t,6.4/tail)*soft(t-.021,.022)
        ir/=np.sqrt(np.sum(ir**2))
        wet=fftconvolve(x[:,c],ir)
        wet[:len(ir)-1]+=wet[N:]
        res.append(wet[:N])
    return st(*res)
def bus():return np.zeros((N,2),'f')
kit,top,bass,bed,lead,fx,pulses=[bus() for _ in range(7)]
pump=np.ones(N,'f')
# drums and air
t=tm(.38)
kick=np.tanh(1.7*(alt(48*t + 2.65*(1-exp(t,64)) + .20*(1-exp(t,540)))*exp(t,10.4)+.19*noise(t)*exp(t,510)))*soft(t,.00035)*soft(t[::-1],.08)
t=tm(.31)
sn=.55*alt(182*t+.62*(1-exp(t,88)))*exp(t,22)+.23*alt(336*t)*exp(t,23)
sn+=bp(noise(t),1050,13200)*(.59*exp(t,16)+.20*exp(t,150))
sn=np.tanh(sn*1.7)*soft(t,.00045)*soft(t[::-1],.05)
cl=[]
for i in range(2):
    click=sum(soft(t-d,.00055)*exp(np.maximum(t-d,0),a) for d,a in [(0,250),(.009,218),(.021,230),(.028,21)])
    cl.append(bp(noise(t),850,9000)*click*soft(t[::-1],.04))
clap=st(*cl)
def hat(dec):
    t=tm(min(2,6/dec))
    metal=sum(np.sign(alt(t*f)) for f in [452,763,1091,1442,2039,3197])*.115
    return hp(.58*noise(t)+metal,7200)*exp(t,dec)*soft(t,.0015)*soft(t[::-1],.005)
closed=hat(91);opn=hat(18);crash=st(hat(3.2),hat(3.2))
t=tm(.31)
duck=.77*exp(np.maximum(t-.033,0),13.3)*soft(t,.004)*soft(t[::-1],.05)
def hit(pos,v):
    at(kit,pos,kick,.84*v)
    j=round(pos*beat)%N
    k=min(len(duck),N-j)
    pump[j:j+k]=np.minimum(pump[j:j+k],1-duck[:k]*v)
    if k<len(duck):pump[:len(duck)-k]=np.minimum(pump[:len(duck)-k],1-duck[k:]*v)
# Voices use a repeated, band-limited one-cycle wavetable. Voices within each
# polyphonic chord have individually seeded oscillator starts and stereo offsets.
@lru_cache(None)
def sawtable(h):
    q=np.arange(4096,dtype='f')/4096
    return sum((.64/k)*alt(q*k) for k in range(1,h+1))
def saw(x,f):return sawtable(min(65,int(15200/f)))[(x*4096).astype('i')&4095]
@lru_cache(None)
def note(kind,n,L):
    length=L*beat/R/4
    f=hz(n)
    tail={'bass':.029,'pad':.54,'pluck':.19,'keys':.49,'stack':.063,'lead':.094}[kind]
    t=tm(length+tail)
    stop=soft(t[::-1],tail)**2
    if kind=='bass':
        x=f*t
        body=alt(x)+.35*alt(x*2)+.165*alt(x*3+.03)
        body+=.44*filt(saw(x*2,f*2)+.42*saw(x*4,f*4),1900)*(.23+.77*exp(t,10))
        return np.tanh(1.26*body)*soft(t,.005)*stop
    if kind in ('pluck','keys'):
        x=f*t
        tone=alt(x+.22*exp(t,18)*alt(x*2.003))+.29*alt(x*2.002)*exp(t,5)+.09*alt(x*4.012)*exp(t,12)
        if kind=='pluck':tone+=.21*saw(x,f)*exp(t,18)
        return tone*soft(t,.0035)*exp(t,11 if kind=='pluck' else 3.1)*stop
    mono=kind=='lead';slow=kind=='pad'
    phase=f*(t-.00072*(1-exp(t,98)) if mono else t)
    if mono:phase+=.000091*f*alt(5.2*t)*soft(t-.105,.17)
    sides=[np.zeros_like(t),np.zeros_like(t)]
    spread=1.24 if not mono else .85
    for det in [-24,-12,-5,4,11,23]:
        osc=saw(phase*2**(spread*det/1200)+rng.random(),f)
        s=int(det>0) ^ int(abs(det)>14)
        sides[s]+=.76*osc;sides[1-s]+=.24*osc
    x=st(*sides)*.38
    if mono:
        x+=st(.49*alt(phase)+.36*saw(phase,f)+.27*alt(phase*2+.09)+.15*alt(phase*.5))
        x+=st(.17*alt(phase*3)*exp(t,9))
    a=.082 if slow else (.005 if mono else .009)
    vel=(.25+.75*exp(t,7))[:,None]
    x=filt(x,6400 if mono else 9750)*vel+filt(x,1640 if mono else 2160)*(1-vel)
    if slow:x=filt(x,1550)
    return np.tanh(x*1.34)*(soft(t,a)*stop*(.81+.19*exp(t,10)))[:,None]
def chord(bus,pos,kind,notes,L,gain):
    for k,n in enumerate(notes):
        at(bus,pos+k*.006,note(kind,n,L),gain,(k%2-.5)*.28)
def line(bus,tick,kind,phrase,vol):
    for s,n,L,*v in phrase:
        at(bus,tick+s*.25,note(kind,n,L),vol*(v[0] if v else 1))
# A two-bar call with a dotted up-beat and a bending, lower response.
call=[(0,72,2),(3,75,1),(4,77,4),(9,72,2),(12,68,2),(14,70,1)]
reply=[(0,72,3),(5,68,2),(7,65,2),(10,68,4)]
lift=[(0,75,2),(3,72,1),(4,80,3),(8,79,1),(10,75,2),(13,72,2)]
tail=[(0,70,3),(5,67,1),(7,70,2),(10,75,2),(12,72,3)]
answers=[[(0,72,1),(2,72,1),(4,77,4),(9,75,1),(11,72,3)],
         [(0,68,3),(4,70,2),(7,72,3),(11,77,3)],
         [(0,80,3),(4,75,1),(6,72,2),(9,75,4),(14,72,1)],
         [(0,70,3),(4,67,2),(7,63,2),(11,67,1),(13,70,2)]]
chords=[[53,60,65,68,75],[49,56,65,68,72],[48,55,63,68,72],[51,58,63,67,70]]
roots=[29,25,32,27]
for b in range(56):
    pos=b*4;r=b%4;root=roots[r];tones=chords[r]
    drop=(8<=b<24 or 32<=b<48)
    opening=b<8;quiet=24<=b<32;build=b in (6,7,30,31,54,55)
    turn=b%8==7;second=32<=b<48; coda=b>=48
    if b in (7,31,55):dry=2.40
    elif b in (15,23,39,47):dry=3.35
    else:dry=4
    # 4-on-floor, broken fills and a sparse half-time bridge
    kicks=([0,1,2,3] if drop or opening or coda else ([0,1.75,3.5] if b%2==0 else [0,2.75]))
    if b in (11,19,35,43):kicks=[0,1,1.75,2.5,3]
    if b in (24,25,31):kicks=[]
    for k in kicks:
        if k<dry:hit(pos+k,.92 if drop else .70 if not quiet else .52)
    for k in ([2] if quiet else [1,3]):
        if k<dry:
            at(kit,pos+k,sn,.49 if drop else .32)
            at(top,pos+k+.012,clap,.26 if not quiet else .15)
    if turn or build:
        count=8 if turn else 4
        for j in range(count):
            at(kit,pos+2+j*2/count,sn,(.056+.034*j)*(.76 if not turn else 1))
    if drop or b in (4,5,6,28,29,30,49,50,51,52,53,54):
        for j in range(4):
            if j+.5<=dry:
                at(top,pos+.5+j,opn,.23 if drop else .13,.19)
                at(top,pos+j+.27,closed,.10 if drop else .058,-.43)
                if (j+b)%2==0:at(top,pos+j+.765,closed,.11,.38)
    if b%8==0:at(top,pos,crash,.21 if drop else .13)
    if b in (7,15,23,31,39,47,55):
        tt=tm(2*bar/R);u=tt/tt[-1]
        sweep=st(bp(noise(tt),1600,9800),bp(noise(tt),1600,9800))*(u**2.3*soft(1-u,.044))[:,None]
        at(fx,pos-4,sweep,.21)
        at(fx,pos-4,alt(100*tt+54*tt*tt)*u**2*soft(1-u,.12),.044)
        at(fx,pos+4,sweep[::-1],.14)
    if quiet:
        chord(bed,pos,'pad',tones,14,.158)
        for j in range(8):
            at(pulses,pos+j*.5,note('keys',tones[[0,2,1,3,4,2,1,3][j]]+12,3),.13 if j%2==0 else .089,.4*(-1)**j)
        if b>=26:line(bass,pos,'bass',[(0,root,12)],.23)
    else:
        chopped=([(0,3),(3,2),(6,2),(9,2),(12,3)] if second and b%2==0 else
                 [(0,4),(5,1),(7,3),(11,2),(14,2)] if b%2==0 else
                 [(0,3),(4,2),(7,2),(10,4),(15,1)])
        sustain=(not drop and (b<4 or coda))
        if sustain:chord(bed,pos,'pad',tones,14,.13)
        for s,L in chopped:
            if s/4>=dry:continue
            onset=pos+s*.25
            gain=(.205 if drop else .128)*(.82 if L<2 else 1)
            chord(bed,onset,'stack',tones,L-.28,gain)
            at(bass,onset,note('bass',root+(12 if s in (5,15) else 0),L-.21),.51 if drop else .38)
        if drop:
            for k in (2,6,10,14):
                if k/4<dry:at(pulses,pos+k*.25,note('pluck',tones[(k//4+r)%3]+12,2),.151,(-1)**(k//4)*.52)
    phrase=([call,reply,lift,tail] if (b//4)%2==0 else answers)[r]
    if b in (7,15,23,31,39,47,55):phrase=phrase[:2]
    if b in (16,17,40,41,48,49):phrase=phrase[1::2]
    if quiet:
        if b in (25,27,29,31):line(lead,pos,'keys',phrase,.20)
    else:
        line(lead,pos,'lead',phrase,.30 if drop else .261)
        if second or (16<=b<24):
            line(pulses,pos,'pluck',[(s,n-12,L) for s,n,L in phrase],.117)
            if b%2: line(pulses,pos,'keys',[(2,tones[2]+12,2),(9,tones[3]+12,3),(13,tones[4]+12,2)],.12)
print('voices',time.time()-start,flush=True)
# Space and motion. A stereo ping-pong on the lead leaves room for the snare.
bed=hp(bed,143)
bed+=.14*rev(bed,1.25,410)
pulses+=.30*tap(pulses,.75,1)+.12*tap(pulses,1.5)
lead=hp(lead,205)
lead+=.21*tap(lead,.75,1)+.102*tap(lead,1.5)+.205*rev(lead,1.55,485)
top+=.15*rev(top,.55,790)
side=pump[:,None]
mix=(kit+top+.8*fx)+side*(bed*1.10+bass*.89)+(.5+.5*side)*(lead+pulses*.9)
mix=hp(mix,28)
mix=.94*mix+.06*hp(mix,3250)
# Resolve any discontinuity from tails active at the start without stealing a sample.
offset=(mix[-1]-mix[0])*.5
ramp=(.5+.5*np.cos(np.linspace(0,np.pi,128)))[:,None]
mix[:128]+=ramp*offset
mix[-128:]-=ramp[::-1]*offset
# Look ahead to round peaks without flattening the attack.
def master(x,scale):
    y=x*scale; p=np.max(np.abs(y),axis=1)
    look=maximum_filter1d(p,size=1600,mode="wrap")
    a=uniform_filter1d(np.minimum(1,.845/np.maximum(.001,look)),size=870,mode="wrap")
    return np.clip(y*a[:,None],-.853,.853)
def export(x):
    write(out/'Highwater.wav',R,np.round(x*.966*32767).astype('<i2'))
    s=subprocess.run(['ffmpeg','-nostdin','-hide_banner','-i',str(out/'Highwater.wav'),'-af','loudnorm=I=-14:TP=-1.2:LRA=11:print_format=json','-f','null','-'],stderr=subprocess.PIPE,text=True,check=True).stderr
    m=json.loads(s[s.rfind('{'):s.rfind('}')+1])
    print('LUFS',m['input_i'],'dBTP',m['input_tp'],'LRA',m['input_lra'],'time',time.time()-start,flush=True)
    return float(m['input_i'])
gain=.57
for _ in range(3):
    level=export(master(mix,gain))
    if abs(level+14)<.68:break
    gain*=10**((-14-level)/20)

