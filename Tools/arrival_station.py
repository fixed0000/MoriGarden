"""Variant A, Flooded Station: an immense old hall near the ocean, half full of still water.

blender -b --factory-startup -P Tools/arrival_station.py -- <folder with the carriage> <out file> [quick]
"""
import sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from arrival_kit import *
ARG=sys.argv[sys.argv.index('--')+1:];TRAIN,OUT=ARG[:2];QUICK='quick' in ARG
S=Place('flooded-station',7);r=S.r
WATER=-.95;SUN=unit(V(.26,.734,-.25));SEA=-4.6
CX,CZ=0.,-52.;RR=15.;CO=(-33.,-52.);CR=8.
# ---------- where the vault has fallen in ----------
HOLES=((5.,-14.,8.2,10.5),(8.,20.,5.2,6.5),(-4.,-31.,2.6,2.8))
def open_(p,g=0.):return any(((p[0]-a)/(c+g))**2+((p[2]-b)/(d+g))**2<.72+.62*n3(p,.55) for a,b,c,d in HOLES)
def damp(p):                                                                     # moss: by the water, under the holes, in patches
    k=max(sm(5,0,abs(p[1]-WATER))*.55,max(sm(2.1,.6,math.hypot((p[0]-a+4)/(c+2),(p[2]-b-4)/(d+2))) for a,b,c,d in HOLES));return min(1.,sm(.40,.66,n3(p,.35,4))*(.25+k))
# ================================================================ the nave
W0,Z0,Z1=13.,-36.,36.;PIER=np.arange(-32,33,8.)
# floors
flag=lambda p:damp(p)*.9
S.floor(-6.02,1.02,Z0,Z1,0,cell=1.55,moss=flag)
for x,m in((-6.24,0),(1.26,1)):                                                  # kerbs; at the water some have slid off
    z=Z0
    while z<Z1:
        L=r.uniform(1.5,2.4);b=min(z+L,Z1);drop=m and noise1(3.1,0,z*.21)>.70
        if not drop:S.block('stone',(x,-.24+r.normal(0,.012),(z+b)/2),(.46,.52,b-z-.02),RZ(r.normal(0,.5)),bevel=.055,moss=damp((x,0,z)))
        else:S.block('stone',(x+.9,-1.35,(z+b)/2),(.46,.52,b-z-.02),RZ(-38)@RY(r.normal(0,8)),bevel=.055,moss=.5)
        z=b
S.solid((-6.45,-.6,Z0),(1.5,0,Z1))
for z in np.arange(Z0+1,Z1,2.0):S.block('inlay',(-5.62,-.045,z),(.16,.12,1.86),bevel=.02,cell=3,tint=r.uniform(.4,.6))     # a glazed line along the edge, far older than any railway
S.floor(-W0,-10.66,Z0,Z1,0,cell=1.5,moss=flag);[S.block('stone',(-10.42,-.24,z),(.46,.52,1.98),bevel=.05,moss=damp((-10.4,0,z))) for z in np.arange(Z0+1,Z1,2.)];S.solid((-W0,-.6,Z0),(-10.2,0,Z1))
S.floor(9.96,14.02,Z0,Z1,0,cell=1.45,moss=flag,keep=lambda p:not(-20<p[2]<-7 and p[0]<11.3) and not(11<p[2]<24 and p[0]>12.9));S.solid((9.6,-.6,Z0),(14,0,-20));S.solid((11.3,-.6,-20),(14,0,-7));S.solid((9.6,-.6,-7),(14,0,Z1))
for z in np.arange(Z0+1,Z1,2.):
    if not -20<z<-7:S.block('stone',(9.76,-.24,z),(.44,.52,1.98),bevel=.05,moss=damp((9.7,0,z)))
# pits: the train's own, and the drowned double track
def side(x,z0,z1,y0,y1,inner,m=.3):S.wall((x,z0),(x,z1),y0,y1,.5,.44,1.3,inner=-inner,moss=lambda p:m*n3(p,.5)*1.4,solid=False)
side(-6.72,Z0,Z1,-1.6,-.5,1);side(-9.95,Z0,Z1,-1.6,-.5,-1);side(1.25,Z0,Z1,-2.3,-.5,-1,.7);side(9.85,Z0,Z1,-2.3,-.5,1,.7)
def grit(x0,x1,z0,z1,y,mat,st=.55,data=(.5,.5,0,0),amp=.1,solid=True,flat=()):
    def h(X,Z):
        return y+(fb2(X,Z,.9,4)-.5)*2*amp+(fb2(X,Z,4,2)-.5)*amp*.5
    S.relief(mat,h,np.arange(x0,x1+st*.5,st),np.arange(z0,z1+st*.5,st),lambda X,Z,Y,ny:np.stack([fb2(X,Z,.5,3),fb2(X,Z,.22,3,5.),fb2(X,Z,.3,3,9.),np.zeros_like(X)],-1))
    if solid:S.solid((x0,y-.5,z0),(x1,y,z1))
grit(-10.2,-6.4,-36,62,-1.38,'gravel',.5);grit(1.3,9.9,-42,36,-1.88,'bed',.55,amp=.16)
S.rails([(-8,-1.12,61),(-8,-1.12,-18.4),(-8.05,-1.16,-20.2)],rust=.35);
for x in(3.45,7.35):S.rails([(x,-1.55,36),(x,-1.57,10),(x+.1,-1.62,-8 if x<4 else 4)],rust=1.)
# piers and the engaged columns with their signs
def column(x,z,y0=0,y1=8.35,q=.62,sg=1,full=False,broken=None):
    a=(0,360) if full else ((-100,100) if sg<0 else (80,280));t=y1 if broken is None else broken
    S.block('stone',(x,y0+.17,z),(q*2.9,.34,q*2.9),bevel=.05,moss=.25);S.lathe('stone',(x,y0,z),[(q*1.34,.34),(q*1.40,.44),(q*1.32,.56),(q*1.12,.62),(q*1.06,.70)],24,a=a)
    k=max(3,int((t-y0-1.5)/.95));S.lathe('stone',(x,y0,z),[(q*(1.02-.14*i/k),.70+(t-y0-1.5)*i/k) for i in range(k+1)],20,flute=20,a=a,depth=.045,data=(r.uniform(.45,.6),.5,.06,0))
    if broken is None:
        h=y1-y0-.8;S.lathe('stone',(x,y0,z),[(q*.9,h),(q*1.0,h+.08),(q*.93,h+.15),(q*1.05,h+.34),(q*1.34,h+.58),(q*1.40,h+.66)],24,a=a);S.lathe('inlay',(x,y0,z),[(q*.955,h+.155),(q*1.00,h+.20),(q*1.0,h+.24),(q*.97,h+.27)],24,a=a);S.block('stone',(x,y1-.06,z),(q*3.0,.22,q*3.0),bevel=.04)
    else:S.lathe('stone',(x,y0,z),[(q*.88,t-y0-.8),(q*.6,t-y0-.62+.2),(q*.2,t-y0-.5),(.01,t-y0-.55)],20,a=a)
    S.solidb((x,(y0+t)/2,z),(q*2.1,t-y0,q*2.1))
for z in PIER:
    for sg in(-1,1):
        x=sg*11.55;S.block('stone',(sg*12.2,-.1,z),(1.9,.5,2.7),bevel=.05,moss=.2)
        for i in range(14):y=.35+i*.62;[S.block('stone',(sg*12.1+r.normal(0,.012),y,z+e*.58),(1.55,.605,1.14),bevel=r.uniform(.03,.06),moss=damp((x,y,z))*.5) for e in(-1,1)] if i%2 else S.block('stone',(sg*12.1,y,z),(1.55,.605,2.3),bevel=.045,moss=damp((x,y,z))*.5)
        S.solidb((sg*12.1,4.5,z),(1.6,9,2.35));column(sg*11.05,z,sg=sg);S.block('stone',(sg*11.5,8.76,z),(2.9,.62,2.7),bevel=.09);S.block('stone',(sg*11.35,9.22,z),(3.3,.34,3.0),bevel=.07)
# west: windows high above the train, blind arches below; the side door to the corridor
west=[(36-z,2.9,5.9,7.15,True) for z in np.arange(-28,29,8.)]+[(36+22.,3.4,0,2.9,True)]
S.wall((-W0-.3,Z1),(-W0-.3,Z0),0,9.2,1.3,.66,1.5,holes=west,inner=-1,both=True,moss=lambda p:damp(p)*.6)
for z in np.arange(-28,29,8.):
    if abs(z+22)<3:continue
    c=V(-12.62,2.75,z);R=RY(90)
    for q,w_,m in((1.62,.30,'stone'),(1.20,.14,'inlay'),(.62,.20,'stone')):S.ring(m,c,R,q,w_,.09,44)
    for k in range(12):
        a=k*30;S.sign('inlay' if k%3 else 'gold',c+R@V(math.cos(math.radians(a))*.92,math.sin(math.radians(a))*.92,0),R@RZ(a-90),.30,int(z)+40+k)
