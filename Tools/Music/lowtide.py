"""Low Tide • original Pie-Rat instrumental. G minor, 96 BPM, 40 bars.
Run with Python 3, NumPy, SciPy and FFmpeg. The synths, drums, room,
turntable cuts and tape flutter are built here from scratch.
"""
import numpy as np
from pathlib import Path
from functools import lru_cache
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.ndimage import maximum_filter1d, uniform_filter1d
from scipy.io.wavfile import write
import subprocess,re

SR=44100
B=60/96
Q=B/4
N=SR*100
tau=2*np.pi
rng=np.random.default_rng(960613)
def hz(k):return 440*2**((k-69)/12)
def time(d):return np.arange(round(SR*d))/SR
def noise(t):return rng.standard_normal(len(t))
def sin(p):return np.sin(tau*p)
def fall(t,d):return np.exp(-t/d)
def rise(t,d):return np.clip(t/d,0,1)
def phase(freq):return np.cumsum(freq)/SR
def filt(x,f,kind='lowpass',poles=2):
    return sosfilt(butter(poles,f,fs=SR,btype=kind,output='sos'),x,axis=0).astype('f')
def hp(x,f):return filt(x,f,'highpass')
def band(x,l,h):return filt(x,(l,h),'bandpass')
def lr(x,y):return np.stack((x,y),axis=-1).astype('f')
def env(t,a,d,r=.012):return rise(t,a)*fall(t,d)*rise(t[::-1],r)
def zero():return np.zeros((N,2),'f')
def stamp(buf,step,x,level=1,pan=0,late=0):
    start=round((step*Q+late)*SR)%N
    if x.ndim==1:x=x[:,None]
    a=x*np.array([1-pan,1+pan],dtype='f')**.5*level
    n=min(len(a),N-start)
    buf[start:start+n]+=a[:n]
    if n<len(a):buf[:len(a)-n]+=a[n:]
def room(x,sec,cut):
    t=time(sec)
    def impulse():
        v=band(noise(t),cut,6100)*fall(t,sec*.17)*rise(t-.018,.01)
        return v/np.linalg.norm(v)
    return fftconvolve(np.vstack((x[-len(t):],x)),lr(impulse(),impulse()),axes=0)[len(t):len(t)+N].astype('f')
def delay(x,steps):return np.roll(x[:,::-1],round(steps*Q*SR),axis=0)
def bounce(x):return x+.21*delay(x,3)+.102*delay(x,6)+.055*delay(x,9)

# A deep, very short kick with a high beater. Leave the long low end to the 808.
t=time(.36)
kick=np.tanh(1.5*sin(49*t+3.4*(1-fall(t,.026))+.37*(1-fall(t,.002)))*fall(t,.096)
             +.43*band(noise(t),750,5600)*fall(t,.006))*env(t,.0005,.30)
t=time(.32)
snare=(sin(189*t+.39*(1-fall(t,.009)))+.41*sin(331*t))*env(t,.001,.046)
snare+=1.65*band(noise(t),1450,10300)*env(t,.0007,.052)
snare=np.tanh(snare*1.2)
def clap():
    t=time(.31)
    a=np.zeros_like(t)
    for start in [0,.009,.016,.023,.034]:
        u=np.maximum(0,t-start)
        a+=rise(u,.00028)*fall(u,.044 if start>.03 else .005)
    return np.tanh(1.7*band(noise(t),790,5200)*a)*rise(t[::-1],.023)
claps=lr(clap(),clap())
def hat(length):
    t=time(length*6)
    metal=sum(np.sign(sin(f*t)) for f in (439,649,917,1187,1723,2521))
    return band(noise(t)+metal*.20,6760,15500)*env(t,.00055,length)
hats=[hat(d) for d in (.019,.028,.047,.132)]
t=time(.13)
rim=(.84*sin(589*t)+.50*sin(892*t)+.35*sin(1472*t)+.44*band(noise(t),1100,7200))*env(t,.0007,.017)
t=time(.236)
perc=(sin(283*t+1.2*(1-fall(t,.014)))+.33*sin(454*t)+.24*noise(t))*env(t,.0008,.045)
t=time(1.19)
crash=lr(band(noise(t),4800,14400),band(noise(t),4700,13900))*env(t,.002,.23)[:,None]

