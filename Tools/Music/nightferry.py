"""Night Ferry • original electronic score for Pie-Rat.
Render with python3 nightferry.py using numpy, scipy and ffmpeg.
64 bars / 172 BPM / F# minor. Circular tails, tempo-locked release.
"""
from pathlib import Path
from functools import lru_cache
import math, re, subprocess, sys
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.ndimage import maximum_filter1d,uniform_filter1d
from scipy.io.wavfile import write
from numpy import sin, cos, exp, pi, tanh, sqrt, clip
path = Path(__file__).resolve().parent
rate = 44100
bpm = 172
six = 60/bpm/4
total = round(rate*six*16*64)
TAU = 2*pi
rng = np.random.default_rng(2901)
def tline(dur):
    return np.arange(round(rate*dur),dtype=float)/rate
def noise(t):
    return rng.standard_normal(len(t))
def filt(a, freq, kind='low', n=2):
    return sosfilt(butter(n,freq,btype=kind,fs=rate,output='sos'),a,axis=0).astype('f')
def hp(a,f): return filt(a,f,'high')
def bp(a,l,h): return filt(a,[l,h],'bandpass')
def hz(k):return 440*2**((k-69)/12)
def st(a,b=None):return np.stack((a,a if b is None else b),-1).astype('f')
def buffer():return np.zeros((total,2),'f')
def put(dst, pos, x, level=1, pan=0):
    start=round(pos*six*rate)%total
    part=min(len(x),total-start)
    mag=(np.sqrt(np.array([1-pan,1+pan],dtype='f'))*level if pan else level)
    dst[start:start+part]+=x[:part]*mag
    if part<len(x):dst[:len(x)-part]+=x[part:]*mag
def echo(x,steps):
    return np.roll(x,round(rate*six*steps),axis=0)
def env(t,at,gate,rel):
    return clip(t/at,0,1)*exp(-np.maximum(t-gate,0)/rel)*clip((t[-1]-t)/.009,0,1)
def room(x,tail,cut):
    t=tline(tail*5.2)
    out=buffer()
    for i in range(2):
        ir=noise(t)*exp(-t/tail)*clip((t-.023)/.054,0,1)
        for dt,f in [(.032,.15),(.047,.19),(.091,-.17)]:ir[round(rate*(dt+i*.004))]=f*sqrt(rate*tail*.5)
        ir/=np.linalg.norm(ir)
        wet=fftconvolve(.72*x[:,i]+.28*x[:,1-i],ir.astype('f'))
        out[:,i]=wet[:total];out[:len(wet)-total,i]+=wet[total:]
    return bp(out,cut,7600)
def percussion():
    t=tline(.32)
    ph=55*t+126*(1-exp(-41*t))/41+620*(1-exp(-370*t))/370
    hit=sin(TAU*ph)*exp(-t*17)+.09*sin(TAU*ph*2)*exp(-t*31)
    transient=.29*bp(noise(t),1700,10400)*exp(-t*590)
    kick=st(tanh(1.67*(hit+transient))*env(t,.00035,.125,.034))
    t=tline(.39)
    sbody=sin(TAU*(189*t+130*(1-exp(-85*t))/85))*exp(-t*26)
    sbody+=.27*sin(TAU*338*t)*exp(-t*36)+.13*sin(TAU*575*t)*exp(-t*44)
    snap=(.73*bp(noise(t),720,12700)+.81*bp(noise(t),1700,3700))*exp(-t*19)
    def clap():
        mult=np.interp(t,[0,.004,.007,.009,.014,.016,.021,.024,.03,.065,.22,.39],[0,1,.2,1,.25,.9,.18,1,.855,.31,0,0])
        return bp(noise(t),1000,9600)*mult
    snare=tanh(1.55*(st(.96*sbody+.56*snap)+st(clap(),clap())*.27))*env(t,.0005,.26,.018)[:,None]
    def cymbal(decay,tone):
        t=tline(5.9*decay)
        ring=sum(sin(TAU*t*f*tone)*sin(TAU*t*(f*1.392+1600)) for f in [3000,4202,4903,5220,6290])*.135
        a=hp((noise(t)+ring),5800)
        b=bp(noise(t),7100,13800)
        return st(a+.42*b,a-.42*b)*(env(t,.001,0,decay)*.86)[:,None]
    t=tline(.17)
    ghost=st((.48*sin(TAU*296*t)+.54*bp(noise(t),420,8000))*exp(-t*29)*env(t,.0002,.13,.008))
    return kick,snare,cymbal(.021,.86),cymbal(.102,1),cymbal(.41,.62),ghost
