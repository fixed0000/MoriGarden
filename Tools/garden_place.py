"""The stone of Mori Garden: the mountain with the waterfall, the cliffs all round, the ruined courtyard, the south terrace.

blender -b --factory-startup -P Tools/garden_place.py -- <solids folder> <out file> [quick]
The solids folder comes from the game's `--garden-dump`: the old shapes that the ways of the garden were made for. The
new rock grows round them, so every ledge, the doorway, the room behind the fall and the balcony stay where they were.
"""
import sys,os,math,json,struct,gzip,time
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np,openvdb as vdb
import arrival_kit as K
from arrival_kit import V,RX,RY,RZ,noise,n3,smooth,fb2,ridge
F=np.float32;args=sys.argv[sys.argv.index('--')+1:];SRC,OUT=args[:2];QUICK='quick' in args
S=K.Place('mori-garden',77);T0=time.time();say=lambda *a:print(*a,f'{time.time()-T0:.0f}s',flush=True)
# ---------------------------------------------------------------- old shapes
pts=np.fromfile(SRC+'/solids.bin','<f4').reshape(-1,3);rows=[l.rstrip('\n').split('\t') for l in open(SRC+'/solids.txt',encoding='utf8')]
def tris(c):o,n=int(c[3]),int(c[4]);return pts[o:o+n]
mountain=[tris(c) for c in rows if c[0]=='mesh' and c[2]=='mountain' and tris(c)[:,0].max()<3]
def hull(p):
    import bmesh;bm=bmesh.new();[bm.verts.new(q) for q in np.unique(np.round(p,4),axis=0)];bmesh.ops.convex_hull(bm,input=bm.verts);bmesh.ops.triangulate(bm,faces=bm.faces);bm.verts.index_update();P=np.array([v.co[:] for v in bm.verts],F);T=np.array([[v.index for v in f.verts] for f in bm.faces],np.int32);bm.free();return P[T].reshape(-1,3)
import re
# ---------------------------------------------------------------- fields of distance
class Field:
    def __init__(s,lo,hi,h):s.lo,s.h=np.array(lo,F),h;s.n=np.ceil((np.array(hi)-lo)/h).astype(int)+1;s.d=np.full(s.n,9.,F);s.ax=[s.lo[i]+np.arange(s.n[i],dtype=F)*h for i in range(3)]
    def grid(s):return np.meshgrid(*s.ax,indexing='ij',sparse=True)
    def mesh(s,soup,half=14):
        u,i=np.unique(np.round(soup,4),axis=0,return_inverse=True);t=i.reshape(-1,3).astype(np.uint32);t=t[(t[:,0]!=t[:,1])&(t[:,1]!=t[:,2])&(t[:,0]!=t[:,2])];g=vdb.FloatGrid.createLevelSetFromPolygons((u-s.lo).astype(float)/s.h,triangles=t,transform=vdb.createLinearTransform(1.),halfWidth=half)
        a=np.empty(s.n,F);g.copyToArray(a,ijk=(0,0,0));return a*s.h
    def at(s,p,a=None):
        a=s.d if a is None else a;q=np.clip((np.asarray(p,F)-s.lo)/s.h,0,np.array(a.shape)-1.001);i=q.astype(int);f=q-i;r=0
        for x in(0,1):
            for y in(0,1):
                for z in(0,1):r=r+a[i[...,0]+x,i[...,1]+y,i[...,2]+z]*(f[...,0] if x else 1-f[...,0])*(f[...,1] if y else 1-f[...,1])*(f[...,2] if z else 1-f[...,2])
        return r
    def normal(s,p,e=None):
        e=e or s.h*.8;n=np.stack([s.at(p+np.eye(3,dtype=F)[k]*e)-s.at(p-np.eye(3,dtype=F)[k]*e) for k in range(3)],-1);return n/np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-6)
    def skin(s,adapt=0.,step=1):
        a=s.d[::step,::step,::step];a=np.ascontiguousarray(a.astype(F));g=vdb.FloatGrid();g.background=9.;g.copyFromArray(a,ijk=(0,0,0),tolerance=0.);p,t,q=g.convertToPolygons(isovalue=0.,adaptivity=adapt);p=p.astype(F)*s.h*step+s.lo
        T=np.concatenate([t.astype(np.int64).reshape(-1,3)]+([q[:,[0,1,2]].astype(np.int64),q[:,[0,2,3]].astype(np.int64)] if len(q) else []))
        c=p[T].mean(1);fn=np.cross(p[T[:,1]]-p[T[:,0]],p[T[:,2]]-p[T[:,0]]);o=s.normal(c);f=(fn*o).sum(1)<0;T[f]=T[f][:,::-1];return p,T
def whole(p,T,least=.02):                                                         # bits that hang in the air are left out
    lab=np.arange(len(p))
    for _ in range(200):
        m=lab[T].min(1);new=lab.copy();np.minimum.at(new,lab[T].ravel(),np.repeat(m,3));new=new[new];new=np.minimum(new,new[lab])
        if (new==lab).all():break
        lab=new
    k=lab[T[:,0]];c=np.bincount(k,minlength=len(p));return T[c[k]>=least*len(T)]
def box(X,Y,Z,lo,hi):return np.maximum.reduce(np.broadcast_arrays(lo[0]-X,X-hi[0],lo[1]-Y,Y-hi[1],lo[2]-Z,Z-hi[2])).astype(F)
def blur(a,k):
    for ax in range(3):
        c=np.cumsum(np.pad(a,[(k+1,k) if i==ax else (0,0) for i in range(3)],mode='edge').astype(np.float64),axis=ax);n=c.shape[ax];hi=np.take(c,range(2*k+1,n),ax);lo=np.take(c,range(0,n-2*k-1),ax);a=((hi-lo)/(2*k+1)).astype(F)
    return a
