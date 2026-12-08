"""Prepare an isolated FMOD authoring project; never overwrite the original song/project/banks.
Then run fmodstudiocl -script Tools/FMOD/ConfigureComboLayers.js against the new fspro,
and build only ComboMusicV2. The generated bank is packaged as a Unity TextAsset.
"""
from pathlib import Path
import json
import shutil
import uuid
import xml.etree.ElementTree as ET
import numpy as np
import soundfile as sf
from build_combo_preview import ROOT, SOURCE, EVENT, sha

DEST = ROOT / "ProjectFMOD/ComboMusicV2"
WORK = ROOT / "Temp/ComboMusicTransitionPreviewV2"
BASE = ROOT / "ProjectFMOD/FightSceneTest"


def prepare():
    assert not (DEST / "ComboMusicV2.fspro").exists(), "Project already exists; reuse it rather than overwriting authoring changes"
    original_hash = sha(SOURCE)
    meta = json.loads((WORK / "separation.json").read_text())
    assert meta["source_sha256"] == original_hash
    for path in (BASE / "Metadata").rglob("*.xml"):
        relative = path.relative_to(BASE)
        if relative.parts[1] in ("Event", "AudioFile"):
            if path.name not in (EVENT.name, "{743ea94b-4980-447f-8246-65c901fb53b7}.xml"):
                continue
        if relative.parts[1] == "Event":
            continue
        target = DEST / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, target)
    shutil.copyfile(BASE / "FightSceneTest.fspro", DEST / "ComboMusicV2.fspro")
    assets = DEST / "Assets"
    assets.mkdir(exist_ok=True)
    shutil.copyfile(SOURCE, assets / SOURCE.name)
    original, rate = sf.read(WORK / "source.wav", dtype="float64", always_2d=True)
    stems = {n: sf.read(WORK / "stems" / (n + ".wav"), dtype="float64", always_2d=True)[0]
             for n in ("drums", "bass", "guitar")}
    stems["texture"] = original - sum(stems.values())
    for name, audio in stems.items():
        assert np.max(np.abs(audio)) < 1
        # Retain the authored source length including the final MP3 padding interval.
        padding = max(0, round(119.76 * rate) - len(audio))
        sf.write(assets / (name + ".wav"), np.pad(audio, ((0, padding), (0, 0))), rate, subtype="PCM_24")
    root = ET.parse(EVENT).getroot()
    mapping = {o.get("id"): "{" + str(uuid.uuid5(uuid.NAMESPACE_URL, "RhythmHunter/ComboMusicV2/" + o.get("id"))) + "}"
               for o in root.findall("object")}
    for node in root.iter():
        if node.get("id") in mapping:
            node.set("id", mapping[node.get("id")])
        if node.text in mapping:
            node.text = mapping[node.text]
    event = root.find("object[@class='Event']")
    event.find("property[@name='name']/value").text = "Ritual Slam _120_3_ComboLayersV2"
    # Assignment to the new dedicated bank is performed through Studio's API.
    event.remove(event.find("relationship[@name='banks']"))
    event_dir = DEST / "Metadata/Event"
    event_dir.mkdir(exist_ok=True)
    event_id = event.get("id")
    ET.indent(root, space="\t")
    ET.ElementTree(root).write(event_dir / (event_id + ".xml"), encoding="UTF-8", xml_declaration=True)
    record = {"event_guid": event_id, "source_sha256": original_hash,
              "original_event_sha256": sha(EVENT), "model": meta["model"],
              "description": "Isolated project; build only ComboMusicV2. Original song/event/banks unchanged."}
    (DEST / "provenance.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
    print(json.dumps(record), flush=True)
    assert sha(SOURCE) == original_hash


if __name__ == "__main__":
    prepare()
