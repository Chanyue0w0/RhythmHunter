"""Review-only reward-first V3. Never edits runtime, original audio or FMOD banks.
Run with Temp/MusicPreviewEnv/Scripts/python.exe Tools/Audio/build_music_v3_preview.py.
New percussion is synthesized here; it is not represented as recovered source stems.
"""
from pathlib import Path
import json
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt
from build_combo_preview import ROOT, SOURCE, EVENT, sha, run, loudness, song_metadata

OUT = ROOT / 'output/audio/music-v3-reward-preview-20261208'
WORK = ROOT / 'Temp/MusicV3Preview'
NAMES = ['drums', 'bass', 'guitar', 'texture']
V2 = np.array([[.7,.35,.05,.15],[.85,.65,.25,.35],[1,.85,.5,.6],[1,1,.75,.8],[1,1,1,1]])
# A substantial permanent foundation; clearly separate added performance layers.
V3 = np.array([[1,.8,.3,.65],[1,1,.3,.65],[1,1,.75,.65],[1,1,1,.9],[1,1,1,1]])
META = song_metadata()
SPB = 60 / META['bpm']
SR = 44100
RNG = np.random.default_rng(12103)

def curve(n, events):
    beats = np.arange(n) / SR / SPB
    result = np.zeros(n, dtype=np.float32)
    for beat, target, duration in events:
        a = np.searchsorted(beats, beat)
        if a >= n: continue
        before = result[a]
        t = np.clip((beats[a:] - beat) / max(duration, 1e-6), 0, 1)
        t = t*t*(3-2*t)
        result[a:] = before + (target-before)*t
    return result

def arrange(tracks, weights, stage):
    a = np.minimum(3, stage.astype(int)); t = stage-a
    result = np.zeros_like(tracks[0])
    for i, audio in enumerate(tracks):
        gain = weights[a,i]*(1-t)+weights[a+1,i]*t
        result += audio*gain[:,None]
    return result

def hit(kind):
    duration = dict(shaker=.10,clap=.18,tambourine=.24,tom=.33,crash=1.2)[kind]
    t = np.arange(round(duration*SR))/SR
    noise = RNG.normal(0,1,len(t))
    if kind in ('shaker','tambourine','crash'):
        noise = sosfilt(butter(2,3500,fs=SR,btype='highpass',output='sos'),noise)
        decay = dict(shaker=40,tambourine=19,crash=4)[kind]
        x = noise*np.exp(-decay*t)
        if kind=='tambourine': x *= .65+.35*np.sin(2*np.pi*31*t)**2
    elif kind=='clap':
        noise=sosfilt(butter(2,[750,6500],fs=SR,btype='bandpass',output='sos'),noise)
        env=sum(np.exp(-90*np.maximum(0,t-d))*(t>=d) for d in (0,.012,.025))
        x=noise*env
    else:
        # Unpitched/descending tom accent rather than a new harmonic melody.
        freq=75+100*np.exp(-22*t)
        x=np.sin(2*np.pi*np.cumsum(freq)/SR)*np.exp(-15*t)+.07*noise*np.exp(-55*t)
    x*=np.minimum(t/.002,1)*np.minimum((duration-t)/.012,1)
    return (x/max(1e-8,np.max(np.abs(x)))).astype(np.float32)

SAMPLES={name:hit(name) for name in ['shaker','clap','tambourine','tom','crash']}

def percussion(beats):
    n=round(beats*SPB*SR)
    layers={name:np.zeros((n,2),np.float32) for name in ['backbeat','shaker','tambourine','fever','success']}
    def add(layer,kind,beat,gain,pan=0):
        pos=round(beat*SPB*SR); sample=SAMPLES[kind][:max(0,n-pos)]
        if pos<0 or pos>=n:return
        stereo=np.array([np.sqrt((1-pan)/2),np.sqrt((1+pan)/2)])
        layers[layer][pos:pos+len(sample)]+=sample[:,None]*stereo*gain
    for b in range(beats):
        if b%4 in (1,3): add('backbeat','clap',b,.045)
        add('shaker','shaker',b+.5,.035,(-1 if b%2 else 1)*.35)
        if b%2: add('tambourine','tambourine',b+.5,.045,-.2)
        if b%8==7:
            for j in range(4):add('fever','tom',b+j*.25,.075-j*.01,(j-1.5)*.25)
        if b%16==0:add('fever','crash',b,.055)
        if b%8==0:add('success','tambourine',b,.055,.25)
    return layers

