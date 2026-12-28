"""
Makes Assets/Volleyball/Core/Strides.cs: how real people move when they walk and run.

The recordings come from the Carnegie Mellon motion capture library (mocap.cs.cmu.edu), which is free for all uses.
Each one is cut into steps, scaled to a 1.92 m player and averaged into one walk and one run.
The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.

  python3 steps.py <folder>     downloads the recordings into the folder, if they aren't there yet
"""
import glob,json,os,struct,sys,urllib.request
import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.signal import find_peaks

HOST='https://huggingface.co/datasets/codepawl/cmu-mocap-glb/resolve/main/'
WALK=['07_01','08_01','35_01','35_02','35_03','35_28']
RUN=['09_01','09_05','127_06','127_07']

def load(p):
    b=open(p,'rb').read(); n=struct.unpack('<I',b[12:16])[0]
    j=json.loads(b[20:20+n]); o=20+n; m=struct.unpack('<I',b[o:o+4])[0]; d=b[o+8:o+8+m]
    def acc(i):
        a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]
        c={'SCALAR':1,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]; t={5126:'<f4',5122:'<i2',5123:'<u2'}[a['componentType']]
        x=np.frombuffer(d,t,a['count']*c,v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,c).astype(float)
        return x/32767 if t=='<i2' else x
    return j,acc

def qm(a,b):
    x1,y1,z1,w1=a.T; x2,y2,z2,w2=b.T
    return np.stack([w1*x2+x1*w2+y1*z2-z1*y2,w1*y2-x1*z2+y1*w2+z1*x2,w1*z2+x1*y2-y1*x2+z1*w2,w1*w2-x1*x2-y1*y2-z1*z2],1)
def rot(q,v):
    t=2*np.cross(q[:,:3],v); return v+q[:,3:]*t+np.cross(q[:,:3],t)
def world(p):
    j,acc=load(p); N=j['nodes']; a=j['animations'][0]; T=None
    ch={(c['target']['node'],c['target']['path']):a['samplers'][c['sampler']] for c in a['channels']}
    end=max(acc(s['input'])[-1,0] for s in a['samplers']); t=np.arange(0,end+1e-4,1/60)
    def get(i,path,default):
        s=ch.get((i,path))
        if s is None: return np.repeat([default],len(t),0).astype(float)
        x=acc(s['input'])[:,0]; y=acc(s['output'])
        if path=='rotation':
            for k in range(1,len(y)):
                if (y[k]*y[k-1]).sum()<0: y[k]=-y[k]
        r=np.stack([np.interp(t,x,y[:,k]) for k in range(y.shape[1])],1)
        return r/np.linalg.norm(r,axis=1,keepdims=True) if path=='rotation' else r
    P={};Q={}
    def go(i,p,q):
        n=N[i]; tr=get(i,'translation',n.get('translation',[0,0,0])); ro=get(i,'rotation',n.get('rotation',[0,0,0,1]))
        P[n['name']]=p+rot(q,tr); Q[n['name']]=qm(q,ro)
        for c in n.get('children',[]): go(c,P[n['name']],Q[n['name']])
    kids={c for n in N for c in n.get('children',[])}
    for i in range(len(N)):
        if i not in kids: go(i,np.zeros((len(t),3)),np.repeat([[0,0,0,1.]],len(t),0))
    return t,P,Q

K=100; grid=np.arange(K)/K
def clip(f):
    t,P,Q=world(f)
    ok=np.linalg.norm(P['root'],axis=1)>.3; 
    if not ok.all(): i=np.where(~ok)[0][0]; P={k:v[:i-1] for k,v in P.items()};Q={k:v[:i-1] for k,v in Q.items()}
    for k in P: P[k]=gaussian_filter1d(P[k],1,axis=0,mode='nearest')
    r=P['root']; d=r[-1]-r[0]; a=np.arctan2(d[0],d[2]); c,s=np.cos(a),np.sin(a)
    # way of travel = +z, right = +x (as the game has it)
    turn=lambda p:np.stack([-(p[:,0]*c-p[:,2]*s),p[:,1],p[:,0]*s+p[:,2]*c],1)
    W={k:turn(v) for k,v in P.items()}
    ax={k:[turn(rot(Q[k],np.repeat([e],len(r),0).astype(float))) for e in ([-1,0,0],[0,1,0],[0,0,1])] for k in Q}
    fl=np.percentile(np.minimum(W['ltoes'][:,1],W['rtoes'][:,1]),3)
    for k in W: W[k][:,1]-=fl
    return W,ax
