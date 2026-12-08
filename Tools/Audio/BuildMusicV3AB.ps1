$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$ffmpeg = 'D:/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe'
$out = Join-Path $repo 'output/audio/music-v3-instrument-ab-20261208'
$work = Join-Path $out 'sources'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$names = @('drums','bass','guitar','texture')
$inputs = @($names | ForEach-Object { Join-Path $repo "ProjectFMOD/ComboMusicV2/Assets/$_.wav" })
$protected = @($inputs) + @((Join-Path $repo 'Assets/FightDemo/Resources/ComboMusicV2Bank.bytes'), (Join-Path $repo 'Assets/StreamingAssets/Master.bank'), (Join-Path $repo 'ProjectFMOD/FightSceneTest/Assets/Ritual Slam _120_3.mp3'))
$hashes = @($protected | ForEach-Object { Get-FileHash -LiteralPath $_ -Algorithm SHA256 })
$culture = [Globalization.CultureInfo]::InvariantCulture
$start = (64 * 60 / 121 + 0.04527083333333334).ToString('R',$culture)
$duration = (16 * 60 / 121).ToString('R',$culture)
function Invoke-Audio([string[]]$Arguments) {
    $log = & $ffmpeg -hide_banner -nostdin -y @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join "`n") }
    return ($log -join "`n")
}
function Measure-Audio([string]$Path) {
    $log = Invoke-Audio @('-i',$Path,'-af','loudnorm=I=-18:TP=-2:LRA=11:print_format=json','-f','null','NUL')
    $match = [regex]::Match($log,'(?s)\{\s*"input_i".*?\}')
    if (!$match.Success) { throw "No loudness data for $Path" }
    return ($match.Value | ConvertFrom-Json)
}
$common = @()
foreach ($path in $inputs) { $common += @('-ss',$start,'-t',$duration,'-i',$path) }
$fadeStart = (16*60/121-.008).ToString('R',$culture)
$edge = "afade=t=in:d=0.008,afade=t=out:st=${fadeStart}:d=0.008"
$arrangements = [ordered]@{
    before='[0:a][1:a]amix=inputs=2:normalize=0';
    after='[0:a][1:a][2:a][3:a]amix=inputs=4:normalize=0';
    added='[2:a][3:a]amix=inputs=2:normalize=0'
}
$measurements = @{}
foreach ($entry in $arrangements.GetEnumerator()) {
    $path = Join-Path $work ($entry.Key+'.wav')
    Invoke-Audio ($common + @('-filter_complex',($entry.Value+','+$edge+'[mix]'),'-map','[mix]','-c:a','pcm_f32le',$path)) | Out-Null
    $measurements[$entry.Key] = Measure-Audio $path
}
# Static gain only. Match both excerpts' integrated loudness at the same peak-safe target.
$target = -18.0
foreach ($name in @('before','after')) {
    $m = $measurements[$name]
    $target = [Math]::Min($target,[double]::Parse($m.input_i,$culture)-2-[double]::Parse($m.input_tp,$culture))
}
$final = @{}
foreach ($name in @('before','after','added')) {
    $m = $measurements[$name]
    $level = if ($name -eq 'added') { [Math]::Min(-20,[double]::Parse($m.input_i,$culture)-2-[double]::Parse($m.input_tp,$culture)) } else { $target }
    $gain = ($level-[double]::Parse($m.input_i,$culture)).ToString('R',$culture)
    $path = Join-Path $out ($name+'.wav')
    Invoke-Audio @('-i',(Join-Path $work ($name+'.wav')),'-af',"volume=${gain}dB",'-c:a','pcm_s24le',$path) | Out-Null
    $final[$name] = Measure-Audio $path
    if ([double]::Parse($final[$name].input_tp,$culture) -gt -1.9) { throw "True peak exceeded: $name" }
}
if ([Math]::Abs([double]::Parse($final.before.input_i,$culture)-[double]::Parse($final.after.input_i,$culture)) -gt .15) { throw 'A/B loudness mismatch' }
$ab = Join-Path $out '01_Before_then_After.wav'
Invoke-Audio @('-i',(Join-Path $out 'before.wav'),'-f','lavfi','-t','1','-i','anullsrc=r=44100:cl=stereo','-i',(Join-Path $out 'after.wav'),'-filter_complex','[0:a][1:a][2:a]concat=n=3:v=0:a=1[mix]','-map','[mix]','-c:a','pcm_s24le',$ab) | Out-Null
Invoke-Audio @('-i',$ab,'-codec:a','libmp3lame','-q:a','2',(Join-Path $out '01_Before_then_After.mp3')) | Out-Null
Invoke-Audio @('-i',(Join-Path $out 'added.wav'),'-codec:a','libmp3lame','-q:a','2',(Join-Path $out '02_Added_Instruments_Only.mp3')) | Out-Null
foreach ($original in $hashes) {
    if ((Get-FileHash -LiteralPath $original.Path -Algorithm SHA256).Hash -ne $original.Hash) { throw "Protected input changed: $($original.Path)" }
}
$report = [ordered]@{
    status='Offline audition only; no gameplay change'; bpm=121; event_start_seconds=64*60/121;
    source_start_seconds=[double]::Parse($start,$culture); phrase_seconds=16*60/121;
    after_starts_seconds=16*60/121+1; before='Drums + bass'; after='Same drums + bass, plus guitar and texture residual';
    additional_synthesized_effects=$false; target_integrated_lufs=$target; measurements=$final;
    original_files_unchanged=$true; sha256=$hashes
}
$report | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $out 'manifest.json') -Encoding utf8
$report | ConvertTo-Json -Depth 4 | Write-Output