def rewards(layers, stage, fever, successes):
    reward=np.zeros_like(layers['fever'])
    for name, threshold in [('backbeat',1),('shaker',2),('tambourine',3)]:
        reward+=layers[name]*np.clip(stage-threshold+1,0,1)[:,None]
    reward+=layers['fever']*fever[:,None]
    reward+=layers['success']*successes[:,None]
    return reward*3.5

def mapped(source, start, beats):
    n=round(beats*SPB*SR)
    event=start+np.arange(n)/SR
    lo,hi=47.6033125,63.4710833333333
    wrapped=np.where(event<hi,event,lo+(event-hi)%(hi-lo))
    pos=np.rint((wrapped+META['source_offset_seconds'])*SR).astype(int)
    out=source[:,pos].copy()
    for frame in np.flatnonzero(np.diff(pos)<0)+1:
        count=min(round(.008*SR),n-frame)
        x=np.linspace(0,1,count)[None,:,None]
        tail=source[:,pos[frame-1]+1+np.arange(count)]
        out[:,frame:frame+count]=tail*(1-x)+out[:,frame:frame+count]*x
    return out

def write(name,data):
    assert np.isfinite(data).all()
    sf.write(OUT/(name+'.wav'),data,SR,subtype='PCM_24')
    run(['-i',OUT/(name+'.wav'),'-codec:a','libmp3lame','-q:a','2',OUT/(name+'.mp3')])

def measure_gain(data,name,target=-18):
    path=WORK/(name+'.wav');sf.write(path,data,SR,subtype='FLOAT')
    info=loudness(path)
    gain=min(target-float(info['input_i']),-2-float(info['input_tp']))
    return 10**(gain/20),info

