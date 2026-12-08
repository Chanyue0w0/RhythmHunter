ComboMusicV2 — isolated battle music bank

This project preserves ProjectFMOD/FightSceneTest and its original audio/banks.
The original MP3 is copied unchanged. drums/bass/guitar are htdemucs_6s estimates;
texture is the source minus those three stems, retaining the original arrangement.
The four PCM24 stems share sample rate, length and timeline offset.

The event contains the original track plus four aligned tracks, original tempo,
named markers and Overtime loop. Five GainDb parameters select/mix the tracks.
Runtime uses the event GUID in provenance.json and the existing game's master bus.
No replacement of the game's Master.bank or Master.strings.bank is needed.

Rebuild from repository root (FMOD Studio 2.02.31):
& 'D:/FMOD Studio 2.02.31/fmodstudiocl.exe' -build -banks ComboMusicV2 -platforms Desktop -ignore-warnings ProjectFMOD/ComboMusicV2/ComboMusicV2.fspro
Copy-Item ProjectFMOD/ComboMusicV2/build/Desktop/ComboMusicV2.bank Assets/FightDemo/Resources/ComboMusicV2Bank.bytes

Studio also builds its local Master dependency. Do NOT copy that local Master bank
over the game's original banks. Only package ComboMusicV2.bank as the TextAsset.
Desktop is the tested platform. Other target platforms need their own bank build.

For initial authoring only, Tools/Audio/build_combo_runtime_bank.py prepares this
project from the cached V2 separation; Tools/FMOD/ConfigureComboLayers.js adds the
tracks/parameters. Both refuse duplicate preparation. Existing checkout only needs
the rebuild commands above, not a new source separation or authoring pass.

Runtime integration update:
The original event now remains the authoritative transport/beat source. This V2
bank is a synchronized companion; its OriginalGainDb stays at -80 in gameplay.
The original/filtered modes output the authored event, and V2 outputs the stems.
Both receive identical loop, pause, pitch, start and Boss seek commands.
Normal stages arm Overtime even when their combat deadline is disabled.
FightMusicBankGuard validates authoring timeline parity before every Player build.

Approved opening mix update (2026-12-08): runtime stage one now uses
drums/bass/guitar/texture = 0.7/0.35/0.05/0.15. All extra stage loudness
compensation has been removed. Intermediate stages grow monotonically to
1/1/1/1; full music remains unchanged. No bank rebuild is needed for this mix.
The historical preview exports retain the previous mix; the approved comparison
is output/audio/combo-opening-check-20261208/opening_current_candidate_full.wav.
