"""Variant B, Forgotten Hillside: the train stands on an old terrace of a mountain, high above a valley and the ocean.

blender -b --factory-startup -P Tools/arrival_hillside.py -- <folder with the carriage> <out file> [quick]
"""
import sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from arrival_kit import *
ARG=sys.argv[sys.argv.index('--')+1:];TRAIN,OUT=ARG[:2];QUICK='quick' in ARG
S=Place('forgotten-hillside',11);r=S.r
SUN=unit(V(.618,.597,-.25));SEA=-37.;POOL=(6.6,-62.);WATER=-12.95
NODES=dict(Train=(2.55,-.04,.3),Meadow=(8.2,-1.25,-9),Lookout=(15.4,-1.65,-23),StairTop=(14.5,-2.35,-32),StairTurn=(25.5,-7.9,-40.5),Ravine=(20,-11.0,-50.5),Hollow=(13.6,-12.55,-58),Ford=(31,-14.6,-55.5),Bend=(45,-18.4,-48),Terraces=(55,-21.6,-35),RuinGate=(66.5,-24.9,-25),Valley=(78.5,-27.8,-18.5),Exit=(90,-29.9,-15.5))
WAYS=['Train-Meadow','Meadow-Lookout','Lookout-StairTop','StairTop-StairTurn','StairTurn-Ravine','Ravine-Hollow','Ravine-Ford','Ford-Bend','Bend-Terraces','Terraces-RuinGate','RuinGate-Valley','Valley-Exit']
N=lambda k:V(*NODES[k]);MAIN=np.array([N(k) for k in('Meadow','Lookout','StairTop','StairTurn','Ravine','Ford','Bend','Terraces','RuinGate','Valley','Exit')]+[V(99,-31,-14.5),V(118,-32,-20)])
SIDE=np.array([N('Ravine'),N('Hollow')])
STREAM=np.array([(10.3,-13.0,-62.6),(16,-13.6,-64),(23,-14.5,-61.5),(29.5,-15.2,-60),(33.2,-15.7,-56.2),(38,-17.0,-55.5),(47,-19.9,-56),(60,-23.4,-50),(74,-27.2,-43),(92,-30.9,-38),(112,-32.9,-34)],float)
# ================================================================ the land
broken=lambda z:smooth(-21.5,-18,z)*smooth(-7.5,-11,z)                             # here the old wall has given way
RAV=lambda x,z:np.exp(-((z+59.5+5*np.sin(x*.05))/(8.6+np.maximum(x,0)*.05))**2)
def ways(X,Z):
    D,H=path_d(X,Z,MAIN);d,h=path_d(X,Z,SIDE);k=d<D;return np.where(k,d,D),np.where(k,h,H)
def land(X,Z):
    X,Z=np.broadcast_arrays(np.asarray(X,float),np.asarray(Z,float));a=fb2(X,Z,.021,5);b=fb2(X,Z,.085,4)-.5;c=fb2(X,Z,.42,3)-.5;rg=ridge(X,Z,.018,5,3.)
    xs=8.5+8.5*np.exp(-((Z+21)/10.)**2)+3.*np.sin(Z*.09)+b*5;d=X-xs
    low=-1.22+c*.16-3.3*smooth(0,7,d)-np.maximum(d-2,0)*.318+b*np.clip(d,0,26)*.24+(rg-.4)*np.clip(d-4,0,30)*.13
    val=-31.6+b*3.2+(a-.5)*5-7.5*smooth(120,172+18*np.sin(Z*.021),X);low=np.where(X>70,low*(1-smooth(72,112,X))+val*smooth(72,112,X),low)
    u=-5.45-X;w=broken(Z);up=-1.15+c*.12+(4.9*(1-w)*smooth(-.3,.55,u)+w*np.minimum(np.maximum(u+2.2,0)*.88,4.9+np.maximum(u,0)*.1))+np.maximum(u,0)*.42+b*np.clip(u,0,30)*.34
    up=up+13*smooth(-1.5,4,u-13+(a-.5)*26+b*9)+(rg-.35)*np.clip(u-8,0,60)*.40+24*smooth(-3,7,u-44+(a-.5)*46+b*14)+34*smooth(-4,12,u-86+(a-.5)*60)+np.maximum(u-60,0)*.36
    y=np.where(X<-5.0,up,low);y=np.where((X>=-5.0)&(X<8.5),-1.2+c*.14-np.maximum(X-5,0)*.02,y)*1.
    y=np.where((X>=-5.0)&(X<8.5),y+(low-y)*smooth(6.,8.5,X),y)
    s=smooth(56.5,70,Z+c*3);y=y+s*(9+10*a)*smooth(34,6,np.abs(X+6))                         # the spur that swallowed the line in the south
    g=RAV(X,Z);y=y-g*(13.4*smooth(-40,-5,X)*(1-.66*smooth(6,60,X)))*1.0                     # the ravine
    q=np.hypot(X-13.4,Z+58.6);y=y+(np.minimum(y*0-12.6+c*.14,y+3)-y)*smooth(7.4,4.6,q)        # the floor of the hollow
    D,H=ways(X,Z);k=smooth(4.6+8*smooth(43,51,X)*smooth(84,74,X),1.7+2.6*smooth(43,51,X)*smooth(84,74,X),D+b*1.3*(D>2));y=y*(1-k)+(H-.03+c*.05)*k
    p=np.hypot(X-POOL[0],Z-POOL[1])+c*1.1;y=np.minimum(y,np.where(p<4.9,-12.6-1.25*smooth(4.3,1.6,p),99))
    Ds,Hs=path_d(X,Z,STREAM);wide=.9+np.maximum(X-20,0)*.022;y=np.where(Ds<9,np.minimum(y,Hs+.35+np.maximum(Ds-wide,0)*.75-.55*smooth(wide+.35,wide*.3,Ds)),y)
    return y