S.frieze((-W0-.3,Z1),(-W0-.3,Z0),9.72,.95,inner=-1,out=.72,seed=5,keep=lambda p:not open_(p+V(0,3,0)));S.frieze((W0-.2,Z1),(W0-.2,Z0),9.72,.95,inner=1,out=.9,seed=6,keep=lambda p:not open_(p+V(0,3,0),1))
# east: the arcade that looks over the sunken gallery to the sea
S.wall((12.3,Z1),(12.3,Z0),0,9.4,1.5,.66,1.5,holes=[(36-z,5.5,0,5.35,True) for z in np.arange(-28,29,8.)],inner=1,both=True,moss=lambda p:damp(p)*.6)
# the vault: ribs at every pier, flat ribs along, sunk panels with a small glazed sign
AX=lambda t,q,z:V(math.cos(math.radians(t))*q,9.3+math.sin(math.radians(t))*q,z);ok=lambda p:not open_(p)
for z in np.arange(-36,37,8.):S.arch((0,9.3,z),np.eye(3),11.95,1.5,1.0,keep=lambda p:not open_(p,-.6),key=False);S.arch((0,9.3,z),np.eye(3),11.68,.7,.3,keep=lambda p:not open_(p,-.6),key=False)
NA=24
for i in range(NA):
    t=(i+.5)*180/NA
    for k in range(45):
        z=-36+(k+.5)*1.6;p=AX(t,13.25,z);e=(k%5)*1.6-3.2
        if not ok(p):continue
        S.block('stone',p,(13*math.pi/NA*.995,.5,1.585),RZ(t-90),bevel=.04,omit='Y',moss=.4*damp(p)+.35*float(any(((p[0]-a)/(c+2.2))**2+((p[2]-b)/(d+2.2))**2<1.25 for a,b,c,d in HOLES)),cell=1.7)
        if i%3==1 and k%5!=4 and z%8>1.5:
            q=AX(t,12.99,z+.0);R=RZ(t+90)@RX(-90);S.ring('stone',q,R,.48,.13,.07,22);S.ring('inlay' if (i+k)%4 else 'gold',q,R,.17,.16,.06,12)
for i in range(0,NA+1,3):
    t=i*180/NA
    for k in range(40):
        z=-36+(k+.5)*1.8;p=AX(t,12.82,z)
        if 3<t<177 and ok(p):S.block('stone',p,(.42,.5,1.78),RZ(t-90),bevel=.05,omit='Y',cell=2.5)
# south: two mouths of the tunnel under a great wheel of signs
ROUND=lambda half:[(half+8,4.5,-1.6,1.9,True),(half-5.4,7.6,-2.2,1.6,True)]
S.wall((13,36.4),(-13,36.4),-1.6,23,1.6,.72,1.6,holes=[(21.,4.6,-1.6,2.0,True),(7.6,7.0,-1.6,1.6,True)],inner=-1,top=lambda u:9.3+math.sqrt(max(0,13.1**2-(u-13)**2)),moss=lambda p:damp(p)*.7)
for q,w_,h_,m in((5.0,.5,.22,'stone'),(4.45,.16,.12,'inlay'),(3.1,.42,.2,'stone'),(2.6,.12,.12,'gold'),(1.1,.5,.25,'stone'),(.45,.5,.16,'inlay')):S.ring(m,(0,13.6,35.58),RY(180),q,w_,h_,72)
for k in range(24):a=k*15;S.sign('inlay' if k%2 else 'stone',V(0,13.6,35.58)+RY(180)@V(math.cos(math.radians(a))*3.78,math.sin(math.radians(a))*3.78,0),RY(180)@RZ(a-90),.78,100+k)
for k in range(8):a=math.radians(k*45+22.5);S.stroke('stone',(0,13.6,35.58),RY(180),(math.cos(a)*1.4,math.sin(a)*1.4),(math.cos(a)*2.85,math.sin(a)*2.85),.22,.16)
def tube(x,half,spr,y0,z0,z1,moss=.2):
    for z in np.arange(z0,z1,1.3):
        for k in range(11):t=(k+.5)*180/11;S.block('stone',(x+math.cos(math.radians(t))*(half+.25),spr+math.sin(math.radians(t))*(half+.25),z+.65),(half*math.pi/11*1.12,.5,1.28),RZ(t-90),bevel=.04,omit='Y',cell=2,moss=moss)
        for e in(-1,1):[S.block('stone',(x+e*(half+.25),y0+(j+.5)*(spr-y0)/4,z+.65),(.5,(spr-y0)/4-.01,1.28),bevel=.04,cell=2,moss=moss) for j in range(4)]
tube(-8,2.3,2.0,-1.6,37.2,62);tube(5.4,3.5,1.6,-2.3,37.2,46);S.solid((-11,-2,37),(-10.3,6,62));S.solid((-5.7,-2,37),(1.9,6,62));S.solid((-11,-2,61),(-5,6,62));S.solid((1.9,-2.3,45),(8.9,6,46));S.solid((8.9,-2,37),(9.6,6,46))
for i in range(60):x=r.uniform(2.2,8.6);z=r.uniform(40,46);e=r.uniform(.5,1.5);S.block('stone',(x,-2+(z-40)*.95*r.uniform(.3,1),z),(e*1.3,e*.7,e),RY(r.uniform(0,360))@RX(r.normal(0,25)),bevel=.1,rough=.08,cell=.7)
# north: the great arch into the round hall
S.wall((-13,-36.5),(13,-36.5),0,23,1.6,.72,1.6,holes=[(13.,16.5,-2.,8.2,True)],inner=-1,both=True,top=lambda u:9.3+math.sqrt(max(0,13.1**2-(u-13)**2)),moss=lambda p:damp(p)*.7)
S.arch((0,8.2,-36.5),np.eye(3),9.05,1.5,.35,'inlay',key=False);S.arch((0,8.2,-36.5),np.eye(3),9.4,2.1,.55,key=False)
# ================================================================ the sunken gallery towards the sea
S.floor(14.05,20.2,Z0,Z1,-1.45,cell=1.7,moss=lambda p:.35);side(13.75,Z0,Z1,-1.9,-.4,-1,.8)
S.wall((20.9,Z1),(20.9,Z0),-1.9,9.6,1.4,.66,1.5,holes=[(36-z,5.3,-.35,4.3,True) for z in np.arange(-28,29,8.)],inner=1,both=True,moss=lambda p:damp(p)*.8,keep=lambda p:not(8<p[2]<18 and p[1]>4.5+1.8*n3(p,.5)+abs(p[2]-13)*.5))
for z in np.arange(-32,33,8.):
    S.arch((16.95,5.55,z),np.eye(3),3.05,1.1,.55,key=False,keep=lambda p:not(9<p[2]<18));column(19.65,z,-1.45,5.2,.42,sg=1)
for k in range(44):
    z=-36+(k+.5)*72/44
    for i in range(9):
        t=(i+.5)*20;p=V(16.95+math.cos(math.radians(t))*3.75,5.55+math.sin(math.radians(t))*3.75,z)
        if ((z-13)/5.5)**2+((p[0]-18)/3.4)**2<.8+.5*n3(p,.7) or ((z+21)/2.4)**2+((p[0]-17)/2)**2<1:continue
        S.block('stone',p,(1.36,.42,72/44-.015),RZ(t-90),bevel=.04,omit='Y',cell=1.8,moss=.35*damp(p))
for a,b in(((14,36.3),(21,36.3)),((21,-36.3),(14,-36.3))):S.wall(a,b,-1.9,9.5,1,.66,1.4,inner=1,both=True,moss=lambda p:damp(p))
for z in(-28.,-4.,28.):S.steps((14.05,0,z),(16.3,-1.45,z),4.6,7,moss=.45)
S.rubble((17.6,-1.45,13),3.4,46,(.3,1.25),1.0,moss=.55);S.solidb((18,-1.1,13),(4,.9,4.4))
# ================================================================ what fell: the island of stones under the great hole, and its tree
S.rubble((5.9,-1.85,-13.5),4.9,150,(.35,1.9),2.1,moss=.65);S.solidb((5.9,-1.3,-13.5),(5.6,1.7,6.4),step=False);S.solidb((5.9,-.45,-13.5),(3.4,1.0,4),step=False)
S.rubble((9.9,-.9,-13),2.6,46,(.4,1.5),1.0,moss=.5);S.rubble((8.4,-1.88,20),2.8,50,(.3,1.3),1.1,moss=.6);S.solidb((8.4,-1.4,20),(3.2,1.,3.6))
def island(X,Z):q=np.hypot((X-5.9)/4.2,(Z+13.5)/4.9);return -1.95+2.5*(1-smooth(.15,1.05,q))+(fb2(X,Z,.9,3)-.5)*.5
S.relief('ground',island,np.arange(1.9,9.8,.4),np.arange(-18.6,-8.3,.4),lambda X,Z,Y,ny:np.stack([smooth(-.6,-1.1,Y),fb2(X,Z,.5),np.zeros_like(X),fb2(X,Z,.3)],-1))
S.plant('tree0',(5.7,.2,-13.9),1.12,30);S.plant('tree4',(7.3,-.1,-11.7),.62,200);S.plant('tree5',(4.1,-.3,-15.4),.55,100)
def drum(c,q,L,yaw,roll=0,moss=.35,tilt=0):                                       # a fallen length of column
    R=RY(yaw)@RX(tilt)@RX(90);A=np.radians(np.linspace(0,360,61));y=np.linspace(-L/2,L/2,max(3,int(L/.7)));P=np.empty((len(y),61,3))
    for i,v in enumerate(y):k=q*(1-.05*(np.abs(np.sin(A*10))<.45));P[i]=np.stack([np.cos(A)*k,np.full(61,v),np.sin(A)*k],1)@R.T+np.asarray(c,float)
    P+=(np.stack([noise(P*1.4+k*9.3) for k in range(3)],-1)-.5)*.08;S.sheet('stone',P,(.5,.5,moss,0),wrap=True,flip=True)
    for e in(-1,1):
        g=np.linspace(0,1,4)[:,None,None];ring=np.stack([np.cos(A)*q*.96,np.full(61,e*L/2),np.sin(A)*q*.96],1)[None]*np.array((1,1,1))*1.;ring=np.concatenate([ring*np.array((f,1,f)) for f in(1,.66,.33,.001)]);S.sheet('stone',ring@R.T+np.asarray(c,float),(.55,.5,moss*.6,0),wrap=True,flip=e>0)
    S.solidb(c,(q*1.75,L,q*1.75),R)