# Soft-clipped sine bass with pitch dives and octave slides. The upper
# harmonics keep the bass line audible on small speakers.
@lru_cache(None)
def sub(note,span,slide=0):
    t=time(span*Q)
    gliss=rise(t-(span*Q-.148),.101)
    p=phase(hz(note)*2**((slide*gliss**2+9*fall(t,.018))/12))
    x=sin(p)+.27*sin(p*2+.08)+.101*sin(p*3)*fall(t,.32)
    x=np.tanh(1.67*x)+.12*sin(4*p)*fall(t,.5)
    return x*env(t,.005,1.27,.039)

# The chopped electric piano and brass are a small self-contained band.
@lru_cache(None)
def keys(note,d):
    t=time(d*Q+.38)
    p=hz(note)*(t+.00032*sin(1.3*t)+.00006*sin(6.3*t))
    a=sin(p+.17*fall(t,.095)*sin(2.006*p))+.23*sin(2.003*p)*fall(t,.24)
    a+=.12*sin(3.982*p)*fall(t,.055)+.12*noise(t)*fall(t,.007)
    return (a*env(t,.004,.51)*fall(np.maximum(0,t-d*Q),.067)).astype('f')
@lru_cache(None)
def horns(note,span):
    t=time(Q*span+.125)
    f=hz(note)
    p=phase(f*(1-.054*fall(t,.022)+.0035*sin(5.55*t)*rise(t,.2)))
    bright=rise(t,.034)*fall(t,.135)
    def bell(p):
        a=sin(p)+.68*sin(2*p)+.49*sin(3*p)+.19*sin(4*p)
        a+=bright*sum((3/j)*sin(j*p) for j in range(5,15))
        return a
    a=bell(p)
    return lr(a+.74*bell(.993*p+.22),a+.74*bell(1.008*p+.35))*(env(t,.013,.35)*fall(np.maximum(0,t-Q*span),.029))[:,None]
@lru_cache(None)
def whine(note,span,bend):
    t=time(span*Q+.14)
    p=phase(hz(note)*2**((bend*fall(t,.031)+.132*sin(5.45*t)*rise(t,.22))/12))
    a=sin(p)+.25*sin(2*p)+.072*sin(3*p)+.12*sin(p*1.006)
    return a*env(t,.019,1.35)*fall(np.maximum(0,t-span*Q),.028)
@lru_cache(None)
def mute(note):
    t=time(.239)
    x=noise(t)*fall(t,.008)*.35
    for i in range(1,13):
        x+=sin(i*hz(note)*(t+.00045*(1-fall(t,.011))))*np.sin(i*.85)*fall(t,.14/i**.55)/i**.37
    return hp(x,274)*env(t,.001,.118)
def scratch():
    t=time(.61)
    speed=1.42*sin(2.5*t+.077)+.55*sin(7.1*t)-.23
    p=phase(154*speed)
    gate=(.5+.5*np.tanh(9*sin(6.5*t+.15)))*rise(abs(speed),.5)
    x=band(sum(sin(p*i)*np.exp(-((i-7)/4)**2) for i in range(1,16)),490,4900)
    return np.tanh(x*.76+band(noise(t),1030,6000)*.24)*gate*env(t,.002,.76,.075)

# A clipped formant synth answers the horns in the second hook.
@lru_cache(None)
def chop(note,span):
    t=time(Q*span+.042)
    p=phase(hz(note)*2**((.22*sin(5.6*t)-2.75*fall(t,.021))/12))
    pulse=sum(sin(p*i)*i**-.68 for i in range(1,23))
    oo=band(pulse,345,565)+2*band(pulse,870,1050)
    ah=band(pulse,625,834)+1.4*band(pulse,1175,1360)+band(pulse,2450,2730)
    openup=rise(t,.048)*fall(t,.31)
    return np.tanh((openup*ah+(1-openup)*oo)*2.1)*env(t,.005,.25,.043)

drums,hand,bass,bed,brass,lead,fx=[zero() for _ in range(7)]
duck=np.zeros(N,'f')
# E-flat major ninth, D7 flat nine and two G minor voicings.
roots=[31,27,29,26,31,27,24,26]
chords=[(55,58,62,69),(51,58,62,65),(53,57,60,67),(54,57,60,63),
        (55,58,62,65),(55,58,62,65),(51,55,58,62),(54,57,60,66)]
