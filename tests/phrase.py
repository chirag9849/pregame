# Makes the made-up tracks for tests/Phrase.cs and scores what the app knew: which beat is the one, build-ups, drops.
# python tests/phrase.py make <folder>                       writes six tracks (.pcm) and their truth (.truth)
# python tests/phrase.py score <folder with .truth> <folder with .csv>
# A .truth file has lines "one <s>", "build <a> <b>", "maybe <a> <b>" (cannot be judged), "drop <s>", "dropok <s>" (right if shown, no fault if not), "out <a> <b>" (no low end).
# For made-up tracks the truth is exact. For real songs the ones come from Beat This! (its larger model, whole file, past and future together: the same
# family as the app's model, so it can share its mistakes) and the rest was read by eye from pictures of the sound before any result was seen.
import sys,os,glob,csv
import numpy as np
SR=44100
class T:
    def __init__(s,sec,bpm,lead): s.x=np.zeros(int(sec*SR)); s.B=60/bpm; s.lead=lead; s.r=np.random.default_rng(5); s.truth=[]
    def at(s,beat): return .4+(beat+s.lead)*s.B          # beat 0 is a one; lead beats come before it
    def add(s,beat,y,g):
        a=int(s.at(beat)*SR); 
        if a<0 or a>=len(s.x): return
        y=y[:len(s.x)-a]; s.x[a:a+len(y)]+=g*y
    def kick(s,b,g=.8): t=np.arange(int(.3*SR))/SR; s.add(b,np.tanh(1.6*np.sin(2*np.pi*(48*t+3.6*(1-np.exp(-t/.028)))))*np.exp(-t/.13),g)
    def noise(s,b,sec,g,lo,hi,fall=None):
        n=int(sec*SR); X=np.fft.rfft(s.r.standard_normal(n)); f=np.fft.rfftfreq(n,1/SR); y=np.fft.irfft(X*((f>lo)&(f<hi)),n); y/=y.std()+1e-9; t=np.arange(n)/SR; s.add(b,y*(np.exp(-t/fall) if fall else 1),g)
    def clap(s,b,g=.16): s.noise(b,.2,g,900,9000,.05)
    def hat(s,b,g=.05,fall=.02): s.noise(b,.15,g,7000,16000,fall)
    def saw(s,b,beats,hz,g,cut):
        n=int(beats*s.B*SR); t=np.arange(n)/SR; y=sum(np.sin(2*np.pi*hz*k*t)/k/(1+(hz*k/cut)**2) for k in range(1,40) if hz*k<18000); s.add(b,y*np.minimum(1,np.minimum(t/.005,(t[-1]-t)/.02)),g)
    def bar(s,b,kick=1,bass=1,tops=1,chord=1):
        n=[55,55,65.4,49][int(b/4)%4]
        for q in range(4):
            if kick: s.kick(b+q)
            if bass: s.saw(b+q+.5,.45,n,.35,400)
            if tops:
                if q%2: s.clap(b+q)
                s.hat(b+q+.5,.09,.05)
                for i in range(4): s.hat(b+q+i/4,.03)
        if chord:
            for h in(4,4.76,6): s.saw(b,1.5,n*h,.07,2500); s.saw(b+2.5,1,n*h,.06,2500)
    def riser(s,b,beats,g):
        n=int(beats*s.B*SR); w=s.r.standard_normal(n); k=np.zeros(n); u=np.arange(n)/n
        for i in range(0,n-2048,1024):
            X=np.fft.rfft(w[i:i+2048]*np.hanning(2048)); f=np.fft.rfftfreq(2048,1/SR); c=600*14**u[i]; k[i:i+2048]+=np.fft.irfft(X*np.exp(-(np.log((f+1)/c)/.5)**2),2048)
        s.add(b,k/(k.std()+1e-9)*(.08+.92*u**1.5),g)
    def roll(s,b,beats):
        p=0
        while p<beats: u=p/beats; s.clap(b+p,.07+.10*u); p+=1 if u<.5 else .5 if u<.75 else .25
    def save(s,d,name):
        env=0; y=np.tanh(1.1*s.x); (y/np.abs(y).max()*29000).astype('<i2').tofile(os.path.join(d,name+'.pcm'))
        k=0; ones=[]
        while s.at(k)<len(s.x)/SR: ones.append(s.at(k)); k+=4
        open(os.path.join(d,name+'.truth'),'w').write(''.join('one %.3f\n'%o for o in ones)+''.join(' '.join([a]+['%.3f'%s.at(v) for v in v2])+'\n' for a,*v2 in s.truth))
def make(d):
    os.makedirs(d,exist_ok=True)
    for name,bpm,lead in(('groove_126_starts_on_3',126,2),('groove_140_starts_on_2',140,3)):      # nothing happens: no build-up, no drop
        t=T(80,bpm,lead); n=int(80/t.B/4)
        for q in range(-lead,0): t.kick(q); t.hat(q+.5,.09,.05)
        for b in range(n):
            t.bar(4*b)
            if b%8==7: t.roll(4*b+2,2)
            if b%8==0: t.noise(4*b,1.5,.10,4000,16000,.5)
        t.save(d,name)
    for name,keep in(('build_bass_out',0),('build_kick_stays',1)):
        t=T(90,128,0); 
        for b in range(47):
            if b<16 or b>=32: t.bar(4*b)
            elif b<24: t.bar(4*b,kick=keep,bass=keep,tops=0)
            else: t.bar(4*b,kick=keep and b<31,bass=0,tops=0,chord=1)
        t.riser(96,31,.35); t.roll(96,31); t.truth+=[('build',96,127),('drop',128) if not keep else ('dropok',128),('maybe',127,128),('dropok',0)]+([] if keep else [('out',64,128)])
        t.save(d,name)
    t=T(80,124,0)                                                                                    # the bass goes and comes back twice, with no build-up
    for b in range(40): t.bar(4*b,kick=not(8<=b<12 or 20<=b<28),bass=not(8<=b<12 or 20<=b<28))
    t.truth+=[('out',32,48),('drop',48),('out',80,112),('drop',112),('dropok',0)]; t.save(d,'bass_gone_no_build')
    t=T(80,87,0)                                                                                     # slow broken beat
    for b in range(28):
        for q in(0,2.5): t.kick(4*b+q)
        t.clap(4*b+1); t.clap(4*b+3); t.saw(4*b,3.8,[41,41,49,37][b%4],.4,300)
        for i in range(8): t.hat(4*b+i/2,.05)
        for h in(4,4.76,6): t.saw(4*b,3.5,[41,41,49,37][b%4]*h,.05,2000)
    t.save(d,'broken_87')