drum((3.9,-1.05,1.6),.68,3.4,64);drum((6.9,-1.25,-.2),.66,2.3,80,tilt=6);drum((-3.2,.60,-24.5),.62,2.6,18);drum((-1.0,.58,-27.2),.60,1.7,75);drum((11.6,.58,8.6),.60,2.2,8)
S.rubble((-2.4,0,-29.8),1.9,20,(.2,.8),.35,moss=.3);S.solidb((-2.4,.2,-29.8),(1.6,.5,1.6));S.rubble((-11.9,0,-6),1.0,12,(.2,.6),.2);S.rubble((-11.8,0,15),1.0,10,(.2,.55),.2)
# the pit before the train is filled by what came down; here one walks over to the corridor
S.rubble((-8.3,-1.4,-16.6),2.0,46,(.3,1.1),.9,moss=.5);S.floor(-10.2,-6.45,-24.4,-19.6,0,cell=1.7,thick=.6,moss=lambda p:.35,wob=.03);S.floor(-10.2,-6.45,-36,-24.4,0,cell=1.6,moss=flag);S.solid((-10.2,-1.6,-36),(-6.45,0,-19.6));S.wall((-6.5,-19.7),(-10.2,-19.7),-1.5,-.5,.4,.45,1.1,inner=1,solid=False)
# ================================================================ the round hall
TH=lambda a,q,y=0:V(CX+math.cos(math.radians(a))*q,y,CZ+math.sin(math.radians(a))*q);RT=lambda a:RY(-90-a)        # local +z looks to the centre
def canal(p):return 1.5<p[0]<9.6 and p[2]>CZ
def rwall(c,q,y0,y1,gaps,thick=1.2,course=.68,length=1.5,a=(0,360),keep=None,moss=damp,solid=True,both=False,mat='stone'):
    C=lambda t,o,y:V(c[0]+math.cos(math.radians(t))*(q+o),y,c[1]+math.sin(math.radians(t))*(q+o));n=max(1,round((y1-y0)/course));ch=(y1-y0)/n;da=math.degrees(length/q)
    for i in range(n):
        y=y0+(i+.5)*ch;t=a[0]+(da*.5 if i%2 else 0)*r.uniform(.8,1.2)
        if i%2 and a[1]-a[0]<360:t=a[0]-da*.5
        end=t+(a[1]-a[0]);m=max(3,round((a[1]-a[0])/da));d=(a[1]-a[0])/m
        for k in range(m+(1 if i%2 and a[1]-a[0]<360 else 0)):
            u=t+(k+.5)*d
            if a[1]-a[0]<360 and not a[0]-.1<u<a[1]+.1:continue
            seg=[(u-d/2,u+d/2)]
            for g,w,sill,spr in gaps:
                if y<sill:continue
                hw=w/2 if y<=spr else math.sqrt(max(0,(w/2)**2-(y-spr)**2))
                if hw<=0:continue
                hw=math.degrees((hw+.45)/q);z=[]
                for e,f in seg:
                    for g2 in(g-360,g,g+360):
                        if f>g2-hw and e<g2+hw:
                            z=[(e,min(f,g2-hw)),(max(e,g2+hw),f)];break
                    else:z=[(e,f)]
                    seg=[x for x in z if x[1]-x[0]>math.degrees(.15/q)]
            for e,f in seg:
                p=C((e+f)/2,r.normal(0,.018),y)
                if keep is None or keep(p):S.block(mat,p,(math.radians(f-e)*(q if both else q-thick*.5+.03)-.012,ch-.012,thick),RY(-90-(e+f)/2),bevel=r.uniform(.025,.055),omit='' if both else 'z',moss=moss(p))
    for g,w,sill,spr in gaps:
        R=RY(-90-g);S.arch(C(g,0,spr),R,w/2,thick+.3,.66);k=max(1,round((spr-sill)/.8))
        for e in(-1,1):
            for j in range(k):S.block('stone',C(g,0,sill+(j+.5)*(spr-sill)/k)+R@V(e*(w/2+.26),0,.02),(.56+.06*(j%2),(spr-sill)/k-.014,thick+.24),R,bevel=.045)
    if solid:
        m=int((a[1]-a[0])/7.5)
        for k in range(m):
            t=a[0]+(k+.5)*(a[1]-a[0])/m;lo=y0
            hit=[x for x in gaps if abs((t-x[0]+180)%360-180)<math.degrees((x[1]/2+.35)/q)];w_=math.radians((a[1]-a[0])/m)*q*1.06
            if keep is not None and not keep(C(t,0,min(y0+1.5,y1))):continue
            if hit:
                g,w,sill,spr=hit[0]
                if sill>y0+.1:S.solidb(C(t,0,(y0+sill)/2),(w_,sill-y0,thick),RY(-90-t))
                if y1>spr+w/2+.3:S.solidb(C(t,0,(spr+w/2+y1)/2),(w_,y1-spr-w/2,thick),RY(-90-t))
            else:S.solidb(C(t,0,(y0+y1)/2),(w_,y1-y0,thick),RY(-90-t))
        for g,w,sill,spr in gaps:                                                # exact jambs
            for e in(-1,1):S.solidb(C(g,0,(sill+spr)/2)+RY(-90-g)@V(e*(w/2+.5),0,0),(1.0,spr-sill,thick),RY(-90-g))
GA=[(0,4.2,0,4.0),(180,3.6,0,3.1),(312,4.4,6.0,8.0),(338,3.4,6.0,8.0),(286,3.4,6.0,8.0)]
NAVE=lambda p:not(p[2]>-41.5 and abs(p[0])<9.8 and p[1]<17.4)
rwall((CX,CZ),RR+.6,0,10.4,GA,keep=NAVE,a=(0,360),both=True)
for g0,g1,top in((8,82,10.3),(98,171,10.3),(189,277,10.3),(277,347,5.8),(347,352,10.3)):  # no daylight through the joints of the round wall
    A_=np.radians(np.arange(g0,g1+.1,3.));A_=A_ if g0 not in(8,98) else np.array([t for t in A_ if (CZ+(RR+.6)*math.sin(t))<-41.6])
    for f in(False,True):S.sheet('stone',np.stack([np.stack([CX+np.cos(A_)*(RR+.62),np.full(len(A_),v),CZ+np.sin(A_)*(RR+.62)],1) for v in(-.6,top)]),(.3,.5,.1,0),flip=f)
# the joint between the two halls
for sg in(-1,1):S.wall((sg*9.3,-36),(sg*9.3,-41.4),-.7,9,1.2,.68,1.4,inner=sg,moss=damp,solid=False);S.solid((sg*8.7,0,-41.2),(sg*9.9,9,-36))
# the dome, its eye and the side that fell
def dome_open(p):
    a=math.degrees(math.atan2(p[2]-CZ,p[0]-CX))%360;e=math.degrees(math.atan2(p[1]-10.4,math.hypot(p[0]-CX,p[2]-CZ)));q=((a-322+180)%360-180);return (abs(q)/(34+30*max(0,(e-30)/60)))**2+((e-58)/30)**2<.75+.6*n3(p,.45) or (p[2]>-38.6 and p[1]<18.4)
NE=15
for j in range(NE):
    e0=j*78/NE;e=e0+39/NE;q=(RR+.35)*math.cos(math.radians(e));y=10.4+(RR+.35)*math.sin(math.radians(e));m=max(8,round(2*math.pi*q/1.75))
    for k in range(m):
        a=(k+.5*(j%2)+.5)*360/m;p=TH(a,q,y)
        if dome_open(p):continue
        w_=2*math.pi*q/m;S.block('stone',p,(w_*(RR+.1)/(RR+.35)-.01,(RR+.1)*math.radians(78/NE)-.012,.5),RT(a)@RX(-e) if False else RY(-90-a)@RX(e),bevel=.045,omit='z',cell=1.9,moss=.3*damp(p)+(.45 if dome_open(p+V(0,1.3,0)) or dome_open(p-V(0,1.3,0)) else 0))
for k in range(16):                                                              # ribs to the eye
    a=k*22.5+11.25
    for j in range(13):
        e=(j+.5)*78/13;q=(RR-.02)*math.cos(math.radians(e));p=TH(a,q,10.4+(RR-.02)*math.sin(math.radians(e)))
        if not dome_open(p):S.block('stone',p,(.62-.3*e/90,RR*math.radians(6)*1.02,.42),RY(-90-a)@RX(e),bevel=.06,omit='z')
for a in np.arange(0,360,22.5):
    p=TH(a,RR-.02,10.55);S.block('stone',p,(6.1,.42,.75),RY(-90-a),bevel=.07) if NAVE(p) else None
for k in range(46):
    a=k*360/46
    if noise1(k*.37,2.2,0)>.3 and NAVE(TH(a,RR,9.75)):S.sign('inlay' if k%3 else 'gold',TH(a,RR-.02,9.75),RY(-90-a),.72,300+k%17)
