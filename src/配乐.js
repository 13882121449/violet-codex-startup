// 《暮港来信》十五秒原声。原始波形、琴弦泛音、机械声和混响均在本地合成。
'use strict';
const fs = require('fs');
const path = require('path');
const rate = 44100, count = 15 * rate, circle = 2 * Math.PI;
const left = new Float64Array(count), right = new Float64Array(count);
let seed = 1422;
function random() {
  seed = (Math.imul(1664525, seed) + 1013904223) >>> 0;
  return seed / 2147483648 - 1;
}
function sound(at, length, pan, voice) {
  const start = Math.round(at * rate);
  const end = Math.min(count, start + length * rate);
  const l = Math.sqrt(1 - pan), r = Math.sqrt(1 + pan);
  for (let i = start; i < end; i++) {
    const t = (i - start) / rate;
    const v = voice(t) * Math.min(1, (end-i) / 220);
    left[i] += v*l;
    right[i] += v*r;
  }
}
function piano(time, midi, volume) {
  const f = 440 * 2 ** ((midi - 69)/12);
  const pan = Math.min(.45, Math.max(-.44, (midi-60)/65));
  const life = 2.2 * (440/f) ** .3;
  [1, .41, .22, .1, .046, .035, .025, .014].forEach((a,i) => {
    const k = i+1, w = circle*f*k*Math.sqrt(1+.00018*k*k);
    const decay = (1.35+i*.74)/life;
    const phase = random()*.4;
    sound(time,Math.min(6,6.5/decay),pan+random()*.04,t =>
      volume*a*(1-Math.exp(-t*220))*Math.exp(-t*decay)*
      (.72*Math.sin(w*t+phase)+.28*Math.sin(1.0017*w*t+phase)));
  });
  let lp = 0;
  sound(time, .12, pan, t => (lp = .78*lp+.22*random()) * volume*.25*Math.exp(-48*t));
}
// 左手分解和弦和迟半拍的高音，末尾落到降 E 大调。
[
  [0.08,44,51,60,67,70,75],[2.77,43,50,58,65,67,74],
  [5.46,36,43,55,62,63,70],[8.15,41,48,56,63,67,72],
  [10.84,46,53,62,65,70,77],[12.24,39,46,58,63,67,75]
].forEach(([t,...ns],j) => ns.forEach((m,i) =>
  piano(t+[0,.17,.36,.53,.67,.82][i]*(j==4?.63:1),m,
    [.087,.053,.043,.051,.04,.093][i]*(j==5?.96:1))));
[[1.6,74],[2.15,70],[4.18,70],[4.85,67],[6.96,67],[7.29,70],
 [7.69,74],[9.65,75],[10.28,74],[11.72,74],[12.03,70],[13.45,79]]
 .forEach(([t,m])=>piano(t,m,.067));
function bell(time,f,amp) {
  [1,2.003,2.69,4.12,5.35].forEach((k,i)=>sound(time,3.6,.22,t=>
    Math.sin(circle*f*k*t)*amp/(1+i*1.8)*Math.exp(-t*(1.8+i*1.1))*Math.min(1,t*240)));
}
function rustle(time,length,amp,pan) {
  let low=0,fast=0;
  sound(time,length,pan,t=>{
    const n=random();
    low+=.028*(n-low); fast+=.28*(n-fast);
    return (fast-low)*amp*(.85+.13*Math.sin(53*t))*Math.sin(Math.PI*t/length)**2;
  });
}
function key(time,pan) {
  for(const [delay,vol] of [[0,.16],[.044,.062]]) {
    const base=177+random()*23;
    sound(time+delay,.156,pan,t=>vol*(random()*.88*Math.exp(-132*t)+
      (.56*Math.sin(circle*base*t)+.31*Math.sin(circle*732*t)+
      .22*Math.sin(circle*1744*t))*Math.exp(-51*t)+.06*Math.sin(circle*3170*t)*Math.exp(-30*t)));
  }
}
bell(1.28,1568,.018);
for(let i=0;i<9;i++) if(i!==4) key(3.52+i*.087, .07-i*.019);
rustle(4.28,.30,.093,-.12);
for(let i=0;i<13;i++) key(4.65+i*.146, -.18+i*.029);
bell(6.59,1174.66,.039);
rustle(6.94,.86,.079,-.26); rustle(7.59,.52,.068,.2);
rustle(8.06,.59,.068,0);
sound(8.88,.24,0,t=>(.24*Math.sin(circle*(128-106*t)*t)+.091*random())*Math.exp(-28*t));
rustle(9.51,1.18,.042,-.41); rustle(9.94,1.7,.051,.43);
bell(11.17,311.13,.046); bell(12.54,932.31,.012);
// 稀疏早反射和不同延时的左右声道扩散。
for (const [channel,other] of [[left,right],[right,left]]) {
  const dry=channel.slice();
  for(const seconds of [.046,.071,.105,.133,.169]) {
    const lag=Math.round((seconds+random()*.004)*rate);
    const wet=new Float64Array(count);
    let m=0;
    for(let i=lag;i<count;i++){
      m+=.45*(dry[i-lag]+.12*other[i-lag]+wet[i-lag]*.56-m);
      wet[i]=m; channel[i]+=.088*m;
    }
  }
}
const buffer=Buffer.alloc(44+count*4);
buffer.write('RIFF');buffer.writeUInt32LE(buffer.length-8,4);
buffer.write('WAVEfmt ',8);buffer.writeUInt32LE(16,16);buffer.writeUInt16LE(1,20);
buffer.writeUInt16LE(2,22);buffer.writeUInt32LE(rate,24);buffer.writeUInt32LE(rate*4,28);
buffer.writeUInt16LE(4,32);buffer.writeUInt16LE(16,34);buffer.write('data',36);buffer.writeUInt32LE(count*4,40);
let peak=0;
for(let i=0;i<count;i++) peak=Math.max(peak,Math.abs(left[i]),Math.abs(right[i]));
for(let i=0;i<count;i++) {
  const g=22000/peak*Math.min(1,(count-i)/(rate*1.45))**1.55;
  buffer.writeInt16LE(Math.round(left[i]*g),44+4*i);
  buffer.writeInt16LE(Math.round(right[i]*g),46+4*i);
}
fs.writeFileSync(path.join(__dirname,'../assets/1214_暮港原声_v1.wav'),buffer);