def worley(p,seed=0):                                                            # broken blocks: own number of the nearest one and how near the crack is
    i=np.floor(p).astype(np.int64);f=p-i;d1=np.full(len(p),9.,F);d2=d1.copy();own=np.zeros(len(p),F);T=K._T
    for a in(-1,0,1):
        for b in(-1,0,1):
            for c in(-1,0,1):
                j=i+np.array((a,b,c));h=(j[:,0]+seed*7)&63,(j[:,1]+seed*3)&63,(j[:,2]+seed*5)&63;q=np.stack([T[h],T[(h[0]+17)&63,h[1],h[2]],T[h[0],(h[1]+29)&63,h[2]]],1)*.8+.1;r=np.linalg.norm(q+np.array((a,b,c),F)-f,axis=1).astype(F);k=r<d1;d2=np.where(k,d1,np.minimum(d2,r));own=np.where(k,T[(h[0]+41)&63,(h[1]+7)&63,h[2]],own);d1=np.where(k,r,d1)
    return own,d2-d1
def crag(f,amp,size,seed,band=2.4,crack=.5,beds=.5,bed=1.15):
    """Breaks the smooth mass into blocks and beds: amp is how far a block may stand out (array or number)."""
    k=np.abs(f.d)<band;i=np.argwhere(k);p=f.lo+i.astype(F)*f.h;A=np.broadcast_to(np.asarray(amp,F),f.d.shape)[k];tilt=p[:,1]+p[:,0]*.10+(noise(p*.11+seed)-.5)*2.2
    w=p*np.array((1,1,1),F)+(np.stack([noise(p*.45+seed+k_*9.1) for k_ in range(3)],-1)-.5)*1.5;w[:,1]=tilt;out=np.zeros(len(p),F)
    for z,g in((size,1.),(size*.42,.42)):
        own,e=worley(w/np.array((z*.9,z*1.15,z*.9),F),seed+int(z*10));out+=(own-.5)*g*1.5-crack*g*(1-smooth(0.,.16,e)).astype(F)
    b=tilt/bed;j=np.floor(b).astype(np.int64);t=b-j;r=K._T[j&63,(seed*5)&63,11];r2=K._T[(j+1)&63,(seed*5)&63,11];out+=beds*((r+(r2-r)*smooth(.78,1.,t).astype(F))-.5-.55*(smooth(.86,.97,t)*(1-smooth(.97,1.,t))).astype(F))*1.2
    out+=(n3(p,.9)-.5)*.8 if False else (noise(p*1.1+seed)-.5)*.7+(noise(p*2.7+seed*2)-.5)*.35
    f.d[k]-=out.astype(F)*A
# ---------------------------------------------------------------- A: the mountain that the ways lead through
h=.22 if QUICK else .19
A=Field((-28.5,-1.6,-31),(3.2,17,-6.6),h);X,Y,Z=A.grid()
led=[hull(t) for c in rows if c[0]=='solid' and c[4]=='12' and c[2].startswith('stone;') for t in[tris(c)]];rest=[t for c in rows if c[0]=='mesh' and c[2]=='mountain' and 'LedgeLook' not in c[1] and 'SteppingStone' not in c[1] for t in[tris(c)] if t[:,0].max()<3]
say('shapes',len(led),len(rest))
d=np.full(A.n,9.,F)
for t in rest:
    d=np.minimum(d,A.mesh(t))
for c in rows:
    if c[0]=='solid' and re.match(r'RockCollider(8|9|15|16|17|18)?_col',c[1].split('/')[-1]):d=np.minimum(d,A.mesh(hull(tris(c))))
say('old mass')
# a few crags of its own stand on the old mass, away from every way
for c,r in(((-24.2,6.5,-23.6),(3.6,8.0,3.4)),((-19.5,8.2,-24.4),(3.2,6.6,3.0)),((-14.6,9.4,-26.2),(4.0,6.2,3.4)),((-7.6,10.,-26.4),(3.6,6.4,3.0)),((-2.4,7.2,-23.6),(2.7,6.4,2.7)),((-26.6,2.,-22.6),(2.6,4.2,2.8)),((.2,2.4,-22.4),(1.8,4.,2.2)),((-.4,1.,-20.6),(1.3,1.9,1.3))):
    q=np.sqrt(((X-c[0])/r[0])**2+((Y-c[1])/r[1])**2+((Z-c[2])/r[2])**2);d=np.minimum(d,((q-1)*min(r)).astype(F))
soft=blur(np.clip(d,-1.4,1.4),max(1,int(round(.30/h))));A.d=np.where(np.abs(d)<1.3,soft,d)
way=np.array([(1.5,0,-7),(-2,.8,-10),(-2,1.6,-12.7),(-2.4,2.4,-15.3),(-4.4,3.2,-17.2),(-7,4,-18.3),(-7,4.73,-20.3),(-9,5.46,-20),(-11.7,7.5,-20),(-12.9,7.5,-19),(-11.7,7.5,-17.6)],F)
D=np.full(A.n,99.,F)
for a,b in zip(way[:-1],way[1:]):
    e=b-a;t=np.clip(((X-a[0])*e[0]+(Y-a[1]-.9)*e[1]+(Z-a[2])*e[2])/(e@e),0,1);D=np.minimum(D,np.sqrt((X-a[0]-e[0]*t)**2+((Y-a[1]-.9-e[1]*t)*.8)**2+(Z-a[2]-e[2]*t)**2).astype(F))
