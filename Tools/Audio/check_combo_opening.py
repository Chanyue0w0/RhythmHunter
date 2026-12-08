"""Compare the actual V2 stem mix at the song opening without changing assets."""
from pathlib import Path
import json
import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
out = ROOT / 'output/audio/combo-opening-check-20261208'
out.mkdir(parents=True, exist_ok=True)
names = ['drums', 'bass', 'guitar', 'texture']
tracks = []
for name in names:
    data, rate = sf.read(ROOT / 'ProjectFMOD/ComboMusicV2/Assets' / (name + '.wav'))
    tracks.append(data)
tracks = np.stack(tracks)
full = tracks.sum(axis=0)
low = (tracks * np.array([1,.85,.1,.25])[:,None,None]).sum(axis=0) * 10**(3.55/20)
def rms(x): return float(np.sqrt(np.mean(x*x)))
report = []
for start,end in [(0,4),(4,8),(8,16),(16,24),(32,40)]:
    a,b = round(start*rate),round(end*rate)
    report.append(dict(seconds=[start,end], stems_rms=dict(zip(names,[rms(t[a:b]) for t in tracks])),
        full_rms=rms(full[a:b]),low_rms=rms(low[a:b]),
        normalized_correlation=float(np.corrcoef(full[a:b].flatten(),low[a:b].flatten())[0,1])))
# Same opening phrase twice, first current low stage then full, with one-second silence.
# Use the game's default volume and exact authored source offset; no per-clip normalization.
start=round(.04527083333333334*rate); end=start+round(8*rate)
compare=np.concatenate([low[start:end],np.zeros((rate,2)),full[start:end]])*.673
sf.write(out/'opening_low_then_full.wav',compare,rate,subtype='PCM_16')
candidate=(tracks*np.array([.7,.35,.05,.15])[:,None,None]).sum(axis=0)
review=np.concatenate([low[start:end],np.zeros((rate,2)),candidate[start:end],
    np.zeros((rate,2)),full[start:end]])*.673
sf.write(out/'opening_current_candidate_full.wav',review,rate,subtype='PCM_16')
(out/'analysis.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
