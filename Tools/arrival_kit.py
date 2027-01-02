"""Building kit of the two arrival places: stones, vaults, relief, rails, and the soft light baked into every corner.

Runs inside Blender (numpy + Cycles). Everything is written in the game's own coordinates: metres, y up.
One place becomes one packed file, read by Scripts/ArrivalPlace.cs.
"""
import math,struct,gzip,time,json
import numpy as np
F=np.float32
def V(*a):return np.array(a,float)
def hexc(h):c=np.array([int(h[i:i+2],16)/255 for i in(0,2,4)]);return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def smooth(a,b,x):t=np.clip((np.asarray(x,float)-a)/(b-a),0,1);return t*t*(3-2*t)
def RY(d):a=math.radians(d);c,s=math.cos(a),math.sin(a);return np.array([[c,0,s],[0,1,0],[-s,0,c]])
def RX(d):a=math.radians(d);c,s=math.cos(a),math.sin(a);return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def RZ(d):a=math.radians(d);c,s=math.cos(a),math.sin(a);return np.array([[c,-s,0],[s,c,0],[0,0,1]])
def unit(v):v=np.asarray(v,float);return v/max(np.linalg.norm(v),1e-9)
# ---------------------------------------------------------------- value noise
_T=np.random.default_rng(5).uniform(0,1,(64,64,64)).astype(F)
def noise(p):
    p=np.asarray(p,F);i=np.floor(p).astype(np.int64);f=p-i;f=f*f*(3-2*f);r=0
    for a in(0,1):
        for b in(0,1):
            for c in(0,1):r=r+_T[(i[...,0]+a)&63,(i[...,1]+b)&63,(i[...,2]+c)&63]*(f[...,0] if a else 1-f[...,0])*(f[...,1] if b else 1-f[...,1])*(f[...,2] if c else 1-f[...,2])
    return r
_L=_T.astype(float).tolist()
def noise1(x,y,z):                                                               # the same for one point, without arrays
    i,j,k=math.floor(x),math.floor(y),math.floor(z);a,b,c=x-i,y-j,z-k;a*=a*(3-2*a);b*=b*(3-2*b);c*=c*(3-2*c);i&=63;j&=63;k&=63;P,Q=_L[i],_L[(i+1)&63];j1,k1=(j+1)&63,(k+1)&63
    u=P[j][k]*(1-c)+P[j][k1]*c;v=P[j1][k]*(1-c)+P[j1][k1]*c;w=Q[j][k]*(1-c)+Q[j][k1]*c;t=Q[j1][k]*(1-c)+Q[j1][k1]*c;return (u*(1-b)+v*b)*(1-a)+(w*(1-b)+t*b)*a
def n3(p,s=.3,o=3):
    x,y,z=float(p[0])*s,float(p[1])*s,float(p[2])*s;a,r,t=1.,0.,0.
    for k in range(o):q=k*17.3;r+=a*noise1(x+q,y+q,z+q);t+=a;a*=.5;x*=2.03;y*=2.03;z*=2.03
    return r/t
def sm(a,b,x):t=min(1.,max(0.,(x-a)/(b-a)));return t*t*(3-2*t)
class Grid:                                                                      # a slow surface remembered on a net, for single questions
    def __init__(s,f,x0,x1,z0,z1,d):
        s.x0,s.z0,s.d=x0,z0,d;X,Z=np.meshgrid(np.arange(x0,x1+d,d),np.arange(z0,z1+d,d));s.v=f(X,Z).astype(float).tolist();s.n,s.m=len(s.v[0])-2,len(s.v)-2
    def __call__(s,x,z):
        u=min(max((x-s.x0)/s.d,0),s.n);v=min(max((z-s.z0)/s.d,0),s.m);i,j=int(u),int(v);a,b=u-i,v-j;A,B=s.v[j],s.v[j+1];return (A[i]*(1-a)+A[i+1]*a)*(1-b)+(B[i]*(1-a)+B[i+1]*a)*b
def fbm(p,o=4,g=.5,l=2.03):
    p=np.asarray(p,F);a,r,s=1,0,0
    for k in range(o):r=r+a*noise(p+k*17.3);s+=a;a*=g;p=p*l
    return r/s
def fb2(x,z,s=1,o=4,y=0.):x,z=np.broadcast_arrays(np.asarray(x,F),np.asarray(z,F));return fbm(np.stack([x*s,np.full_like(x,y),z*s],-1),o)
def ridge(x,z,s,o=5,y=0.):
    x,z=np.broadcast_arrays(np.asarray(x,F),np.asarray(z,F));p=np.stack([x*s,np.full_like(x,y),z*s],-1);a,r,t,w=1,0,0,1
    for k in range(o):v=(1-np.abs(noise(p+k*11.7)*2-1))**2*w;r=r+a*v;t+=a;w=np.clip(v*1.6,0,1);a*=.5;p=p*2.07
    return r/t
def path_d(X,Z,pts):
    P=np.asarray(pts,float);D=np.full(np.shape(X),99.);H=np.zeros(np.shape(X))
    for a,b in zip(P[:-1],P[1:]):
        d=b-a;t=np.clip(((X-a[0])*d[0]+(Z-a[2])*d[2])/(d[0]**2+d[2]**2),0,1);q=np.hypot(X-a[0]-d[0]*t,Z-a[2]-d[2]*t);k=q<D;D=np.where(k,q,D);H=np.where(k,a[1]+d[1]*t,H)
    return D,H
def curve(pts,n=8):
    P=np.asarray(pts,float);P=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]);o=[]
    for i in range(1,len(P)-2):
        for k in range(n):t=k/n;o.append(.5*((2*P[i])+(-P[i-1]+P[i+1])*t+(2*P[i-1]-5*P[i]+4*P[i+1]-P[i+2])*t*t+(-P[i-1]+3*P[i]-3*P[i+1]+P[i+2])*t**3))
    return np.array(o+[P[-2]])