LG=Grid(land,-60,130,-130,90,.5);ld=lambda x,z:LG(x,z)
WG=Grid(lambda X,Z:ways(X,Z)[0],-10,110,-90,62,.5);SG=Grid(lambda X,Z:path_d(X,Z,STREAM)[0],-10,130,-90,62,.5)
def paint(X,Z,Y,ny):
    D,_=ways(X,Z);w=fb2(X,Z,.8,3)-.5;Ds,_=path_d(X,Z,STREAM);tr=smooth(2.3,1.2,np.abs(X)+w*.8)*smooth(-29,-17,Z+w*9)*smooth(60,54,Z)
    return np.stack([np.clip(np.maximum(smooth(1.35,.45,D+w*1.5),tr*.75)+smooth(3.4,1.0,np.hypot(X-3.2,Z-.3)+w)*.5,0,1),fb2(X,Z,.055,3),np.clip(smooth(.84,.66,ny+w*.14)+smooth(1.6,.7,Ds+w)*.8,0,1),smooth(SEA+2.2,SEA+1.,Y+w)*(X>100)],-1)
xs=np.r_[np.arange(-190,-60,4.2),np.arange(-60,-26,2.),np.arange(-26,-7,1.),np.arange(-7,96,.78),np.arange(96,150,2.6),np.arange(150,216,6)];zs=np.r_[np.arange(-330,-130,9),np.arange(-130,-84,2.6),np.arange(-84,64,.8),np.arange(64,110,2.6),np.arange(110,330,9)]
S.relief('ground',land,xs,zs,paint,solid=lambda x,z:(x>-16)&(x<108)&(z>-86)&(z<62))
S.relief('sea',lambda X,Z:np.full(X.shape,SEA),np.r_[np.arange(128,216,4),np.arange(216,500,24),np.arange(500,2900,160)],np.r_[np.arange(-2600,-330,150),np.arange(-330,330,10),np.arange(330,2600,150)],lambda X,Z,Y,ny:np.stack([np.clip((SEA-land(X,Z))/8,0,1),np.zeros_like(X),np.zeros_like(X),np.zeros_like(X)],-1))
# the stream: a thin skin of quick water over the stones
P=curve(STREAM,7);T=np.gradient(P,axis=0);T[:,1]=0;T/=np.linalg.norm(T,axis=1,keepdims=True);Q=np.stack([T[:,2],0*T[:,0],-T[:,0]],1);Wd=(1.05+np.maximum(P[:,0]-20,0)*.026)[:,None]
S.sheet('sea',np.stack([P+Q*Wd*u+V(0,.02,0) for u in np.linspace(-1,1,7)],1),np.stack([np.stack([np.full(len(P),.012+.055*(1-u*u)),0*P[:,0],0*P[:,0],0*P[:,0]],-1) for u in np.linspace(-1,1,7)],1),flip=True)
for i in range(150):
    k=r.integers(0,len(P));e=r.choice((-1,1));p=P[k]+Q[k]*e*Wd[k]*r.uniform(.75,1.5);a=r.uniform(.16,.62)
    if WG(p[0],p[2])>1.1:S.boulder((p[0],ld(p[0],p[2])+a*.1,p[2]),(a*1.25,a*.7,a),moss=r.uniform(0,.6),solid=False,seg=(10,7))