for a in np.arange(0,360,15.):NAVE(TH(a,RR,9.22)) and S.block('stone',TH(a,RR-.02,9.22),(4.0,.16,.34),RY(-90-a),bevel=.04)
EYE=3.15;yE=10.4+(RR+.3)*math.sin(math.radians(78))
for k in range(18):
    a=(k+.5)*20;p=TH(a,EYE+.12,yE)
    if not 285<a<345:S.block('stone',p,(1.15,.75,.8),RY(-90-a),bevel=.08,moss=.5)
# ring walk, steps into the pool
def rfloor(q0,q1,y,rows,keep=None,thick=.5,moss=damp,c=(CX,CZ),a=(0,360),w=1.5):
    for i in range(rows):
        a0,a1=q0+(q1-q0)*i/rows,q0+(q1-q0)*(i+1)/rows;q=(a0+a1)/2;m=max(6,round(math.radians(a[1]-a[0])*q/w))
        for k in range(m):
            t=a[0]+(k+.5*(i%2)+.25)*(a[1]-a[0])/m;p=V(c[0]+math.cos(math.radians(t))*q,y,c[1]+math.sin(math.radians(t))*q)
            if keep is None or keep(p):S.block('stone',p+V(0,-thick/2+r.normal(0,.015),0),(math.radians((a[1]-a[0])/m)*a1*.992,thick,a1-a0-.014),RY(-90-t)@RX(r.normal(0,.4)),bevel=r.uniform(.03,.055),omit='y',moss=moss(p))
dry=lambda p:not canal(p) or False;rfloor(10.7,15.3,0,3,keep=lambda p:dry(p) and p[2]<-35.9)
for i in range(5):rfloor(10.7-1.0*(i+1),10.7-1.0*i,-.42*(i+1),1,keep=dry,thick=.62,moss=lambda p:.35+.4*n3(p,.5))
def poolbed(X,Z):return -2.14+(fb2(X,Z,.8,3)-.5)*.3
S.relief('bed',poolbed,np.arange(-6.5,7,.5),np.arange(-58.5,-45,.5),lambda X,Z,Y,ny:np.stack([fb2(X,Z,.5,3),fb2(X,Z,.22,3,5.),fb2(X,Z,.3,3,9.),np.zeros_like(X)],-1),hole=lambda x,z:np.hypot(x-CX,z-CZ)>6.3);S.solid((-6.5,-2.6,-58.5),(6.5,-2.14,-45.5))
m=48
for k in range(m):                                                               # feet: walk and the cone of the steps
    a0,a1=k*360/m,(k+1)*360/m;am=(a0+a1)/2;P=[TH(a0,10.6),TH(a1,10.6),TH(a1,15.4),TH(a0,15.4)];c=TH(am,13)
    if not(1.0<c[0]<10 and c[2]>CZ+5):S.solidt(P,[(0,1,2),(0,2,3)] if np.cross(P[1]-P[0],P[2]-P[0])[1]>0 else [(0,2,1),(0,3,2)])
    P=[TH(a0,5.7,-2.1),TH(a1,5.7,-2.1),TH(a1,10.75,0),TH(a0,10.75,0)]
    if not(1.2<TH(am,9)[0]<9.8 and TH(am,9)[2]>CZ+3):S.solidt(P,[(0,1,2),(0,2,3)] if np.cross(P[1]-P[0],P[2]-P[0])[1]>0 else [(0,2,1),(0,3,2)])
S.solid((-9.4,-.6,-41.5),(1.5,0,-36));S.floor(-8.9,1.4,-38.6,-36,0,cell=1.5,moss=flag,solid=False);[S.floor(a,b,-42.6,-38.4,-.045,cell=1.3,moss=flag,solid=False) for a,b in((-9.9,-3.,),(9.7,10.6))]
side(1.25,-50.5,-36,-2.3,-.45,1 if False else -1,.8);side(9.85,-47.6,-36,-2.3,-.45,1,.8);S.solid((9.6,-.6,-47.5),(11,0,-36))
# the bridge over the water between the halls, and the old landing it starts from
BZ=-43.4;S.floor(-3.2,1.4,-45.3,-41.3,0,cell=1.5,moss=flag,solid=False);S.solid((-3.2,-.6,-45.3),(1.5,0,-41.4));[S.wall(a,b,-2.3,-.42,.7,.5,1.1,inner=1,both=True,moss=lambda p:.5,solid=False) for a,b in(((-2.9,-41.5),(-2.9,-45.2)),((-3.2,-44.95),(1.2,-44.95)))]
for k in range(9):
    u=(k+.5)/9;x=1.35+8.4*u;y=.30*math.sin(u*math.pi);S.block('stone',(x,y-.17,BZ),(.92,.38,3.2),RZ(math.degrees(math.atan(.30*math.pi/8.4*math.cos(u*math.pi)))),bevel=.05,moss=.3*n3((x,0,3),.7))
S.arch((5.55,-3.05,BZ),np.eye(3),3.0,3.0,.45,a0=35,a1=145,key=False,moss=.5);S.solidt([V(1.2,0,BZ+1.7),V(5.5,.30,BZ+1.7),V(9.9,0,BZ+1.7),V(1.2,0,BZ-1.7),V(5.5,.30,BZ-1.7),V(9.9,0,BZ-1.7)],[(0,1,4),(0,4,3),(1,2,5),(1,5,4)])
for e in(BZ+1.55,BZ-1.55):
    for k in range(5):
        x=2.2+k*1.7
        if k!=3 or e<BZ:S.block('stone',(x,.62,e),(.30,.62,.30),bevel=.05);k<4 and not(e>BZ and k in(2,3)) and S.block('stone',(x+.85,.98,e),(1.7,.17,.36),bevel=.05,moss=.2)
S.solid((1.6,0,BZ-1.7),(9.6,1.1,BZ-1.4));S.solid((1.6,0,BZ+1.4),(6.2,1.1,BZ+1.7))
# the great wheel: one ring still stands askew in the pool, its heart has sunk beside it
def hoop(c,R,q,w,h,seg=84,a=(0,360),sign=None,mat='stone',moss=.25):
    A=np.radians(np.linspace(a[0],a[1],seg+1));pr=[(-w/2+.06,-h/2),(w/2-.06,-h/2),(w/2,-h/2+.06),(w/2,h/2-.06),(w/2-.06,h/2),(-w/2+.06,h/2),(-w/2,h/2-.06),(-w/2,-h/2+.06),(-w/2+.06,-h/2)];R=np.asarray(R);P=np.stack([np.stack([np.cos(A)*(q+u),np.sin(A)*(q+u),np.full(len(A),v)],1)@R.T+np.asarray(c,float) for u,v in pr]);P=P+(np.stack([noise(P*1.1+k*9.3) for k in range(3)],-1)-.5)*.10;S.sheet(mat,P,(.55,.5,moss,0),flip=True)
    if sign:
        for k in range(int((a[1]-a[0])/360*sign)):
            t=a[0]+(k+.5)*360/sign
            for e in(-1,1):S.sign('inlay' if k%4 else 'gold',np.asarray(c)+R@V(math.cos(math.radians(t))*q,math.sin(math.radians(t))*q,e*h/2),R@(np.eye(3) if e>0 else RY(180))@RZ((t-90)*(1 if e>0 else -1)),w*.62,500+k)
    n=max(4,int((a[1]-a[0])/24))
    for k in range(n):t=math.radians(a[0]+(k+.5)*(a[1]-a[0])/n);S.solidb(np.asarray(c)+R@V(math.cos(t)*q,math.sin(t)*q,0),(q*math.radians((a[1]-a[0])/n)*1.05,w,h),R@RZ(math.degrees(t)-90))
RW=RY(24)@RX(-13)@RZ(20);hoop((-.6,1.9,-52.6),RW,4.15,.95,.62,a=(-62,262),sign=30);hoop((.5,1.0,-52.0),RY(-30)@RX(-58),2.5,.55,.42,sign=20,a=(0,300));hoop((2.9,-1.7,-54.9),RY(40)@RX(-82),1.3,.5,.4);S.boulder((-.3,-.9,-52.4),(.95,.95,.95),'inlay',3,0)
S.rubble((2.2,-2.1,-56),2.5,34,(.3,1.2),.8,moss=.6)
# curved stairs and the upper gallery with the view to the sea
ST=(212,262);NS=30
for k in range(NS):
    a=ST[0]+(k+.5)*(ST[1]-ST[0])/NS;y=5.2*(k+1)/NS;S.block('stone',TH(a,13.75,y/2),(13.9*math.radians((ST[1]-ST[0])/NS)*1.25,y,2.5),RY(-90-a),bevel=.045,cell=1.1,moss=damp(TH(a,13.7,y))*.8,omit='y')
    a0,a1=ST[0]+k*(ST[1]-ST[0])/NS,ST[0]+(k+1)*(ST[1]-ST[0])/NS;P=[TH(a0,12.5,5.2*k/NS),TH(a1,12.5,5.2*(k+1)/NS),TH(a1,15.1,5.2*(k+1)/NS),TH(a0,15.1,5.2*k/NS)];S.solidt(P,[(0,1,2),(0,2,3)] if np.cross(P[1]-P[0],P[2]-P[0])[1]>0 else [(0,2,1),(0,3,2)])
    if k%3==1 and k>4:S.solidb(TH(a,12.55,y/2),(.9,y,.25),RY(-90-a))
