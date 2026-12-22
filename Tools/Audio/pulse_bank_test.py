"""Offline pulse bank regression. Run with x64 Windows Python from repository root."""
import ctypes as c
import json
from pathlib import Path

dll = c.WinDLL(str(Path("Assets/Plugins/FMOD/platforms/win/lib/x86_64/fmodstudio.dll").resolve()))
system, core, bank, desc, instance = [c.c_void_p() for _ in range(5)]
ref = c.byref

def call(name, *args):
    code = getattr(dll, "FMOD_" + name)(*args)
    if code:
        raise RuntimeError((name, code))

def update():
    call("Studio_System_Update", system)

def event(method, *args):
    call("Studio_EventInstance_" + method, instance, *args)

@c.WINFUNCTYPE(c.c_int, c.c_uint, c.c_void_p, c.c_void_p)
def callback(kind, obj, data):
    if kind == 4096:
        beats.append(c.cast(data, c.POINTER(c.c_int))[2])
    if kind == 2048:
        markers.append(c.cast(data, c.POINTER(c.c_char_p))[0].decode())
    return 0

def run(song, spec):
    beats.clear()
    markers.clear()
    path = "event:/" + Path(spec["file"]).stem
    call("Studio_System_GetEvent", system, path.encode(), ref(desc))
    call("Studio_EventDescription_CreateInstance", desc, ref(instance))
    event("SetCallback", callback, 6144)
    event("SetParameterByName", b"Overtime", c.c_float(1), 1)
    event("Start")
    pos, state = c.c_int(), c.c_int()
    previous = loops = 0
    for i in range(30000):
        update()
        event("GetTimelinePosition", ref(pos))
        event("GetPlaybackState", ref(state))
        if state.value == 2 and i > 10:
            break
        if pos.value < previous - 500:
            loops += 1
            if loops == 2:
                event("SetParameterByName", b"Overtime", c.c_float(0), 1)
            assert loops <= 2
        previous = pos.value
    print(song, loops, len(beats), markers, flush=True)
    event("Release")
    expected = []
    for b in range(300):
        k = max(i for i, (n, _) in enumerate(spec["anchors"][:-1]) if n <= b)
        n, t = spec["anchors"][k]
        ms = 1000*(t + (b-n)*60/spec["tempo"][k])
        if ms < spec["bossEnd"]*1000:
            expected.append(ms)
    expected[spec["bossBeat"]:spec["bossBeat"]] = expected[spec["loopBeat"]:spec["bossBeat"]]*2
    # FMOD keeps emitting tempo callbacks in the mixer tail after Boss_End.
    actual = [a for a in beats if a < spec["bossEnd"]*1000]
    assert len(actual) == len(expected) and loops == 2 and state.value == 2
    error = max(abs(a-b) for a,b in zip(actual,expected))
    assert error < 2 and markers.count("Normal_End") == 1 and "Boss_End" in markers
    assert markers.count("Overtime_Start") == 3 and markers.count("Overtime_End") == 1
    call("Studio_EventDescription_CreateInstance", desc, ref(instance))
    event("Start")
    for _ in range(50):
        update()
    event("SetPaused", 1)
    for _ in range(20):
        update()
    event("GetTimelinePosition", ref(pos))
    frozen = pos.value
    for _ in range(60):
        update()
    event("GetTimelinePosition", ref(pos))
    assert frozen == pos.value
    event("SetPaused", 0)
    target = round(spec["bossStart"]*1000)
    event("SetParameterByName", b"Overtime", c.c_float(0), 1)
    for _ in range(150):
        update()
    event("GetTimelinePosition", ref(pos))
    assert pos.value > frozen
    event("SetTimelinePosition", target)
    for _ in range(250):
        update()
        event("GetTimelinePosition", ref(pos))
        if pos.value > target:
            break
    assert target < pos.value < target + 1000
    event("Stop", 1)
    event("Release")
    print(f"PASS {len(actual)} beats, worst grid rounding {error:.3f} ms, pause, resume, seek")

beats, markers = [], []
call("Studio_System_Create", ref(system), 0x00020314)
try:
    call("Studio_System_GetCoreSystem", system, ref(core))
    call("System_SetOutput", core, 4)
    call("Studio_System_Initialize", system, 64, 4, 3, None)
    for name in ("Master", "Master.strings"):
        call("Studio_System_LoadBankFile", system, f"ProjectFMOD/FightSceneTest/build/Desktop/{name}.bank".encode(), 0, ref(bank))
    for key, value in json.load(open("Docs/PulseLab/timing.json")).items():
        run(key, value)
finally:
    call("Studio_System_Release", system)