# ================================================================ the line
bal=lambda X,Z:-1.40+(fb2(X,Z,.9,4)-.5)*.16+.10-.16*smooth(1.0,2.2,np.abs(X))-.5*smooth(-15,-27,Z+(fb2(X,Z,.5,3)-.5)*9)-.15
S.relief('gravel',lambda X,Z:bal(X,Z)+.2,np.arange(-2.4,2.5,.4),np.arange(-30,58,.5),lambda X,Z,Y,ny:np.stack([fb2(X,Z,.5,3),fb2(X,Z,.22,3,5.),np.clip(fb2(X,Z,.3,3,9.)+.55*smooth(-6,-22,Z),0,1),np.zeros_like(X)],-1))
S.rails([(0,-1.12,60),(0,-1.12,-15),(-.05,-1.15,-20),(-.2,-1.27,-25),(-.5,-1.46,-29)],rust=.55,lost=lambda p:p[2]<-9 and noise1(p[2]*.9,1,4)>.62-.02*(-9-p[2]))
S.rails([(.9,-.95,-31),(1.5,-1.12,-35),(1.9,-1.6,-38.6)],rust=1.,lost=lambda p:noise1(p[2]*1.3,5,2)>.35)
S.train(TRAIN,0,2.5,.3)
# a ledge of great old stones happens to lie before the one open door
for k,(x0,x1,y) in enumerate(((1.56,3.5,-.04),(3.5,4.25,-.34),(4.25,5.0,-.64),(5.0,5.8,-.94))):
    z=-2.9-k*.25
    while z<3.2+k*.2:
        L=r.uniform(1.1,1.9);S.block('stone',((x0+x1)/2,y-.5,z+L/2),(x1-x0-.02,1.0,L-.02),RZ(r.normal(0,.5))@RX(r.normal(0,.5)),bevel=.06,moss=.25+.4*n3((x0,0,z),.6));z+=L
    S.solid((x0,y-1.2,-2.9-k*.25),(x1,y,3.9+k*.2))
S.solidt([V(3.4,-.04,-2.9),V(3.4,-.04,3.9),V(6.6,-1.24,4.3),V(6.6,-1.24,-3.6)],[(0,1,2),(0,2,3)])
# ================================================================ the wall that holds the mountain
mw=lambda p:.15+.75*float(smooth(.40,.66,n3(p,.33)))*float(smooth(-1.5,3.,p[1])*.5+.5)
S.wall((-5.4,58),(-5.4,-33),-1.9,4.3,1.15,.66,1.5,inner=-1,both=True,top=lambda u:4.3-1.5*float(smooth(.5,.8,n3((u,0,0),.12))),moss=mw,keep=lambda p:float(broken(p[2]))<.5+.3*(n3(p,.7)-.5) )
S.solid((-6.0,-2,-7.5),(-4.8,9,58));S.solid((-6.0,-2,-33),(-4.8,9,-21))
for z in np.arange(-29,57,8.6):
    if float(broken(z))>.1:continue
    for j in range(8):S.block('stone',(-4.55-.09*j,-1.5+j*.66,z),(1.3-.13*j,.645,1.9-.05*j),bevel=.06,moss=mw((-4.5,j*.66-1.5,z)))
    S.solidb((-4.7,.6,z),(1.2,5,1.8))
for z in np.arange(-24.7,52,8.6):                                                  # blind arches with signs nobody can read
    if float(broken(z))>.05:continue
    c=V(-4.80,1.35,z);S.arch(c,RY(90),1.55,.34,.44,moss=.25);S.ring('inlay',c+V(.04,.1,0),RY(90),.86,.13,.06,36);S.ring('stone',c+V(.04,.1,0),RY(90),1.14,.15,.08,36);S.sign('gold' if int(z)%3==0 else 'inlay',c+V(.06,.1,0),RY(90),.95,int(z)+70)
    for e in(-1,1):
        for j in range(4):S.block('stone',V(-4.80,-1.1+j*.62,z+e*1.78),(.36,.60,.44),bevel=.04,moss=.3)