GL=(262,352);rfloor(12.3,15.1,5.2,2,a=GL,thick=.45,keep=lambda p:not(math.degrees(math.atan2(p[2]-CZ,p[0]-CX))%360>346 and math.hypot(p[0]-CX,p[2]-CZ)<13.6))
for a in np.arange(GL[0],GL[1],7.5):P=[TH(a,12.3,5.2),TH(a+7.5,12.3,5.2),TH(a+7.5,15.2,5.2),TH(a,15.2,5.2)];S.solidb(TH(a+3.75,13.7,5.0),(1.95,.4,2.9),RY(-90-a-3.75))
for a in np.arange(GL[0]+3,GL[1]-4,14.):column(*TH(a,12.75)[[0,2]],0,4.85,.30,full=True);S.arch(TH(a+7,12.75,3.35),RY(-90-a-7),1.25,.6,.32,key=False) if a<GL[1]-18 else None
for a in np.arange(GL[0],GL[1]-8,7.):S.block('stone',TH(a+3.5,12.55,5.72),(.26,.62,.26),bevel=.04);S.block('stone',TH(a+3.5,12.55,6.10),(1.55,.16,.36),RY(-90-a-3.5),bevel=.05,moss=.2);S.solidb(TH(a+3.5,12.5,5.7),(1.6,1.0,.3),RY(-90-a-3.5))
S.solidb(TH(349,13.7,5.8),(.3,1.2,3),RY(-90-349))
# ================================================================ west: passage, corridor, and the quiet court
def hallway(a,b,half,spr,y=0,ends=True,dip=None,gaps=(),skyl=(),light_moss=.35):
    a,b=np.asarray(a,float),np.asarray(b,float);d=(b-a);L=np.linalg.norm(d);d/=L;q=np.array((d[1],-d[0]));yaw=math.degrees(math.atan2(d[0],d[1]));R=RY(yaw);H=dip or (lambda u:y)
    for sg in(-1,1):
        o=a+q*sg*(half+.35);e=b+q*sg*(half+.35);S.wall(o,e,min(y,H(L/2))-.2,spr+y,.7,.6,1.3,holes=[g[1:] for g in gaps if g[0]==sg],inner=-sg,moss=lambda p:damp(p)*.8+.12)
        lo=min(y,H(L/2))-.3;seg=max(1,int(L/2))                                 # earth behind the stones: no daylight through the joints
        for i in range(seg):
            g=[v for v in gaps if v[0]==sg and abs((i+.5)*L/seg-v[1])<v[2]/2+1.2]
            if not g:c=o+(e-o)*(i+.5)/seg+q*sg*.47;S.block('stone',V(c[0],(lo+spr+y+.5)/2,c[1]),(.2,spr+y+.5-lo,L/seg+.02),R,bevel=.0,cell=9)
    n=int(L/1.25)
    for i in range(n):
        u=(i+.5)*L/n;c=a+d*u
        for k in range(9):
            t=(k+.5)*20;p=V(c[0],y+spr+math.sin(math.radians(t))*(half+.25),c[1])+V(q[0],0,q[1])*math.cos(math.radians(t))*(half+.25)
            if any(((u-s0)/s1)**2+((k-4)/2.6)**2<.6+.6*n3(p,.8) for s0,s1 in skyl):continue
            S.block('stone',p,((half+.25)*math.pi/9*1.06,.45,L/n-.015),RY(yaw)@RZ((t-90) if (R@V(1,0,0))[0]*q[0]+(R@V(1,0,0))[2]*q[1]>0 else 90-t),bevel=.04,omit='Y',cell=2,moss=light_moss*n3(p,.6))
    S.solidb(V((a[0]+b[0])/2,y+spr+half+.45,(a[1]+b[1])/2),(2*half+1.4,.5,L),R);return H
hallway((-15.2,-52),(-25.6,-52),1.85,2.9,gaps=((1,4.95,3.2,0,2.3,True),),skyl=((7.6,1.5),));S.floor(-25.8,-15,-53.9,-50.1,0,cell=1.3,moss=flag)
DIP=lambda u:-1.22*(smooth(5.5,9.5,u)-smooth(19.5,23.5,u))
S.floor(-20.3,-12.5,-23.75,-20.25,0,cell=1.3,moss=flag)
hallway((-13.9,-22),(-18.6,-22),1.75,2.6);hallway((-20.2,-20.0),(-20.2,-50.2),1.65,2.6,y=0,dip=lambda u:-1.0,gaps=((-1,2.0,3.5,0,2.2,True),),skyl=((6.,1.9),(13.5,3.0),(23.,2.7)))
S.wall((-22.3,-19.9),(-18.1,-19.9),0,4.4,.7,.6,1.2,inner=1,moss=lambda p:.3);S.block('stone',(-20.2,2.,-19.42),(5,5.4,.2),bevel=0.,cell=9);S.block('stone',(-20.2,2.,-50.8),(5,5.4,.2),bevel=0.,cell=9) if 0 else None
S.glow+=[((-22.4,-2,-50.4),(-18,4.6,-19.6),(.040,.050,.052)),((-26,-.5,-54.2),(-14.4,5,-49.8),(.025,.030,.031)),((-19,-.5,-24),(-13.4,4.6,-20),(.025,.030,.031)),((14.6,-1.5,-56),(32,9,-48),(.16,.16,.145)),((-15,-3,-67),(22,24,38),(.020,.022,.022))]
S.floor(-21.85,-18.55,-50.2,-20.,0,cell=1.15,moss=lambda p:.45*n3(p,.6),height=lambda x,z:float(DIP(-20-z)),solid=False)
for k in range(30):
    z0,z1=-20-k*30.2/30,-20-(k+1)*30.2/30;y0,y1=float(DIP(-20-z0)),float(DIP(-20-z1));P=[V(-21.9,y0,z0),V(-18.5,y0,z0),V(-18.5,y1,z1),V(-21.9,y1,z1)];S.solidt(P,[(0,1,2),(0,2,3)])
# court
rwall(CO,CR+.5,-.2,4.6,[(0,3.4,0,2.9)],course=.58,length=1.25,moss=lambda p:.25+.5*n3(p,.5),keep=lambda p:p[1]<4.6-1.3*float(smooth(.45,.8,n3((p[0],0,p[2]),.22)))*(p[0]>-36))
def cfloor(X,Z):return (fb2(X,Z,.6,3)-.5)*.10
S.relief('ground',cfloor,np.arange(-42,-24.6,.4),np.arange(-60.8,-43.2,.4),lambda X,Z,Y,ny:np.stack([smooth(.42,.62,fb2(X,Z,.35,3))*.8+.2*smooth(6.5,7.8,np.hypot(X-CO[0],Z-CO[1])),fb2(X,Z,.4),np.zeros_like(X),fb2(X,Z,.3)],-1),hole=lambda x,z:(np.hypot(x-CO[0],z-CO[1])>8.3)&~((x>-25.9)&(np.abs(z+52)<1.8)))
S.solid((-42,-.5,-61),(-24.5,0,-43))
for i in range(4):rfloor(2.1+i*1.25,3.25+i*1.25,.03,1,c=(CO[0]+.8,CO[1]),thick=.3,keep=lambda p:noise1(*(p*.9+3))>.40 and math.hypot(p[0]+37.6,p[2]+55.2)>2.6,moss=lambda p:.25+.6*n3(p,.6),w=1.2)
for k in range(14):                                                              # the rest of a roof, towards the hill
    for j in range(3):
        a=118+(k+.5)*130/14;e=8+j*13;q=(CR+.4)*math.cos(math.radians(e));p=V(CO[0]+math.cos(math.radians(a))*q,4.6+(CR+.4)*.62*math.sin(math.radians(e)),CO[1]+math.sin(math.radians(a))*q)
        if j<2 or noise1(*(p*.8))>.5:S.block('stone',p,(q*math.radians(130/14)*.98,(CR+.4)*math.radians(13)*.82,.5),RY(-90-a)@RX(e*.86),bevel=.06,omit='',cell=1.5,moss=.5*n3(p,.6))
for k in range(9):a=130+k*13;S.block('stone',V(CO[0]+math.cos(math.radians(a))*6.9,.23,CO[1]+math.sin(math.radians(a))*6.9),(1.5,.46,.75),RY(-90-a),bevel=.07,moss=.45);k in range(9) and S.solidb(V(CO[0]+math.cos(math.radians(a))*6.9,.23,CO[1]+math.sin(math.radians(a))*6.9),(1.5,.46,.75),RY(-90-a))
for q,w_,m in((1.9,.26,'stone'),(1.45,.14,'inlay'),(.85,.22,'stone'),(.34,.34,'gold')):S.ring(m,(CO[0]+.8,.035,CO[1]),RX(-90),q,w_,.05,48)
for k in range(10):a=k*36;S.sign('inlay',V(CO[0]+.8,.035,CO[1])+RX(-90)@V(math.cos(math.radians(a))*1.15,math.sin(math.radians(a))*1.15,0),RX(-90)@RZ(a-90),.34,700+k)
drum((-29.6,.5,-46.9),.5,2.6,70,moss=.6);S.plant('tree3',(-38.9,0,-48.6),.72,40)
for k in range(5):S.boulder((-37.6+math.cos(k*1.3)*2.3,-.05,-55.3+math.sin(k*1.3)*2.0),(.6,.4,.5),moss=.7,solid=False)
# ================================================================ east: the gate to the sea
S.floor(15,32.4,-55,-49,0,cell=1.6,moss=flag,height=lambda x,z:-.7*float(smooth(22.2,25.6,x)),solid=False);S.solidt([V(14.5,0,-55),V(14.5,0,-49),V(22.3,0,-49),V(22.3,0,-55),V(25.7,-.7,-49),V(25.7,-.7,-55),V(36,-.7,-49),V(36,-.7,-55)],[(0,1,2),(0,2,3),(3,2,4),(3,4,5),(5,4,6),(5,6,7)])
for sg in(-1,1):
    S.wall((16,CZ+sg*3.6),(30.4,CZ+sg*3.6),-2.4,5.4,1.1,.64,1.5,inner=sg,both=True,holes=[(8.5,2.2,1.4,3.2,True)],moss=lambda p:damp(p)*.8)
    for x in(18.2,22.4,26.6):column(x,CZ+sg*2.75,-.35 if x<23 else -.75,5.1,.34,full=True)