riff=[
 [(0,74,1.35),(2.16,70,1.04),(3.35,67,2.36),(7.12,65,.8),(8,67,2.1)],
 [(2.16,70,.68),(3.35,74,1.31),(6,72,1.16),(7.16,70,2.12)],
 [(0,72,1.35),(2.16,69,.94),(3.35,65,2.45),(7.12,60,.84),(8,65,1.67)],
 [(1.13,66,1.8),(4,69,.7),(5.15,72,1.58),(8,69,.82),(10,66,1.4)]]
answer=[[(10.2,79,1.41,-5),(12.15,77,.94,2),(13.15,74,2.41,3)],
        [(10,77,1.45,-2),(12,74,2.8,3)],
        [(10.1,81,1.15,-4),(12.1,79,.81,2),(13.2,77,2.13,2)],
        [(12.2,74,.78,5),(13.15,72,.73,2),(14,69,1.35,3)]]
lowpat=[[(0,5.5,0,0),(6.13,2.66,0,0),(9.16,1.46,12,0),(11.23,4.65,0,-4)],
        [(0,4.52,0,0),(5.2,2.57,0,0),(8,4.85,0,0),(14,1.9,7,-5)],
        [(0,3,0,0),(3.1,4.36,0,0),(9.16,2.67,0,0),(12,3.94,0,9)],
        [(0,5,0,0),(6,3.2,0,0),(10.1,1.75,12,0),(13.13,2.74,0,5)]]
for bar in range(40):
    p=bar*16
    i=(bar-4)%8
    j=i%4
    hook=4<=bar<12 or 24<=bar<32
    intro=bar<4
    bridge=20<=bar<24
    fill=bar in [3,11,19,23,31,39]
    cut=12 if fill else 16
    def at(buf,step,x,g,pan=0,late=0):
        if step<cut:stamp(buf,p+step,x,g,pan,late)
    for pos,length,g in [(0,2.6,.78),(3.19,1.45,.58),(6.13,2.6,.49),(10.15,.9,.67),(13.13,1.76,.5)]:
        if bridge and pos!=0:continue
        for q,k in enumerate(chords[i]):
            at(bed,pos,keys(k,11 if bridge else length),g*.195,(q-1.5)*.28,q*.005)
    for k in (2.1,5.19,7.15,11.14,14):
        if int(k)==2 and j%2:continue
        for q,n in enumerate(chords[i][1:]):
            at(bed,k,mute(n+12),.072 if hook else .099,(-1)**q*.46,.008*q)
    if hook or intro or bridge or bar>=36:
        for pos,n,d in riff[j]:
            if (bridge or bar in [1,37]) and pos>3:continue
            if i==6:n={72:72,69:67,65:63,60:60}[n]
            if 24<=bar<32 and j%2==0 and pos>3:continue
            for k,v,pan in [(n,.16,-.13),(n-12,.102,.22)]:
                at(brass,pos,horns(k,d),v*(.68 if intro or bridge else 1),pan)
    if hook or 13<=bar<=19 or bar in (1,3,21,22,33,35,36,38):
        for pos,n,d,b in answer[j]:
            if 24<=bar<32 and j==1:n+=3
            at(lead,pos,whine(n,d,b),.245 if hook else .216,.06)
    if 24<=bar<32:
        calls=[[(4.16,67,1.42),(6.22,70,.84),(7.24,67,2.52)],
               [(0,63,1.69),(8.56,65,1.19)],
               [(4.11,65,.76),(5.17,65,.74),(6.37,67,1.33),(8.1,65,1.66)],
               [(0,62,.85),(9.33,66,.7),(10.16,69,1.29)]]
        for step,n,d in calls[j]:
            if i==6 and n==65:n=63
            at(lead,step,chop(n,d),.37,.09)
            at(lead,step+.071,chop(n-12,d),.17,-.26)
    if 12<=bar<20 or 32<=bar<36:
        for q,k in enumerate([0,3.17,6,7.3,9.2]):
            n=chords[i][[3,2,1,2,3][q]]+12
            at(lead,k,keys(n,1.13 if q!=2 else 2),.20,.18*(-1)**q)
    if bar>=2 and bar not in (20,21):
        pattern=lowpat[j]
        if 24<=bar<32 and j==0:
            pattern=[(0,2.88,0,0),(3.14,2.62,0,0),(6.06,4.57,0,12),(11,1.5,12,0),(13.21,2.68,0,-4)]
        if 24<=bar<32 and j==1:
            pattern=[(0,3.66,0,0),(5.2,2.63,0,0),(8,1.71,0,0),(10.16,2.59,0,0),(13.15,2.7,7,-7)]
        for step,length,offset,glide in pattern:
            if bar in (2,3,22,23) and step>6:continue
            if fill:length=min(length,12-step)
            if length<.38:continue
            note=roots[i]+offset
            if note<26:note+=12
            at(bass,step,sub(note,length,glide),.716)
            at(drums,step,kick,1.12 if step<.1 else 1.02)
            f=round((p+step)*Q*SR)
            t=time(.195)
            duck[f:f+len(t)]=np.maximum(duck[f:f+len(t)],fall(t,.067))
    if bar in (0,20):stamp(drums,p,kick,.83)
    if bar not in (0,20,21):
        for pos in (4,12):
            if fill and pos==12:continue
            stamp(drums,p+pos,snare,.453,late=.014)
            stamp(hand,p+pos,claps,.351,late=.009)
            stamp(hand,p+pos,rim,.203,.15,late=.021)
        if j in (0,2):at(drums,10.18,snare,.081,-.17)
        if j==1:at(drums,3.05,rim,.20,-.24)
        for step in range(0,16,2):
            off=step%4==2
            at(hand,step,hats[2 if off else 1],rng.uniform(.126,.174) if off else .095,.22*(-1 if off else 1),rng.uniform(-.006,.007)+.007)
        for step in ([5,7,11,13] if j%2 else [3,9,11,15]):
            at(hand,step+.13,hats[0],rng.uniform(.054,.1),.28)
        if j==1 or j==3:
            for u in range(6):at(hand,14+u/3,hats[0],.118-.012*u,-.4+.14*u)
        if hook:at(hand,2 if j%2 else 10,hats[3],.164,-.18)
    for step in (3.12,7.14,14):
        if rng.random()>.51:at(hand,step,perc,.161,-.45)
    if bar in (4,12,24,32):stamp(fx,p,crash,.195)
    if fill:
        stamp(fx,p+12.16,scratch(),.207,-.1)
        for step,g in [(12,.39),(13.13,.21),(14,.27),(14.67,.24),(15.33,.34)]:
            stamp(drums,p+step,snare,g)
    if bar in (3,23):
        t=time(2.49)
        stamp(fx,p,lr(band(noise(t),1370,7900),band(noise(t),1380,7800))*(.205*rise(t,2.39)**3*rise(t[::-1],.085))[:,None])
    if bar in (15,35):stamp(fx,p+12.1,scratch(),.14,.13)

