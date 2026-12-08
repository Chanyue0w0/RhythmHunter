"""Version 2: offline continuous progression/Fever audition; no game mutations.

Uses the approved v1 weights and the existing native song loop markers. All model
output goes to Temp; deliverables go to a new v2 folder. The original song, banks,
event metadata and v1 previews are guarded by SHA-256 before and after rendering.
"""
from pathlib import Path
import argparse
import json
import xml.etree.ElementTree as ET

import numpy as np
import soundfile as sf

from build_combo_preview import ROOT, SOURCE, EVENT, WORK as V1_WORK, OUT as V1_OUT
from build_combo_preview import run, loudness, sha, MODEL

WORK = ROOT / "Temp/ComboMusicTransitionPreviewV2"
OUT = ROOT / "output/audio/combo-transition-preview-v2-20261208"
SCHEDULE = [
    (0, 0, 0, "起始／第 1 階"),
    (8, 1, 2, "升至第 2 階"),
    (16, 2, 2, "升至第 3 階"),
    (32, 3, 2, "升至第 4 階"),
    (48, 4, 2, "升至第 5 階／完整編曲"),
    (64, 0, 4, "模擬失誤／4 拍降回第 1 階"),
    (80, 2, 2, "模擬重新累積／回到第 3 階"),
    (96, 2, 0, "Fever 充能／保留第 3 階，持續 16 拍"),
    (112, 4, 2, "Fever 成功／2 拍打開完整編曲"),
    (114, 4, 0, "Fever 高潮／完整編曲維持 30 拍"),
    (144, 2, 4, "Fever 結束／4 拍返回第 3 階"),
    (160, 3, 2, "正常戰鬥繼續／升至第 4 階"),
]


def protect_paths():
    paths = [SOURCE, EVENT, *sorted(V1_OUT.rglob("*")),
             *sorted((ROOT / "ProjectFMOD/FightSceneTest/build/Desktop").glob("*.bank"))]
    return [p for p in paths if p.is_file()]


def begin_guard():
    WORK.mkdir(parents=True, exist_ok=True)
    state = {str(p.relative_to(ROOT)): sha(p) for p in protect_paths()}
    path = WORK / "protected_inputs.json"
    if path.exists():
        assert json.loads(path.read_text(encoding="utf-8")) == state, "Protected inputs changed; review before rerendering"
    else:
        path.write_text(json.dumps(state, indent=2, ensure_ascii=False), encoding="utf-8")
    return state


def verify_guard():
    before = json.loads((WORK / "protected_inputs.json").read_text(encoding="utf-8"))
    for name, digest in before.items():
        assert sha(ROOT / name) == digest, f"Protected file changed: {name}"
    return before


def separate():
    import torch
    from demucs.pretrained import get_model
    from demucs.apply import apply_model

    begin_guard()
    torch.hub.set_dir(str(V1_WORK / "models"))
    torch.set_num_threads(4)
    torch.manual_seed(121)
    run(["-i", SOURCE, "-vn", "-ac", 2, "-ar", 44100, "-c:a", "pcm_f32le", WORK / "source.wav"])
    data, sr = sf.read(WORK / "source.wav", dtype="float32", always_2d=True)
    print(f"Separating full source ({len(data)/sr:.3f}s), cached {MODEL}, CPU/4 threads", flush=True)
    model = get_model(MODEL).eval()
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
        print("Saved " + name, flush=True)
    (WORK / "separation.json").write_text(json.dumps({
        "source_sha256": sha(SOURCE), "model": MODEL, "sources": model.sources,
        "sample_rate": sr, "frames": len(data), "seed": 121, "segment_seconds": 6,
    }, indent=2), encoding="utf-8")
    verify_guard()


def markers():
    root = ET.parse(EVENT).getroot()
    result = {}
    for item in root.findall("object[@class='NamedMarker']"):
        result[item.find("property[@name='name']/value").text] = float(item.find("property[@name='position']/value").text)
    return result