for i in range(10):
    x=16.6+i*1.45
    for k in range(9):
        t=(k+.5)*20;p=V(x,5.35+math.sin(math.radians(t))*3.5,CZ+math.cos(math.radians(t))*3.5)
        if not(i>5 and p[2]>-52.5 and noise1(*(p*.6+1))>.35):S.block('stone',p,(1.44,.5,1.28),RX(90-t),bevel=.04,cell=1.5,moss=.35*n3(p,.5))
S.solidb((23,9.2,CZ),(14,.5,7));S.wall((30.9,CZ+4.6),(30.9,CZ-4.6),-2.4,9.6,1.3,.66,1.4,holes=[(4.6,4.6,-.9,4.1,True)],inner=1,both=True,top=lambda u:7.2+2.4*math.sin(min(1,max(0,u/9.2))*math.pi),moss=lambda p:damp(p)*.8)
S.wall((20.6,-36.6),(13.4,-43.6),-2.2,7.6,1.,.66,1.4,inner=1,both=True,top=lambda u:7.6-1.6*n3((u,0,5),.4),moss=lambda p:.35)
A_=np.radians(np.linspace(15,345,70));S.sheet('stone',np.stack([np.stack([CO[0]+np.cos(A_)*(CR+.95),np.full(70,v),CO[1]+np.sin(A_)*(CR+.95)],1) for v in(-.8,2.4)]),(.3,.5,.3,0));S.sheet('stone',np.stack([np.stack([CO[0]+np.cos(A_)*(CR+.95),np.full(70,v),CO[1]+np.sin(A_)*(CR+.95)],1) for v in(-.8,2.4)]),(.3,.5,.3,0),flip=True)
# ================================================================ outside of the great walls
def shell(f,mat='stone',keep=None):pass
S.wall((21.9,-36),(21.9,-37.6),-1.9,9.6,1,.7,1.4,inner=-1,both=True,solid=False)
for k in range(23):                                                              # the roofs, seen from the shore
    for i in range(13):
        t=8+(i+.5)*13;z=-36+(k+.5)*72/23;p=AX(t,13.95,z)
        if not open_(p,.3) and t<176:S.block('stone',p,(14*math.radians(13)*1.03,.6,72/23-.02),RZ(t-90),bevel=.07,omit='y',cell=1.7,moss=.35+.4*n3(p,.3))
for j in range(8):
    e=j*80/8+5;q=(RR+1.2)*math.cos(math.radians(e));m=max(6,round(2*math.pi*q/3))
    for k in range(m):
        a=(k+.5*(j%2))*360/m;p=TH(a,q,10.4+(RR+1.2)*math.sin(math.radians(e)))
        if not dome_open(p):S.block('stone',p,(2*math.pi*q/m*1.02,(RR+1)*math.radians(10)*1.03,.6),RY(-90-a)@RX(e),bevel=.07,omit='Z',cell=1.7,moss=.35+.4*n3(p,.3))
rwall((CX,CZ),RR+1.5,-2,11.2,[(0,6.2,-2,3.4),(312,4.4,6.,8.),(338,3.4,6.,8.),(286,3.4,6.,8.)],a=(262,395),thick=.8,length=1.9,course=.8,solid=False,moss=lambda p:.15+.5*n3(p,.3),keep=lambda p:not(p[0]>14 and abs(p[2]-CZ)<3.4 and p[1]<8.8)) if False else None
for i in range(17):
    for k in range(50):
        a=250+(k+.5*(i%2))*150/50;y=-1.9+(i+.5)*.78;p=TH(a,RR+1.55,y)
        if any(abs((a-g+180)%360-180)<math.degrees((w/2+.5)/RR) and sill<y<spr+w/2+.3 for g,w,sill,spr in GA[2:]) or (p[0]>14.2 and abs(p[2]-CZ)<3.3 and y<8.7) or p[2]>-37.4:continue
        S.block('stone',p,(16.6*math.radians(3)*1.0-.014,.765,.7),RY(-90-a),bevel=.05,omit='Z',moss=.12+.5*n3(p,.3),cell=1.5)
# ================================================================ the land
WAY=curve([(31.5,-.7,-52),(36,-1.0,-52.3),(41.5,-1.75,-55.5),(47,-2.15,-61),(51,-2.0,-67.5),(57,-1.35,-73),(64,-.55,-77.5),(71,-.1,-83)],8)
def land(X,Z):
    X,Z=np.asarray(X,float),np.asarray(Z,float);a=fb2(X,Z,.045,4);b=fb2(X,Z,.19,3)-.5
    w=5.4+np.maximum(0,-X-24)*.42+(a-.45)*6*smooth(-22,-40,X)+b*1.2;w=np.where(X>-24,np.minimum(w,5.6),w)             # the hill behind
    w=3.0+(w-3.0)*smooth(9.,17.,np.hypot(X-CO[0],Z-CO[1]))
    shore=56+10*np.sin(Z*.045+1.1)+6*np.sin(Z*.11)+9*(fb2(X*0,Z,.05,3)-.5)+22*smooth(-66,-80,Z)*smooth(-122,-100,Z)
    e=-1.45-1.1*smooth(24,50,X)+(a-.45)*2.4*smooth(23,34,X)+b*.9*smooth(21.5,28,X);d=X-shore;e=e-1.9*smooth(-6,3,d)-7*smooth(1,26,d)
    head=smooth(24,6,np.hypot((X-70)/1.25,(Z+84)))*3.4*smooth(9,-3,d);e=e+head*.9
    n=smooth(-64,-84,Z)*smooth(40,-10,X)*(9+12*a)+smooth(-69,-80,Z)*smooth(44,24,X)*3;so=smooth(37.5,50,Z)*(14+10*a)*smooth(34,14,X)
    y=np.where(X<0,w,e);y=np.where((X>=0)&(Z>37)&(X<40),np.maximum(y,-1.5+so+(a-.4)*3),y);y=np.where((X<0)&(Z>37),np.maximum(w,so),y);y=np.maximum(y,np.where(Z<-64,-1.45+n-9*smooth(-3,18,d),-99));y=np.where((X<0)&(X>-15)&(Z<-67),np.maximum(-1.45+n,2.),y)
    D,H=path_d(X,Z,WAY);k=smooth(4.2,1.3,D);return y*(1-k)+(H-.03+b*.10)*k
_land=land;G_=Grid(_land,-90,116,-152,94,.5)
def ld(x,z):return G_(x,z)
def footprint(x,z):return ((x>-13.8)&(x<21.4)&(z>-37)&(z<37.2))|(np.hypot(x-CX,z-CZ)<16.6)|(np.hypot(x-CO[0],z-CO[1])<8.9)|((x>13)&(x<31.2)&(np.abs(z-CZ)<3.75))
def foot1(x,z):return (-13.8<x<21.4 and -37<z<37.2) or math.hypot(x-CX,z-CZ)<16.6 or math.hypot(x-CO[0],z-CO[1])<8.9 or (13<x<31.2 and abs(z-CZ)<3.75)
xs=np.r_[np.arange(-84,-44,4),np.arange(-44,-24,1.1),np.arange(-24,22,2.),np.arange(22,86,.75),np.arange(86,112,2.5)];zs=np.r_[np.arange(-150,-100,4),np.arange(-100,-30,.85),np.arange(-30,40,1.5),np.arange(40,92,4)]
def paint(X,Z,Y,ny):
    D,_=path_d(X,Z,WAY);w=(fb2(X,Z,.8,3)-.5);return np.stack([np.maximum(smooth(1.9,.7,D+w*1.6),smooth(3,0,np.abs(X-31.5))*smooth(5,3,np.abs(Z-CZ))*.6),fb2(X,Z,.07,3),smooth(.80,.62,ny+w*.16),smooth(-2.7,-3.5,Y+w)],-1)
S.relief('ground',land,xs,zs,paint,hole=footprint,solid=lambda x,z:(x>20)&(x<92)&(z>-104)&(z<40))
S.solid((-60,-3,-130),(22,-2.2,70))
sx=np.r_[np.arange(38,112,2.2),np.arange(112,240,10),np.arange(240,1500,70)];sz=np.r_[np.arange(-1400,-220,80),np.arange(-220,-130,8),np.arange(-130,90,2.2),np.arange(90,200,8),np.arange(200,1400,80)]
S.relief('sea',lambda X,Z:np.full(X.shape,SEA),sx,sz,lambda X,Z,Y,ny:np.stack([np.clip((SEA-land(X,Z))/8,0,1),np.zeros_like(X),np.zeros_like(X),np.zeros_like(X)],-1))
for i in range(9):                                                               # cape and islands in the haze
    a=(-62+i*15.)*math.pi/180;d=r.uniform(330,760);S.boulder((math.cos(a)*d,SEA-4,math.sin(a)*d-20),(r.uniform(26,90),r.uniform(18,74),r.uniform(22,60)),'far',40+i,0.,False,(40,24))