# Layered room around snare and chops, center the kick and sub.
brass=hp(brass,127)
lead=bounce(hp(lead,196))
bed=hp(bed,164)
wet=room(brass*.28+bed*.26+lead*.19,.78,320)
music=bed+lead+brass+wet
# Thin the opening and the four-bar bridge like a radio before the bass arrives.
for bar in (0,20):
    a=round(bar*4*B*SR)
    b=a+10*SR
    t=time(10)
    weight=(.94-.94*rise(t-5.9,3.6))[:,None]
    music[a:b]=music[a:b]*(1-weight)+band(music[a:b],350,2150)*weight
mix=music*(1-.31*duck[:,None])+drums+hand+room(.19*hand+.092*drums,.19,670)+fx+bass*(1-.82*duck[:,None])
mix=np.tanh(hp(np.vstack((mix[-SR:],mix)),26)[SR:]*.88)
mix+=.084*hp(mix,5000)
ramp=.5+.5*np.cos(np.linspace(0,np.pi,220))[:,None]
offset=.5*(mix[-1]-mix[0])
mix[:220]+=offset*ramp
mix[-220:]-=offset*ramp[::-1]
def loudness(a):
    p=subprocess.run(['ffmpeg','-hide_banner','-nostats','-f','f32le','-ar',str(SR),'-ac','2','-i','-','-af','ebur128=peak=true','-f','null','-'],input=a.astype('<f4').tobytes(),stderr=subprocess.PIPE,check=True)
    summary=p.stderr.decode().split('Summary:')[-1]
    print(summary,flush=True)
    return float(re.search(r'I:\s*([-\d.]+) LUFS',summary)[1])
v=mix*10**((-14-loudness(mix))/20)
pk=maximum_filter1d(abs(v).max(axis=1),1510,mode='wrap')
v*=uniform_filter1d(np.minimum(1,.822/np.maximum(pk,.001)),675,mode='wrap')[:,None]
loudness(v)
write(Path(__file__).with_name('LowTide.wav'),SR,np.rint(np.clip(v,-.85,.85)*32767).astype('<i2'))
