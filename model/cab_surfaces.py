"""Build native 2048 cab surfaces from metric coordinates in Class150CabFinish."""
from pathlib import Path
import cv2
import numpy as np

out = Path(__file__).resolve().parents[1]/'UnityProject/Assets/Class150/Art/CabFinish'
out.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(150244)
N=2048
V,U=np.indices((N,N),dtype=np.float32)/N
V=1-V
clip=lambda v: np.clip(v,0,1)
def field(k,h=None):
    a=rng.standard_normal((h or k,k),dtype=np.float32)
    return cv2.remap(a,U*k,V*(h or k),cv2.INTER_CUBIC,borderMode=cv2.BORDER_WRAP)
def save(name,a):
    cv2.imwrite(str(out/(name+'.png')),np.clip(a[:,:,::-1],0,255).astype('uint8'))

grain=field(N)
mottle=field(8)*.65+field(26)*.43+field(80)*.32+field(244)*.18
dust=clip((field(535)+.6*grain+.8*mottle-1.7)*.9)
wear=field(80)+.6*field(300)+.45*grain
# Tiled warm grey lining, downward cleaning traces and paint inclusions.
lining=field(112,7)*2+mottle*5+grain*3-22*dust
save('Lining',np.array([177,176,166],np.float32)+lining[:,:,None])
# Rubber coin mat with dirt in the grooves, scuffed tread and stippling.
r=np.hypot(U*42%1-.5,V*42%1-.5)
tread=12*clip((.36-r)*70)-15*np.exp(-((r-.37)*36)**2)
rubber=grain*4+mottle*6+tread+20*dust
save('Mat',np.array([52,55,55],np.float32)+rubber[:,:,None])
# Dense woven navy seat with faded offset bars and broken diagonal yarns.
warp=np.sin(2*np.pi*U*532)*7+np.sin(2*np.pi*(V*514+U*44))*6
bars=((U*40+np.floor(V*80)*.25)%1<.34)&(V*80%1<.39)
thread=np.where((V*20%1<.25)[:,:,None],[124,67,54],[60,110,124])
cloth=np.where(bars[:,:,None],thread,[28,48,64])+(warp+grain*9+mottle*4)[:,:,None]
save('Cloth',cloth)
# One square metre. Left column contains the deck and sloping console.
x,y=U,V
a=np.empty((N,N,3),np.float32)
a[:]=[79,99,111]
a+=(grain*3.6+mottle*6-16*dust)[:,:,None]
cuts=np.zeros_like(x)
for i in range(2400):
    px,py=rng.integers(N,size=2).tolist()
    cv2.line(cuts,(px,py),(px+int(rng.normal()*16),py+int(rng.normal()*7)),float(rng.uniform(-32,45)),1)
a+=cuts[:,:,None]
def mix(col,f):
    a[:]+=(np.asarray(col,np.float32)-a)*clip(f)[:,:,None]
def panel(cx,cy,w,h):
    dx,dy=abs(x-cx)-w/2,abs(y-cy)-h/2
    d=-np.maximum(dx,dy)
    mask=d>=0
    a[:]-=(mask*15*np.exp(-abs(d)*44))[:,:,None]
    mix([54,46,40],mask*clip(1.25-abs(d-.012)*1250)*.85)
    mix([165,170,159],mask*clip(1-abs(d-.013)*1300)*.42)
    mix([122,82,59],mask*clip(1.6-d*150+wear*.49))
    mix([168,163,143],mask*clip(1.3-d*220+wear*.55))
    for xx in (cx-w/2+.021,cx+w/2-.021):
        for yy in (cy-h/2+.021,cy+h/2-.021):
            i,j=round(N*xx),round(N*(1-yy))
            cv2.circle(a,(i,j),11,(36,39,39),-1)
            cv2.circle(a,(i,j-1),8,(136,140,131),-1)
            cv2.ellipse(a,(i,j-1),(7,7),0,190,330,(195,194,178),2)
            t=rng.uniform(0,np.pi)
            k,l=round(7*np.cos(t)),round(7*np.sin(t))
            cv2.line(a,(i-k,j-l),(i+k,j+l),(40,43,40),3)
panel(.41,.265,.78,.48)
panel(.41,.70,.78,.33)
panel(.28,.933,.50,.08)
# Dirt against gauge rims and switch bases, smoother arcs around moving handles.
def contact(cx,cy,r):
    d=np.hypot(x-cx,y-cy)-r
    mix([33,29,24],clip(1-abs(d-.001)*39+.12*wear)*.74)
    mix([176,161,131],clip(1-abs(d-.011)*85+.33*wear-.45)*.52)
for xx,z,r in [(.67,9.70,.048),(.94,9.665,.031),(.82,9.56,.022),
               (.53,9.85,.014),(.70,9.85,.015),(.87,9.85,.014),
               (1.07,9.645,.029),(1.10,9.82,.025),(1.015,9.785,.018)]:
    contact(xx-.41,.265+z-9.765,r)
for xx,r in [(.575,.053),(.725,.069),(.875,.054),(1.035,.076)]:
    contact(xx-.41,.765,r)
for xx in [.5925,.715,.8325,.9425,1.0525]:
    contact(xx-.41,.633,.042)
for xx in [.11,.28,.45]:
    contact(xx,.933,.015)
for xx in [.23,.55,.68]:
    rad=np.hypot(x-xx,(y-.062)*1.55)
    mix([157,162,153],clip(1-rad*11+.085*wear)*(rad<.115)*.36)
save('Console',a)
