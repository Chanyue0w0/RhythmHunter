// Run only against the isolated ProjectFMOD/ComboMusicV2 project.
var event = studio.project.lookup("{fcf3ae75-47fb-50e1-9ae4-5575af308a93}");
if (!event) throw new Error("Isolated ComboMusicV2 event missing");
if (event.groupTracks.length > 1)
    throw new Error("Already configured; rebuild the existing project instead of adding duplicate tracks");
var bank = studio.project.model.Bank.findInstances().filter(function(b) { return b.name === "ComboMusicV2"; })[0];
if (!bank) { bank = studio.project.create("Bank"); bank.name = "ComboMusicV2"; }
event.relationships.banks.add(bank);
var names = ["Original", "Drums", "Bass", "Guitar", "Texture"];
for (var i = 0; i < names.length; i++) {
    var track;
    if (i === 0) track = event.groupTracks[0];
    else {
        track = event.addGroupTrack(names[i]);
        var sound = track.addSound(event.timeline, "SingleSound", 0, 119.71472916666667);
        sound.audioFile = studio.project.importAudioFile(studio.project.filePath.replace(/[^\/\\]+$/, "") + "Assets/" + names[i].toLowerCase() + ".wav");
        sound.timelockedOffset = 0.045270833333333337;
    }
    var param = event.addGameParameter({ name: names[i] + "GainDb", type: studio.project.parameterType.User, min: -80, max: 6 });
    param.preset.initialValue = i === 0 ? 0 : -80;
    var curve = track.mixerGroup.addAutomator("volume").addAutomationCurve(param.preset);
    curve.addAutomationPoint(-80, -80);
    curve.addAutomationPoint(6, 6);
}
studio.project.save();
console.log("ComboMusicV2 configured");
