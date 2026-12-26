// Run after hero_sfx.cjs from the project root. No remote assets or audio dependencies.
const fs = require('fs'), out='output/HeroSFX/'
const names=fs.readFileSync(out+'Events.txt','utf8').trim().split(/\r?\n/).map(x=>x.split(' ')[1])
const groups=[
 ['06','震脈武僧','震拳 滿勁 崩山擊'],
 ['07','共鳴吟遊詩人','疾風旋律 三重奏'],
 ['08','風鳴劍豪','架劍 半拍反擊'],
 ['09','風弦戰舞者','環刃 接力交棒'],
 ['10','鳴槍聖騎士','聖槍準備 突刺 格擋反擊'],
 ['11','共振戰鼓勇士','鼓擊 激怒 戰鼓共振'],
 ['34','聖音祭司','祝福 格擋治療'],
 ['12','雙鳴劍客','雙鳴斬 回應斬'],
 ['14','回聲劍士','回聲斬 劍影'],
 ['15','脈衝龍騎士','起跳 重落地 提前落地'],
 ['16','隕星魔導士','預約 隕星落地'],
 ['30','發條時術師','空轉 加速'],
 ['03','死亡比利','順風追擊']
]
const gain=[.55,.42,.77,.53,.73,.58,.52,.52,.35,.52,.56,.55,.64,.84,.71,.52,.65,.6,.6,.51,.43,.54,.75,.5,.5,.72,.36,.44,.46]
const sounds=names.map(k=>fs.readFileSync('ProjectFMOD/FightSceneTest/Assets/SoundEffects/'+k+'.wav'))
const render=(events,seconds)=>{
 const samples=new Float32Array(96000*seconds)
 for(const [time,...ids] of events)for(const id of ids){
  const b=sounds[id],offset=2*Math.round(time*48000)
  for(let i=44;i<b.length;i+=2)samples[offset+(i-44)/2]+=gain[id]*b.readInt16LE(i)
 }
 const wav=Buffer.alloc(44+samples.length*2)
 sounds[0].copy(wav,0,0,44)
 wav.writeUInt32LE(wav.length-8,4);wav.writeUInt32LE(wav.length-44,40)
 let peak=0
 for(let i=0;i<samples.length;i++){
  peak=Math.max(peak,Math.abs(samples[i]))
  wav.writeInt16LE(Math.max(-32768,Math.min(32767,Math.round(samples[i]))),44+i*2)
 }
 if(peak>=32767)throw Error('Clipping: '+peak)
 console.log('Peak dBFS',20*Math.log10(peak/32768))
 return wav
}
const chain=[[0,0],[.5,0],[1,0,1],[1.5,2],[2.5,3],[3,7],[3.5,5],[3.75,6],[4,8,4],[4.25,28],
 [5,9],[5.5,12],[6,12],[6.5,13],[7,14],[7.5,5],[7.62,11],[7.75,6],[8.5,15],[9,5],[9.12,16],[9.25,6],
 [10,17],[10.5,19],[11,20,18],[12,21],[12.5,23],[13,24],[13.5,21],[14.5,22,25],[15.5,26],[16,24],[16.5,25,27]]
const demo=render(chain,18)
fs.writeFileSync(out+'HeroCombos.wav',demo)
fs.writeFileSync(out+'HeroLevels.wav',render(names.map((n,i)=>[i,i]),names.length))
const data=b=>'data:audio/wav;base64,'+b.toString('base64')
let idx=0
const cards=groups.map(([id,title,labels])=>{
 const buttons=labels.split(' ').map(t=>{
  const i=idx++
  return '<button data-i="'+i+'" title="'+names[i]+'">'+t+'</button>'
 }).join('')
 return '<article><small>'+id+'</small><h2>'+title+'</h2>'+buttons+'</article>'
}).join('')
if(idx!==sounds.length)throw Error('Cue count mismatch')
fs.writeFileSync(out+'index.html',`<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>對拍勇者 ｜ 戰鬥音效</title>
<style>*{box-sizing:border-box}body{background:#0b121c;color:#fff3dc;font:16px/1.55 system-ui;margin:36px auto;width:92%;max-width:1080px}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(291px,1fr));gap:14px}article,header{background:#152334;border:1px solid #284158;padding:18px;box-shadow:0 4px #060b13}header{margin:20px 0}h1{font-size:26px;margin:0}small{color:#f9c669;font:bold 16px monospace}h2{font-size:19px;margin:0 0 16px}article small{float:right}button{font:inherit;margin:3px 6px 4px 0;padding:6px 10px;cursor:pointer;background:#233952;border:1px solid #456182;color:#fff4d0;box-shadow:0 3px #080f16}button:hover,button.on{background:#67dfc2;color:#082c36}audio{width:100%;max-width:560px;display:block;margin:10px 0}p{color:#a6bace;margin:6px 0}label{cursor:pointer}output{color:#73dfc9;display:inline-block;margin-left:16px}</style>
<small>RHYTHM HUNTER　/　SFX</small><h1>對拍勇者　戰鬥音效</h1>
<header><b>18 秒連動試聽</b><p>武僧 → 順風 → 戰鼓反擊 → 祝福 → 雙劍 → 躍升與隕星 → 加速</p>
<audio controls src="${data(demo)}"></audio><p>依遊戲呼叫音量編排，未加入背景音樂或場景混音。</p>
<label><input type="checkbox">單音使用原檔音量</label><output aria-live="polite">選擇動作試聽</output></header>
<main>${cards}</main>
<script>
const clips=${JSON.stringify(sounds.map(data))},levels=${JSON.stringify(gain)},one=new Audio(),seq=document.querySelector('audio')
function stop(){one.pause();document.querySelectorAll('.on').forEach(x=>x.classList.remove('on'))}
seq.onplay=stop;one.onended=stop
document.querySelectorAll('button').forEach(btn=>btn.onclick=()=>{stop();seq.pause();const i=+btn.dataset.i;one.src=clips[i];one.volume=document.querySelector('input').checked?1:levels[i];btn.classList.add('on');document.querySelector('output').textContent=btn.title;one.play()})
</script></html>`)