S.rubble((-4.6,-1.2,-14.3),4.4,110,(.35,1.7),1.2,moss=.5,ground=ld,solid=True)
# the line's end in the south: a mouth choked with earth long ago
S.wall((-7,57.5),(7.5,57.5),-2,8.4,1.5,.72,1.6,holes=[(7.,5.6,-2,2.4,True)],inner=1,both=True,top=lambda u:8.4-1.9*n3((u,0,3),.3)-.03*(u-7)**2,moss=mw)
for q,w_,m in((3.9,.26,'stone'),(3.55,.12,'inlay')):S.ring(m,(0,2.4,56.72),RY(180),q,w_,.14,48,a=(0,180))
for k in range(11):a=10+k*16;S.sign('inlay',V(0,2.4,56.70)+RY(180)@V(math.cos(math.radians(a))*4.35,math.sin(math.radians(a))*4.35,0),RY(180)@RZ(a-90),.5,40+k)
S.rubble((0,-1.3,59),3.6,90,(.4,1.7),2.6,moss=.55)
# ================================================================ the viaduct over the ravine
def fallen(p):return (p[2]<-61.5+2.2*n3(p,.5) and p[2]>-69+2.5*n3(p,.6) and p[1]>-9.8+2.6*n3((p[0],0,p[2]),.6)) or (p[1]>-3.2 and n3((0,0,p[2]),.3)>.60)
S.wall((0,-36.5),(0,-84),-17,-1.6,4.3,.84,1.9,holes=[(8.,8.,-17,-6.9,True),(19.,8.,-17,-6.9,True),(30.,8.,-17,-6.9,True),(41.,8.,-17,-6.9,True)],inner=-1,both=True,moss=lambda p:.12+.6*float(smooth(.42,.68,n3(p,.25))),keep=lambda p:not fallen(p))
S.floor(-2.5,2.5,-84,-35.5,-1.35,cell=1.6,thick=.42,moss=lambda p:.3+.6*n3(p,.4),keep=lambda p:not fallen((p[0],-2.,p[2])),solid=False)
for sg in(-1,1):
    for k in range(40):
        z=-36.3-k*1.2;p=(sg*2.3,-1.0,z)
        if not fallen((p[0],-2.,z)) and noise1(k*.5,sg*3,1)>.38:S.block('stone',p,(.42,.66,1.16),bevel=.06,moss=.4)
    for c in(-44.5,-55.5,-77.5):
        S.ring('inlay',(sg*2.20,-2.9,c-5.5),RY(90*sg),.62,.13,.07,28);S.ring('stone',(sg*2.20,-2.9,c-5.5),RY(90*sg),.95,.2,.10,28);S.sign('gold',(sg*2.22,-2.9,c-5.5),RY(90*sg),.62,int(-c))
S.rubble((4.6,-12.8,-66.5),4.0,80,(.5,2.2),1.5,moss=.6,ground=ld,solid=True);S.rubble((-4,-12,-66),4,40,(.5,2.0),1.2,moss=.6,ground=ld)
# ================================================================ the hollow with the spring: the quiet place
hc=(13.6,-58.)
for q,w_,m in((2.35,.34,'stone'),(1.80,.15,'inlay'),(1.05,.26,'stone'),(.40,.40,'gold')):S.ring(m,(hc[0],-12.56,hc[1]),RX(-90),q,w_,.06,52)
for k in range(12):a=k*30;S.sign('inlay',V(hc[0],-12.55,hc[1])+RX(-90)@V(math.cos(math.radians(a))*1.44,math.sin(math.radians(a))*1.44,0),RX(-90)@RZ(a-90),.38,900+k)
for k in range(7):                                                               # a half circle of seats, some sunk
    a=math.radians(-62-k*21);x,z=hc[0]+math.cos(a)*5.2,hc[1]+math.sin(a)*5.2
    if WG(x,z)>1.8 and SG(x,z)>1.5:S.block('stone',(x,-12.38-.1*noise1(k*1.7,0,0),z),(1.7,.66,.8),RY(-90-math.degrees(a))@RZ(r.normal(0,2.5)),bevel=.08,moss=.5);S.solidb((x,-12.4,z),(1.6,.62,.75),RY(-90-math.degrees(a)))
for x,z,a,b,c in((3.9,-57.2,1.6,1.5,1.3),(9.8,-66.6,1.9,1.3,1.5),(3.2,-64.5,1.3,1.1,1.4),(18.6,-65.8,2.0,1.6,1.7),(21.5,-54.6,1.5,1.2,1.3),(8.2,-50.4,2.3,2.0,2.1)):S.boulder((x,ld(x,z)+b*.3,z),(a,b,c),moss=.55)
# ================================================================ the path down
S.steps(N('StairTop')+V(0,.02,0),N('StairTurn')+V(0,.02,0),2.5,24,moss=.35,lift=.11,skip={(5,1),(11,0),(12,0),(18,1),(19,1)})
S.steps(N('StairTurn')+V(0,.02,0),N('Ravine')+V(0,.02,0),2.3,14,moss=.45,lift=.11,skip={(4,0),(9,1)})
for a,b,off in(('Lookout','StairTop',.5),('Ravine','Hollow',.0),('Ravine','Ford',0),('Ford','Bend',0),('Bend','Terraces',0),('Terraces','RuinGate',0),('RuinGate','Valley',0),('Valley','Exit',0),('Meadow','Lookout',0)):
    A,B=N(a),N(b);L=np.linalg.norm(B-A);k=int(L/1.15);yaw=math.degrees(math.atan2((B-A)[0],(B-A)[2]))
    for i in range(k):
        if noise1(i*.55,A[0],1)<.47:continue
        p=A+(B-A)*(i+.5)/k;x,z=p[0]+r.normal(0,.35),p[2]+r.normal(0,.2)
        if SG(x,z)>1.5:S.block('stone',(x,ld(x,z)-.045,z),(r.uniform(.7,1.2),.2,r.uniform(.55,.95)),RY(yaw+r.normal(0,14)),bevel=.05,moss=.3)