def score(D,O):
    rows=[]
    for f in sorted(glob.glob(O+'/*.csv')):
        nm=os.path.basename(f)[:-4]; tr=[l.split() for l in open(os.path.join(D,nm+'.truth'))]; g=lambda k:[tuple(map(float,l[1:])) for l in tr if l[0]==k]
        r=list(csv.DictReader(open(f))); c=lambda k:np.array([float(q[k]) for q in r]); n=len(r); T_=np.arange(n)/100; one=np.array([o[0] for o in g('one')]); gap=np.median(np.diff(one))
        # only where the reference itself counts evenly: whole bars before and after
        even=np.zeros(n,bool)
        for a,b in zip(one[:-1],one[1:]):
            if abs(b-a-gap)<.06*gap: even[int(a*100):int(b*100)]=True
        even[:1000]=False; tick=c('tick')>0; near=lambda t:np.abs(one-t).min()<=.07
        def ones(count,known): i=np.nonzero(tick&even&(count%4==0)&known)[0]; return [near(k/100) for k in i]
        known=c('barbeat')>0; new=ones(c('count'),np.ones(n,bool)); new2=ones(c('count'),known); was=ones(c('countwas'),np.ones(n,bool)); share=known[even].mean() if even.any() else np.nan; first=np.nonzero(known)[0]
        mv=np.nonzero(tick)[0]; cnt=c('count')[mv]; jumps=int(np.sum((np.diff(cnt)%4!=1)&(mv[1:]>1000)))
        build=np.zeros(n,bool); skip=np.zeros(n,bool)
        for a,b in g('build'): build[int(a*100):int(b*100)+50]=True
        for a,b in g('maybe'): skip[int(a*100):int(b*100)+100]=True
        for d in g('drop')+g('dropok'): skip[int(d[0]*100):int(d[0]*100)+100]=True
        d=dict(nm=nm,new=100*np.mean(new) if new else np.nan,new2=100*np.mean(new2) if new2 else np.nan,was=100*np.mean(was) if was else np.nan,known=100*share,first=first[0]/100 if len(first) else np.nan,jumps=jumps)
        plain=~build&~skip; plain[:400]=False; d['plain']=plain.sum()/100
        for k,s in(('build','n'),('buildwas','w')):
            v=c(k); d['fa'+s]=np.sum(plain&(v>.35))/100; d['fb'+s]=np.sum(plain&(v>.6))/100
            d['hit'+s]=[(round(100*np.mean(v[int((a+b)*50):int(b*100)]>.35)),next((round(b-t/100,1) for t in range(int(a*100),int(b*100)) if v[t]>.35),0.)) for a,b in g('build')]
        dr=np.nonzero(np.diff(c('drops'))>0)[0]/100; want=[x[0] for x in g('drop')]; ok=want+[x[0] for x in g('dropok')]
        d['drops']=(sum(any(abs(t-w)<.3 for t in dr) for w in want),len(want),sum(all(abs(t-w)>.3 for w in ok) for t in dr if t>4))
        br=c('breakdown')>0; out=np.zeros(n,bool); 
        for a,b in g('out'): out[int((a)*100):int(b*100)+20]=True
        d['brk']=(100*np.mean(br[out]) if out.any() else np.nan,np.sum(br&~out)/100); rows.append(d)
    print('%-24s the one right %%: now (when known) before | known %% from s  moves | build shown in its 2nd half %%, s before its end: now, before | false s >.35 (>.6): now, before, of | drops found/all false | breakdown shown %%, false s'%'')
    for d in rows: print('%-24s %5.0f (%3.0f) %5.0f | %4.0f %5.1f %3d | %s  %s | %4.1f (%3.1f)  %4.1f (%3.1f) of %3.0f | %d/%d %d | %3.0f %4.1f'%(d['nm'],d['new'],d['new2'],d['was'],d['known'],d['first'],d['jumps'],d['hitn'],d['hitw'],d['fan'],d['fbn'],d['faw'],d['fbw'],d['plain'],*d['drops'],*d['brk']))
    m=lambda k:np.nanmean([d[k] for d in rows]); s=lambda k:sum(d[k] for d in rows); q=lambda i:sum(d['drops'][i] for d in rows)
    print('ALL  the one right: now %.0f%%, when known %.0f%% (known %.0f%% of the time), before %.0f%% | false build-up per hour: now %.0f s, before %.0f s | drops %d/%d, false %d'%(m('new'),m('new2'),m('known'),m('was'),3600*s('fan')/s('plain'),3600*s('faw')/s('plain'),q(0),q(1),q(2)))
if __name__=='__main__': make(sys.argv[2]) if sys.argv[1]=='make' else score(sys.argv[2],sys.argv[3])
