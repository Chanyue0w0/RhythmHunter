// Original one-shots. Node.js, no plug-ins. Run from the repo root.
const fs = require('fs'), crypto = require('crypto')
const root='ProjectFMOD/FightSceneTest/', src=root+'Assets/SoundEffects/', out='output/HeroSFX/'
for(const dir of [out+'Layers',src]) fs.mkdirSync(dir,{recursive:true})
const sr=48000, tau=2*Math.PI, exp=Math.exp, sin=Math.sin
// Signature: pitch sweep (Hz), decay, transient, ringing modes, optional second transient
const cues = [
 ['Monk_Palm',240,86,.042,'fist',[340,476],0],
 ['Monk_Focus',460,920,.063,'spark',[1370,1845],.046],
 ['Monk_Break',290,51,.085,'rock',[124,267,583],.032],
 ['Bard_Wind',550,1100,.072,'air',[664,998,1322],0],
 ['Bard_Trio',325,490,.094,'string',[492,615,737,1475],.024],
 ['Windblade_Guard',1220,500,.036,'steel',[844,1354,2200],0],
 ['Windblade_Riposte',1020,235,.038,'blade',[720,1464,2471],.018],
 ['Dancer_Ring',790,410,.04,'blade',[1252,1780,2712],.042],
 ['Dancer_Relay',922,1480,.03,'spark',[1750,2336],0],
 ['Lancer_Ready',262,524,.07,'steel',[525,1053,1581],.072],
 ['Lancer_Pierce',654,132,.04,'thrust',[374,997,1806],0],
 ['Lancer_Counter',812,112,.057,'thrust',[538,1073,2140],.024],
 ['Drummer_Beat',190,98,.073,'drum',[153,206,295],0],
 ['Drummer_Provoke',178,62,.099,'drum',[118,172,215,353],.061],
 ['Drummer_Rage',245,83,.069,'drum',[144,186,247],.026],
 ['Cleric_Bless',655,988,.065,'bell',[987,1485,2468],0],
 ['Cleric_Heal',492,986,.095,'spark',[660,986,1323],.072],
 ['Duelist_Cut',652,226,.034,'blade',[557,870,1572],0],
 ['Duelist_Reply',945,296,.045,'blade',[660,998,2010],.049],
 ['Echo_Cut',563,205,.044,'blade',[476,963,1376],0],
 ['Echo_Shade',920,482,.051,'air',[480,957,1431],.042],
 ['Dragoon_Leap',122,603,.066,'jet',[248,487,744],0],
 ['Dragoon_Drop',252,58,.081,'rock',[125,196,395],.016],
 ['Dragoon_Dive',320,101,.043,'jet',[205,367,644],0],
 ['Meteor_Cast',290,723,.066,'spark',[585,1157,1847],.03],
 ['Meteor_Fall',190,44,.094,'rock',[81,166,225,309],.045],
 ['Chrono_Tick',1280,640,.012,'clock',[1332,2179],.038],
 ['Chrono_Shift',409,1065,.052,'clock',[818,1232,2053],.052],
 ['Billy_Encore',678,156,.031,'thrust',[410,872,1374],.012]
]
function wav(x) {
 const b=Buffer.alloc(44+x.length*2)
 b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16)
 b.writeUInt16LE(1,20);b.writeUInt16LE(2,22);b.writeUInt32LE(sr,24);b.writeUInt32LE(sr*4,28)
 b.writeUInt16LE(4,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(b.length-44,40)
 for(let i=0;i<x.length;i++) b.writeInt16LE(Math.round(32767*Math.max(-1,Math.min(1,x[i]))),44+2*i)
 return b
}
const tracks=['Body','Texture','Resonance'].map(s=>'<TRACK\nNAME "'+s+'"\n')
let preview=[],markers='',seed=4321
const event=fs.readFileSync(root+'Metadata/Event/{267fae73-81ad-538d-8f27-ca3b3dcf1263}.xml','utf8')
const file=fs.readFileSync(root+'Metadata/AudioFile/{02742790-79d4-5a8a-8867-e77fb25cb5b9}.xml','utf8')
function guid(name,id) {
 const h=crypto.createHash('sha256').update('RhythmHunter/HeroFX/'+name+id).digest('hex')
 return '{'+[h.slice(0,8),h.slice(8,12),'5'+h.slice(13,16),'a'+h.slice(17,20),h.slice(20,32)].join('-')+'}'
}
function metadata(name,duration) {
 const ids=new Map([...event.matchAll(/ id="([^"]+)"/g),...file.matchAll(/ id="([^"]+)"/g)].map(m=>[m[1],guid(name,m[1])]))
 for(const [dir,data] of [['AudioFile',file],['Event',event]]){
  const xml=data.replace(/\{[0-9a-f-]{36}\}/g,id=>ids.get(id)||id).replaceAll('Dwarf_Forge_F02_1',name).replace('>0.36<','>'+duration+'<')
  fs.writeFileSync(root+'Metadata/'+dir+'/'+xml.match(/ id="([^"]+)"/)[1]+'.xml',xml)
 }
}
for(const [index,[name,start,end,decay,kind,modes,delay]] of cues.entries()){
 const frames=Math.round(sr*Math.min(.48,Math.ceil((decay*4.6+delay+.024)*100)/100))
 const layers=tracks.map(()=>new Float32Array(2*frames))
 const heavy=['rock','drum','fist'].includes(kind), magic=['spark','bell','string','air'].includes(kind)
 const [body,noise,ring,cutoff,tail]=({
  fist:[1,.94,.15,1250,.023],rock:[1,1,.33,880,.061],drum:[1,.32,.47,1950,.019],
  blade:[.31,1,.22,3450,.045],steel:[.28,.67,.48,4750,.018],thrust:[.61,1,.23,2760,.028],
  spark:[.29,.39,.47,4170,.035],bell:[.16,.21,.51,4690,.018],string:[.29,.34,.46,3100,.042],
  air:[.19,.67,.21,1710,.056],jet:[.33,1,.19,1390,.056],clock:[.41,.93,.27,4920,.012]
 })[kind]
 for(const onset of delay?[0,delay]:[0]){
  let lo=0,high=0
  for(let n=0;n+Math.round(onset*sr)<frames;n++){
   const t=n/sr, i=2*(n+Math.round(onset*sr)), attack=Math.min(1,t/.00085)
   const rnd=(seed=(Math.imul(seed,1664525)+1013904223)>>>0)/2147483648-1
   const fc=cutoff*(kind=='jet'?.35+2*Math.min(1,t/.14):.36+.94*exp(-t/.045))
   high+=(rnd-high)*(1-exp(-tau*fc/sr));lo+=(high-lo)*(1-exp(-tau*fc*.28/sr))
   const z=heavy?.012:.033, ph=tau*(end*t+(start-end)*z*(1-exp(-t/z)))*(onset?1.109:1)
   const a=attack*(onset?(kind=='blade'?.93:.57):1)*Math.min(1,(2*frames-i)/1200)
   const pulse=(sin(ph)+.18*sin(2.03*ph))*exp(-t/decay)*body
   const grit=(high-lo)*noise*exp(-t/tail)*(heavy?3.6:2.3)
   for(let c=0;c<2;c++){
    let r=0
    for(let j=0;j<modes.length;j++){
     const u=t-(magic?j*.007:0)
     if(u>=0)r+=Math.min(1,u/.0015)*sin(tau*modes[j]*(1+c*.0016)*u)*exp(-u/(decay*(magic?1.14:.82)/(1+j*.25)))/(1+.27*j)
    }
    layers[0][i+c]+=a*pulse
    layers[1][i+c]+=a*grit*(c?.97:1)
    layers[2][i+c]+=a*r*ring
   }
  }
 }
 const mix=layers[0].map((v,i)=>v+layers[1][i]+layers[2][i])
 let peak=0,sum=0
 for(const x of mix){peak=Math.max(peak,Math.abs(x));sum+=x*x}
 const gain=Math.min(.82/peak,.113/Math.sqrt(sum/(sr*.32)))
 for(let i=0;i<mix.length;i++)mix[i]*=gain
 fs.writeFileSync(src+name+'.wav',wav(mix))
 metadata(name,frames/sr)
 for(const x of mix)preview.push(x*.78)
 while(preview.length<2*sr*(index+1))preview.push(0)
 markers+='MARKER '+(index+1)+' '+index+' "'+name+'" 0 0 1 B\n'
 layers.forEach((layer,j)=>{
  const p='Layers/'+name+'_'+j+'.wav'
  fs.writeFileSync(out+p,wav(layer.map(x=>x*gain)))
  tracks[j]+='<ITEM\nPOSITION '+index+'\nLENGTH '+frames/sr+'\nNAME "'+name+'"\nFADEIN 1 0 0 1 0 0 0\nFADEOUT 1 0 0 1 0 0 0\n<SOURCE WAVE\nFILE "'+p+'"\n>\n>\n'
 })
}
fs.writeFileSync(out+'HeroFX.rpp','<REAPER_PROJECT 0.1 "7" 0\nSAMPLERATE 48000 1 0\n'+markers+tracks.map(t=>t+'>\n').join('')+'>\n')
fs.writeFileSync(out+'Preview.wav',wav(preview))
fs.writeFileSync(out+'Events.txt',cues.map(([name],i)=>i+'s '+name).join('\n'))
