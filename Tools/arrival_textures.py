"""Original tiling textures of the two arrival places (Assets/Arrival). Run: python Tools/arrival_textures.py

Everything is made here from periodic noise and painted strokes with fixed seeds, like Tools/garden_textures.py.
The alpha of every albedo is its height (used for blending and for small roughness changes).
"""
from __future__ import annotations
import os,sys
import numpy as np
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from garden_textures import spectral,voronoi,warp

OUT=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),"Assets","Arrival")
def lerp(a,b,t):return a+(b-a)*t
def ss(a,b,x):t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def col(h):return np.array([int(h[i:i+2],16)/255 for i in(0,2,4)],np.float32)
def norm(x):return (x-x.min())/max(np.ptp(x),1e-9)
def mix(a,b,t):return a+(b-a)*t[...,None]
def normal(h,k):
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*k;dy=(np.roll(h,-1,0)-np.roll(h,1,0))*k
    n=np.dstack([-dx,dy,np.ones_like(h)]);return n/np.linalg.norm(n,axis=2,keepdims=True)
def save(name,rgb,h,k):
    os.makedirs(OUT,exist_ok=True)
    Image.fromarray((np.clip(np.dstack([rgb,norm(h)]),0,1)*255+.5).astype(np.uint8),'RGBA').save(os.path.join(OUT,name+'.webp'),quality=90,method=5,exact=True)
    Image.fromarray(((normal(h,k)*.5+.5)*255+.5).astype(np.uint8)).save(os.path.join(OUT,name+'_n.webp'),quality=92,method=5);print(name)
def ridged(n,b,seed,**k):return 1-np.abs(spectral(n,b,seed,**k)*2-1)
def spots(n,count,seed,r0,r1):
    f1,_,idx=voronoi(n,count,seed);r=np.random.default_rng(seed+1).uniform(r0,r1,count)[idx];return np.clip(1-f1/r,0,1)