def build():
    OUT.mkdir(parents=True,exist_ok=True);WORK.mkdir(parents=True,exist_ok=True)
    protected=[SOURCE,EVENT,ROOT/'Assets/FightDemo/Resources/ComboMusicV2Bank.bytes',
               ROOT/'Assets/StreamingAssets/Master.bank',ROOT/'Assets/RhythmDemo/Scripts/FmodBeatClock.Layers.cs']
    protected+=list((ROOT/'ProjectFMOD/ComboMusicV2').rglob('*.wav'))
    before={str(p.relative_to(ROOT)):sha(p) for p in protected}
    src=[]
    for name in NAMES:
        audio,rate=sf.read(ROOT/'ProjectFMOD/ComboMusicV2/Assets'/(name+'.wav'),dtype='float32')
        assert rate==SR;src.append(audio)
    src=np.stack(src)
    # Export actual solos, retaining a common gain and including three distinct song regions.
    audit={}
    for i,name in enumerate(NAMES):
        parts=[];audit[name]={}
        for label,start in [('opening',0),('normal_loop',47.6033125),('boss',63.4710833333333)]:
            a=round((start+META['source_offset_seconds'])*SR);part=src[i,a:a+6*SR]
            parts += [part,np.zeros((SR//2,2),np.float32)]
            audit[name][label]={'rms':float(np.sqrt(np.mean(part**2))),'peak':float(np.max(np.abs(part)))}
        sf.write(OUT/('solo_'+name+'.wav'),np.concatenate(parts)*.8,SR,subtype='PCM_24')
    beats=96;n=round(beats*SPB*SR)
    events=[(0,0,0),(8,1,2),(12,2,2),(16,3,2),(20,4,2)]
    stage=curve(n,events)
    fever=curve(n,[(0,0,0),(48,1,1),(80,0,2)])
    success=curve(n,[(0,0,0),(32,1,0),(33,0,0),(40,1,0),(41,0,0)])
    layers=percussion(beats)
    base=arrange(mapped(src,0,beats),V3,stage)
    extra=rewards(layers,stage,fever,success)
    dynamic=base+extra
    gain,_=measure_gain(dynamic,'continuous')
    write('01_V3_Continuous',dynamic*gain)
    # Damage at beat 28 and Miss at beat 36 intentionally do not mutate stage/volume.
    assert np.all(stage[round(22*SPB*SR):]==4)
    # Same native normal-loop segment and successful inputs in both conditions.
    count=32;count_n=round(count*SPB*SR);loop=mapped(src,47.6033125,count)
    rise=[(0,0,0),(4,1,2),(8,2,2),(12,3,2),(16,4,2)]
    old_stage=curve(count_n,rise+[(24,0,4)])
    new_stage=curve(count_n,rise)
    old=arrange(loop,V2,old_stage)
    new=arrange(loop,V3,new_stage)+rewards(percussion(count),new_stage,np.zeros(count_n),np.zeros(count_n))
    ga,ma=measure_gain(old,'compare_v2');gb,mb=measure_gain(new,'compare_v3')
    # Use a shared target reduction if either sample's true peak constrains loudness matching.
    level_a=float(ma['input_i'])+20*np.log10(ga);level_b=float(mb['input_i'])+20*np.log10(gb)
    target=min(level_a,level_b)
    ga=10**((target-float(ma['input_i']))/20);gb=10**((target-float(mb['input_i']))/20)
    comparison=np.concatenate([old*ga,np.zeros((SR,2)),new*gb])
    write('02_V2_then_V3_SameLoop',comparison)
    # Solo newly composed percussion, in four clearly separated phrases, not source separation.
    demo=percussion(16)
    phrases=[demo['backbeat'],demo['shaker'],demo['tambourine'],demo['fever']]
    solo=np.concatenate([x for p in phrases for x in (p,np.zeros((SR//2,2)))])
    solo_gain,_=measure_gain(solo,'reward_solo',target=-24)
    write('03_NewRewardLayers_Solo',solo*solo_gain)
    measurements={}
    for name in ['01_V3_Continuous','02_V2_then_V3_SameLoop','03_NewRewardLayers_Solo']:
        measurements[name]=loudness(OUT/(name+'.wav'))
        assert float(measurements[name]['input_tp'])<=-1, name+' true peak overload'
    for path,digest in before.items():assert sha(ROOT/path)==digest,path+' changed'
    timeline=[(0,'起始基底；前 4 拍暖場'),(4,'開始成功對拍'),(8,'累積 4 次：貝斯／拍手節奏加入'),
              (12,'累積 8 次：吉他與沙鈴加入'),(16,'累積 12 次：背景與鈴鼓加入'),
              (20,'累積 16 次：全階；2 拍完成轉場'),(28,'模擬受傷：Combo 歸零，音樂保留'),
              (32,'再次成功：短促獎勵點綴'),(36,'模擬 Miss：音樂保留'),(40,'再次成功點綴'),
              (48,'Fever：額外鼓花／銅鈸'),(80,'Fever 結束：只移除 Fever 層'),(96,'試聽結束')]
    manifest={'status':'offline-review-only, not integrated','bpm':META['bpm'],'sample_rate':SR,
              'v3_weights':V3.tolist(),'timeline':[{'beat':b,'seconds':round(b*SPB,3),'label':s} for b,s in timeline],
              'comparison_v3_start_seconds':count*SPB+1,'comparison_lufs':target,'reward_mix_gain':3.5,
              'new_layers':'Procedurally synthesized clap, shaker, tambourine, tom fills and crash; not extracted original stems.',
              'stem_audit':audit,'measurements':measurements,'protected_sha256':before,
              'checks':{'damage_and_miss_hold_stage':True,'full_preserved_after_fever':True,'original_and_v2_unchanged':True}}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False),encoding='utf-8')
    print(json.dumps({'output':str(OUT),'comparison_lufs':target,'measurements':measurements},indent=2),flush=True)

if __name__=='__main__':build()
