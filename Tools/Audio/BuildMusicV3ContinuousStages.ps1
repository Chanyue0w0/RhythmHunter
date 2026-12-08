$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$ffmpeg = 'D:/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe'
$out = Join-Path $repo 'output/audio/music-v3-continuous-stages-20261209'
$work = Join-Path $out 'sources'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$culture = [Globalization.CultureInfo]::InvariantCulture
function Number([double]$Value) { return $Value.ToString('R',$culture) }
function Run-Audio([string[]]$Arguments) {
    $log = & $ffmpeg -hide_banner -nostdin -y @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join "`n") }
    return ($log -join "`n")
}
function Measure-Audio([string]$Path) {
    $log = Run-Audio @('-i',$Path,'-af','loudnorm=I=-18:TP=-2:LRA=11:print_format=json','-f','null','NUL')
    $match = [regex]::Match($log,'(?s)\{\s*"input_i".*?\}')
    if (!$match.Success) { throw "No loudness result for $Path" }
    return $match.Value | ConvertFrom-Json
}
$names = @('drums','bass','guitar','texture')
$paths = @($names | ForEach-Object { Join-Path $repo "ProjectFMOD/ComboMusicV2/Assets/$_.wav" })
$protected = @($paths) + @((Join-Path $repo 'Assets/FightDemo/Resources/ComboMusicV2Bank.bytes'),(Join-Path $repo 'Assets/StreamingAssets/Master.bank'),(Join-Path $repo 'ProjectFMOD/FightSceneTest/Assets/Ritual Slam _120_3.mp3'),(Join-Path $repo 'Assets/RhythmDemo/Scripts/FmodBeatClock.Layers.cs'))
$before = @($protected | ForEach-Object { Get-FileHash -LiteralPath $_ -Algorithm SHA256 })
$rate=44100
$phraseFrames=[int][Math]::Round(16*60/121*$rate)
$phrase=$phraseFrames/[double]$rate
$totalFrames=$phraseFrames*6
$start=Number (64*60/121+.04527083333333334)
$ramp=Number (60/121)
$edgeStart=Number ($phrase-.003)
$arguments=@()
foreach ($path in $paths) { $arguments += @('-ss',$start,'-i',$path) }
$filters=@()
for ($i=0; $i -lt 4; $i++) {
    $at=Number ($i*$phrase)
    # Same 16-beat phrase throughout; a 3 ms edge fade avoids sample discontinuities.
    # Each layer is added once; no layers or gains change at the damage marker.
    $volume = if ($i -eq 0) { '1' } else { "min(1,max(0,(t-${at})/${ramp}))" }
    $filters += "[${i}:a]atrim=end_sample=${phraseFrames},asetpts=PTS-STARTPTS,afade=t=in:d=0.003,afade=t=out:st=${edgeStart}:d=0.003,aloop=loop=5:size=${phraseFrames},atrim=end_sample=${totalFrames},volume='${volume}':eval=frame[s${i}]"
}
$filters += '[s0][s1][s2][s3]amix=inputs=4:normalize=0[mix]'
$raw=Join-Path $work 'continuous_float.wav'
Run-Audio ($arguments+@('-filter_complex',($filters -join ';'),'-map','[mix]','-c:a','pcm_f32le',$raw)) | Out-Null
$meter=Measure-Audio $raw
$gain=[Math]::Min(-18-[double]::Parse($meter.input_i,$culture),-2-[double]::Parse($meter.input_tp,$culture))
$gainString=Number $gain
$wav=Join-Path $out '01_Continuous_Instrument_Stages.wav'
Run-Audio @('-i',$raw,'-af',"volume=${gainString}dB",'-c:a','pcm_s24le',$wav) | Out-Null
Run-Audio @('-i',$wav,'-codec:a','libmp3lame','-q:a','2',(Join-Path $out '01_Continuous_Instrument_Stages.mp3')) | Out-Null
$final=Measure-Audio $wav
if ([double]::Parse($final.input_tp,$culture) -gt -1.9) { throw 'True peak exceeded' }
# Compare the settled full-stage phrase before damage with both phrases after it.
$checks=@()
foreach ($index in @(3,4,5)) {
    $a=$index*$phraseFrames+[int][Math]::Round(.6*$rate);$b=($index+1)*$phraseFrames
    $pcm=Join-Path $work "held-$index.pcm"
    Run-Audio @('-i',$wav,'-af',"atrim=start_sample=${a}:end_sample=${b}",'-c:a','pcm_s24le','-f','s24le',$pcm) | Out-Null
    $checks += (Get-FileHash -LiteralPath $pcm -Algorithm SHA256).Hash
}
if ($checks[0] -ne $checks[1] -or $checks[1] -ne $checks[2]) { throw 'Music changed across the simulated damage boundary' }
foreach ($file in $before) {
    if ((Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash -ne $file.Hash) { throw "Protected file changed: $($file.Path)" }
}
$timeline=@(
    @{seconds=0;stage=1;action='鼓：節奏基底'},
    @{seconds=$phrase;stage=2;action='加入貝斯，鼓保留'},
    @{seconds=$phrase*2;stage=3;action='加入吉他，鼓／貝斯保留'},
    @{seconds=$phrase*3;stage=4;action='加入其他伴奏，完整音樂'},
    @{seconds=$phrase*4;stage=4;action='模擬受傷：Combo 歸零；音樂不變'},
    @{seconds=$phrase*6;stage=4;action='試聽結束'}
)
@{status='offline review only; not integrated'; bpm=121; phrase_frames=$phraseFrames;
  phrase_seconds=$phrase; duration_seconds=$phrase*6; transition_beats=1;
  timeline=$timeline; common_gain_db=$gain; measurements=$final;
  post_damage_phrases_sample_identical=$true; original_and_v2_unchanged=$true;
  note='Four actual source groups, not five distinct clean instrument stems. Texture is a residual mixture. Each stage held 16 beats for audition, not final gameplay thresholds.';
  protected_sha256=$before} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $out 'manifest.json') -Encoding utf8
Write-Output "PASS: continuous stages; post-damage phrases identical; originals unchanged. $wav"
$final | ConvertTo-Json
