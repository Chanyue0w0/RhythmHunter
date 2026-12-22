"""Ritual Slam pulse audit. Requires Python 3, NumPy and ffmpeg. Run from repo root.
Measured anchors in source seconds, beat zero at start. Original MP3 is decoded
gaplessly by ffmpeg; the FMOD authoring offset is intentionally left untouched.
"""
import json, os, subprocess, hashlib
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
FMOD = ROOT/'ProjectFMOD/FightSceneTest'
DEST = ROOT/'Docs/PulseLab'
FF = os.environ.get("FFMPEG", "ffmpeg")
SONGS = {
    'Astral': ('Ritual Slam _120_3.mp3', [(0,0),(240,240*60/121)],96,128,119.713333),
    'Heavy': ('Ritual Slam_120_3_Heavy.wav', [(0,0),(4,1.996),(16,7.914),(40,19.698),(64,31.429),
              (120,58.744),(152,74.350),(216,105.547),(252,123.085)],120,152,123.69),
    'Swift': ('Ritual Slam_120_3_Swift.wav', [(0,0),(16,7.852),(40,19.533),(72,35.083),
              (96,46.730),(128,62.240),(176,85.447),(208,100.890),(236,114.364)],96,128,115.57)
}

def decode(path):
    return np.frombuffer(subprocess.check_output([FF,'-v','error','-i',str(path),'-ar','48000',
                        '-ac','2','-f','f32le','-']),dtype='<f4').reshape(-1,2)

def seam(x, a, b):
    # Search at most 3 ms on either side, jointly minimizing L/R steps and slope changes.
    def ranges(t):
        i = round(t*48000)+np.arange(-144,145)
        return x[i-1], x[i-1]-x[i-2], i
    u,du,ia=ranges(a)
    v,dv,ib=ranges(b)
    err=np.max(abs(u[:,None]-v),2)+.7*np.max(abs(du[:,None]-dv),2)
    i,j=np.unravel_index(err.argmin(),err.shape)
    return float(ia[i]/48000),float(ib[j]/48000),float(err[i,j])

def seconds(grid,b):
    return np.interp(b,*zip(*grid))

def analyse(x,grid):
    # 3 ms spectral flux across 0.65–6 kHz. Fold quarter-beat subdivisions in
    # overlapping local windows. Low confidence windows are reported separately.
    y=x.mean(axis=1)[::4]
    f=np.lib.stride_tricks.sliding_window_view(np.pad(y,256),512)[::36]
    mag=abs(np.fft.rfft(f*np.hanning(512),axis=1))
    flux=np.maximum(np.diff(np.log1p(4*mag[:,28:]),axis=0),0).mean(1)
    offsets=np.arange(-55,56)
    rows=[]
    for b in range(0,grid[-1][0],4):
        p=np.arange(max(b-2,0),min(b+2,grid[-1][0]),.25)
        idx=np.rint((seconds(grid,p)[:,None]*1000+offsets-7)/3).astype(int)
        z=flux[idx.clip(0,len(flux)-1)].mean(0)
        rows.append([b,round(float(seconds(grid,b)),4),int(offsets[z.argmax()]),round(float(z.max()/z.mean()),2)])
    # Low-mid spectral fingerprints, independently scored over 16-beat phrases.
    f=np.lib.stride_tricks.sliding_window_view(np.pad(y,1200),2400)[::240]
    spectrum=abs(np.fft.rfft(f*np.hanning(2400),axis=1))[:,6:160]
    ts=np.rint(seconds(grid,np.arange(grid[-1][0]+1))*50).astype(int)
    v=np.log1p(2*np.stack([spectrum[l:r].mean(0) for l,r in zip(ts,ts[1:])]))
    v=(v-v.mean(0))/(.35+v.std(0))
    return rows,v/np.linalg.norm(v,axis=1)[:,None]

def preview(path,x):
    data=np.clip(x*.85,-1,1).astype('<f4').tobytes()
    subprocess.run([FF,'-v','error','-y','-f','f32le','-ar','48000','-ac','2','-i','-',
                    '-b:a','192k',str(path)],input=data,check=True)

def main():
    DEST.mkdir(exist_ok=True,parents=True)
    report={}
    for name,(file,anchors,loop,boss,end) in SONGS.items():
        path=FMOD/'Assets'/file
        x=decode(path)
        grid=anchors.copy()
        start,stop=seconds(grid,[loop,boss])
        if name!='Astral':
            start,stop,join=seam(x,start,stop)
            grid=[(b,start if b==loop else stop if b==boss else t) for b,t in grid]
        rows,feat=analyse(x,grid)
        if name=='Astral': ref=feat
        item=report[name]=dict(file=file,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
             decodedSeconds=len(x)/48000,anchors=grid,loopBeat=loop,bossBeat=boss,
             loopStart=float(start),bossStart=float(stop),bossEnd=end,
             windows=rows,tempo=[round(60*(j-i)/(v-u),6) for (i,u),(j,v) in zip(grid,grid[1:])])
        if name!='Astral':
            item['joinScore']=join
            item['matches']={}
            for b in [96,128,144,160,192,208]:
                scores=np.array([np.sum(ref[b:b+16]*feat[k:k+16])/16 for k in range(len(feat)-15)])
                item['matches'][b]=[int(scores.argmax()),round(float(scores.max()),3)]
            assert item['matches'][96][0]==loop and item['matches'][128][0]==boss
            assert 0<start<stop<end<len(x)/48000
        valid=[abs(r[2]) for r in rows if r[3]>=1.5]
        print(name,grid,'median/p95/max ms',np.percentile(valid,[50,95,100]),'windows',len(valid),len(rows))
        if name!='Astral':
            assert np.percentile(valid,95)<20
        # All click tracks preserve the underlying recording and use a distinct bar accent.
        guide=x.copy()
        ts=seconds(grid,np.arange(grid[-1][0]+1))
        for b,t in enumerate(ts):
            idx=round(t*48000)
            s=np.arange(min(1440,len(x)-idx))/48000
            click=np.sin(2*np.pi*(1600 if b%4==0 else 980)*s)*np.exp(-125*s)
            guide[idx:idx+len(s)]+=click[:,None]*.38
        preview(DEST/(name+'-click.mp3'),guide)
        lo,hi=round(start*48000),round(stop*48000)
        preview(DEST/(name+'-loop.mp3'),np.concatenate([x[lo:hi]]*3))
        preview(DEST/(name+'-transition.mp3'),x[hi-8*48000:hi+10*48000])
        preview(DEST/(name+'-ending.mp3'),x[-16*48000:])
    (DEST/'timing.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')

if __name__=='__main__': main()
