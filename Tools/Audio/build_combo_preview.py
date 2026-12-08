"""Offline, review-only stem experiment. Does not edit Unity, FMOD, or banks.

Run with Temp/MusicPreviewEnv/Scripts/python.exe. See requirements-preview.txt.
Weights are downloaded from the official Demucs model repository into Temp.
"""
from pathlib import Path
import argparse
import hashlib
import json
import math
import os
import re
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ProjectFMOD/FightSceneTest/Assets/Ritual Slam _120_3.mp3"
EVENT = ROOT / "ProjectFMOD/FightSceneTest/Metadata/Event/{6eee4bf1-1dfb-4dbe-a009-827539738fb6}.xml"
WORK = ROOT / "Temp/ComboMusicPreview"
OUT = ROOT / "output/audio/combo-preview-20261208"
FFMPEG = os.environ.get("COMBO_FFMPEG", "D:/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe")
MODEL = "htdemucs_6s"


def sha(path):
    return hashlib.file_digest(open(path, "rb"), "sha256").hexdigest()


def run(args):
    result = subprocess.run([FFMPEG, "-hide_banner", "-nostdin", "-y", *map(str, args)],
                            capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode:
        raise RuntimeError(result.stderr)
    return result


def song_metadata():
    root = ET.parse(EVENT).getroot()
    tempo = float(root.find(".//object[@class='TempoMarker']/property[@name='tempo']/value").text)
    offset = float(root.find(".//object[@class='SingleSound']/property[@name='timelockedOffset']/value").text)
    # Same convention as the project's chart/waveform importer: source = event + offset.
    return {"bpm": tempo, "source_offset_seconds": offset,
            "context_start": 24 * 60 / tempo + offset, "context_beats": 64,
            "excerpt_event_beat": 48, "excerpt_beats": 32,
            "excerpt_source_start": 48 * 60 / tempo + offset,
            "excerpt_seconds": 32 * 60 / tempo}


def separate():
    import numpy as np
    import soundfile as sf
    import torch
    from demucs.pretrained import get_model
    from demucs.apply import apply_model

    WORK.mkdir(parents=True, exist_ok=True)
    torch.hub.set_dir(str(WORK / "models"))
    torch.set_num_threads(4)
    torch.manual_seed(121)
    meta = song_metadata()
    pcm = WORK / "context.wav"
    run(["-i", SOURCE, "-ss", meta["context_start"], "-t", meta["context_beats"] * 60 / meta["bpm"],
         "-vn", "-ac", 2, "-ar", 44100, "-c:a", "pcm_f32le", pcm])
    data, sr = sf.read(pcm, dtype="float32", always_2d=True)
    print(f"Separating {len(data) / sr:.3f}s context, model={MODEL}, CPU/4 threads", flush=True)
    model = get_model(MODEL)
    model.eval()
    wav = torch.from_numpy(data.T.copy())
    ref = wav.mean(0)
    mean, std = ref.mean(), ref.std()
    with torch.no_grad():
        result = apply_model(model, ((wav - mean) / std)[None], device="cpu", shifts=1,
                             split=True, overlap=.25, segment=6, progress=True, num_workers=0)[0]
    result = result * std + mean
    stem_dir = WORK / "stems"
    stem_dir.mkdir(exist_ok=True)
    for name, stem in zip(model.sources, result):
        audio = stem.cpu().numpy().T
        assert audio.shape == data.shape and np.isfinite(audio).all()
        sf.write(stem_dir / f"{name}.wav", audio, sr, subtype="FLOAT")
        print(f"Saved {name}: rms={np.sqrt(np.mean(audio ** 2)):.6f}", flush=True)
    meta.update(source_sha256=sha(SOURCE), model=MODEL, model_sources=model.sources, separation_sample_rate=sr)
    meta["model_files"] = {p.name: sha(p) for p in (WORK / "models/checkpoints").glob("*.th")}
    (WORK / "separation.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")


def loudness(path):
    result = run(["-i", path, "-af", "loudnorm=I=-18:TP=-2:LRA=11:print_format=json", "-f", "null", "NUL"])
    return json.loads(re.findall(r'\{\s*"input_i".*?\}', result.stderr, re.S)[-1])


def build():
    import numpy as np
    import soundfile as sf

    OUT.mkdir(parents=True, exist_ok=True)
    diagnostic = OUT / "stem-check"
    diagnostic.mkdir(exist_ok=True)
    meta = json.loads((WORK / "separation.json").read_text(encoding="utf-8"))
    selection = song_metadata()
    assert meta["context_start"] == selection["context_start"]
    assert meta["source_sha256"] == sha(SOURCE), "Source changed; separate again before building"
    for key in ("excerpt_event_beat", "excerpt_beats", "excerpt_source_start", "excerpt_seconds"):
        meta[key] = selection[key]
    original, sr = sf.read(WORK / "context.wav", dtype="float64", always_2d=True)
    stems = {name: sf.read(WORK / "stems" / f"{name}.wav", dtype="float64", always_2d=True)[0]
             for name in meta["model_sources"]}
    residual = original - sum(stems.values())
    # Keep the model's unassigned residual in the texture group. All groups sum to source.
    groups = {"drums": stems["drums"], "bass": stems["bass"], "guitar": stems["guitar"],
              "texture": stems["other"] + stems["piano"] + stems["vocals"] + residual}
    lo = round((meta["excerpt_source_start"] - meta["context_start"]) * sr)
    count = round(meta["excerpt_seconds"] * sr)
    cut = slice(lo, lo + count)
    source_clip = original[cut].copy()
    clips = {name: value[cut].copy() for name, value in groups.items()}
    # Short edge fades affect only standalone audition boundaries, not musical timing.
    fade = np.ones((count, 1))
    edge = round(.008 * sr)
    fade[:edge, 0] = np.linspace(0, 1, edge)
    fade[-edge:, 0] = np.linspace(1, 0, edge)
    names = ["01_Rhythm", "02_Build", "03_Drive", "04_High", "05_Full"]
    weights = [[1, .85, .10, .25], [1, 1, .30, .45], [1, 1, .55, .65],
               [1, 1, .80, .85], [1, 1, 1, 1]]
    raw = {"00_Original": source_clip * fade}
    for name, gain in zip(names, weights):
        raw[name] = sum(clip * weight for clip, weight in zip(clips.values(), gain)) * fade
    assert np.max(np.abs(raw["05_Full"] - raw["00_Original"])) < 1e-10
    measurements = {}
    for name, clip in raw.items():
        path = WORK / f"{name}_raw.wav"
        sf.write(path, clip, sr, subtype="FLOAT")
        measurements[name] = loudness(path)
    # Match integrated loudness with linear gain only; avoid a compressor hiding differences.
    max_targets = [float(m["input_i"]) - 2 - float(m["input_tp"]) for m in measurements.values()]
    target = math.floor(min([-18, *max_targets]) * 2) / 2
    report = {"source": str(SOURCE.relative_to(ROOT)), **meta, "target_lufs": target,
              "groups": list(groups), "weights": dict(zip(names, weights)),
              "residual_rms_dbfs": float(20 * np.log10(np.sqrt(np.mean(residual ** 2)) + 1e-12)),
              "note": "AI-estimated stems, not original multitracks. Residual level is NOT a separation-quality score.",
              "versions": {}}
    for name, clip in raw.items():
        gain_db = target - float(measurements[name]["input_i"])
        gained = clip * 10 ** (gain_db / 20)
        assert np.isfinite(gained).all() and np.max(np.abs(gained)) < 1
        sf.write(WORK / "export.wav", gained, sr, subtype="FLOAT")
        wav = OUT / f"{name}.wav"
        run(["-i", WORK / "export.wav", "-ar", 48000, "-c:a", "pcm_s24le", wav])
        run(["-i", wav, "-c:a", "libmp3lame", "-b:a", "256k", OUT / f"{name}.mp3"])
        measured = loudness(wav)
        report["versions"][name] = {"gain_db": gain_db, "measured_lufs": float(measured["input_i"]),
                                    "true_peak_db": float(measured["input_tp"])}
        assert abs(float(measured["input_i"]) - target) < .15
        assert float(measured["input_tp"]) <= -1.8
        print(f"Exported {name}: {measured['input_i']} LUFS, {measured['input_tp']} dBTP", flush=True)
    # One common gain for diagnostic stems preserves their relative strength.
    diagnostic_gain = 10 ** (report["versions"]["00_Original"]["gain_db"] / 20)
    report["stem_rms_dbfs"] = {}
    for name, clip in clips.items():
        peak = float(np.max(np.abs(clip * diagnostic_gain)))
        safe_gain = min(diagnostic_gain, .89 / max(float(np.max(np.abs(clip))), 1e-12))
        report["stem_rms_dbfs"][name] = float(20 * np.log10(np.sqrt(np.mean(clip ** 2)) + 1e-12))
        sf.write(WORK / "export.wav", clip * fade * safe_gain, sr, subtype="FLOAT")
        run(["-i", WORK / "export.wav", "-ar", 48000, "-c:a", "pcm_s24le", diagnostic / f"{name}.wav"])
    # Same phrase per stage, separated by 0.6 seconds of silence (not a runtime transition demo).
    combined = []
    report["comparison_cues"] = []
    cursor = 0
    expected_frames = None
    for i, name in enumerate(names):
        clip, rate = sf.read(OUT / f"{name}.wav", always_2d=True)
        assert rate == 48000 and clip.shape[1] == 2
        if expected_frames is None:
            expected_frames = len(clip)
        assert len(clip) == expected_frames
        report["comparison_cues"].append({"name": name, "start_seconds": cursor / rate})
        combined.append(clip); cursor += len(clip)
        if i != len(names) - 1:
            gap = np.zeros((round(.6 * rate), 2))
            combined.append(gap); cursor += len(gap)
    sf.write(OUT / "FiveStage_Comparison.wav", np.concatenate(combined), 48000, subtype="PCM_24")
    run(["-i", OUT / "FiveStage_Comparison.wav", "-c:a", "libmp3lame", "-b:a", "256k", OUT / "FiveStage_Comparison.mp3"])
    report["comparison_duration"] = cursor / 48000
    # Check MP3 codec peaks as well as WAV peaks, and preserve the result for review.
    report["comparison_mp3_measurements"] = loudness(OUT / "FiveStage_Comparison.mp3")
    assert float(report["comparison_mp3_measurements"]["input_tp"]) < -.5
    report["original_full_max_sample_difference"] = float(np.max(np.abs(raw["05_Full"] - raw["00_Original"])))
    (OUT / "manifest.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"PASS: stereo, equal frame count, matched loudness, safe peaks, original/full null test. {OUT}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["separate", "build"])
    args = parser.parse_args()
    separate() if args.action == "separate" else build()