kick,snare,hat,openhat,crash,ghost=percussion()
kit=buffer();breaks=buffer();wash=buffer();duck=np.zeros(total,'f')
def pump(p,d=1):
    a=round(p*six*rate)%total
    t=tline(.21); dip=clip(1-np.maximum(t-.02,0)/.17,0,1)**2*d
    dip*=np.minimum(t/.003,1)
    k=min(total-a,len(t))
    duck[a:a+k]=np.maximum(duck[a:a+k],dip[:k])
    if k<len(t): duck[:len(t)-k]=np.maximum(duck[:len(t)-k],dip[k:])
def up(p,d,down=False):
    t=tline(d*six);u=t/t[-1]
    h=st(bp(noise(t),3200,12700),bp(noise(t),3200,12700))
    m=st(bp(noise(t),480,5000),bp(noise(t),480,5000))
    fx=m*(.19*u*(1-u))[:,None]+h*(.13*u**3)[:,None]
    fx+=st(sin(TAU*(170*t+340*t*u**2)),sin(TAU*(171*t+344*t*u**2)))*(.044*u**3)[:,None]
    fx*=env(t,.03,t[-1]-.10,.036)[:,None]
    put(wash,p if down else p-d,fx[::-1] if down else fx,.62 if down else 1)
# A short hand-programmed break laid underneath the close mics.
for b in range(64):
    p=b*16
    drop=8<=b<24 or b>=40
    build=4<=b<8 or 32<=b<40
    fill=b%8==7; turn=b in (7,23,39,63)
    if b in (0,8,16,24,32,40,48,56):
        put(wash,p,crash,.19 if drop else .084)
        up(p,16,True)
    if fill:up(p+16,32 if turn else 12)
    if b<4 or 24<=b<32:
        if (b<4 or b>=28) and not fill:
            put(kit,p,kick,.51);pump(p,.45)
            put(kit,p+8,snare,.3);put(breaks,p+11,ghost,.15)
            put(breaks,p+6,openhat,.067)
            put(breaks,p+14,openhat,.061)
        continue
    kicks=[0,10] if drop or b>34 or b>=5 and b<8 else [0,6]
    if b%8 in (1,5):kicks=[0,7,10]
    if b%8==3:kicks=[0,9,14]
    if b%8==6:kicks=[0,3,10]
    if turn:kicks=[0,6]
    volume=.82 if drop else .64
    for k in kicks:
        put(kit,p+k,kick,volume*(.77 if k in (3,7,14) else 1));pump(p+k,.84)
    for j in ([4] if turn else [4,12]):
        put(kit,p+j,snare,.63 if drop else .49);pump(p+j,.48)
    for j in range(16):
        if turn and j>=9:break
        if j%2 and not drop:continue
        if j in (4,12):continue
        o=(j%8==6 or (b%2 and j==2))
        gain=.125 if o else [.123,.043,.098,.068][j%4]
        put(breaks,p+j+.055*(j%2),openhat if o else hat,gain*rng.uniform(.83,1.15),.28*sin(j*.9))
    if drop and not turn:
        for j in ([2,5,7,9,13,15] if b%2 else [3,6,7,9,11,14]):
            put(breaks,p+j+.063,ghost,.088 if j%2 else .173,pan=.17*cos(j))
        if b>=40:put(breaks,p+8,openhat,.1,.2)
    if fill or (build and b in (6,37,38)):
        for j in np.arange(8,14 if turn else 16,.5 if turn else 1):
            put(breaks,p+j,ghost if j%1 else snare,(.075+.026*(j-8))*(.68 if j%1 else 1),.34*cos(j*3))
        if turn:put(breaks,p+14,snare,.27)