def ancient(n=1024):
    """Old pale limestone: soft bedding, shell pits, hair cracks, dark weathering that runs down."""
    big=spectral(n,1.7,11);mid=spectral(n,1.25,12,fmin=4);fine=spectral(n,.75,13,fmin=24)
    bed=spectral(n,1.3,14,fmin=2,aniso=(3.2,.55));pits=spots(n//2,900,15,2,6.5);pits=np.asarray(Image.fromarray(pits.astype(np.float32)).resize((n,n),Image.BICUBIC))*ss(.42,.62,spectral(n,1.5,16))
    w=(spectral(n//2,1.6,17)-.5)*90;w2=(spectral(n//2,1.6,18)-.5)*90;f1,f2,_=voronoi(n//2,17,19);cr=warp(f2-f1,w,w2);cr=np.asarray(Image.fromarray(cr.astype(np.float32)).resize((n,n),Image.BICUBIC));crack=(1-ss(.3,2.0,cr))*ss(.48,.66,spectral(n,1.4,20))
    h=big*.5+mid*.36+bed*.25+fine*.16-pits*.38-crack*.5
    t=norm(big*.5+mid*.5);c=mix(mix(col('8f8671')[None,None]*np.ones((n,n,1)),col('c9bd9f'),ss(.2,.75,t)),col('ded4b9'),ss(.6,1,norm(bed))*.7)
    c=mix(c,col('a89f92'),ss(.55,.8,spectral(n,1.5,21))*.45);c=mix(c,col('b99e73'),ss(.62,.85,spectral(n,1.6,22))*.35)
    drip=ss(.56,.82,spectral(n,1.25,23,fmin=2,aniso=(.42,3.0)));c=mix(c,col('6f6a5b'),drip*.30)
    c=mix(c,col('575043'),np.clip(pits*1.2+crack*.85,0,1)*.7);c*=(.90+.20*fine)[...,None];c*=(.93+.14*mid)[...,None];save('ancient',c,h,9)
def cliff(n=1024):
    """Living rock: broken ledges and facets without drawn outlines."""
    w=(spectral(n//2,1.7,31)-.5)*150;w2=(spectral(n//2,1.7,32)-.5)*110
    def cells(k,s,an):
        f1,f2,i=voronoi(n//2,k,s,aniso=an);r=np.random.default_rng(s);lv=r.uniform(0,1,k)[i];a=warp(lv,w,w2);b=warp(np.minimum(f2-f1,14)/14,w,w2);return [np.asarray(Image.fromarray(x.astype(np.float32)).resize((n,n),Image.BICUBIC)) for x in(a,b)]
    a,ea=cells(36,33,(.7,1.9));b,eb=cells(150,34,(.8,1.8));big=spectral(n,1.8,35);mid=ridged(n,1.35,36,fmin=3);fine=spectral(n,.9,37,fmin=16)
    h=a*.5+b*.22+big*.35+mid*.22+fine*.14+ss(0,.5,ea)*.20+ss(0,.5,eb)*.08
    t=norm(h);c=mix(mix(col('5d5a50')[None,None]*np.ones((n,n,1)),col('948b78'),ss(.15,.6,t)),col('bdb195'),ss(.6,.95,t));c=mix(c,col('7f7f76'),ss(.5,.8,spectral(n,1.6,38))*.5);c=mix(c,col('9a7f5c'),ss(.63,.85,spectral(n,1.5,39))*.4)
    c*=(.74+.26*ss(0,.55,ea))[...,None]*(.90+.10*ss(0,.5,eb))[...,None]*(.90+.20*fine)[...,None];lich=ss(.60,.70,spectral(n,1.15,40,fmin=6))*ss(.45,.7,big);c=mix(c,col('b9b78f'),lich*.45);save('cliff',c,h,10)
def moss(n=512):
    f=spectral(n,.55,51,fmin=10);b=spectral(n,1.5,52);d=spots(n,1500,53,7,13);h=d*.55+f*.3+b*.4;t=norm(h)
    c=mix(mix(col('2f4218')[None,None]*np.ones((n,n,1)),col('5f7c2c'),ss(.2,.62,t)),col('9aa84a'),ss(.66,1,t)*.8);c=mix(c,col('6b6a33'),ss(.6,.85,spectral(n,1.5,54))*.4);c*=(.85+.3*f)[...,None];save('moss',c,h,7)
def strokes(n,count,seed,l0,l1,w,hue):
    from PIL import ImageDraw
    r=np.random.default_rng(seed);S=2;im=Image.new('RGB',(n*S,n*S),tuple(int(v*255) for v in hue[0]));d=ImageDraw.Draw(im);hm=Image.new('L',(n*S,n*S),0);e=ImageDraw.Draw(hm);grow=norm(spectral(n,1.5,seed+3))
    for i in range(count):
        x,y=r.uniform(0,n,2);a=r.uniform(0,2*np.pi);l=r.uniform(l0,l1);k=i/count;g=grow[int(y)%n,int(x)%n];c=lerp(hue[1],hue[2],np.clip(k*.7+r.uniform(-.3,.3)+(g-.5)*.5,0,1));c=c*r.uniform(.85,1.12);bx,by=x+np.cos(a)*l,y+np.sin(a)*l;px,py=-np.sin(a)*w,np.cos(a)*w
        for ox in(-n,0,n):
            for oy in(-n,0,n):
                P=[((p+ox)*S,(q+oy)*S) for p,q in((x-px,y-py),(x+px,y+py),(bx,by))]
                if all(-40<p[0]<n*S+40 and -40<p[1]<n*S+40 for p in P):d.polygon(P,fill=tuple(int(np.clip(v,0,1)*255) for v in c));e.polygon(P,fill=int(60+195*k))
    f=lambda q:np.asarray(q.resize((n,n),Image.LANCZOS)).astype(np.float32)/255
    return f(im),f(hm)
def meadow(n=1024):
    c,h=strokes(n,15000,61,14,34,1.7,(col('3c3a1e'),col('4f5f26'),col('95a04c')));b=spectral(n,1.6,62);c=mix(c,col('a39a5b'),ss(.55,.85,b)*.35);c*=(.88+.24*spectral(n,1.1,63))[...,None];save('meadow',c,h+b*.4,3.2)
def gravel(n=512):
    f1,f2,i=voronoi(n,620,71);e=np.clip((f2-f1)/7,0,1);r=np.random.default_rng(72);v=r.uniform(0,1,620)[i];h=ss(0,1,e)*.7+v*.35+spectral(n,1,73)*.15;c=mix(col('5a5348')[None,None]*np.ones((n,n,1)),col('a99e8a'),v);c=mix(c,col('8a6a4c'),(r.uniform(0,1,620)[i]>.72)*.5);c*=(.35+.65*ss(0,.6,e))[...,None]*(.85+.3*spectral(n,.8,74))[...,None];save('gravel',c,h,6)
def earth(n=512):
    b=spectral(n,1.5,81);f=spectral(n,.9,82,fmin=8);p=spots(n,260,83,3,8);h=b*.5+f*.3+p*.5;c=mix(col('6d5639')[None,None]*np.ones((n,n,1)),col('a58a5e'),ss(.2,.8,norm(b*.6+f*.4)));c=mix(c,col('b3a88f'),ss(.05,.5,p)*.8);c*=(.85+.3*f)[...,None];save('earth',c,h,6)
def sheet(n=512):
    """Rust and old paint for rails and iron."""
    b=spectral(n,1.3,91);f=spectral(n,.8,92,fmin=10);c=mix(col('3d2a20')[None,None]*np.ones((n,n,1)),col('8a5230'),ss(.25,.75,b));c=mix(c,col('b87a45'),ss(.6,.85,f)*.6);save('rust',c,b*.4+f*.4,4)
if __name__=='__main__':
    for f in(ancient,cliff,moss,meadow,gravel,earth,sheet):
        if len(sys.argv)<2 or f.__name__ in sys.argv[1:]:f()