for k,(dx,dz) in enumerate(((-1.25,.35),(-.45,.0),(.35,-.2),(1.1,.1))):                # stepping stones at the ford
    d=unit(N('Bend')-N('Ford'));p=V(33.6,0,-56.)+d*(dx*1.0)+V(-d[2],0,d[0])*dz*.2;Hy=float(path_d(np.array([p[0]]),np.array([p[2]]),MAIN)[1][0]);S.block('stone',(p[0],Hy-.16,p[2]),(.95,.5,.85),RY(k*37),bevel=.1,moss=.25,rough=.03)
def post(at,h,seed,yaw=0,tilt=0):                                                 # a way stone with one sign
    p=np.asarray(at,float);R=RY(yaw)@RZ(tilt);S.block('stone',p+V(0,h/2-.25,0),(.62,h+.3,.46),R,bevel=.07,moss=.35,cell=.6);S.block('stone',p+V(0,.05,0),(1.0,.3,.85),RY(yaw),bevel=.06,moss=.4);S.sign('inlay',p+V(0,h*.68,0)+R@V(0,0,.235),R,.42,seed);S.solidb(p+V(0,h/2,0),(.6,h,.45),R)
for i,(k,ox,oz,h,t) in enumerate((('Lookout',-2.3,1.2,1.7,3),('StairTop',-2.3,-.6,1.5,-4),('StairTurn',2.5,-1.6,1.6,5),('Ravine',2.4,1.6,1.2,-9),('Bend',2.2,1.8,1.6,4),('Terraces',-2.4,-1.6,1.8,-3),('Valley',2.0,2.3,1.5,7))):p=N(k);x,z=p[0]+ox,p[2]+oz;post((x,ld(x,z),z),h,700+i,r.uniform(-60,60),t)
# the lookout: a worn parapet over the edge
for k in range(13):
    a=math.radians(-62+k*10.5);x,z=13.2+math.cos(a)*6.9,-22.5+math.sin(a)*6.9;y=-1.75
    if k not in(3,8):
        S.block('stone',(x,y+.24,z),(1.22,1.0,.62),RY(-90-math.degrees(a)),bevel=.07,moss=.4);S.solidb((x,y+.3,z),(1.25,1.1,.6),RY(-90-math.degrees(a)))
        if k%4!=1:S.block('stone',(x,y+.84,z),(1.28,.2,.78),RY(-90-math.degrees(a)),bevel=.06,moss=.5)
# old field terraces along the slope, walls that follow the contour
for (a,b,y0,y1) in(((50.5,-29.5),(61,-20.5),-24,-18.6),((40,-41.5),(50,-28.8),-20.5,-15.0),((62,-37),(75,-29),-29,-23.6),((28,-31),(38,-21),-13.5,-8.6)):
    y0,y1=min(ld(*a),ld(*b))-1.4,max(ld(*a),ld(*b))+1.3;L=math.hypot(b[0]-a[0],b[1]-a[1]);g=lambda u,a=a,b=b,L=L:ld(a[0]+(b[0]-a[0])*u/L,a[1]+(b[1]-a[1])*u/L)+1.25-1.5*float(smooth(.5,.75,n3((u,a[0],0),.3)))
    S.wall(a,b,y0,y1,.95,.52,1.15,inner=1,both=True,top=g,moss=lambda p:.25+.6*n3(p,.4))
# the gate on the way to the valley
GP=N('RuinGate');d=unit(N('Valley')-N('Terraces'));GR=RY(math.degrees(math.atan2(d[0],d[2])));S.arch(GP+V(0,3.9,0),GR,2.45,1.7,.9,moss=.35)
for e in(-1,1):
    for j in range(7):S.block('stone',GP+V(0,.05+j*.62,0)+GR@V(e*3.15,0,0),(1.55-.06*(j%2),.61,1.8),GR,bevel=.07,moss=.35)
    S.solidb(GP+V(0,1.9,0)+GR@V(e*3.15,0,0),(1.5,5.,1.7),GR);S.block('stone',GP+V(0,-.1,0)+GR@V(e*3.15,0,0),(2.1,.6,2.2),GR,bevel=.08,moss=.4);a,b=GP+GR@V(e*3.9,0,0),GP+GR@V(e*10.5,0,0);a,b=(a,b) if e>0 else (b,a)
    S.wall((a[0],a[2]),(b[0],b[2]),-28.5,-20.6,1.1,.6,1.3,inner=1,both=True,top=lambda u,a=a,b=b,e=e:ld(a[0]+(b[0]-a[0])*u/6.6,a[2]+(b[2]-a[2])*u/6.6)+(2.6-.36*(u if e>0 else 6.6-u))+.7*n3((u,3,e),.6),moss=lambda p:.45)