crag(A,.10+.62*smooth(1.3,4.2,D)*(.55+.45*smooth(2.,7.,np.broadcast_to(Y,A.n))),2.3,3)
say('broken')
# where somebody walks there is air
def air(lo,hi):A.d=np.maximum(A.d,-box(X,Y,Z,lo,hi))
tops=[]
for t in led:lo,hi=t.min(0),t.max(0);tops.append((lo,hi));air((lo[0]-.02,hi[1],lo[2]+.02),(hi[0]+.1,hi[1]+2.3,hi[2]+.3))
for lo,hi in(((-14.02,7.49,-19.17),(-8.9,10.,-16.2)),((-14.02,7.49,-21.2),(-11.7,10.,-17.4))):air(lo,hi)
ramp=np.maximum.reduce(np.broadcast_arrays(-11.75-X,X+8.9,-21.2-Z,Z+18.75,(5.46+(-8.95-X)*.72)-Y,Y-10.2)).astype(F);A.d=np.maximum(A.d,-ramp)
L=np.full(A.n,9.,F)
for t,(lo,hi) in zip(led,tops):q=A.mesh(t);L=np.minimum(L,q)
for c in rows:
    if c[0]=='solid' and int(c[4])>400 and 'stone' in c[2] and tris(c)[:,0].max()<0:L=np.minimum(L,A.mesh(hull(tris(c))))
k=np.abs(L)<.9;i=np.argwhere(k);p=A.lo+i.astype(F)*A.h;own,e=worley(p/np.array((.85,.62,.85),F),5);side=np.ones(len(p),F)
for lo,hi in tops:side*=1-((p[:,1]>hi[1]-.20)&(p[:,1]<hi[1]+.5)&(p[:,0]>lo[0]-.3)&(p[:,0]<hi[0]+.3)&(p[:,2]>lo[2]-.3)&(p[:,2]<hi[2]+.3)).astype(F)*.94
L[k]-=(((own-.5)*.16-.07*(1-smooth(0,.14,e))+(noise(p*1.9)-.5)*.12)*side).astype(F)
A.d=np.minimum(A.d,L)
# the room behind the fall, its doorway, the gate to the plaza, the falling water
for lo,hi in(((-14.65,-.35,-24.75),(-8.85,2.6,-20.95)),((-12.15,-.35,-21.21),(-9.85,2.6,-16.)),((-13.465,7.492,-21.23),(-11.69,9.79,-17.35)),((-13.35,-1.,-16.80),(-8.65,7.6,-14.)),((-13.18,7.10,-18.42),(-8.82,7.52,-16.)),((-13.5,-3,-15.6),(-8.5,7.6,-8))):air(lo,hi)
gx,gy=X+18.45,Y-.43;arch=np.maximum(np.maximum(np.sqrt(gx**2+np.maximum(0,gy-2.53)**2)-2.22,-17.62-Z),-gy);A.d=np.maximum(A.d,-np.broadcast_to(arch,A.n).astype(F))
air((-20.9,.02,-17.62),(-16.0,5.4,-14.));say('mountain')
# ---------------------------------------------------------------- B: the cliffs in the north
hb=.42 if QUICK else .38
B=Field((-66,-2.5,-47),(92,37,-20),hb);X,Y,Z=B.grid();x=X[:,0,0]
n1=lambda s,o,a=1.:(fb2(x*s,np.full_like(x,o),1,4)-.5)*2*a
z0=-24.9+n1(.085,3.1,1.5)+n1(.31,8.7,.5);z0=np.clip(z0,-26.1,-22.6)
t1=9.5+n1(.07,21.,3.5);t2=t1+7.5+n1(.06,33.,3.);top=25.+n1(.055,47.,6.)+n1(.21,51.,2.5);ends=smooth(-64,-50,x)*(1-smooth(72,90,x));fall=np.exp(-((x+13.)/5.)**2);top=top*(.25+.75*ends)-fall*4.5;t2=np.minimum(t2,top-3)
s1,s2=2.6+n1(.11,61.,1.4),3.0+n1(.13,67.,1.6)
E=lambda v:v[:,None,None].astype(F)
zf=E(z0)-.10*np.maximum(Y,0)-E(s1)*smooth(-.9,.9,Y-E(t1))-E(s2)*smooth(-1.,1.,Y-E(t2))
ht=E(top)+(ridge(X[:,:,0],np.zeros(1,F),.09,4,3.)[:,:,None] if False else 0)+(fb2(X,Z,.13,4)-.5)*7+2.2*smooth(-34,-41,Z)
B.d=np.maximum((Z-zf)*.86,(Y-ht)*.62).astype(F);B.d=np.broadcast_to(B.d,B.n).copy()
# heaps of fallen rock lean on the foot
r=np.random.default_rng(12)
for _ in range(46):
    cx=r.uniform(-50,72);i=int(np.argmin(abs(x-cx)));q=r.uniform(.5,1.7);c=(cx,q*r.uniform(-.1,.35),z0[i]+r.uniform(-.2,.55))
    if -28<cx<3:continue
    e=np.sqrt(((X-c[0])/(q*r.uniform(.9,1.5)))**2+((Y-c[1])/(q*r.uniform(.7,1.1)))**2+((Z-c[2])/(q*.9))**2);B.d=np.minimum(B.d,((e-1)*q*.8).astype(F))