def coefficient_curve(beats, stages):
    curve = np.tile(stages[0], (len(beats), 1))
    events = []
    for beat, index, duration, label in SCHEDULE:
        frame = int(np.searchsorted(beats, beat))
        assert frame < len(beats)
        before = curve[frame].copy()
        if duration:
            x = np.clip((beats[frame:] - beat) / duration, 0, 1)
            x = x * x * (3 - 2 * x)
            curve[frame:] = before + x[:, None] * (stages[index] - before)
        else:
            curve[frame:] = stages[index]
        events.append({"beat": beat, "stage": index + 1, "transition_beats": duration, "label": label})
    assert np.isfinite(curve).all()
    # Boundary continuity, and exact target coefficients after each transition.
    for i, (beat, index, duration, _) in enumerate(SCHEDULE):
        frame = int(np.searchsorted(beats, beat))
        if frame:
            assert np.max(np.abs(curve[frame] - curve[frame - 1])) < 1e-4
        end = int(np.searchsorted(beats, beat + duration + .001))
        next_beat = SCHEDULE[i + 1][0] if i + 1 < len(SCHEDULE) else float("inf")
        if beat + duration + .001 < next_beat:
            assert np.max(np.abs(curve[end] - stages[index])) < 1e-7
    return curve, events


def build():
    begin_guard()
    OUT.mkdir(parents=True, exist_ok=True)
    previous = json.loads((V1_OUT / "manifest.json").read_text(encoding="utf-8"))
    metadata = json.loads((WORK / "separation.json").read_text(encoding="utf-8"))
    assert metadata["source_sha256"] == previous["source_sha256"] == sha(SOURCE)
    original, sr = sf.read(WORK / "source.wav", dtype="float64", always_2d=True)
    stems = {name: sf.read(WORK / "stems" / f"{name}.wav", dtype="float64", always_2d=True)[0]
             for name in metadata["sources"]}
    assert all(value.shape == original.shape for value in stems.values())
    # This is the same four-group arrangement approved in v1. Full sum = original.
    groups = {"drums": stems["drums"], "bass": stems["bass"], "guitar": stems["guitar"],
              "texture": original - stems["drums"] - stems["bass"] - stems["guitar"]}
    null_error = float(np.max(np.abs(sum(groups.values()) - original)))
    assert null_error < 1e-12
    del stems
    bpm = previous["bpm"]
    spb = 60 / bpm
    length = round(176 * spb * sr)
    beats = np.arange(length) / sr / spb
    start_event_seconds = 16 * spb
    song_seconds = start_event_seconds + np.arange(length) / sr
    song_markers = markers()
    loop_start, loop_end = song_markers["Overtime_Start"], song_markers["Overtime_End"]
    loop_length = loop_end - loop_start
    wrapped = np.where(song_seconds < loop_end, song_seconds,
                       loop_start + (song_seconds - loop_end) % loop_length)
    positions = np.rint((wrapped + previous["source_offset_seconds"]) * sr).astype(np.int64)
    assert positions.min() >= 0 and positions.max() < len(original)
    # All groups use an identical map. No independent clocks, pitch or time stretching.
    joins = np.flatnonzero(np.diff(positions) < 0) + 1
    bridge_frames = round(.008 * sr)

    def map_audio(audio):
        mapped = audio[positions].copy()
        # A fixed-length 8ms crossfade at authored loop wraps, without shifting the beat grid.
        for frame in joins:
            end = min(frame + bridge_frames, len(mapped))
            n = end - frame
            outgoing = int(positions[frame - 1]) + 1 + np.arange(n)
            assert outgoing[-1] < len(audio)
            x = np.linspace(0, 1, n)[:, None]
            mapped[frame:end] = audio[outgoing] * (1 - x) + mapped[frame:end] * x
        return mapped

    names = list(previous["weights"])
    stage_coefficients = np.array([np.array(previous["weights"][name]) *
                                   10 ** (previous["versions"][name]["gain_db"] / 20) for name in names])
    curve, events = coefficient_curve(beats, stage_coefficients)
    dynamic = np.zeros((length, 2))
    for i, audio in enumerate(groups.values()):
        dynamic += map_audio(audio) * curve[:, i, None]
    reference = map_audio(original) * 10 ** (previous["versions"]["05_Full"]["gain_db"] / 20)
    # Verify the fully opened Fever segment equals the same-time original reference.
    full = (beats >= 114.01) & (beats < 144)
    fever_null_error = float(np.max(np.abs(dynamic[full] - reference[full])))
    assert fever_null_error < 1e-12
    # End fade only; no silence is inserted between states.
    fade = np.minimum(np.clip(beats / .1, 0, 1), np.clip((176 - beats) / 1, 0, 1))[:, None]
    dynamic *= fade
    reference *= fade
    focus_start, focus_end = round(88 * spb * sr), round(152 * spb * sr)
    focus = dynamic[focus_start:focus_end].copy()
    short_fade = np.ones((len(focus), 1))
    edge = round(.008 * sr)
    short_fade[:edge, 0] = np.linspace(0, 1, edge)
    short_fade[-edge:, 0] = np.linspace(1, 0, edge)
    focus *= short_fade
    raw = {"01_Continuous_Progression_Fever": dynamic, "02_Fever_Focus": focus,
           "03_Original_SameTimeline": reference}
    before = {}
    for name, clip in raw.items():
        assert np.isfinite(clip).all()
        sf.write(WORK / f"{name}.wav", clip, sr, subtype="FLOAT")
        before[name] = loudness(WORK / f"{name}.wav")
    # One common gain for all exports; no per-stage normalization during playback.
    gain_db = min(-18 - float(before["01_Continuous_Progression_Fever"]["input_i"]),
                  *[-2 - float(m["input_tp"]) for m in before.values()])
    exports = {}
    for name, clip in raw.items():
        sf.write(WORK / "export.wav", clip * 10 ** (gain_db / 20), sr, subtype="FLOAT")
        wav = OUT / f"{name}.wav"
        run(["-i", WORK / "export.wav", "-ar", 48000, "-c:a", "pcm_s24le", wav])
        run(["-i", wav, "-c:a", "libmp3lame", "-b:a", "256k", OUT / f"{name}.mp3"])
        wave_measure = loudness(wav)
        mp3_measure = loudness(OUT / f"{name}.mp3")
        assert float(wave_measure["input_tp"]) <= -1.8
        assert float(mp3_measure["input_tp"]) < -.5
        info = sf.info(wav)
        assert info.channels == 2 and info.samplerate == 48000
        exports[name] = {"duration_seconds": info.duration, "frames": info.frames,
                         "wav_lufs": wave_measure["input_i"], "wav_true_peak": wave_measure["input_tp"],
                         "mp3_lufs": mp3_measure["input_i"], "mp3_true_peak": mp3_measure["input_tp"]}
        print(f"Exported {name}: {info.duration:.3f}s; {wave_measure['input_i']} LUFS; {wave_measure['input_tp']} dBTP", flush=True)
    assert exports["01_Continuous_Progression_Fever"]["frames"] == exports["03_Original_SameTimeline"]["frames"]
    for event in events:
        event["seconds"] = event["beat"] * spb
    for frame in joins:
        assert np.max(np.abs(np.diff(dynamic[frame - 1:frame + bridge_frames + 1], axis=0))) < .5
    preserved = verify_guard()
    report = {"version": "v2-offline-review-only", "source": str(SOURCE.relative_to(ROOT)),
              "source_sha256": sha(SOURCE), "bpm": bpm, "model": MODEL,
              "source_start_event_seconds": start_event_seconds, "source_offset_seconds": previous["source_offset_seconds"],
              "loop_markers": {"start": loop_start, "end": loop_end},
              "loop_wrap_preview_seconds": [int(f) / sr for f in joins], "loop_bridge_ms": 8,
              "sample_rate": 48000, "common_output_gain_db": gain_db,
              "stage_weights": previous["weights"],
              "stage_compensation_db": {name: previous["versions"][name]["gain_db"] for name in names},
              "events": events, "fever_focus_start_seconds": 88 * spb,
              "exports": exports, "source_reconstruction_max_error": null_error,
              "fever_full_reference_max_error": fever_null_error,
              "protected_files_unchanged": preserved,
              "limitations": ["AI estimates, not original multitracks", "Offline scripted scenario, not gameplay integration",
                              "Fever opens the original full arrangement; no newly composed chorus", "Subjective listening approval pending"]}
    (OUT / "manifest.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"PASS: smooth scheduled transitions, Fever return, shared timeline/loop, full-original null test, peaks, {len(preserved)} protected files unchanged", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["separate", "build"])
    args = parser.parse_args()
    separate() if args.action == "separate" else build()