for k in range(7):                                                               # a broken row of arches that once carried the line out over the water
    x,z=96+k*13.,-34-k*5.5
    if k not in(3,):S.block('rock2' if False else 'stone',(x,SEA+4,z),(3.2,17,3.6),RY(22.9),bevel=.3,cell=2.4,moss=.3,rough=.04)
    if k in(0,1,4,5):S.arch((x+6.5,SEA+8.3,z-2.75),RY(22.9),5.0,3.4,1.5,key=False,moss=.3);S.block('stone',(x+6.5,SEA+15.2,z-2.75),(14.1,1.1,3.8),RY(22.9),bevel=.2,moss=.5,cell=2.6)
# the walled garden between hall and shore: remains with a plan, not scattered stones
for z0,z1,x in((-30,-8,33.),(2,26,33.)):S.wall((x,z1),(x,z0),-2.6,.6,.9,.55,1.3,inner=1,both=True,top=lambda u:-.4+1.5*n3((u,0,x),.25),moss=lambda p:.3+.5*n3(p,.4))
for z in(-34,-4.5,-1,29):S.block('stone',(33,-.6,z),(1.2,3.6,1.2),bevel=.07,moss=.4);S.solidb((33,-.6,z),(1.2,3.6,1.2))
for i,(x,z) in enumerate(((27.4,-26),(27.4,-18),(27.4,-10),(27.4,6),(27.4,14),(27.4,22))):column(x,z,ld(x,z)-.15,4.5,.45,full=True,broken=(1.2,3.4,.3,2.6,None,1.9)[i])
# the exit: an old gate on the headland
GX,GZ=70.,-82.3;GY=-.15;GR=RY(-51);S.arch((GX,GY+3.7,GZ),GR,2.3,1.6,.85,moss=.35)
for e in(-1,1):
    for j in range(6):S.block('stone',V(GX,GY+.3+j*.62,GZ)+GR@V(e*2.95,0,0),(1.5-.06*(j%2),.61,1.7),GR,bevel=.07,moss=.35)
    S.solidb(V(GX,GY+1.8,GZ)+GR@V(e*2.95,0,0),(1.45,4.6,1.6),GR);S.block('stone',V(GX,GY+.1,GZ)+GR@V(e*2.95,0,0),(2.0,.5,2.1),GR,bevel=.08,moss=.4)
S.hoopc=(GX,GY+7.3,GZ);hoop((GX,GY+8.0,GZ),GR,1.35,.5,.5,a=(-50,200),sign=14);S.wall(tuple((V(GX,0,GZ)+GR@V(3.6,0,0))[[0,2]]),tuple((V(GX,0,GZ)+GR@V(11,0,0))[[0,2]]),-2.2,2.0,1.1,.58,1.3,inner=1,both=True,top=lambda u:1.9-u*.34+.6*n3((u,3,0),.6),moss=lambda p:.45);S.wall(tuple((V(GX,0,GZ)+GR@V(-10,0,0))[[0,2]]),tuple((V(GX,0,GZ)+GR@V(-3.6,0,0))[[0,2]]),-2.2,1.6,1.1,.58,1.3,inner=1,both=True,top=lambda u:-.6+u*.3+.6*n3((u,7,0),.6),moss=lambda p:.45)
for k in range(13):
    p=WAY[2+k*4];t=WAY[min(len(WAY)-1,3+k*4)]-p
    for e in(-.45,.45):
        if r.random()<.8:S.block('stone',(p[0]+e+r.normal(0,.1),p[1]-.06,p[2]+r.normal(0,.2)),(r.uniform(.8,1.1),.22,r.uniform(.6,.9)),RY(math.degrees(math.atan2(t[0],t[2]))+r.normal(0,8)),bevel=.05,moss=.25)
for x,z,a,b,c in((45,-52,1.6,1.1,1.3),(54,-64.5,2.2,1.6,1.8),(46.5,-69,2.6,2.2,2.1),(62,-69,2.0,1.3,1.6),(75.5,-77,2.4,2.0,2.2),(38.5,-63.5,2.4,2.4,2.),(36,-46,1.3,.8,1.2)):S.boulder((x,ld(x,z)+b*.25,z),(a,b,c),moss=.35)
for i in range(70):
    z=r.uniform(-100,60);x0=56+10*math.sin(z*.045+1.1)+6*math.sin(z*.11)+22*float(smooth(-66,-80,z)*smooth(-122,-100,z));x=x0+r.uniform(-4,9);a=r.uniform(.5,2.3);S.boulder((x,ld(x,z)+a*.1,z),(a*1.2,a*.8,a),moss=.1,solid=False,seg=(12,8))