crag(B,.52+.75*smooth(3,11,np.broadcast_to(Y,B.n)),3.7,9,band=3.2,crack=.55,beds=.55,bed=1.9)
B.d=np.maximum(B.d,-box(X,Y,Z,(-60,-3,-22.35),(90,3.5,-10)));say('north')
# ---------------------------------------------------------------- C: the low rocks in the south
C=Field((-66,-2.5,36.5),(92,13,58),hb);X,Y,Z=C.grid();x=X[:,0,0]
zs=42.3+n1(.075,13.,1.6)+n1(.33,18.,.4);zs=np.clip(zs,40.2,43.6);hs=4.2+n1(.06,71.,3.6)+n1(.19,77.,1.5);hs=np.maximum(hs,1.5)*(.3+.7*smooth(-64,-50,x)*(1-smooth(72,90,x)))
hc=E(hs)*(1-.45*smooth(3.5,13.,Z-E(zs)))+(fb2(X,Z,.17,4)-.5)*3
C.d=np.broadcast_to(np.maximum((E(zs)+.16*np.maximum(Y,0)-Z)*.85,(Y-hc)*.6).astype(F),C.n).copy();crag(C,.55,2.6,21,band=2.4,crack=.5,beds=.5,bed=1.3);say('south')
# ---------------------------------------------------------------- skins
def paint(f,p,n,north=0.):
    up=n[:,1];m=smooth(.52,.86,up)*.95+.30*smooth(.45,.7,noise(p*.37+4))*smooth(-.1,.5,up)+.22*smooth(1.6,.0,p[:,1]);return np.stack([.5+(noise(p*.23+9)-.5)*.5,.5+(noise(p*.06+31)-.5)*.9,np.clip(m,0,1),np.zeros(len(p))],1)
def put(f,keep,adapt=.03):
    p,T=f.skin(adapt);T=whole(p,T);c=p[T].mean(1);T=T[keep(c)];u,i=np.unique(T,return_inverse=True);p=p[u];T=i.reshape(-1,3);n=f.normal(p);S.raw('rock',p,n,T,paint(f,p,n));return p,T,n
ga=put(A,lambda c:(c[:,1]>-.9)&(c[:,0]>-28.3)&(c[:,0]<3.)&(c[:,2]>-30.6)&~((c[:,2]<-27.5)&(c[:,1]<8)))
gb=put(B,lambda c:(c[:,1]>-1.2)&(c[:,2]>-44.5)&~((c[:,0]>-25)&(c[:,0]<-1)&(c[:,1]<6.5)))
gc=put(C,lambda c:(c[:,1]>-1.2)&(c[:,2]<56.5));say('skins',[len(g[1]) for g in(ga,gb,gc)])
# what stops feet: the same rock, coarser, where anybody can come
for f,k in((B,lambda c:(c[:,1]<9)&(c[:,1]>-1.4)&(c[:,2]>-33)),(C,lambda c:(c[:,1]<9)&(c[:,1]>-1.4)&(c[:,2]<50))):
    p,T=f.skin(.03,2);T=whole(p,T);S.solidt(p,T[k(p[T].mean(1))])