# ---------------------------------------------------------------- a worn block, as a template per subdivision
_B={}
FACES={'x':(0,-1),'X':(0,1),'y':(1,-1),'Y':(1,1),'z':(2,-1),'Z':(2,1)}
def template(nx,ny,nz,omit=''):
    k=(nx,ny,nz,omit)
    if k in _B:return _B[k]
    N=(nx,ny,nz);S,I,Nn,Tr,grid=[],[],[],[],{}                                   # S: -1..1 position, I: how the bevel pulls each axis in
    for nm,(ax,sg) in FACES.items():
        if nm in omit:continue
        u,v=[(1,2),(2,0),(0,1)][ax];g=np.empty((N[u]+1,N[v]+1),int)
        for i in range(N[u]+1):
            for j in range(N[v]+1):
                s=[0]*3;s[ax]=sg;s[u]=-1+2*i/N[u];s[v]=-1+2*j/N[v];e=[0]*3;n=[0]*3;n[ax]=sg
                for w,q,m in((u,i,N[u]),(v,j,N[v])):
                    if q in(0,m):e[w]=-1 if q==0 else 1;n[w]=.38*e[w]
                g[i,j]=len(S);S.append(s);I.append(e);Nn.append(n)
        for i in range(N[u]):
            for j in range(N[v]):a,b,c,d=g[i,j],g[i+1,j],g[i+1,j+1],g[i,j+1];Tr+=[(a,b,c),(a,c,d)] if sg>0 else [(a,c,b),(a,d,c)]
        grid[nm]=(g,ax,u,v)
    def side(nm,ax,sg,at=None):                                                  # the row of face nm that lies along the edge towards (ax,sg)
        g,a,u,v=grid[nm];q=0 if sg<0 else -1;return g[q,:] if u==ax else g[:,q]
    P=np.array(S,float);names=list(grid);NN=np.array(Nn,float)
    def face(a,b,c):
        n=np.cross(P[b]*.97-P[a]*.97,P[c]-P[a]);T=[a,b,c];return T
    q=P-np.array(I,float)*.1
    def put(a,b,c):
        n=np.cross(q[b]-q[a],q[c]-q[a]);o=NN[a]+NN[b]+NN[c]
        if np.linalg.norm(n)>1e-9:Tr.append((a,b,c) if n@o>0 else (a,c,b))
    for i,a in enumerate(names):
        for b in names[i+1:]:
            (xa,sa),(xb,sb)=FACES[a],FACES[b]
            if xa==xb:continue
            r,t=side(a,xb,sb),side(b,xa,sa)
            for k_ in range(len(r)-1):put(r[k_],r[k_+1],t[k_+1]);put(r[k_],t[k_+1],t[k_])
    for sx in'xX':
        for sy in'yY':
            for sz in'zZ':
                if sx in grid and sy in grid and sz in grid:
                    c=[]
                    for nm in(sx,sy,sz):
                        g,a,u,v=grid[nm];sg=[FACES[sx][1],FACES[sy][1],FACES[sz][1]];c.append(g[0 if sg[u]<0 else -1,0 if sg[v]<0 else -1])
                    put(*c)
    _B[k]=(np.array(S,F),np.array(I,F),np.array(Nn,F),np.array(Tr,np.int32));return _B[k]