print("Breaks printed", flush=True)
# Band-limited saw tables and wavetable modulation
s=np.arange(16384)/16384
sawtab=np.array([sum((1-k/(h+1))*sin(TAU*k*s)/k for k in range(1,h+1)) for h in [6,12,22]],'f')
def saw(phase,table=1):
    return sawtab[table,(phase*16384).astype('i')&16383]
@lru_cache(maxsize=300)
def voice(kind,k,length):
    pad=kind=='pad'; lead=kind=='hook'; arp=kind=='arp'
    gate=six*length
    t=tline(gate+(.72 if pad else .27 if lead else .32))
    f=hz(k)
    phase=f*(t-.0015*(1-exp(-t/.017))+.00019*sin(TAU*5.2*t)*clip((t-.064)*6,0,1))
    if pad:
        left=saw(phase*.9945+.18)+saw(phase*1.003+.34)+saw(phase*.999+.71)
        right=saw(phase*1.0055+.65)+saw(phase*.997+.31)+saw(phase*1.001+.16)
        a=st(left,right)*.31+st(sin(TAU*phase))*.18
        a=filt(a,1850)
        return a*env(t,.093,gate,.2)[:,None].astype('f')
    if arp:
        z=sin(TAU*phase+1.7*exp(-t*24)*sin(TAU*phase*2.004))+.24*sin(TAU*phase*3.01)
        return st(z*env(t,.0025,gate,.064)*exp(-t*11))
    # Narrow core surrounded by pitched unison and a hard pluck transient
    core=.46*sin(TAU*phase)+.45*saw(phase,0)
    core+=.26*sin(TAU*phase*2.004+.41)*exp(-t*13)
    l=.29*saw(phase*.995+.21)+.32*saw(phase*1.009+.36)+.14*saw(phase*2.012,0)
    r=.29*saw(phase*1.005+.21)+.32*saw(phase*.991+.36)+.14*saw(phase*1.991,0)
    x=st(l,r)+st(core)
    x=filt(x,4900)
    return tanh(x*1.32)*(env(t,.005,gate,.048)*(.76+.34*exp(-t*15)))[:,None].astype('f')
@lru_cache(maxsize=100)
def low(k,length,grit):
    t=tline(length*six+.069)
    p=hz(k)*(t+.004*(1-exp(-t*58)))
    sub=.92*sin(TAU*p)+.32*sin(TAU*2*p)+.08*sin(TAU*3*p)
    shape=env(t,.009,length*six-.024,.017)
    bass=st(tanh(sub*1.34)*shape)
    if grit:
        left=saw(p*2.025+.31,2)+saw(p*1.988,2)+.65*saw(p*4.013,2)
        right=saw(p*1.975+.31,2)+saw(p*2.012,2)+.65*saw(p*3.988,2)
        fuzz=tanh(st(left,right)*1.5+st(sub))
        pulse=.32+.32*cos(TAU*t/(six*(6 if grit==1 else 3)))
        bass+=.44*hp(filt(fuzz,580)+bp(fuzz,590,2540)*pulse[:,None],109)*shape[:,None]
    return bass
chords=[
 (30,[49,57,61,68]),(26,[45,54,61,64]),(33,[52,57,61,71]),(28,[47,56,59,66]),
 (26,[45,54,61,64]),(35,[50,54,61,69]),(30,[49,57,61,68]),(28,[47,56,59,66])]
mel=[
 [(0,73,2.3),(3,69,1.1),(5,71,1),(6,68,2.8),(10,69,1.5),(13,66,2.8)],
 [(2,69,1.6),(5,76,2.6),(9,73,3),(14,69,1.45)],
 [(0,71,2),(3,73,1.5),(6,76,2.2),(10,78,2.5),(13,76,2)],
 [(0,71,4),(6,68,2.7),(10,64,4)],
 [(0,73,2.3),(3,69,1),(5,71,1),(6,68,2.8),(10,69,1.6),(13,66,3)],
 [(1,69,2),(5,71,1),(6,73,2.7),(10,74,2),(13,73,2)],
 [(0,69,1.4),(2,68,1.5),(5,66,3),(9,68,1),(10,73,4.5)],
 [(0,71,2.3),(3,68,2.2),(6,64,3),(10,66,2.3),(13,68,1.5)]]