say('solid',sum(len(t) for t in S.tris)//3)
# ---------------------------------------------------------------- the ruined courtyard (37,-1) and the south terrace
R0=np.eye(3);r=S.r
def worn(x,z):return noise(np.array([x*.35,2.,z*.35],F))
S.floor(23.,51.,-11.5,9.5,.032,cell=1.7,thick=.34,moss=lambda p:.08+.44*(worn(p[0]+9,p[2])>.5)*r.random(),keep=lambda p:not(min(p[0]-23,51-p[0],p[2]+11.5,9.5-p[2])<1.4 and r.random()<.42) and not(worn(p[0],p[2])>.70) and math.hypot(p[0]-37,p[2]+1)>3.3,solid=False,wob=.005)
def column(x,z,y,rad,whole=True,seed=0,cap=True):
    S.block('stone',(x,.06,z),(rad*3.0,.30,rad*3.0),RY(seed*17%9-4),bevel=.04,moss=.5,cell=.6);S.lathe('stone',(x,.2,z),[(rad*1.34,0),(rad*1.42,.05),(rad*1.42,.12),(rad*1.15,.18),(rad*1.22,.24),(rad*1.05,.30)],24,data=(.5,.5,.25,0))
    n=max(1,round((y-.5)/1.05));e=(y-.5-(.34 if cap else .0))/n
    for i in range(n):a=.5+i*e;S.lathe('stone',(x+r.normal(0,.008),a,z+r.normal(0,.008)),[(rad*.97,.0),(rad*1.0,.035),(rad*1.0,e-.035),(rad*.97,e)],20,flute=20,depth=.085,data=(r.uniform(.42,.6),r.uniform(.3,.7),.12+.3*(i==0),0))
    if cap:S.lathe('stone',(x,y-.34,z),[(rad*1.0,0),(rad*1.1,.05),(rad*1.05,.09),(rad*1.42,.20),(rad*1.42,.22)],24,data=(.5,.5,.2,0));S.block('stone',(x,y-.06,z),(rad*2.95,.125,rad*2.95),RY(seed*31%7-3),bevel=.025,moss=.80,cell=.6)
    else:                                                                        # broken off: a rough crown of splinters
        for j in range(7):q=r.uniform(0,6.28);S.block('stone',(x+math.cos(q)*rad*.5,y-.05+r.uniform(-.1,.05),z+math.sin(q)*rad*.5),(rad*.75,.30,rad*.75),RY(r.uniform(0,90))@RX(r.normal(0,14)),bevel=.05,rough=.05,cell=.3,moss=.5)
for side in(-1,1):
    for i in range(6):
        x,z=25+i*4.7,side*8.5-1;y=2.1+((i+side+1)%4)*.68;column(x,z,y,.44,seed=i*3+side,cap=y>2.9)
        if y>3.4 and i<5 and 2.1+((i+1+side+1)%4)*.68>3.4:pass
# one span of the old beam still lies on its two tall columns
for (x0,z0_),(x1,z1_),y in(((39.1,-9.5),(48.5,-9.5),0),):pass
# fountain: basin, steps of its rim, a fluted stem with two bowls
S.lathe('stone',(37,0,-1),[(4.30,-.1),(4.30,.10),(4.22,.14),(3.98,.14),(3.95,.20),(3.84,.26),(3.84,.44),(3.95,.49),(3.95,.57),(3.88,.60),(3.60,.60),(3.52,.56),(3.50,.2),(3.50,.12)],64,data=(.55,.5,.28,0));S.lathe('inlay',(37,0,-1),[(3.52,.13),(1.8,.15),(.3,.15)],48)
S.lathe('stone',(37,0,-1),[(.95,.1),(.95,.50),(.80,.58),(.55,.66),(.46,.78),(.46,1.15),(.52,1.22),(.40,1.30),(.85,1.44),(1.20,1.62),(1.26,1.72),(1.20,1.74),(1.08,1.66),(.5,1.55),(.20,1.52),(.18,1.95),(.30,2.0),(.52,2.10),(.55,2.17),(.46,2.16),(.12,2.08),(.02,2.08)],40,data=(.55,.5,.3,0))
for i in range(20):a=i*18.;S.sign('inlay',(37+math.sin(math.radians(a))*3.845,.35,-1+math.cos(math.radians(a))*3.845),RY(a),.17,500+i%9)
# fallen drums and blocks outside the walked floor
for x,z,a in((22.2,-12.9,24),(52.6,10.9,-31),(44.9,-12.9,80)):
    p0=V(x,.36,z);q=RY(a)
    P=[(.40,-.5),(.44,-.46),(.44,.46),(.40,.5)];A_=np.radians(np.linspace(0,360,61));S.sheet('stone',np.stack([np.stack([p0+q@V(t,math.cos(w)*rr*(1-.08*(abs(math.sin(w*10))<.45)),math.sin(w)*rr) for w in A_]) for rr,t in P]),(.5,.5,.5,0),wrap=True)
    for e in(-.5,.5):S.block('stone',p0+q@V(e*.96,0,0),(.05,.6,.6),q,bevel=.02,moss=.3)
    S.solidb(p0,(1.0,.72,.80),q)
# the south terrace: ten pillars, nine worn slabs
for i in range(10):a=i*2*math.pi/10;y=1.70+(i%3)*.90;column(6+math.cos(a)*9,27+math.sin(a)*6,y,.60,seed=40+i)
for i in range(9):
    y=.16+(i%4)*.075;c=V(1+i*1.1,0,18+i*.82);q=RY(i*9);cut=r.uniform(-.3,.3)
    for lo,hi in((-1.35,cut),(cut,1.35)):S.block('stone',c+q@V((lo+hi)/2,y-.20,0),(hi-lo-.015,.40,2.1),q,bevel=.05,moss=.2+.4*r.random(),cell=.8)
# ---------------------------------------------------------------- the ways: what is left of an old pavement, and two lookouts
src=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../Scripts/GardenWays.cs'),encoding='utf8').read()
ways=[(float(a),[float(v) for v in re.findall(r'-?[\d.]+',p.replace('f',''))]) for a,p in re.findall(r'^\s*\(([\d.]+)f,[\d.]+f,new\[\]\{([^}]*)\}',src,re.M)]+[(float(a),[float(v) for v in re.findall(r'-?[\d.]+',p.replace('f',''))]) for a,p in re.findall(r'\),\(([\d.]+)f,[\d.]+f,new\[\]\{([^}]*)\}',src)]
say('ways',len(ways));w_=np.random.default_rng(61)
def bare(x,z):return math.hypot(x+10,z+10)>12.1 and not(22.9<x<51.1 and -11.6<z<9.6) and not any(math.hypot(x-1-i*1.1,z-18-i*.82)<1.9 for i in range(9)) and math.hypot(x-2,z+5.15)>.5
laid=[]
def flag(x,z,a,l,w,moss=.25):
    if not bare(x,z) or any(math.hypot(x-p,z-q)<.5*(l+m) for p,q,m in laid):return
    laid.append((x,z,l));S.block('stone',(x,-.047+w_.normal(0,.002),z),(l,.13,w),RY(a),bevel=.03,moss=.5*moss+.30*w_.random()**2,cell=.5)
for half,line in ways:
    if half<.5:continue
    p=np.array(line).reshape(-1,2);c=np.array(K.curve([tuple(q) for q in p],9))[:,:2];d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(c,axis=0),axis=1))];t=.5
    while t<d[-1]:
        q=V(np.interp(t,d,c[:,0]),np.interp(t,d,c[:,1]));e=V(np.interp(t+.3,d,c[:,0]),np.interp(t+.3,d,c[:,1]))-q;a=math.degrees(math.atan2(-e[1],e[0]));whole_=noise(np.array([q[0]*.16+3,5.,q[1]*.16],F));n=K.unit(V(-e[1],0,e[0]))
        if float(whole_)>.47 or t<2.6 or d[-1]-t<2.6:
            for o in((-.45,.42) if half>.78 else (0.,)):
                if w_.random()<.86:flag(q[0]+n[0]*(o*half*1.1+w_.normal(0,.05)),q[1]+n[2]*(o*half*1.1+w_.normal(0,.05)),a+90+w_.normal(0,6),w_.uniform(.62,.86),w_.uniform(.55,.80))
        t+=.86