for k in range(3):S.ring('inlay',GP+V(0,6.9,0)+GR@V(0,0,.02),GR,1.2-k*.35,.14,.5-.1*k,30)
S.ring('stone',GP+V(0,6.9,0)+GR@V(0,0,-.2),GR,1.45,.3,.7,36,a=(-40,215))
# a toppled colonnade beside the lower path: it once led to the gate
for i,t in enumerate((.12,.36,.6,.84)):
    for e in(-1,1):
        p=N('Terraces')+(N('RuinGate')-N('Terraces'))*t+V(-d[2],0,d[0])*e*3.4;y=ld(p[0],p[2]);h=(3.3,1.1,3.7,.6,2.2,3.5,.8,2.9)[i*2+(e>0)];S.block('stone',(p[0],y+.1,p[2]),(1.35,.5,1.35),GR,bevel=.06,moss=.4);S.lathe('stone',(p[0],y+.3,p[2]),[(.50,0),(.47,.2),(.44,h*.5),(.42,h),(.25,h+.1),(.01,h+.14)],18,flute=18,depth=.045,data=(.5,.5,.3,0));S.solidb((p[0],y+h/2,p[2]),(.85,h+.5,.85))
# ================================================================ rocks with a reason: under the cliffs, along the edges
for i in range(230):
    x,z=(r.uniform(-34,-7),r.uniform(-80,56)) if i%2 else (r.uniform(10,104),r.uniform(-84,58))
    if x>-7 and (WG(x,z)<3.2 or SG(x,z)<1.6 or math.hypot(x-hc[0],z-hc[1])<8 or math.hypot(x-13,z+22)<8):continue
    if x<-5 and float(broken(z))>.2 and x>-10:continue
    st=abs(ld(x+1,z)-ld(x-1,z))+abs(ld(x,z+1)-ld(x,z-1))
    if st<.9 and r.random()<.7:continue
    a=r.uniform(.5,1.5)*(1.5 if r.random()<.18 else 1);S.boulder((x,ld(x,z)+a*.12,z),(a*1.25,a*r.uniform(.7,1.1),a),moss=r.uniform(.1,.6),solid=x>-7,seg=(14,9))
# ================================================================ the far world
def range_(x0,x1,z0,z1,dx,dz,f,snow):
    S.relief('far',f,np.arange(x0,x1,dx),np.arange(z0,z1,dz),lambda X,Z,Y,ny:np.stack([np.full_like(X,.5),fb2(X,Z,.01,3),smooth(snow,snow+70,Y+60*(fb2(X,Z,.02,3)-.5)),smooth(snow-120,snow-30,Y)*.5],-1))
edge=lambda X,Z,x0,x1,z0,z1,m:smooth(x0,x0+m,X)*smooth(x1,x1-m,X)*smooth(z0,z0+m,Z)*smooth(z1,z1-m,Z)
range_(-240,760,-1500,-420,16,15,lambda X,Z:-44+edge(X,Z,-240,760,-1500,-420,230)*(ridge(X,Z,.0035,6,1.)*330*smooth(760,120,X)+40*ridge(X,Z,.016,4,2.)),210.)          # north: the long range that runs down to the sea
range_(-200,700,420,1500,16,15,lambda X,Z:-44+edge(X,Z,-200,700,420,1500,230)*(ridge(X,Z,.0032,6,7.)*300*smooth(700,60,X)+34*ridge(X,Z,.017,4,8.)),220.)
range_(-900,-176,-700,700,16,16,lambda X,Z:20+smooth(-176,-420,X)*(ridge(X,Z,.0036,6,4.)*470)+44*ridge(X,Z,.015,4,5.)+smooth(-170,-240,X)*62,250.)        # above us
range_(200,620,-430,-210,9,9,lambda X,Z:-44+edge(X,Z,200,620,-430,-210,95)*(24+62*ridge(X,Z,.010,5,3.)),400.)                                                 # a headland across the bay
for i,(x,z,a,b,c) in enumerate(((720,-180,70,60,44),(840,-40,40,90,34),(930,160,90,52,60),(640,250,44,38,36),(1250,-420,160,120,90),(1400,300,190,90,110),(560,40,16,34,14),(590,66,10,20,11))):S.boulder((x,SEA-6,z),(a,b,c),'far',60+i,0.,False,(40,24))
# what somebody has built there once, larger than any need: a ring by the sea, and the arches that led to it
RG=V(300,-30,-118);RR_=RY(62);S.arch(RG+V(0,34,0),RR_,31,13,10,'far',a0=-58,a1=176,key=False);S.block('far',RG+RR_@V(34,-4,0),(26,18,22),RR_,bevel=1.4,cell=6);S.block('far',RG+RR_@V(-35,-5,3),(24,15,22),RR_@RZ(9),bevel=1.4,cell=6)
S.arch(RG+V(0,34,0)+RR_@V(0,0,7),RR_,25.5,3,2.4,'gold',a0=-50,a1=170,key=False)
AQ0,AQ1=V(150,-36,-196),V(268,-36,-128);n_=7
for k in range(n_+1):
    p=AQ0+(AQ1-AQ0)*k/n_;yw=math.degrees(math.atan2(-(AQ1-AQ0)[2],(AQ1-AQ0)[0]));R=RY(yw)
    if k!=4:S.block('stone',p+V(0,15,0),(5,34,6),R,bevel=.5,cell=4,moss=.2,rough=.05);S.block('stone',p+V(0,32.4,0),(6.4,1.6,7.4),R,bevel=.3,cell=4,moss=.3)
    if k<n_ and k not in(3,4):S.arch(p+(AQ1-AQ0)/n_/2+V(0,32,0),R,7.0,5,2.2,key=False,moss=.25);S.block('stone',p+(AQ1-AQ0)/n_/2+V(0,43.2,0),(20,2.,6.4),R,bevel=.3,cell=4,moss=.5)
