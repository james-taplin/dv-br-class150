"""Generate the continuous paint tiles. Neither UV0 nor the AO bake is an input."""
from pathlib import Path
import numpy as np
import cv2

N=2048
out=Path(__file__).resolve().parent/"paint"
rng=np.random.default_rng(150)
def noise(w,h=None):
 a=rng.standard_normal((h or w,w),dtype=np.float32)
 # periodic bicubic sampling
 return cv2.remap(a,X*w,Y*(h or w),cv2.INTER_CUBIC,borderMode=cv2.BORDER_WRAP)
Y,X=np.indices((N,N),dtype=np.float32)/N
clip=lambda x:np.clip(x,0,1)
grain=noise(N)
cloud=noise(12)*.5+noise(32)*.4+noise(97)*.27+noise(210)*.17
fleck=clip((noise(430)+grain*.65+cloud*.8-1.33)*.6)
run=clip((noise(340,11)+noise(138,6)*.65+noise(930,22)*.42+cloud*.55-.7)*.45)
scuff=np.zeros_like(X)
for _ in range(460):
 x,y=rng.integers(N,size=2).tolist()
 cv2.line(scuff,(x,y),(x+int(rng.normal()*12),y+int(rng.normal()*4)),float(rng.uniform(.08,.46)),1)
def save(name,a):
 cv2.imwrite(str(out/(name+'.png')),np.clip(a[:,:,::-1]*255+.5,0,255).astype('uint8'))
sill=clip((1.98-(1-Y)*4.4)/.8)**1.5
# The projected body tile spans 4.4 metres vertically. Fade across the
# unused bottom margin so that roof repeats do not pick up sill dirt.
height=(1-Y)*4.4
sprayMask=sill*clip(height/.8)*(.113+.028*cloud+.057*fleck)
roof=clip((height-3.18)/.72)*clip((4.4-height)/.28)
film=.019+.006*cloud+.046*roof
for name,dirt in [('Enamel',.017*cloud+.012*grain+.079*fleck+.081*run+.22*scuff+sprayMask),('Oxide',.019*cloud+.013*grain+.083*fleck+.24*scuff)]:
 save(name,.529-(dirt+(film if name=="Enamel" else .027))[:,:,None]*np.array([.83,.98,1.1],np.float32))
relief=(.32*grain+.44*noise(720)+fleck+.8*scuff)*(1+.11*cloud+.28*fleck)
dx,dy=np.gradient(relief)
save('Pitting',np.stack([.5+.135*dy,.5+.135*dx,np.ones_like(dx)],2))