bed=buffer();hook=buffer();sub=buffer();arp=buffer()
for b in range(64):
    p=b*16;i=b%8
    drop=8<=b<24 or b>=40
    rest=24<=b<32
    turn=b in (7,23,39,63)
    root,ch=chords[i]
    for j,k in enumerate(ch):
        put(bed,p,voice('pad',k,10 if turn else 15.5),.165 if rest else .14,.26*cos(j*2))
    for j in range(8):
        if turn and j>=5:continue
        k=ch[[0,2,1,3,2,1,0,2][j]]+12
        if b in (24,25,26,27) and j%2: continue
        if j%2 and b<16: continue
        put(arp,p+j*2,voice('arp',k,1.4),(.083 if drop else .122)*(.78 if j%2 else 1),.59*cos(j*1.9))
    if not rest or b>=28:
        line=[(0,15.95,0)]
        if drop:
            line=[[(0,5,0),(6,3.5,0),(10,3,0),(13,2,12)],[(0,7,0),(7,2,7),(10,5.8,0)],
                  [(0,3,0),(3,2,12),(6,4,0),(10,5,0)],[(0,8,0),(9,3,0),(13,3,7)]][i%4]
            if b>=40 and i%2==0:line=[(0,3,0),(3,3,0),(6,2,12),(8,2,7),(10,5,0)]
        if turn:line=[(0,8,0)]
        for start,length,shift in line:
            put(sub,p+start,low(root+shift,length,(1+int(b>=40)) if drop else 0),(.52 if drop else .35)*(.65 if shift else 1))
    notes=mel[i]
    if b in [24,25,26,27]:continue
    if b in range(16,24) or 48<=b<56:
        notes=[(0,ch[2]+12,4),(6,ch[3]+12,3),(10,ch[1]+12,3.8),(14,ch[0]+12,1.5)]
    for j,(offset,k,length) in enumerate(notes):
        if turn and offset>=10: continue
        if rest or 32<=b<36:k-=12
        put(hook,p+offset,voice('hook',k,length),.271 if drop else .217)
        if drop:
            put(hook,p+offset,voice('hook',k-12,length),.121)
        if b>=40 and j%2==0:
            put(hook,p+offset+.06,voice('hook',k+12 if k<74 else k-5,length),.064,.25)
print("Voices printed",flush=True)
def bounce(a):
    return a+.29*echo(a[:,::-1],3)+.14*echo(a,6)+.082*echo(a[:,::-1],9)
beds=hp(bed,168)+bounce(hp(arp,440))
hooks=bounce(hp(hook,211))
verb=room(hooks*.26+beds*.49+wash*.21,.59,300)
drums=kit+breaks+room(kit*.16+breaks*.21,.127,570)
mix=drums*.93+wash+(sub*.88)*(1-duck*.90)[:,None]+(beds+hooks+verb)*(1-duck*.61)[:,None]
# Circular highpass, soft saturation, 3ms lookahead, 62ms release
mix=hp(np.concatenate((mix[-rate:],mix)),27)[rate:]
mix=tanh(mix*.99)
def limit(x):
    peak=np.max(np.abs(x),axis=1)
    curve=maximum_filter1d(peak,2900,origin=1260,mode='wrap')
    gain=uniform_filter1d(np.minimum(.854/np.maximum(curve,.001),1),320,mode='wrap')
    return x*gain[:,None]
def stats(x):
    log=subprocess.run(['ffmpeg','-nostats','-hide_banner','-f','f32le','-ar',str(rate),'-ac','2','-i','-','-af','ebur128=peak=true','-f','null','-'],input=x.astype('<f4').tobytes(),stderr=subprocess.PIPE,check=True).stderr.decode().split('Summary:')[-1]
    print(log,flush=True)
    return float(re.search(r'I:\s*([-0-9.]+) LUFS',log)[1])
gain=10**((-13.6-stats(mix))/20)
final=limit(mix*gain)
stats(final)
write(path/'NightFerry.wav',rate,np.rint(final*32767).astype('<i2'))
