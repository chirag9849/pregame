# Compares what the lights did (OnBeat.exe) with the real beats, found by reading each whole song with the beat model, past and future together.
# python tests/onbeat.py <folder of OnBeat.exe> <beat.onnx> [list.tsv]
# real: flashes within 50 ms of a real beat or of a drum hit found here straight from the sound (past and future, no beat model, none of the app's code).
# luck: what flashes at random moments would score on that. Songs on odd lines of the list (first, third...) are never tuned on; their mean is given apart.
import sys,os,glob,csv
import numpy as np, onnxruntime as ort
sys.stdout.reconfigure(encoding='utf-8')
D,M=sys.argv[1:3]; names=[l.split('\t')[0].replace('\\','/').split('/')[-1].replace('_spotdown.org','')[:-4] for l in open(sys.argv[3],encoding='utf-8')] if len(sys.argv)>3 else None
so=ort.SessionOptions(); so.intra_op_num_threads=4; net=ort.InferenceSession(M,so)
mel=lambda f:f*3/200 if f<1000 else 15+np.log(f/1000)*27/np.log(6.4)
hz=lambda m:m*200/3 if m<15 else 1000*np.exp((m-15)*np.log(6.4)/27)
a,b=mel(30),mel(11000); e=[hz(a+(b-a)*i/129) for i in range(130)]; k=np.arange(513)*22050/1024
FB=np.array([np.maximum(0,np.minimum((k-e[m])/(e[m+1]-e[m]),(e[m+2]-k)/(e[m+2]-e[m+1]))) for m in range(128)])
W=.5-.5*np.cos(2*np.pi*np.arange(1024)/1024); h=np.arange(-32,33); LP=np.sinc(h/2*.94)*np.hanning(65); LP/=LP.sum()
def load(p): return np.fromfile(p,'<i2')/32768.
def model(x):
    x=np.convolve(x,LP,'same')[::2]; x=x*.18/max(1e-4,np.sqrt(np.mean(x*x))); n=len(x)//441; x=np.pad(x,(512,1024))
    S=np.abs(np.fft.rfft(np.stack([x[i*441:i*441+1024]*W for i in range(n)]),axis=1))/32
    X=np.log(1+1000*S @ FB.T).astype('f4'); y=np.full((n,2),-9.); L=501
    for s in list(range(0,n-L,300))+[n-L]:
        o=net.run(None,{'spec':X[None,s:s+L]})[0].reshape(L,2); i0=0 if s==0 else 100; y[s+i0:s+L]=o[i0:]
    return y
def peaks(v): return np.array([i/50 for i in range(3,len(v)-3) if v[i]>0 and v[i]==v[i-3:i+4].max()])
def rises(v,by):   # moments where a light comes on
    return np.array([i/100 for i in range(1,len(v)) if v[i]-v[i-1]>by])
HOP=220   # 5 ms
def drum_hits(x):   # sudden rises of the bass, and of the whole spectrum
    n=len(x)//HOP; X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/44100); lo=np.fft.irfft(X*np.clip((200-f)/50,0,1),len(x))
    c=np.concatenate([[0],np.cumsum(lo*lo)]); i=np.arange(n)*HOP; env=np.sqrt(np.maximum(0,c[np.minimum(i+441,len(x))]-c[np.maximum(i-441,0)])/882)
    low=np.zeros(n); low[2:-2]=np.maximum(0,env[4:]-env[:-4]); w=np.hanning(1024); pad=np.pad(x,(512,1024)); S=np.empty((n,513))
    for s in range(0,n,4000): S[s:s+4000]=np.sqrt(np.abs(np.fft.rfft(np.stack([pad[k*HOP:k*HOP+1024]*w for k in range(s,min(n,s+4000))]),axis=1)))
    broad=np.zeros(n); broad[2:]=np.maximum(0,S[2:]-S[:-2]).sum(axis=1); return low,broad