def seat(x,z,a):
    R=RY(a);S.block('stone',(x,.41,z),(1.75,.15,.52),R,bevel=.04,moss=.35,cell=.6)
    for o in(-.56,.56):q=V(x,.16,z)+R@V(o,0,0);S.block('stone',q,(.30,.40,.42),R,bevel=.03,moss=.3,cell=.5)
    S.solidb((x,.24,z),(1.75,.49,.52),R)
for cx,cz,side in((67.,1.,1),(-45.2,4.,-1)):                                     # a half ring of flags before the widest view, two seats and a low broken wall
    for ring,num in((.0,1),(.95,6),(1.85,11)):
        for i in range(num):
            b=360/num*i+ring*20
            if w_.random()<.90:flag(cx+ring*math.cos(math.radians(b)),cz+ring*math.sin(math.radians(b)),90-b,.80,.78,.2)
    for b in(-52,52):seat(cx-side*.2+2.75*math.cos(math.radians(b))*side*.55,cz+2.9*math.sin(math.radians(b)),b*side*.35+(0 if b>0 else 0))
    column(cx+side*2.3,cz-3.9,1.5,.42,seed=901+side,cap=False);column(cx+side*2.3,cz+3.9,2.9,.42,seed=905+side)
    for o,h in((-3.9,1.5),(3.9,2.9)):
        for t in(0,45):S.solidb((cx+side*2.3,h/2,cz+o),(.86,h,.86),RY(t))
# heaps of rock with what grows round them: they give the wide lawn its rooms
r2=np.random.default_rng(408)
def heap(x,z,size,trees=0):
    for i in range(4 if size>1.1 else 3):
        b=i*2.2+r2.uniform(0,.8);q=0 if i==0 else size*r2.uniform(.95,1.35);e=size*(1. if i==0 else r2.uniform(.38,.62));S.boulder((x+math.cos(b)*q,e*.18,z+math.sin(b)*q),(e*1.15,e*.80,e*.95),seed=int(r2.integers(9999)),moss=.45,seg=(26,17) if i==0 else (18,12),solid=False,yaw=0)
        for o in(0,45):S.solidb((x+math.cos(b)*q,e*.37-.1,z+math.sin(b)*q),(e*1.15*1.42,e*.94+.2,e*.95*1.42),RY(o))   # upright sides: a foot never finds itself on a slope
    for i in range(9):b=r2.uniform(0,6.28);q=size*r2.uniform(1.2,2.1);e=r2.uniform(.10,.26);S.boulder((x+math.cos(b)*q,.02,z+math.sin(b)*q),(e*1.2,e*.6,e),moss=.2,solid=False,seg=(9,6))
    for i in range(int(16*size)):b=r2.uniform(0,6.28);q=size*r2.uniform(1.15,2.3);S.plant(('meadow','fern','fern','grass','flower1')[i%5],(x+math.cos(b)*q,-.02,z+math.sin(b)*q),r2.uniform(.6,1.1),tint=r2.random())
    for i in range(trees):
        b=1.1+i*2.4+r2.uniform(-.3,.3);q=size*1.5+.5;tx,tz=x+math.cos(b)*q,z+math.sin(b)*q;k_=r2.uniform(.85,1.2);S.plant(f'tree{6+int(r2.integers(3))}',(tx,-.05,tz),k_,tint=r2.random());S.solid((tx-.22,0,tz-.22),(tx+.22,2.4,tz+.22))
for h_ in((-38.5,-8.,1.7,2),(-32.,23.2,1.3,2),(-46.,-15.,1.5,1),(-47.,26.5,1.2,1),(-13.,20.,.8,0),(-21.,36.8,1.4,2),(21.5,34.5,1.5,2),(49.,31.5,1.6,2),(62.,26.,1.1,1),(58.5,-13.5,1.6,2),(57.5,8.2,.9,1),(13.5,-18.5,1.1,0),(-31.,-16.5,1.,1),(43.,15.8,.9,0)):heap(*h_)
# ---------------------------------------------------------------- banks of the pond
for i in range(24):
    a=i*2*math.pi/24
    if .46<a<1.12 or 2.92<a<3.35:continue
    c=(-10+math.cos(a)*11.55,.05,-10+math.sin(a)*11.55);s_=(1+(i%3)*.17);S.boulder(c,(.60*s_,.27+.05*(i%3),.50),seed=300+i,moss=.35,solid=False,seg=(22,14),yaw=-(i*19+7))
    for _ in range(4):
        b=a+r.uniform(-.11,.11);q=11.4+r.uniform(-.75,.7);e=r.uniform(.08,.22);S.boulder((-10+math.cos(b)*q,-.02+(q<11.3)*-.10,-10+math.sin(b)*q),(e*1.25,e*.55,e),moss=.2*r.random(),solid=False,seg=(10,7))
for _ in range(190):
    a=r.uniform(0,6.283);q=11.9+r.exponential(.45) if r.random()<.55 else r.uniform(3.5,11.3)
    if math.sin(a)<-.55 and q>11:continue
    e=r.uniform(.03,.10);S.boulder((-10+math.cos(a)*q,0. if q>11.4 else -.29 if q<9.8 else -.3*(11.4-q)/1.6,-10+math.sin(a)*q),(e*1.3,e*.6,e),moss=0,solid=False,seg=(7,5))