for i,(x,z,h) in enumerate(((132,58,21),(146,88,15),(168,46,27),(190,104,18))):          # four old towers in the valley
    y=ld(x,z) if x<130 else float(land(x,z));S.lathe('stone',(x,y-2,z),[(5.2,0),(4.7,h*.3),(4.2,h*.7),(4.3,h*.86),(5.0,h*.9),(5.0,h),(3.8,h+.1)],32,data=(.5,.5,.3,0));S.ring('stone',(x,y+h-2,z),RX(-90),4.0,1.2,1.6,24,a=(20,250))
# woods in the valley, as crowns
for i in range(900):
    x,z=r.uniform(104,178),r.uniform(-250,250);y=float(ld(x,z)) if x<129 and -129<z<89 else float(land(x,z))
    if y<SEA+2.2 or n3((x,0,z),.03)<.47 or SG(min(x,129),max(-89,min(61,z)))<7 and -90<z<62:continue
    if math.hypot(x-90,z+15.5)<62:
        if i%3==0:S.plant('tree%d'%(i%6),(x,y-.2,z),r.uniform(.9,1.4))
        continue
    a=r.uniform(2.6,5.2);S.boulder((x,y+a*.55,z),(a,a*.85,a),'far',int(i%40),0.,False,(9,6))
# ================================================================ green things
def steep(x,z):return math.hypot(ld(x+.5,z)-ld(x-.5,z),ld(x,z+.5)-ld(x,z-.5))
TREES=[]
for i in range(2600):
    x,z=(r.uniform(-58,-7.5),r.uniform(-118,84)) if i%2 else (r.uniform(8,104),r.uniform(-112,84))
    w=WG(x,z) if -10<x<110 and -90<z<62 else 99
    if w<4.0 or -7.6<x<9 or SG(x,z)<2.4 or math.hypot(x-hc[0],z-hc[1])<8.5 or math.hypot(x-17,z+22)<9 or steep(x,z)>1.15:continue
    if 9<x<46 and -32<z<32 and r.random()<.93:continue                                 # the view stays open
    if x>46 and -42<z<10 and r.random()<.75:continue
    if n3((x,0,z),.05)<.40 or any((a-x)**2+(b-z)**2<(17 if x<0 or z<-45 else 34) for a,b,*_ in TREES) or len(TREES)>330:continue
    y=ld(x,z);k=r.uniform(.75,1.35);TREES.append((x,z,y,k));S.plant('tree%d'%int(r.integers(0,6)),(x,y-.18,z),k)
    if -6<x<104 and -84<z<60:S.solidb((x,y+2,z),(.6*k,4.4,.6*k))