# ---------------------------------------------------------------- one place
class Place:
    def __init__(s,name,seed=1):s.name=name;s.r=np.random.default_rng(seed);s.m={};s.blocks={};s.boxes=[];s.tris=[];s.plants={};s.probes=[];s.meta={};s.hidden=[];s.glow=[];s.t=time.time()
    def raw(s,mat,p,n,t,data=None,light=None):                                    # data: (k,4) bytes-like 0..1, what the material reads
        p=np.asarray(p,F).reshape(-1,3);n=np.asarray(n,F).reshape(-1,3);t=np.asarray(t,np.int32).reshape(-1,3);d=np.zeros((len(p),4),F)
        if data is not None:d[:]=data
        else:d[:]=(.5,.5,0,0)
        s.m.setdefault(mat,[]).append((p,n,t,d))
    def sheet(s,mat,P,data=None,flip=False,wrap=False,split=False):               # a grid of points (a,b,3)
        P=np.asarray(P,float);a,b=P.shape[:2];du=np.gradient(P,axis=0);dv=np.gradient(P,axis=1)
        if wrap:dv=(np.roll(P,-1,1)-np.roll(P,1,1));dv[:,0]=P[:,1]-P[:,-2];dv[:,-1]=dv[:,0]
        n=np.cross(dv,du);l_=np.linalg.norm(n,axis=2,keepdims=True);n/=np.maximum(l_,1e-9)
        for e_,o_ in((0,1),(-1,-2)):                                                 # a row that is one point (a pole) looks where its neighbours look
            if a>2 and l_[e_].max()<1e-7:n[e_]=unit(n[o_].mean(0))
        i=np.arange(a*b).reshape(a,b);A,B,C,D=i[:-1,:-1].ravel(),i[1:,:-1].ravel(),i[1:,1:].ravel(),i[:-1,1:].ravel();t=np.concatenate([np.stack([A,C,B],1),np.stack([A,D,C],1)])
        if flip:n=-n;t=t[:,::-1]
        d=None if data is None else np.broadcast_to(np.asarray(data,F),(a,b,4)).reshape(-1,4)
        s.raw(mat,P.reshape(-1,3),n.reshape(-1,3),t,d);return t
    # size, centre, turn; tint .5 = as it is; moss and stain 0..1
    def block(s,mat,at,size,R=None,bevel=.035,tint=None,warm=None,moss=0.,stain=0.,cell=.95,omit='',rough=0.,taper=None):
        sx,sy,sz=size;n=tuple(int(min(6,max(1,round(x/cell)))) for x in(sx,sy,sz));r=s.r
        s.blocks.setdefault((mat,n,omit),[]).append((np.asarray(at,F),np.array((sx,sy,sz),F)*.5,np.eye(3,dtype=F) if R is None else np.asarray(R,F),min(bevel,.45*min(size)),r.uniform(.36,.64) if tint is None else tint,r.uniform(.3,.7) if warm is None else warm,moss,stain,rough,(1,1) if taper is None else taper))
    def solid(s,lo,hi,yaw=0,R=None,at=None,step=False):                           # what stops feet and camera
        lo,hi=np.minimum(lo,hi),np.maximum(lo,hi);c=(np.asarray(lo,float)+hi)/2
        if R is None:R=RY(yaw)
        s.boxes.append((c if at is None else np.asarray(at,float),np.asarray(hi,float)-lo,np.asarray(R,float),step))
    def solidb(s,at,size,R=None,step=False):s.boxes.append((np.asarray(at,float),np.asarray(size,float),np.eye(3) if R is None else np.asarray(R,float),step))
    def fence(s,pts,high=7.,thick=1.2):                                           # stops who walks, not the camera
        for a,b in zip(pts[:-1],pts[1:]):a,b=np.asarray(a,float),np.asarray(b,float);d=b-a;L=math.hypot(d[0],d[2]);s.boxes.append(((a+b)/2+V(0,high/2-2,0),V(thick,high,L+thick),RY(math.degrees(math.atan2(d[0],d[2]))),True))
    def solidt(s,p,t):s.tris.append(np.asarray(p,F).reshape(-1,3)[np.asarray(t).reshape(-1,3)].reshape(-1,3))
    def plant(s,kind,at,size=1.,yaw=None,R=None,tint=.5):
        yaw=s.r.uniform(0,360) if yaw is None else yaw;M=(RY(yaw) if R is None else np.asarray(R))*(np.asarray(size,float) if np.ndim(size) else float(size));s.plants.setdefault(kind,[]).append((np.asarray(at,float),M,tint))
    def finish(s):
        for (mat,n,omit),L in s.blocks.items():
            S,I,Nn,T=template(*n,omit);k,q=len(L),len(S);at=np.stack([b[0] for b in L]);h=np.stack([b[1] for b in L]);R=np.stack([b[2] for b in L]);bv=np.array([b[3] for b in L],F);par=np.array([b[4:9] for b in L],F);tp=np.array([b[9] for b in L],F)
            p=S[None]*h[:,None]-I[None]*bv[:,None,None];up=(S[:,1]*.5+.5)[None];p[...,0]*=1+(tp[:,0:1]-1)*up;p[...,2]*=1+(tp[:,1:2]-1)*up
            w=np.einsum('kij,kqj->kqi',R,p)+at[:,None];nn=np.einsum('kij,qj->kqi',R,Nn);rg=par[:,4]
            j=np.stack([noise(w*1.9+c*23.1) for c in range(3)],-1)-.5;j2=np.stack([noise(w*.55+c*13.7+7) for c in range(3)],-1)-.5;w=w+j*(.028+rg[:,None,None]*.5)+j2*(.03+rg[:,None,None]*.9)
            if rg.max()>.02:nn=nn+j*rg[:,None,None]*2.2
            nn/=np.linalg.norm(nn,axis=2,keepdims=True);d=np.zeros((k,q,4),F);d[...,0]=par[:,0:1];d[...,1]=par[:,1:2];d[...,2]=par[:,2:3];d[...,3]=par[:,3:4]
            s.raw(mat,w.reshape(-1,3),nn.reshape(-1,3),(T[None]+(np.arange(k)*q)[:,None,None]).reshape(-1,3),d.reshape(-1,4))
        s.blocks={}
        for m in s.m:
            L=s.m[m];o=np.cumsum([0]+[len(x[0]) for x in L]);s.m[m]=[(np.concatenate([x[0] for x in L]),np.concatenate([x[1] for x in L]),np.concatenate([x[2]+a for x,a in zip(L,o)]),np.concatenate([x[3] for x in L]))]
        print('MADE',s.name,{m:(len(x[0][0]),len(x[0][2])) for m,x in s.m.items()},'boxes',len(s.boxes),'plants',{k:len(v) for k,v in s.plants.items()},f'{time.time()-s.t:.0f}s',flush=True)
    # ---------------------------------------------------------------- masonry
    def wall(s,a,b,y0,y1,thick=1.,course=.62,length=1.35,holes=(),mat='stone',top=None,moss=None,both=False,keep=None,solid=True,inner=1,ring=True,dress=.55):
        """From a to b (x,z); the visible side is on the left hand when looking from a to b (inner=-1: the right one).
        holes: (centre along, width, sill, spring, arch?)"""
        a,b=np.asarray(a,float),np.asarray(b,float);L=np.linalg.norm(b-a);d=(b-a)/L;nrm=np.array((d[1],-d[0]))*inner;yaw=math.degrees(math.atan2(-d[1],d[0]));R=RY(yaw);r=s.r;n=max(1,round((y1-y0)/course));ch=(y1-y0)/n
        P=lambda u,y,o:V(a[0]+d[0]*u+nrm[0]*o,y,a[1]+d[1]*u+nrm[1]*o)
        omit='' if both else ('Z' if (R@V(0,0,1))@V(nrm[0],0,nrm[1])<0 else 'z')
        for i in range(n):
            y=y0+(i+.5)*ch;u=-r.uniform(0,length) if i%2 else -length*r.uniform(.3,.6)
            while u<L:
                w=length*r.uniform(.62,1.35);q0,q1=max(u,0),min(u+w,L);u+=w
                if q1-q0<.12:continue
                segs=[(q0,q1)]
                for c,hw,sill,spr,arch in holes:
                    if y<sill:continue
                    half=hw/2
                    if y>spr:
                        if not arch:continue
                        half=half**2-(y-spr)**2
                        if half<=0:continue
                        half=math.sqrt(half)
                    half+=dress*(.5 if y<=spr else .8);segs=[z for (e,f) in segs for z in((e,min(f,c-half)),(max(e,c+half),f)) if z[1]-z[0]>.14]
                for e,f in segs:
                    m=(e+f)/2
                    if top is not None and y>top(m):continue
                    if keep is not None and not keep(P(m,y,0)):continue
                    o=r.normal(0,.018)+(.05 if r.random()<.06 else 0);mo=0 if moss is None else moss(P(m,y,0));s.block(mat,P(m,y,o),(f-e-.012,ch-.012,thick),R,bevel=r.uniform(.02,.05),omit=omit if (top is None or y<top(m)-ch*1.3) else omit,moss=mo)
        for c,hw,sill,spr,arch in holes:
            hw_=hw/2
            if ring and arch:s.arch(P(c,spr,0),R,hw_,thick+.16,.72,mat,omit='' if both else '')
            k=max(1,round((spr-sill)/.85))
            for e in(-1,1):
                for i in range(k):y=sill+(i+.5)*(spr-sill)/k;s.block(mat,P(c+e*(hw_+dress*.5),y,0),(dress+.05*(i%2),(spr-sill)/k-.014,thick+.12),R,bevel=.045)
        if solid:
            T=lambda m:y1 if top is None else min(y1,top(m));cuts=sorted((c-hw/2,c+hw/2,sill,spr+(hw/2*.93 if arch else 0)) for c,hw,sill,spr,arch in holes);u=0
            for e,f,lo,hi in cuts+[(L,L,0,0)]:
                if e>u:
                    k=max(1,round((e-u)/6)) if top is not None else 1
                    for i in range(k):x0,x1=u+(e-u)*i/k,u+(e-u)*(i+1)/k;t=T((x0+x1)/2);t>y0+.1 and s.solidb(P((x0+x1)/2,(y0+t)/2,0),(x1-x0,t-y0,thick),R)
                if f>e:
                    if lo>y0+.05:s.solidb(P((e+f)/2,(y0+lo)/2,0),(f-e,lo-y0,thick),R)
                    t=T((e+f)/2)
                    if t>hi+.1:s.solidb(P((e+f)/2,(hi+t)/2,0),(f-e,t-hi,thick),R)
                u=max(u,f)
    def arch(s,c,R,r0,depth,h=.7,mat='stone',a0=0,a1=180,keep=None,omit='',key=True,moss=0.):
        """A ring of wedge stones around c in the wall's own plane (x along, y up)."""
        R=np.asarray(R,float);n=max(5,int(round(math.radians(a1-a0)*(r0+h/2)/.78)));n+=(n%2==0)
        for i in range(n):
            t=a0+(a1-a0)*(i+.5)/n;q=math.radians(t);mid=abs(i-n//2)==0 and key;rr=r0+h/2+(.10 if mid else 0);o=R@V(math.cos(q)*rr,math.sin(q)*rr,0);p=np.asarray(c,float)+o
            if keep is not None and not keep(p):continue
            w=math.radians(a1-a0)/n;wi,wo=w*r0,w*(r0+h);s.block(mat,p,(wo*.995,h*(1.28 if mid else 1),depth+(.14 if mid else 0)),R@RZ(t-90),bevel=.04,cell=1.1,taper=(1,1),omit=omit,moss=moss)
    def lathe(s,mat,c,prof,seg=28,flute=0,data=(.5,.5,0,0),depth=.05,a=(0,360),cut=None):
        """prof: (radius, y) from below to above."""
        prof=np.asarray(prof,float);A=np.radians(np.linspace(a[0],a[1],seg*(3 if flute else 1)+1));P=np.empty((len(prof),len(A),3))
        for i,(r,y) in enumerate(prof):
            rr=r-(depth*r*(np.abs(np.sin(A*flute/2))<.45) if flute and 0<i<len(prof)-1 else 0);P[i]=np.stack([c[0]+np.cos(A)*rr,np.full(len(A),c[1]+y),c[2]+np.sin(A)*rr],1)
        P+=(np.stack([noise(P*1.4+k*9.3) for k in range(3)],-1)-.5)*.05;s.sheet(mat,P,data,wrap=(a[1]-a[0]==360),flip=True)
    def ring(s,mat,c,R,r,w,h,seg=40,a=(0,360),data=(.5,.5,0,0)):                  # a flat raised band, for the unknown signs
        A=np.radians(np.linspace(a[0],a[1],seg+1));R=np.asarray(R,float);prof=[(r-w/2,0),(r-w/2+.3*min(w,h),h),(r+w/2-.3*min(w,h),h),(r+w/2,0)];P=np.stack([np.stack([np.cos(A)*q,np.sin(A)*q,np.full(len(A),z)],1)@R.T+np.asarray(c,float) for q,z in prof]);s.sheet(mat,P,data,wrap=a[1]-a[0]==360,flip=True)
    def stroke(s,mat,c,R,p,q,w=.05,h=.04,data=(.5,.5,0,0)):                       # a raised bar between two points of a wall's plane
        R=np.asarray(R,float);p,q=V(*p,0),V(*q,0);d=q-p;L=np.linalg.norm(d)
        if L<1e-4:return
        t=math.degrees(math.atan2(d[1],d[0]));s.block(mat,np.asarray(c,float)+R@((p+q)/2+V(0,0,h*.4)),(L+w*.6,w,h),R@RZ(t),bevel=min(w,h)*.3,tint=data[0],warm=data[1],cell=9,omit='z')
    def sign(s,mat,c,R,size,seed):                                                # one unknown letter: arcs, dots and bars on a small grid
        r=np.random.default_rng(seed);g=lambda i,j:((i-1)*size*.42,(j-1)*size*.42);w=size*.10;D=(.5,.5,0,0);k=r.integers(0,5)
        if k in(0,3):s.ring(mat,c,R,size*.30,w,.035,18,data=D)
        if k in(1,4):a=r.choice((0,90,180,270));s.ring(mat,np.asarray(c)+np.asarray(R)@V(0,size*.05,0),R,size*.36,w,.035,12,(a,a+180),D)
        for _ in range(r.integers(1,4)):
            p=r.integers(0,3,2);q=p+r.choice(([0,1],[1,0],[0,2],[1,1],[1,-1]));q=np.clip(q,0,2)
            if (p!=q).any():s.stroke(mat,c,R,g(*p),g(*q),w,.035,D)
        if r.random()<.6:p=g(*r.integers(0,3,2));s.ring(mat,np.asarray(c)+np.asarray(R)@V(*p,0),R,size*.055,size*.09,.035,8,data=D)
    def frieze(s,a,b,y,h,mat='inlay',back='stone',inner=1,out=.55,seed=3,cell=None,keep=None):
        a,b=np.asarray(a,float),np.asarray(b,float);L=np.linalg.norm(b-a);d=(b-a)/L;nr=np.array((d[1],-d[0]))*inner;yaw=math.degrees(math.atan2(nr[0],nr[1]));R=RY(yaw);cell=cell or h*.95;n=int(L/cell)
        for i in range(n):
            u=(i+.5)*L/n;p=V(a[0]+d[0]*u+nr[0]*out,y,a[1]+d[1]*u+nr[1]*out)
            if keep is not None and not keep(p) or noise1(*(p*.31+3.7))>.66:continue
            s.sign(mat,p,R,h*.62,seed*1000+i%23)
        for e in(-1,1):
            k=max(1,int(L/2.2))
            for i in range(k):
                u=(i+.5)*L/k;p=V(a[0]+d[0]*u+nr[0]*(out-.05),y+e*h*.5,a[1]+d[1]*u+nr[1]*(out-.05))
                if keep is None or keep(p):s.block(back,p,(L/k-.02,.13,.34),RY(yaw),bevel=.04,cell=2.5)
    def steps(s,a,b,w,n,mat='stone',moss=0.,solid=True,under=True,wob=.02,length=1.6,skip=(),lift=0.):
        """A flight from a to b (both on the walking line), n steps."""
        a,b=np.asarray(a,float),np.asarray(b,float);d=b-a;L=math.hypot(d[0],d[2]);yaw=math.degrees(math.atan2(d[0],d[2]));R=RY(yaw);t=L/n
        for i in range(n):
            f=(i+.5)/n;y=a[1]+d[1]*((i+1)/n if d[1]>0 else (i/n if False else (i+1)/n));y=max(a[1]+d[1]*i/n,y) if d[1]<0 else y;k=max(1,round(w/length));c=a+d*f
            for j in range(k):
                if (i,j) in skip:continue
                o=(j+.5)/k*w-w/2;h=abs(d[1]/n)+.34;p=V(c[0],y-h/2,c[2])+R@V(o,0,0);p[1]+=s.r.normal(0,wob*.5);s.block(mat,p,(w/k-.015,h,t+.16),R@RZ(s.r.normal(0,wob*20)),bevel=.05,moss=moss,cell=1.1)
        if solid:
            q=R@V(w/2,0,0);u=V(0,lift,0);P=[a-q+u,a+q+u,b+q+u,b-q+u];s.solidt(P,[(0,1,2),(0,2,3)] if np.cross(P[1]-P[0],P[2]-P[0])[1]>0 else [(0,2,1),(0,3,2)])
    def floor(s,x0,x1,z0,z1,y,mat='stone',cell=1.5,thick=.4,moss=None,keep=None,solid=True,yaw=0,wob=.016,height=None,gap=.014):
        """Great worn flags, rows of different width."""
        r=s.r;z=z0
        while z<z1-.05:
            d=min(cell*r.uniform(.75,1.25),z1-z);d=z1-z if z1-z-d<.5 else d;x=x0-(r.uniform(0,cell*.6))
            while x<x1-.02:
                w=cell*r.uniform(.7,1.6);a,b=max(x,x0),min(x+w,x1)
                if x1-b<.35:b=x1;w=x1-x+1
                x+=w
                if b-a<.1:continue
                p=V((a+b)/2,y,z+d/2);yy=y if height is None else height(p[0],p[2])
                if keep is None or keep(p):s.block(mat,(p[0],yy-thick/2+r.normal(0,wob),p[2]),(b-a-gap,thick,d-gap),RX(r.normal(0,.35))@RZ(r.normal(0,.35)),bevel=r.uniform(.02,.05),moss=0 if moss is None else moss(p),omit='y',cell=1.0)
            z+=d
        if solid:s.solid((x0,y-max(thick,.5),z0),(x1,y,z1))
    def rubble(s,c,rad,n,size=(.3,1.3),h=.9,mat='stone',moss=.3,ground=None,solid=False,flat=.7):
        r=s.r
        for i in range(n):
            q=rad*math.sqrt(r.random());a=r.uniform(0,2*math.pi);x,z=c[0]+math.cos(a)*q,c[2]+math.sin(a)*q;y=(c[1] if ground is None else ground(x,z));k=1-q/rad;e=r.uniform(*size)*(.55+.6*k);y+=h*k*r.uniform(.2,1);R=RY(r.uniform(0,360))@RX(r.normal(0,24))@RZ(r.normal(0,24));z3=(e*r.uniform(.8,1.5),e*r.uniform(.45,.8)*flat/.7,e*r.uniform(.6,1.1));s.block(mat,(x,y+z3[1]*.25,z),z3,R,bevel=.09*e,moss=moss*r.uniform(.3,1.4),rough=.10*e,cell=.5)
            if solid and e>.5:s.solidb((x,y+z3[1]*.25,z),np.array(z3)*.9,R)
    def boulder(s,c,size,mat='rock',seed=None,moss=.2,solid=True,seg=(18,12),yaw=None):
        seed=int(s.r.integers(0,9999)) if seed is None else seed;u=np.linspace(0,2*np.pi,seg[0]+1);v=np.linspace(-np.pi/2,np.pi/2,seg[1]+1);d=np.stack([np.cos(v)[:,None]*np.cos(u),np.repeat(np.sin(v)[:,None],len(u),1),np.cos(v)[:,None]*np.sin(u)],-1)
        rg=np.random.default_rng(seed)
        k=np.ones(d.shape[:2])
        for _ in range(11):n=unit(rg.normal(0,1,3)*V(1,.8,1));h=rg.uniform(.62,.95);q=d@n;k=np.minimum(k,np.where(q>1e-3,h/np.maximum(q,1e-3),9))   # cut by planes: facets, no ball
        k=k*(1+.22*(fbm(d*2.1+seed*1.7,3)-.5));P=d*k[...,None]*np.asarray(size,float)@RY(s.r.uniform(0,360) if yaw is None else yaw).T+np.asarray(c,float);t=s.sheet(mat,P,(s.r.uniform(.4,.6),.5,moss,0),wrap=True,flip=True)
        if solid:q=P[::2,::2];i=np.arange(q.shape[0]*q.shape[1]).reshape(q.shape[:2]);A,B,C,D=i[:-1,:-1].ravel(),i[1:,:-1].ravel(),i[1:,1:].ravel(),i[:-1,1:].ravel();s.solidt(q.reshape(-1,3),np.concatenate([np.stack([A,B,C],1),np.stack([A,C,D],1)]))
    def relief(s,mat,h,x,z,paint,hole=None,solid=None,eps=.25):
        """A height field on the crossing lines x,z; paint(x,z,y,ny) -> four channels."""
        X,Z=np.meshgrid(np.asarray(x,float),np.asarray(z,float));Y=h(X,Z);n=np.stack([h(X-eps,Z)-h(X+eps,Z),np.full_like(X,2*eps),h(X,Z-eps)-h(X,Z+eps)],-1);n/=np.linalg.norm(n,axis=2,keepdims=True);d=np.asarray(paint(X,Z,Y,n[...,1]),F);a,b=X.shape;i=np.arange(a*b).reshape(a,b);A,B,C,D=i[:-1,:-1],i[:-1,1:],i[1:,1:],i[1:,:-1]
        t=np.concatenate([np.stack([A,C,B],-1).reshape(-1,3),np.stack([A,D,C],-1).reshape(-1,3)]);P=np.stack([X,Y,Z],-1).reshape(-1,3)
        if hole is not None:c=P[t].mean(1);t=t[~hole(c[:,0],c[:,2])]
        u=np.unique(t);m=np.zeros(len(P),np.int32);m[u]=np.arange(len(u));t=m[t];s.raw(mat,P[u],n.reshape(-1,3)[u],t,d.reshape(-1,4)[u])
        if solid is not None:c=P[u][t].mean(1);k=solid(c[:,0],c[:,2]);s.solidt(P[u],t[k])
    def rails(s,pts,gauge=1.067,y=None,sleepers=True,rust=.6,lost=None,tie=.62):
        """Along a polyline of points on the top of the rails."""
        P=np.asarray(pts,float);seg=np.linalg.norm(np.diff(P,axis=0),axis=1);L=np.r_[0,np.cumsum(seg)];n=max(2,int(L[-1]/1.1));at=lambda u:np.stack([np.interp(u,L,P[:,k]) for k in range(3)],-1);u=np.linspace(0,L[-1],n);C=at(u);D=np.gradient(C,axis=0);D/=np.linalg.norm(D,axis=1,keepdims=True);S=np.cross(D,V(0,1,0));S/=np.linalg.norm(S,axis=1,keepdims=True)
        prof=np.array([(-.065,-.15),(-.065,-.137),(-.011,-.118),(-.011,-.045),(-.034,-.034),(-.034,-.004),(-.027,0),(.027,0),(.034,-.004),(.034,-.034),(.011,-.045),(.011,-.118),(.065,-.137),(.065,-.15)])
        for e in(-1,1):
            G=C+S*e*(gauge/2+.03);Q=np.stack([G+S*a+V(0,1,0)*b for a,b in prof],1);s.sheet('iron',Q,(.5,rust,0,0),flip=False)
        if sleepers:
            k=int(L[-1]/tie)
            for i in range(k):
                v=(i+.5)*tie+s.r.normal(0,.03);p=at(v);q=at(min(v+.3,L[-1]))-at(max(v-.3,0))
                if lost is not None and lost(p):continue
                R=RY(math.degrees(math.atan2(q[0],q[2]))+s.r.normal(0,1.6));s.block('wood',p+V(0,-.235,0),(2.05+s.r.normal(0,.05),.17,.23),R,bevel=.02,cell=.7,tint=s.r.uniform(.3,.6),moss=s.r.uniform(0,.5))
    def npz(s,path,R,at,mat='paint',scale=1.,skip=(),glass='glass',near=True):    # the film's carriage and its passenger
        d=np.load(path);R=np.asarray(R,float);k=0
        while f'{k}p' in d.files:
            ro,em,gl,mt=d[f'{k}m'];p=d[f'{k}p']@R.T*scale+np.asarray(at,float);n=d[f'{k}n']@R.T;c=np.clip(d[f'{k}c'],0,1);D=np.c_[np.sqrt(c),np.full(len(c),min(1,em/4))];m=glass if gl>.5 else mat+('_metal' if mt>.5 else '')+('_gloss' if ro<.32 and mt<=.5 else '');s.raw(m,p,n,d[f'{k}t'],D);k+=1
    def train(s,folder,cx,cz,door):                                               # as it came: three carriages and one sleeper
        import os
        TR=RY(90);f=lambda n:os.path.join(folder,n)
        for n,z in(('car_full.npz',0),('cab.npz',0),('car_light.npz',18.5),('car_light.npz',37.)):s.npz(f(n),TR,(cx,0,cz+z))
        s.npz(f('sleeper.npz'),TR@RY(180),V(cx,0,cz)+TR@V(-.62,0,1.05))
        for k in range(3):
            z=cz+18.5*k;s.solid((cx-1.45,-.95,z-9.3),(cx+1.45,0,z+9.3));s.solid((cx-1.45,2.3,z-9.3),(cx+1.45,2.9,z+9.3));s.solid((cx-1.45,0,z-9.3),(cx-1.34,2.3,z+9.3))
            if k:s.solid((cx+1.34,0,z-9.3),(cx+1.45,2.3,z+9.3));continue
            s.solid((cx+1.34,0,z-9.3),(cx+1.45,2.3,door-.62));s.solid((cx+1.34,0,door+.62),(cx+1.45,2.3,z+9.3));s.solid((cx+1.34,1.95,door-.7),(cx+1.45,2.3,door+.7));s.solid((cx-1.4,0,z-9.9),(cx+1.4,2.5,z-8.85));s.solid((cx-1.4,0,z+8.85),(cx+1.4,2.5,z+9.3))
            for a,b in((-8.9,-7.26),(-5.94,-2.86),(-1.54,1.54),(2.86,5.94),(7.26,8.9)):
                for e in(-1,1):s.solid((cx+e*.86,0,z+a+.05),(cx+e*1.36,.44,z+b-.05))
    # ---------------------------------------------------------------- light
    def bake(s,sun,sun_power=3.2,sky=((.30,.50,.80),(.72,.80,.84)),samples=160,albedo=None,shade=(),lamps=3.,skip=('glass','far'),bounce=1.):
        """Cycles looks out of every corner of every stone: how much sky it sees, and how much sunlight comes back from the others."""
        import bpy
        T0=time.time();sc=bpy.context.scene
        for o in list(bpy.data.objects):bpy.data.objects.remove(o)
        sc.render.engine='CYCLES';cy=sc.cycles;cy.samples=samples;cy.max_bounces=5;cy.diffuse_bounces=5;cy.use_adaptive_sampling=False;cy.use_denoising=False;cy.sample_clamp_indirect=4
        pr=bpy.context.preferences.addons['cycles'].preferences
        for t in('OPTIX','CUDA'):
            try:pr.compute_device_type=t;pr.get_devices();[setattr(d,'use',d.type==t) for d in pr.devices];cy.device='GPU';break
            except Exception as e:print('no',t,e)
        base=dict(stone=(.56,.50,.40),rock=(.36,.33,.27),ground=(.16,.17,.07),iron=(.16,.10,.07),wood=(.14,.11,.08),inlay=(.10,.34,.33),gold=(.6,.45,.2),bed=(.22,.2,.15));base.update(albedo or {})
        mats=[m for m in s.m if m not in skip];P,Tr,C,E_=[],[],[],[];o=0
        for m in mats:
            p,n,t,d=s.m[m][0];P.append(p);Tr.append(t+o);o+=len(p)
            if m.startswith('paint'):c=d[:,:3]**2;e=d[:,3]*lamps
            else:c=np.repeat(np.array(base.get(m,(.4,.4,.4)),F)[None],len(p),0);c=c*(.7+.6*d[:,0:1]) if m!='ground' else c;c=c*(1-d[:,2:3]*.5)+np.array((.10,.15,.04),F)*d[:,2:3]*.5 if m in('stone','rock') else c;e=np.zeros(len(p),F)
            C.append(c);E_.append(e)
        # flat spots that only remember the light: plants and places where somebody may stand
        pl=[(k,i) for k in s.plants for i in range(len(s.plants[k]))];pp=np.array([s.plants[k][i][0] for k,i in pl],F).reshape(-1,3);pb=np.array(s.probes,F).reshape(-1,3);up=np.array([11.*np.cbrt(abs(np.linalg.det(s.plants[k][i][1]))) if k.startswith('tree') else .25 for k,i in pl],F);pp=pp+np.stack([up*0,up,up*0],1) if len(pp) else pp;spots=np.concatenate([pp,pb]);z=.012
        if len(spots):P.append((spots[:,None]+np.array([(-z,0,-z),(0,0,z),(z,0,-z)],F)[None]).reshape(-1,3));Tr.append(np.arange(len(spots)*3).reshape(-1,3)+o);C.append(np.full((len(spots)*3,3),.3,F));E_.append(np.zeros(len(spots)*3,F))
        P,Tr,C,E_=np.concatenate(P),np.concatenate(Tr),np.concatenate(C),np.concatenate(E_);N0=np.concatenate([s.m[m][0][1] for m in mats]+([np.tile(np.array((0,1,0),F),(len(spots)*3,1))] if len(spots) else []))
        B=np.stack([P[:,0],-P[:,2],P[:,1]],1)+np.stack([N0[:,0],-N0[:,2],N0[:,1]],1)*.012;me=bpy.data.meshes.new('all');me.vertices.add(len(B));me.vertices.foreach_set('co',B.astype(F).ravel());me.loops.add(Tr.size);me.loops.foreach_set('vertex_index',Tr.astype(np.int32).ravel());me.polygons.add(len(Tr));me.polygons.foreach_set('loop_start',np.arange(len(Tr),dtype=np.int32)*3);me.update(calc_edges=True)
        me.polygons.foreach_set('use_smooth',np.ones(len(Tr),bool));me.normals_split_custom_set_from_vertices(np.stack([N0[:,0],-N0[:,2],N0[:,1]],1).tolist())
        al=me.attributes.new('alb','FLOAT_COLOR','POINT');al.data.foreach_set('color',np.c_[C,np.ones(len(C))].astype(F).ravel());em=me.attributes.new('emi','FLOAT','POINT');em.data.foreach_set('value',E_.astype(F));bk=me.color_attributes.new('bake','FLOAT_COLOR','POINT');me.color_attributes.active_color=bk
        ob=bpy.data.objects.new('all',me);sc.collection.objects.link(ob);mt=bpy.data.materials.new('m');mt.use_nodes=True;Nd,Lk=mt.node_tree.nodes,mt.node_tree.links;Nd.clear();out=Nd.new('ShaderNodeOutputMaterial');df=Nd.new('ShaderNodeBsdfDiffuse');a=Nd.new('ShaderNodeAttribute');a.attribute_name='alb';Lk.new(a.outputs['Color'],df.inputs['Color']);ee=Nd.new('ShaderNodeEmission');ae=Nd.new('ShaderNodeAttribute');ae.attribute_name='emi';ee.inputs['Color'].default_value=(1,.93,.80,1);Lk.new(ae.outputs['Fac'],ee.inputs['Strength']);ad=Nd.new('ShaderNodeAddShader');Lk.new(df.outputs[0],ad.inputs[0]);Lk.new(ee.outputs[0],ad.inputs[1]);Lk.new(ad.outputs[0],out.inputs[0]);me.materials.append(mt)
        # crowns of trees as soft half-open balls
        if len(shade):
            sm=bpy.data.materials.new('leaf');sm.use_nodes=True;Ns,Ls=sm.node_tree.nodes,sm.node_tree.links;Ns.clear();so=Ns.new('ShaderNodeOutputMaterial');sd=Ns.new('ShaderNodeBsdfDiffuse');sd.inputs['Color'].default_value=(.09,.15,.03,1);st=Ns.new('ShaderNodeBsdfTransparent');mx=Ns.new('ShaderNodeMixShader');mx.inputs[0].default_value=.55;Ls.new(st.outputs[0],mx.inputs[1]);Ls.new(sd.outputs[0],mx.inputs[2]);Ls.new(mx.outputs[0],so.inputs[0]);import bmesh;bm=bmesh.new();bmesh.ops.create_icosphere(bm,subdivisions=2,radius=1);bl=bpy.data.meshes.new('ball');bm.to_mesh(bl);bm.free();bl.materials.append(sm)
            for c,r in shade:b=bpy.data.objects.new('b',bl);b.location=(c[0],-c[2],c[1]);b.scale=(r[0],r[2],r[1]) if np.ndim(r) else (r,)*3;sc.collection.objects.link(b)
        w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;Wn,Wl=w.node_tree.nodes,w.node_tree.links;bg=Wn['Background'];tc=Wn.new('ShaderNodeTexCoord');sp=Wn.new('ShaderNodeSeparateXYZ');rp=Wn.new('ShaderNodeValToRGB');Wl.new(tc.outputs['Generated'],sp.inputs[0]);Wl.new(sp.outputs[2],rp.inputs[0]);rp.color_ramp.elements[0].color=(*sky[1],1);rp.color_ramp.elements[1].color=(*sky[0],1);Wl.new(rp.outputs[0],bg.inputs[0])
        sl=bpy.data.lights.new('sun','SUN');sl.energy=sun_power*math.pi;sl.color=(1,.93,.80);sl.angle=.02;so=bpy.data.objects.new('sun',sl);sc.collection.objects.link(so);from mathutils import Vector;so.rotation_euler=Vector((sun[0],-sun[2],sun[1])).to_track_quat('Z','Y').to_euler()
        bpy.context.view_layer.objects.active=ob;ob.select_set(True);b=sc.render.bake;b.target='VERTEX_COLORS';b.use_pass_color=False;b.margin=0;res=[];print(f'  ready to light {len(P)} points {time.time()-T0:.0f}s',flush=True)
        for k,(w_,s_,dr) in enumerate(((1,0,True),(0,1,False),(0,1,True))):
            bg.inputs[1].default_value=w_;so.hide_render=not s_;b.use_pass_direct=dr;b.use_pass_indirect=k<2;cy.samples=samples if k<2 else 8
            if k:ee.inputs['Color'].default_value=(0,0,0,1)
            bpy.ops.object.bake(type='DIFFUSE',save_mode='INTERNAL');q=np.empty(len(P)*4,F);bk=me.color_attributes['bake'];bk.data.foreach_get('color',q);res.append(q.reshape(-1,4)[:,:3].copy());print(f'  light {k} mean {res[-1].mean():.3f} {time.time()-T0:.0f}s',flush=True)
        L=res[0]+res[1]*bounce+np.array((.017,.020,.022),F);L=s.soften(P,N0,Tr,L);L=L+s.glows(P,N0);cs=np.maximum(N0@np.asarray(sun,F),.06);vis=np.clip(res[2][:,1]/(sun_power*.93*cs),0,1);s.light={};s.vis={};o=0
        for m in mats:k=len(s.m[m][0][0]);s.light[m]=L[o:o+k];s.vis[m]=vis[o:o+k];o+=k
        q=L[o:].reshape(-1,3,3).mean(1);s.spot=q;s.plights=q[:len(pp)];s.probe_light=q[len(pp):]
    def glows(s,P,N):                                                            # weak light that finds its way in through cracks: (low corner, high corner, colour)
        g=np.zeros((len(P),3),F)
        for lo,hi,c in s.glow:
            lo,hi=np.asarray(lo,F),np.asarray(hi,F);k=np.clip(np.minimum(P-lo,hi-P).min(1)/1.0+.5,0,1);g+=(k*(.75+.25*N[:,1]))[:,None]*np.asarray(c,F)
        return g
    def soften(s,P,N,T,L):
        """Corners buried in a neighbour are black: they take the light of their own stone; then the grain of the rays is smoothed."""
        L=np.maximum(L,0);n=len(P);lab=np.arange(n)
        for _ in range(12):
            m=np.minimum(lab[T[:,0]],np.minimum(lab[T[:,1]],lab[T[:,2]]));q=lab.copy()
            for k in range(3):np.minimum.at(q,T[:,k],m)
            if (q==lab).all():break
            lab=q
        g=np.argmax(np.abs(N),1)*2+(np.take_along_axis(N,np.argmax(np.abs(N),1)[:,None],1)[:,0]>0);y=L@np.array((.3,.6,.1),F)
        def mean(key,w,val):
            _,i=np.unique(key,axis=0,return_inverse=True);i=i.ravel();k=i.max()+1;sw=np.bincount(i,w,k)+1e-9;return np.stack([np.bincount(i,w*val[:,c],k)/sw for c in range(3)],1)[i]
        big=np.bincount(lab,minlength=n)[lab]>400;cl=np.floor(P/1.6).astype(np.int64);key=np.stack([np.where(big,-1,lab),g,np.where(big,cl[:,0],0),np.where(big,cl[:,1],0),np.where(big,cl[:,2],0)],1)
        A=mean(key,y+1e-4,L);L=np.maximum(L,A*.42)
        c=np.floor(P/1.5).astype(np.int64);L=np.maximum(L,mean(np.c_[c,g],y+1e-4,L)*.45)                       # and never much darker than the wall they stand in
        L=np.minimum(L,mean(np.c_[c,g],np.ones(n),L)*1.45)                              # a joint that looks out through the wall does not shine
        for sz,sh in((.42,0),(.42,.21)):c=np.floor((P+sh)/sz).astype(np.int64);B=mean(np.c_[c,g],np.ones(n),L);L=L*.5+B*.5
        return L
    # ---------------------------------------------------------------- file
    def save(s,path,chunk=16.,top=4.,mirror_skip=()):
        """ARR1: a small JSON head, then packed meshes cut into cubes so that the game draws only what is seen."""
        H=dict(name=s.name,top=top,meshes=[],plants=[],meta=s.meta);B=bytearray()
        def put(a):o=len(B);B.extend(a.tobytes());return o
        enc=lambda l:np.clip(np.sqrt(np.maximum(l,0)/top)*255+.5,0,255).astype(np.uint8)
        for m,(x,) in s.m.items():
            p,n,t,d=x;vs=s.vis[m] if m in getattr(s,'vis',{}) else np.ones(len(p),F);l=s.light[m] if m in getattr(s,'light',{}) else np.ones((len(p),3),F)*.6;ck=dict(stone=15.,ground=30.,rock=34.,inlay=26.,gold=40.,wood=40.,iron=40.,bed=40.,gravel=40.).get(m,1e5);c=np.floor(p[t].mean(1)/ck+.37).astype(int)
            if m.startswith('paint') or m=='glass':c=np.floor(p[t].mean(1)/np.array((60,60,18.5))).astype(int)
            _,g=np.unique(c,axis=0,return_inverse=True);g=g.ravel()
            for k in range(g.max()+1):
                tt=t[g==k];u,i=np.unique(tt,return_inverse=True);q=p[u];lo,hi=q.min(0),q.max(0);sc=np.maximum(hi-lo,1e-5);H['meshes'].append(dict(m=m,v=len(u),i=tt.size,lo=[float(z) for z in lo],size=[float(z) for z in sc],p=put(np.round((q-lo)/sc*65535).astype('<u2')),n=put(np.clip(np.round(n[u]*127),-127,127).astype(np.int8)),l=put(np.c_[enc(l[u]),(vs[u]*255).astype(np.uint8)]),d=put(np.clip(d[u]*255+.5,0,255).astype(np.uint8)),t=put(i.reshape(-1).astype('<u4'))))
        o=0
        for k,L in s.plants.items():
            a=np.zeros((len(L),16),'<f4')
            for i,(at,M,ti) in enumerate(L):a[i,:3]=at;a[i,3:12]=M.ravel();a[i,12:15]=s.plights[o+i] if hasattr(s,'plights') else .7;a[i,15]=ti
            o+=len(L);H['plants'].append(dict(kind=k,n=len(L),at=put(a)))
        if s.probes:a=np.zeros((len(s.probes),6),'<f4');a[:,:3]=s.probes;a[:,3:]=s.probe_light if hasattr(s,'probe_light') else .7;H['probes']=dict(n=len(a),at=put(a))
        a=np.zeros((len(s.boxes),16),'<f4')
        for i,(c,z,R,st) in enumerate(s.boxes):a[i,:3]=c;a[i,3:6]=z;a[i,6:15]=R.ravel();a[i,15]=st
        H['boxes']=dict(n=len(a),at=put(a));t=np.concatenate(s.tris).astype('<f4') if s.tris else np.zeros((0,3),'<f4');H['tris']=dict(n=len(t),at=put(t));b=s.bed[2].astype('<f4');H['bed']=dict(x=s.bed[0],z=s.bed[1],w=b.shape[1],n=b.size,at=put(b));h=json.dumps(H,separators=(',',':')).encode();h+=b' '*(-len(h)%4)
        with open(path,'wb') as f:f.write(gzip.compress(b'ARR1'+struct.pack('<i',len(h))+h+bytes(B),6))
        import os;print('SAVED',path[-30:],f'{os.path.getsize(path)/1e6:.1f} MB, {sum(x["i"] for x in H["meshes"])//3} triangles, {len(H["meshes"])} pieces, {time.time()-s.t:.0f}s',flush=True)