# ================================================================ green things
WG=Grid(lambda X,Z:path_d(X,Z,WAY)[0],20,90,-104,42,.5)
def clear(x,z):return WG(x,z) if x>20 else 99.
cnt=0
for i in range(26000):
    x,z=r.uniform(21.6,84),r.uniform(-100,38)
    if foot1(x,z):continue
    y=ld(x,z)if i%1==0 else 0
    if y<SEA+1.6:continue
    d=clear(x,z);q=n3((x,0,z),.16)
    if d<1.0 or r.random()>.35+q*.9:continue
    near=math.hypot(x-50,z+62)<34 or x<40
    S.plant('meadow' if d<9 and r.random()<.75 else 'grass',(x,y-.03,z),r.uniform(.7,1.25)*(.7 if d<1.6 else 1),tint=q);cnt+=1
    if i%23==0:S.plant('flower%d'%(i//23%4),(x,y,z),r.uniform(.9,1.4))
    if i%61==0 and d>3.6 and math.hypot(x-70,z+82)>8:S.plant('shrub',(x,y-.05,z),r.uniform(.45,.9))
    if i%37==0 and d>1.6:S.plant('fern',(x,y,z),r.uniform(.9,1.8))
TREES=[]
for i in range(900):
    x,z=r.uniform(-70,60),r.uniform(-130,80)
    if foot1(x,z) or 21<x<34 and -60<z<36 and r.random()<.8 or -24<x<22 and -66<z<38:continue
    y=ld(x,z)
    if y<-3 or clear(x,z)<4.2 or any((a-x)**2+(b-z)**2<22 for a,b,*_ in TREES) or math.hypot(x-70,z+82)<9:continue
    if x>21 and len([1 for t in TREES if t[0]>21])>34:continue
    TREES.append((x,z,y));S.plant('tree%d'%(i%6),(x,y-.15,z),r.uniform(.75,1.25))
    if x>21 and math.hypot(x-50,z+62)<30:S.solidb((x,y+2,z),(.55,4,.55))
S.fullshade=[((x,y+6.5,z),(3.6,3.0,3.6)) for x,z,y in TREES if x>18 or math.hypot(x-CO[0],z-CO[1])<30]+[((5.7,7.4,-13.9),(3.9,3.0,3.9)),((-38.9,4.6,-48.6),(2.5,2.,2.5))]
def scatter(kind,n,x0,x1,z0,z1,y,ok_,size,lo=.5):
    for i in range(n):
        x,z=r.uniform(x0,x1),r.uniform(z0,z1);p=V(x,y(x,z) if callable(y) else y,z)
        if ok_(p) and n3(p,.45)>lo*r.uniform(.7,1.1):S.plant(kind,p,r.uniform(*size),tint=n3(p,.2))
IG=Grid(island,0,11,-20,-7,.25);isl=lambda x,z:IG(x,z);on=lambda p:p[1]>-.75
scatter('fern',90,2.2,9.6,-18,-9,isl,on,(.7,1.7));scatter('grass',420,2.2,9.6,-18,-9,isl,on,(.6,1.2),.3);scatter('shrub',26,3,9,-17.5,-9.5,isl,on,(.45,.8));scatter('flower0',26,3,9,-17.5,-9.5,isl,on,(.9,1.3),.2)
lit=lambda p:damp(p)>.28
for a,b in((-6,1.3),(-13,-10.5),(10,14)):scatter('grass',520,a,b,-34,34,0,lit,(.35,.8),.2);scatter('fern',70,a,b,-34,34,0,lambda p:lit(p) and (p[0]<-11.5 or p[0]>12.5 or -24<p[2]<-4 and p[0]>-1),(.6,1.3),.2)
scatter('grass',260,-41,-25,-60,-44,0,lambda p:3.0<math.hypot(p[0]-CO[0],p[2]-CO[1])<7.9 and abs(p[2]+52)>1.6,(.5,1.1),.3);scatter('fern',130,-41,-25,-60,-44,0,lambda p:5.4<math.hypot(p[0]-CO[0],p[2]-CO[1])<8.0 and (abs(p[2]+52)>2.4 or p[0]<-33),(.8,1.8),.2);scatter('flower1',60,-41,-25,-60,-44,0,lambda p:3.4<math.hypot(p[0]-CO[0],p[2]-CO[1])<7.7,(.9,1.3),.2);scatter('glow',40,-41,-25,-60,-44,0,lambda p:6.6<math.hypot(p[0]-CO[0],p[2]-CO[1])<7.9 and p[0]<-33,(.8,1.5),.1)
scatter('lily',150,2,9.3,-50,34,WATER+.012,lambda p:n3(p,.25)>.52,(.7,1.5),0);scatter('lily',70,-9,9,-61,-43,WATER+.012,lambda p:5<math.hypot(p[0],p[2]-CZ)<8.2 and n3(p,.3)>.45,(.8,1.6),0);scatter('reed',240,13.9,20.2,-35,35,-1.45,lambda p:n3(p,.2)>.55 and (p[2]+28)**2>10,(.8,1.3),0);scatter('reed',90,2,9.4,-19.5,-7.5,-1.5,lambda p:3.2<math.hypot((p[0]-5.9)/1.,(p[2]+13.5)/1.1)<4.9,(.8,1.3),0);scatter('reed',60,1.8,9.5,16,26,-1.6,lambda p:n3(p,.3)>.45,(.8,1.2),0)
def vine(p,L,out=V(0,0,0),dens=8.5,spread=.07):
    p=np.asarray(p,float).copy();y=p[1];k=int(L*dens)
    for i in range(k):
        p[1]-=L/k;p[0]+=r.normal(0,spread);p[2]+=r.normal(0,spread);R=RY(r.uniform(0,360))@RX(r.uniform(52,95));S.plant('leaf',p+out*r.uniform(0,1),r.uniform(.10,.20)*(1.1-.4*i/k),R=R,tint=.5+.3*(y-p[1])/L)
for (a,b,c,d),n in zip(HOLES,(74,40,16)):                                         # curtains from the broken edges
    i=0;tries=0
    while i<n and tries<4000:
        tries+=1;t=r.uniform(0,360);q=r.uniform(.8,1.5);x,z=a+math.cos(math.radians(t))*c*q,b+math.sin(math.radians(t))*d*q
        if abs(x)>12.4 or abs(z)>35.5:continue
        y=9.3+math.sqrt(13.0**2-x*x);p=V(x,y,z)
        if open_(p) or not open_(p,1.3):continue
        vine(p,r.uniform(1.2,6.5)*(1.4 if x>6 else 1),dens=6.5);i+=1
for i in range(900):                                                             # and from the broken dome
    a,e=r.uniform(262,385),r.uniform(16,80);p=TH(a,(RR)*math.cos(math.radians(e)),10.4+RR*math.sin(math.radians(e)))
    if dome_open(p) or not(dome_open(p+V(0,1.2,0)) or dome_open(TH(a+5,(RR)*math.cos(math.radians(e)),p[1])) or dome_open(TH(a-5,(RR)*math.cos(math.radians(e)),p[1]))):continue
    if r.random()<.34:vine(p,r.uniform(1,5.5),dens=6.5)
for i in range(60):z=r.uniform(-35,35);sg=r.choice((-1,1));x=sg*(11.9 if sg<0 else 11.2);damp((x,6,z))>.16 and vine((x,r.uniform(5.5,9.3),z),r.uniform(1,3.6),V(-sg*.06,0,0),7)
for i in range(150):a=r.uniform(90,290) if i%3 else r.uniform(0,360);p=V(CO[0]+math.cos(math.radians(a))*(CR-.16),r.uniform(3.2,4.6),CO[1]+math.sin(math.radians(a))*(CR-.16));abs((a+180)%360-180)>16 and vine(p,r.uniform(.8,3.2),dens=7)
for i in range(120):z=r.uniform(-34,36);p=(21.68,r.uniform(5,9.6),z);n3(p,.25)>.42 and vine(p,r.uniform(1,4),V(.06,0,0),6)
for u in(12.5,22.):[vine((-20.2+r.uniform(-1,1),4.0,-20-u+r.uniform(-1.8,1.8)),r.uniform(.6,2.4),dens=7) for _ in range(9)]
# ================================================================ the train, as it came
S.train(TRAIN,-8,2.5,.3)
# ================================================================ places
NODES=dict(Train=(-5.2,0,.3),PlatformSouth=(-2.4,0,16),PlatformNorth=(-5.1,0,-17.5),OverTheTrack=(-8.3,0,-22),SideDoor=(-13.9,0,-22),CorridorTurn=(-20.2,0,-22.3),CorridorLow=(-20.2,-1.22,-34),CorridorUp=(-20.2,0,-45.5),PassageMid=(-20.2,0,-52),CourtDoor=(-25.8,0,-52),Court=(-31.2,0,-51.4),RotundaWest=(-12.8,0,-52),RotundaSouth=(-7.2,0,-41.6),Threshold=(-5.1,0,-35),BridgeWest=(-.4,0,-43.4),BridgeTop=(5.5,.28,-43.4),BridgeEast=(11.3,0,-43.6),RotundaEast=(12.5,0,-51.1),GateHall=(18.6,0,-52),GateSteps=(26,-.7,-52),Gate=(32,-.72,-52),Shore1=(41.5,-1.75,-55.5),Shore2=(51,-2.0,-67.5),Shore3=(60.5,-.95,-75.2),Exit=(70.0,-.15,-82.3))
def under(X,Z):                                                                  # the walking floor of the whole place on a one metre net
    y=np.where(footprint(X,Z),.0,land(X,Z));y=np.where((X>1.2)&(X<9.9)&(Z>-42)&(Z<36.5),-1.88,y);y=np.where((X>13.9)&(X<20.4)&(np.abs(Z)<36.2),-1.45,y);q=np.hypot(X-CX,Z-CZ);y=np.where(q<10.6,np.minimum(-2.1+2.1*np.clip((q-5.7)/5.,0,1),y),y)
    return np.where((X>-22.5)&(X<-17.9)&(Z<-20)&(Z>-50.2),DIP(-20-Z),y)
bx,bz=np.meshgrid(np.arange(-46,93.),np.arange(-104,41.));S.bed=(-46.,-104.,under(bx,bz))
S.fence([(21.5,-2,34.5),(88,-4,34.5),(88,-4,-102),(22,2,-102),(15,2,-68)])
for x0,x1,z0,z1 in((-13.5,21.3,-36.8,37),(-15.5,15.5,-66,-37),(-24,-15,-54,-20),(-40,-24,-59,-45),(15,31,-55,-49)):S.sheet('bed',np.array([[(x0,-3.2,z0),(x1,-3.2,z0)],[(x0,-3.2,z1),(x1,-3.2,z1)]],float),(.1,.1,.1,0),flip=True)   # dark earth under the joints of the floors
S.meta=dict(wet=[[-60,-110,24,45]],wetline=WATER,still=[[1.2,-42,9.9,36.3],[13.8,-36,20.4,36],[-10.7,-62.7,10.7,-41.95],[-22,-44,-18.4,-26]],mirrored=[-26,-68,21,37],seaFrom=24.,lowest=SEA-1.3,water=WATER,sea=SEA,sun=[float(x) for x in SUN],nodes={k:[float(x) for x in v] for k,v in NODES.items()},
  ways=['Train-PlatformSouth','Train-PlatformNorth','PlatformNorth-OverTheTrack','OverTheTrack-SideDoor','SideDoor-CorridorTurn','CorridorTurn-CorridorLow','CorridorLow-CorridorUp','CorridorUp-PassageMid','PassageMid-CourtDoor','CourtDoor-Court','PassageMid-RotundaWest','RotundaWest-RotundaSouth','RotundaSouth-Threshold','Threshold-PlatformNorth','RotundaSouth-BridgeWest','BridgeWest-BridgeTop','BridgeTop-BridgeEast','BridgeEast-RotundaEast','RotundaEast-GateHall','GateHall-GateSteps','GateSteps-Gate','Gate-Shore1','Shore1-Shore2','Shore2-Shore3','Shore3-Exit'],
  way=[[float(x) for x in p] for p in WAY[::4]],
  shafts=[[5,20,-14,7.4],[8,18.6,20,4.4],[-4,21.5,-31,2.2],[CX,25,CZ,3.],[9.,21,-59.,7.]])
for p in list(NODES.values()):S.probes.append((p[0],p[1]+.9,p[2]))
for x in np.arange(-12,20,2.):
    for z in np.arange(-35,36,2.5):S.probes.append((x,.9 if not(1.6<x<9.5 or x>14) else -.5,z))
for q in(3,6.5,9.5,12.8):
    for a in range(0,360,24):S.probes.append(tuple(TH(a,q,.9 if q>10 else -.2)))
for a in range(266,350,12):S.probes.append(tuple(TH(a,13.7,6.1)))
for q in(1,4,6.8):[S.probes.append((CO[0]+math.cos(a)*q,.9,CO[1]+math.sin(a)*q)) for a in np.arange(0,6.28,6.28/(3+q*1.6))]
for z in np.arange(-50,-21,2.5):S.probes.append((-20.2,float(DIP(-20-z))+.9,z))
for x in np.arange(-25,-13,2.):S.probes+=[(x,.9,-52)]
for x in(-18,-15.5):S.probes+=[(x,.9,-22)]
for x in np.arange(15.5,34,2.):S.probes+=[(x,.4,-52)]
for z in np.arange(-6.,11,1.5):S.probes.append((-8,1.,z))
for x in np.arange(24,82,6.):
    for z in np.arange(-98,38,8.):
        if not foot1(x,z):S.probes.append((x,ld(x,z)+.9,z))
for a,b in(('Shore3','Exit'),('BridgeTop','BridgeEast'),('BridgeEast','RotundaEast'),('Threshold','BridgeWest')):
    A,B=V(*NODES[a]),V(*NODES[b])
    for k,(c,z,R,step) in enumerate(S.boxes):
        t=[np.all(np.abs(R.T@(A+(B-A)*u+V(0,.8,0)-c))<z/2+.35) for u in np.linspace(0,1,40)]
        if any(t):print('SAVED blocked',a,b,'box',c.round(1),z.round(1),step)
S.finish()
S.bake(SUN,3.4,samples=24 if QUICK else 192,shade=S.fullshade,lamps=5.,bounce=1.7)
S.save(OUT)