# stones and the islet: grass on top, a sandy, stony rim under water
ix=np.linspace(-3.4,3.4,53)
def islet(x,z):q=np.hypot(x+13.2,z+10.8);return np.clip(.32-(q-1.10)*.64/1.95,-.34,.32)+(.012+.05*smooth(1.2,2.,q))*(fb2(x,z,1.3,3)-.5)*2*(1-smooth(2.6,3.,q))-.02*smooth(.9,1.3,q)
def isle(X,Z,Y,ny):q=np.hypot(X+13.2,Z+10.8);w=(fb2(X,Z,1.1,3)-.5)*.5;return np.stack([np.zeros_like(X),np.full_like(X,.5),np.clip(.9*smooth(2.2,2.7,q)+w*.6,0,1)*.8,smooth(1.35,1.75,q+w)],-1)
S.relief('isle',islet,ix-13.2,ix-10.8,isle,hole=lambda x,z:np.hypot(x+13.2,z+10.8)>3.15)
for _ in range(110):
    q=1.45*math.sqrt(r.random());a=r.uniform(0,6.28);x,z=-13.2+math.cos(a)*q,-10.8+math.sin(a)*q
    if math.hypot(x+14.05,z+10.22)<.55 or q<.3:continue
    S.plant('grass' if r.random()<.86 else f'flower{r.choice((0,3))}',(x,float(islet(np.array(x),np.array(z)))-.02,z),r.uniform(.45,.8),tint=r.random())
for lo,hi in tops:                                                                # short grass on the ledges
    for _ in range(int((hi[0]-lo[0])*(hi[2]-lo[2])*17)):
        x,z=r.uniform(lo[0]+.05,hi[0]-.05),r.uniform(lo[2]+.05,hi[2]-.05)
        if any(hi[1]+.05<b[1] and a[0]-.1<x<b[0]+.1 and a[2]-.1<z<b[2]+.1 for a,b in tops):continue
        S.plant('grass' if r.random()<.95 else 'flower0',(x,hi[1]-.02,z),r.uniform(.28,.5),tint=r.random())
for a in(200,222,250,20,48):q=2.25;S.boulder((-13.2+math.cos(math.radians(a))*q,-.03,-10.8+math.sin(math.radians(a))*q),(.34+.1*(a%3),.19,.27),seed=a,moss=.5,solid=False)
S.lathe('rock',(.40,-.46,-9.55),[(.66,0),(.64,.20),(.56,.56),(.47,.70),(.40,.735),(.001,.74)],11,data=(.5,.5,.3,0))   # the stone in the water before the first ledge
for i,(x,y,z) in enumerate(((-20.95,.095,-9.75),(-19.65,.125,-9.68),(-18.35,.15,-9.78),(-17.05,.18,-9.93),(-15.73,.21,-10.09))):S.lathe('rock',(x,-.32,z),[(.74,0),(.72,.12),(.60,y+.22),(.50,y+.30),(.42,y+.325),(.001,y+.33)],11,data=(.5,.5,.3,0))
say('ruins')
# ---------------------------------------------------------------- what grows on the rock
def climb(f,start,length,step=.075,r=r):                                         # a stem feels its way down the stone
    p=np.array(start,F);o=[];side=r.uniform(-1,1)
    for _ in range(int(length/step)):
        n=f.normal(p[None])[0];p=p-n*(f.at(p[None])[0]-.015);g=V(0,-1,0)+V(side,0,side*.3)*.35;t=g-n*(g@n)
        if np.linalg.norm(t)<.2:break
        side=np.clip(side+r.normal(0,.35),-1.3,1.3);p=(p+t/np.linalg.norm(t)*step).astype(F);o.append((p.copy(),n));
        if p[1]<.05:break
    return o
def ivy(f,start,strands,length,spread=1.2,size=(.07,.15)):
    for _ in range(strands):
        q=np.array(start)+V(r.normal(0,spread),0,r.normal(0,spread*.25));way_=climb(f,q,length*r.uniform(.4,1.2));m=len(way_)
        for i,(p,n) in enumerate(way_):
            for _ in range(2):
                w=r.normal(0,.10*(1-i/m*.6),3);w=w-n*(w@n);z=K.unit(n+V(0,.35,0)+r.normal(0,.25,3));xx=K.unit(np.cross(V(0,1,0),z)+1e-4);M=np.stack([xx,np.cross(z,xx),z],1)@RZ(r.uniform(-60,60));e=r.uniform(*size)*(1.1-.5*i/m);S.plant('leaf',p+w+n*r.uniform(.02,.06),e,R=M@RX(-90)@RX(r.uniform(-20,20)),tint=r.random())
k=.35 if QUICK else .55
pa,ta,na=ga
for c,n,l,w in(((-15.6,8.0,-20.2),16,5.5,1.3),((-20.9,7.2,-20.2),16,5.,1.4),((-24.5,8.5,-20.4),18,7.,1.5),((-3.6,9.,-20.6),16,5.2,1.0),((-8.2,11.,-22.),12,4.,1.),((-4.5,3.2,-15.7),8,2.4,1.1),((-2.4,2.4,-13.8),6,1.9,.9),((-14.4,7.2,-16.6),10,3.6,.5),((-8.1,7.0,-16.8),10,3.8,.6)):ivy(A,c,max(2,int(n*k)),l,w)
for cx in np.linspace(-47,70,17):
    if -28<cx<3:continue
    i=int(np.argmin(abs(B.ax[0]-cx)));ivy(B,(cx+r.uniform(-1.5,1.5),min(t1[i],12)+.3,z0[i]-1.2),max(2,int(13*k)),9,1.8,(.10,.21))