def strong(v):      # peaks at least half as strong as the loud ones within 5 s either side
    pad=np.pad(v,14); mx=np.max(np.stack([pad[j:j+len(v)] for j in range(29)]),axis=0); p=np.nonzero((v==mx)&(v>0))[0]
    if not len(p): return np.array([])
    floor=.2*np.percentile(v[p],95); t=p*HOP/44100; val=v[p]; a,b=np.searchsorted(t,t-5),np.searchsorted(t,t+5)
    return np.array([t[j] for j in range(len(p)) if val[j]>=max(floor,.5*np.percentile(val[a[j]:b[j]],90))])
def close(a,t,d): j=np.clip(np.searchsorted(a,t),1,len(a)-1); return np.minimum(np.abs(a[j]-t),np.abs(a[j-1]-t))<=d   # a in order
rows=[]
if __name__=='__main__':
    for f in sorted(glob.glob(D+'/*.csv')):
        r=list(csv.DictReader(open(f))); g=lambda c:np.array([float(q[c]) for q in r]); pcm=load(f[:-3]+'pcm'); ref=peaks(model(pcm)[:,0]); n=len(r)/100
        good=np.sort(np.concatenate([ref]+[strong(v) for v in drum_hits(pcm)])); ref=ref[ref>10]
        if len(ref)<20: continue
        tick=np.nonzero(g('tick'))[0]/100; tick=tick[tick>10]; fl=rises(g('flash'),.12); fl=fl[fl>10]
        gap=np.median(np.diff(ref)); 
        def off(t):
            j=np.clip(np.searchsorted(ref,t),1,len(ref)-1); lo,hi=ref[j-1],ref[j]; near=np.where(t-lo<hi-t,lo,hi); ok=(hi-lo)<1.6*gap; return ((t-near))[ok]
        o,q=off(tick),off(fl); hit=lambda d:100*np.mean(np.abs(d)<=.07) if len(d) else float('nan')
        cover=100*np.mean([np.abs(tick-x).min()<=.07 if len(tick) else 0 for x in ref])
        lit=100*np.mean([np.abs(fl-x).min()<=.07 if len(fl) else 0 for x in ref])
        src=[q2['source'] for q2 in r[1000:]]; bpm=60/gap
        most=max((np.sum((fl>=t)&(fl<t+1)) for t in fl),default=0)
        d=dict(real=100*np.mean(close(good,fl,.05)) if len(fl) else float('nan'),luck=100*np.mean(close(good,np.arange(10,n,.01),.05)),most=most,i=os.path.basename(f)[:2],bpm=bpm,app=np.median(g('bpm')[1000:]),tick=hit(o),cover=cover,lead=1000*np.median(o[np.abs(o)<.1]) if np.any(np.abs(o)<.1) else float('nan'),flash=hit(q),lit=lit,fpm=len(fl)/(n-10)*60,chill=g('chill')[1000:].mean(),dance=g('dance')[1000:].mean(),grid=100*np.mean([s=='grid' for s in src]),lock=100*g('locked')[1000:].mean(),swell=100*np.mean(g('swell')[1000:]>.15),chance=100*.14/gap)
        rows.append(d)
    print('song                           real  app | on beat: ticks  beats hit  flashes  chance  beats lit | offset ms |  real  luck | flashes/min most/s  chill  dance  grid% locked%')
    for d in sorted(rows,key=lambda d:d['tick']):
        nm=names[int(d['i'])][:28] if names else d['i']; print(f"{nm:28} {d['bpm']:5.0f} {d['app']:5.0f} | {d['tick']:12.0f} {d['cover']:9.0f} {d['flash']:9.0f} {d['chance']:7.0f} {d['lit']:10.0f} | {d['lead']:6.0f}    | {d['real']:5.0f} {d['luck']:5.0f} | {d['fpm']:8.0f} {d['most']:5.0f} {d['chill']:8.2f} {d['dance']:6.2f} {d['grid']:5.0f} {d['lock']:5.0f}")
    for what,g in(('ALL',rows),('UNSEEN',[d for d in rows if int(d['i'])%2==0]),('TUNED',[d for d in rows if int(d['i'])%2])):
        if g: print(what,len(g),'songs ',{k:round(float(np.nanmean([d[k] for d in g])),1) for k in('tick','cover','flash','lit','real','luck','chance','lead','fpm','lock')},'most in a second',max(d['most'] for d in g))