for x,z,k in((10.4,8.5,1.15),(18.9,-53.2,1.05),(5.6,-53.6,.9),(20.6,-62.6,1.1),(63.,-30.8,1.1),(10.8,-35.4,.95)):y=ld(x,z);TREES.append((x,z,y,k));S.plant('tree%d'%int(k*20%6),(x,y-.18,z),k);S.solidb((x,y+2,z),(.6,4.4,.6))
S.fullshade=[((x,y+6.3*k,z),(3.5*k,2.9*k,3.5*k)) for x,z,y,k in TREES]
for i in range(52000):
    x,z=(r.uniform(-5,40),r.uniform(-76,58)) if i%3 else (r.uniform(36,100),r.uniform(-72,20))
    d=WG(x,z);q=n3((x,0,z),.14);tr=abs(x)<2.0 and z>-27
    if d<.95 or SG(x,z)<1.25 or math.hypot(x-POOL[0],z-POOL[1])<4.6 or math.hypot(x-hc[0],z-hc[1])<2.8 or 1.3<x<6 and -3.6<z<4.2 or abs(x)<1.7 and -7.5<z<50 or tr and r.random()<.72 or r.random()>.30+q*1.0:continue
    st=steep(x,z)
    if st>1.0:continue
    y=ld(x,z);near=d<7 or x<16
    if not near and r.random()<.35:continue
    S.plant('meadow' if (d>1.7 and abs(x)>2.6 and q>.42) else 'grass',(x,y-.03,z),r.uniform(.7,1.3)*(.7 if d<1.7 else 1),tint=q)
    if i%17==0 and st<.6:S.plant('flower%d'%(int(q*9+i%2)%4),(x,y,z),r.uniform(.9,1.5))
    if i%61==0 and d>3.8 and abs(x)>4:S.plant('shrub',(x,y-.05,z),r.uniform(.45,.9))
    if i%41==0 and d>1.7:S.plant('fern',(x,y,z),r.uniform(.9,1.7))
for i in range(420):
    a=r.uniform(0,6.28);q=r.uniform(3.6,9.5);x,z=hc[0]+math.cos(a)*q-2,hc[1]+math.sin(a)*q-1;y=ld(x,z)
    if WG(x,z)>1.3 and SG(x,z)>1.2 and y>WATER+.05 and steep(x,z)<1.4:S.plant('fern' if i%4 else 'flower1',(x,y-.02,z),r.uniform(.8,1.8),tint=.5)
for i in range(70):
    a=r.uniform(0,6.28);q=r.uniform(3.2,4.5);S.plant('reed',(POOL[0]+math.cos(a)*q,-13.15,POOL[1]+math.sin(a)*q),r.uniform(.6,1.05)) if not(-.9<a-5.8<.9 or -.6<a<.6) else None
for i in range(22):a=r.uniform(0,6.28);q=r.uniform(.6,2.9);S.plant('lily',(POOL[0]+math.cos(a)*q,WATER+.012,POOL[1]+math.sin(a)*q),r.uniform(.7,1.2))
def vine(p,L,out=V(0,0,0),dens=7.,spread=.07):
    p=np.asarray(p,float).copy();y=p[1];k=int(L*dens)
    for i in range(k):p[1]-=L/k;p[0]+=r.normal(0,spread);p[2]+=r.normal(0,spread);S.plant('leaf',p+out*r.uniform(0,1),r.uniform(.10,.20)*(1.1-.4*i/k),R=RY(r.uniform(0,360))@RX(r.uniform(52,95)),tint=.5+.3*(y-p[1])/L)
for i in range(210):
    z=r.uniform(-32,56)
    if float(broken(z))<.1 and n3((0,0,z),.3)>.40:vine((-4.72,r.uniform(2.6,4.3),z),r.uniform(.7,3.6),V(.07,0,0))
for i in range(120):
    z=-37-r.uniform(0,46)
    if not fallen((2.2,-2.,z)):vine((r.choice((-1,1))*2.34,-1.2,z),r.uniform(1,5.5))
# ================================================================ what the game needs to know
bx,bz=np.meshgrid(np.arange(-14,107.),np.arange(-84,62.));S.bed=(-14.,-84.,land(bx,bz))
F_=[(-6.6,1,60),(-6.6,1,-33),(-6.5,-3,-39),(-6.,-8,-50),(-6.,-10,-72),(12,-11,-76),(32,-12,-74),(50,-17,-68),(72,-24,-58),(92,-29,-50),(104,-31,-38),(104,-31,2),(84,-27,4),(58,-20,-4),(36,-12,-10),(25,-6,-8),(17,-3,4),(16,-3,59),(-6.6,1,60)]
S.fence(F_,18.,1.0)
S.meta=dict(still=[[2.2,-66.6,11.2,-57.4]],wet=[[2.2,-66.6,11.2,-57.4]],wetline=-1000.,seaFrom=9999.,lowest=-36.,water=WATER,sea=SEA,sun=[float(x) for x in SUN],nodes={k:[float(x) for x in v] for k,v in NODES.items()},ways=WAYS,way=[[float(x) for x in p] for p in MAIN],shafts=[])
for p in NODES.values():S.probes.append((p[0],p[1]+.9,p[2]))
for z in np.arange(-6,11,1.5):S.probes.append((0,1.,z))
for x in np.arange(-3.5,104,5.):
    for z in np.arange(-76,58,5.5):
        if WG(x,z)<16:S.probes.append((x,ld(x,z)+.9,z))
S.finish()
S.bake(SUN,3.4,samples=24 if QUICK else 192,shade=S.fullshade,lamps=5.)
S.save(OUT)