# tufts, bushes and small trees on the shelves nobody reaches
for (p,T,n),f,num in((ga,A,520),(gb,B,2600),(gc,C,1500)):
    c=p[T].mean(1);fn=np.cross(p[T[:,1]]-p[T[:,0]],p[T[:,2]]-p[T[:,0]]);ar=np.linalg.norm(fn,axis=1)*.5;u=fn[:,1]/np.maximum(ar*2,1e-9);good=(u>.72)&(c[:,1]>(2.2 if f is C else 3.4))
    if f is A:good&=(c[:,1]>7.5)|(c[:,0]<-20)|(c[:,2]<-22);good&=~((c[:,0]>-14.6)&(c[:,0]<-8.4)&(c[:,2]>-21.6)&(c[:,1]>6.8))
    w=ar*good;w=w/w.sum();pick=r.choice(len(c),int(num*k),p=w)
    for j in pick:
        a,b=r.random(2);a,b=(a,b) if a+b<1 else (1-a,1-b);q=p[T[j,0]]*(1-a-b)+p[T[j,1]]*a+p[T[j,2]]*b;v=r.random()
        if v<.60:S.plant('meadow',q-V(0,.05,0),r.uniform(.6,1.25),tint=r.random())
        elif v<.80:S.plant('fern',q-V(0,.04,0),r.uniform(.6,1.3),tint=r.random())
        elif v<.93:S.plant('shrub',q-V(0,.1,0),r.uniform(.7,1.9),tint=r.random())
        elif u[j]>.85 and q[1]>6 or f is C:S.plant(f'tree{r.choice((2,5))}' if r.random()<.75 else 'tree0',q-V(0,.25,0),r.uniform(.55,1.0),tint=r.random())
say('plants',{k:len(v) for k,v in S.plants.items()})
# ---------------------------------------------------------------- distant land: ranges behind ranges, all below the sky line of the cliffs
def land(x,z):
    d=np.hypot(x-11,z);far=smooth(230,760,d);a=ridge(x,z,.0023,6);b=ridge(x+900,z-300,.0061,5);y=-46+26*fb2(x,z,.011,4)+(b-.35)*62*smooth(90,300,d)+np.maximum(a-.28,0)*400*far
    return np.where(d<100,np.minimum(y,-34),y)-60*smooth(1350,1500,d)
g=np.concatenate([-np.geomspace(1500,150,46 if QUICK else 74),np.linspace(-140,140,24),np.geomspace(150,1500,46 if QUICK else 74)])
def fp(X,Z,Y,ny):return np.stack([np.full_like(X,.5),np.clip(.5+(fb2(X,Z,.004,3)-.5)*1.4,0,1),smooth(95,170,Y+(fb2(X,Z,.02,3)-.5)*60),np.zeros_like(X)],-1)
S.relief('far',land,g+11,g,fp,eps=4.)
# the garden stands on a rock table: its flanks west and east
for sx,x0 in((-1,-52.9),(1,74.9)):
    zz=np.linspace(-46,58,70);yy=np.r_[.0,-.3,-.9,-1.6,-3,-5,-8,-12,-18,-26,-36,-48];P=np.empty((len(yy),len(zz),3))
    for i,y in enumerate(yy):
        q=np.stack([np.full_like(zz,y*.13),np.full_like(zz,0.),zz*.13],-1);o=(fb2(zz*.12,np.full_like(zz,y*.10+sx*9),1,4)-.5)*(1.1 if i==0 else 4.)+(0 if i==0 else .6+(-y)*.16+.9*((i*7)%3))
        P[i]=np.stack([x0+sx*(1.1+o),np.full_like(zz,y-(.01 if i==0 else 0)),zz],-1)
    S.sheet('rock',P,(.5,.5,.25,0),flip=sx<0)
# ---------------------------------------------------------------- light: only how much sky every corner sees
gx=np.arange(-54,76.01,.5);gz=np.arange(-28,46.01,.5)
S.relief('ground',lambda a,b:np.zeros_like(a),gx,gz,lambda a,b,y,n:np.zeros((*a.shape,4)))
S.meta=dict(water=-1000.,sea=-1000.,sun=[.3,.8,.3],nodes={'a':[0,0,0]},ways=[],way=[[0,0,0]],shafts=[],seaFrom=1e9,lowest=-60.,wetline=.0,wet=[],still=[],ao=[float(gx[0]),float(gz[0]),.5,len(gx),len(gz)])
S.bed=(0.,0.,np.zeros((2,2),F));S.finish();S.probes=[]
S.bake((.3,.8,.3),sun_power=.01,sky=((1.,1.,1.),(1.,1.,1.)),samples=24 if QUICK else 128,bounce=0.,albedo=dict(ground=(.13,.16,.05),rock=(.42,.38,.31),stone=(.42,.38,.31)))
ao=(S.light['ground']@np.array((.3,.6,.1),F)).reshape(len(gz),len(gx));np.clip(ao*200,0,255).astype(np.uint8).tofile(os.path.splitext(OUT)[0].replace('.bin','')+'-shade.bin');say('shade',ao.min(),ao.max(),ao.mean())
del S.m['ground'];S.light.pop('ground');S.save(OUT);say('done')