def cycles(f,out):
    W,ax=clip(f); n=len(W['root']); r=W['root']
    size=LEG/(np.linalg.norm(W['lfemur']-W['ltibia'],axis=1).mean()+np.linalg.norm(W['ltibia']-W['lfoot'],axis=1).mean())
    vel=np.gradient(r[:,2])*60
    for s,o,sg in (('l','r',-1),('r','l',1)):
        fz=W[s+'foot'][:,2]-r[:,2]; pk,_=find_peaks(fz,distance=25,prominence=.2)
        for a,b in zip(pk[:-1],pk[1:]):
            if a<1 or b>n-2: continue
            speed=(r[b,2]-r[a,2])/((b-a)/60)
            toe=W[s+'toes'];ank=W[s+'foot']
            tv=np.gradient(toe[:,2])*60;av=np.gradient(ank[:,2])*60
            on=np.minimum(np.abs(tv),np.abs(av))<max(.25*speed,.35); on&=(np.minimum(toe[:,1],ank[:,1]-.05)<.07)
            # the strike: first time on the ground after the foot is furthest in front
            def strike(i):
                while i<n-1 and not on[i]: i+=1
                return i
            A,B=strike(a),strike(b)
            if B>=n-1 or B-A<20: continue
            off=A
            while on[off]: off+=1
            x=A+grid*(B-A); u=np.arange(n)
            G=lambda y:np.stack([np.interp(x,u,y[:,k]) for k in range(3)],1)
            line=r[A]+(r[B]-r[A])*grid[:,None]; 
            mid=G(r).mean(0); line0=np.stack([0*grid+mid[0],0*grid,(r[A,2]+(r[B,2]-r[A,2])*grid)],1); line0[:,2]+=(G(r)[:,2]-line0[:,2]).mean()
            pos=lambda k:(G(W[k])-line0)*size*[sg,1,1]
            vec=lambda k,i:G(ax[k][i])*[sg,1,1]
            fw=vec('root',2); up=vec('root',1); sd=vec('root',0)*sg   # side: toward this foot's side
            tf=vec('thorax',2); tu=vec('thorax',1); ts=vec('thorax',0)*sg
            sh,el,wr=pos(s+'humerus'),pos(s+'radius'),pos(s+'hand'); neck=pos('lowerneck')
            wrist=pos(s+'wrist'); l=wrist-sh; l/=np.linalg.norm(l,axis=1)[:,None]; e=el-sh; e-=l*(e*l).sum(1)[:,None]; e/=np.linalg.norm(e,axis=1)[:,None]+1e-6
            ft=pos(s+'toes')-pos(s+'foot'); pitch=np.unwrap(-np.arctan2(ft[:,1],ft[:,2]))
            flat=np.median(pitch[int(.25*(off-A)/(B-A)*K):max(int(.5*(off-A)/(B-A)*K),1+int(.25*(off-A)/(B-A)*K))]); 
            out.append(dict(f=os.path.basename(f)[:6]+s,speed=speed*size,rate=60/(B-A),contact=(off-A)/(B-A),
              pelvis=(pos('lfemur')+pos('rfemur'))/2,neck=neck,hand=wr,handrel=wr-sh*[0,1,1]-neck*[1,0,0],pole=e,foot=pos(s+'foot'),toe=pos(s+'toes'),pitch=pitch-flat,
              hipyaw=np.arctan2(sd[:,2],sd[:,0]),hiproll=np.arcsin(sd[:,1]),hippitch=np.arctan2(up[:,2],up[:,1]),
              chyaw=np.arctan2(ts[:,2],ts[:,0]),chroll=np.arcsin(ts[:,1]),chlean=np.arctan2(tu[:,2],tu[:,1]),
              arm=(np.linalg.norm(el-sh,axis=1)+np.linalg.norm(wrist-el,axis=1)+np.linalg.norm(wr-wrist,axis=1)).mean()))


TIP,HEEL,ANKLE=.13,-.05,.08      # the foot, as Skeleton.Leg has it
LEG=.965                         # hip to ankle in the game
ARM=.70                          # shoulder to knuckles
SHOULDER=-.108                   # how far the shoulder is under the neck

def fetch(folder):
    os.makedirs(folder,exist_ok=True)
    if all(glob.glob(f'{folder}/{i}-*.glb') for i in WALK+RUN): return
    for line in urllib.request.urlopen(HOST+'metadata.jsonl'):
        r=json.loads(line)
        if r['id'].split('-')[0] in WALK+RUN:
            f=r['files']['skeleton']; urllib.request.urlretrieve(HOST+f,f'{folder}/{os.path.basename(f)}')

def flat(c):
    """Where the foot would be flat on the sand, before it tips over its ball or heel."""
    p=c['pitch']; tip=np.where(p>0,TIP,HEEL)
    return c['foot'][:,2]-tip*(1-np.cos(p))-ANKLE*np.sin(p), c['foot'][:,1]-tip*np.sin(p)-ANKLE*np.cos(p), p

def average(folder,ids,off):
    o=[]
    for i in ids:
        n=[]
        for f in glob.glob(f'{folder}/{i}-*.glb'): cycles(f,n)
        o+=[c for c in n if c['contact']>.1]
    who=[c['f'][:2] for c in o]; w=np.array([1/who.count(x) for x in who]); w/=w.sum()
    av=lambda g:sum(k*g(c) for k,c in zip(w,o))
    at=lambda y,x:np.interp(np.asarray(x)*K,np.arange(2*K),np.concatenate([y,y]))
    odd=lambda y:(y-np.roll(y,K//2))/2
    even=lambda y:(y+np.roll(y,K//2))/2-y.mean()
    out={}
    arm=av(lambda c:c['arm']); hand=av(lambda c:c['handrel'])*[1,ARM/arm,ARM/arm]+[0,SHOULDER,0]; pole=av(lambda c:c['pole'])
    neck=av(lambda c:c['neck']-c['pelvis']); pel=av(lambda c:c['pelvis'])
    t=np.arange(N)/N
    def put(name,y): out[name]=at(gaussian_filter1d(y,1.5,mode='wrap'),t)
    for i,n in enumerate(('Out','Up','Front')): put('Hand'+n,hand[:,i]); put('Elbow'+n,pole[:,i])
    put('Sway',odd(pel[:,0])); put('Bob',even(pel[:,1])); put('Surge',even(pel[:,2]))
    put('HipTurn',odd(av(lambda c:c['hipyaw']))); put('HipDrop',odd(av(lambda c:c['hiproll'])))
    put('ChestTurn',odd(av(lambda c:c['chyaw']))); put('ChestDrop',odd(av(lambda c:c['chroll'])))
    put('NeckSway',odd(neck[:,0])); put('NeckNod',even(neck[:,2]))
    z,y,p=(av(lambda c:flat(c)[i]) for i in range(3)); v=av(lambda c:c['speed']); r=av(lambda c:c['rate'])
    world=np.concatenate([z,z])+v/r*np.arange(2*K)/K
    u=np.linspace(0,1,M); x=off+u*(1-off)
    g=np.interp(x*K,np.arange(2*K),world); a,b=g[0],world[K]
    out['Along']=(g-a)/(b-a); h=at(y,x); out['Lift']=np.maximum(h-(h[0]+(h[-1]-h[0])*u),0); out['Pitch']=at(p,x)
    out['Roll']=at(p,u*off)
    print(f'{len(o)} steps, {v:.2f} m/s, {r:.2f} strides a second, hips {pel[:,1].mean():.3f} high, front {z[0]/(z[0]-at(z,off)):.2f}, arm {arm:.2f}',file=sys.stderr)
    return out

N,M=20,13

HEAD='''using System;

namespace Volleyball.Core
{
    /// <summary>
    /// How real people walk and run, made by Tools/Motion/steps.py from recordings. Don't change the numbers by hand.
    /// The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.
    /// Sizes are for a 1.92 m player. Curves that go round start as a foot lands: Out and Sway are toward that foot's side, turns
    /// bring that side forward and drops lift it. Along, Lift and Pitch go from the foot leaving the sand (0) to landing (1),
    /// and Roll is the heel coming up while it's on the sand.
    /// </summary>
    public static class Strides
    {
        public class Curve
        {
            readonly bool round;
            readonly float[] walk, run;
            public Curve(bool round, float[] walk, float[] run) => (this.round, this.walk, this.run) = (round, walk, run);

            /// <param name="t">From 0 to 1. Curves that go round take any number.</param>
            /// <param name="running">0 for a walk and 1 for a run.</param>
            public float At(float t, float running) => Read(walk, t) * (1 - running) + Read(run, t) * running;

            float Read(float[] points, float t)
            {
                int n = points.Length, last = n - 1;
                t = round ? (t - MathF.Floor(t)) * n : Math.Clamp(t, 0, 1) * last;
                int i = Math.Min((int)t, last);
                float u = t - i;
                float P(int k) => points[round ? (k + n) % n : Math.Clamp(k, 0, last)];
                float a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                return b + 0.5f * u * (c - a + u * (2 * a - 5 * b + 4 * c - d + u * (3 * (b - c) + d - a)));
            }
        }

'''
if __name__=='__main__':
    folder=sys.argv[1]; fetch(folder)
    walk,run=average(folder,WALK,.58),average(folder,RUN,.32)
    lines=[]
    for k in walk:
        f=lambda y:', '.join((f'{v+0:.3f}'.rstrip('0').rstrip('.')).replace('-0','0',1 if abs(v)<.0005 else 0)+'f' for v in y)
        lines.append(f'        public static readonly Curve {k} = new Curve({str(k not in ("Along","Lift","Pitch","Roll")).lower()},\n            new[] {{ {f(walk[k])} }},\n            new[] {{ {f(run[k])} }});')
    body='\n'.join(lines)
    path=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Assets/Volleyball/Core/Strides.cs')
    open(path,'w').write(HEAD+body+'\n    }\n}\n')
