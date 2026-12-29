'use strict';
/*
 * node Tests/Party/spec.mjs
 *
 * Execute the actual WebGL transport in one isolated realm per player. No
 * Unity, networking, browser, or dependencies. PeerJS here is an in-memory,
 * asynchronous wire. WebRTC negotiation still needs a real-browser smoke test.
 */
import {EventEmitter} from 'node:events';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {webcrypto as crypto} from 'node:crypto';

const script = new vm.Script(readFileSync(
  new URL('../../Assets/WebGLTemplates/Surge/party.js', import.meta.url), 'utf8'
), {filename:'party.js'});

const peers = new Map();
let serial = 0;
class Connection extends EventEmitter {
  constructor(local, peer, opts) {
    super();
    this.local = local;
    this.peer = peer;
    this.open = false;
    this.metadata = structuredClone(opts?.metadata);
    this.dataChannel = {bufferedAmount:0};
    local.links.add(this);
  }
  send(data) {
    if (!this.open) return;
    const payload = structuredClone(data);
    setImmediate(() => {
      if (this.other.open) this.other.emit('data', payload);
    });
  }
  close() {
    if (this.closed) return;
    for (const side of [this, this.other]) {
      if (!side) continue;
      side.open = false;
      side.closed = true;
      side.local.links.delete(side);
      setImmediate(() => side.emit('close'));
    }
  }
}

class Peer extends EventEmitter {
  constructor(id) {
    super();
    this.id = typeof id === 'string' && id || 'guest-' + (++serial);
    this.links = new Set();
    this.open = false;
    setImmediate(() => {
      if (this.destroyed) return;
      if (peers.has(this.id)) return this.fail('unavailable-id');
      peers.set(this.id, this);
      this.open = true;
      this.emit('open', this.id);
    });
  }
  fail(type) {
    this.emit('error', Object.assign(new Error(type), {type}));
  }
  connect(id, options) {
    const out = new Connection(this, id, options);
    setImmediate(() => {
      if (this.destroyed || out.closed) return;
      const remote = peers.get(id);
      if (!remote) return this.fail('peer-unavailable');
      const incoming = new Connection(remote, this.id, options);
      out.other = incoming;
      incoming.other = out;
      remote.emit('connection', incoming);
      if (out.closed) return;
      out.open = incoming.open = true;
      incoming.emit('open');
      out.emit('open');
    });
    return out;
  }
  destroy() {
    if (this.destroyed) return;
    this.open = false;
    this.destroyed = true;
    if (peers.get(this.id) === this) peers.delete(this.id);
    for (const link of this.links) link.close();
    this.emit('close');
  }
}

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
async function until(ok, description, limit=2000) {
  const end = Date.now()+limit;
  while(!ok()) {
    if (Date.now() > end) assert.fail('Timed out waiting for ' + description);
    await delay(5);
  }
}

function client(href='https://camluck.github.io/pierat-play/broadside/?v=test&mute=1', data=new Map()) {
  const user = {s:{},data,history:[]};
  const env = {
    Peer, crypto, URL, URLSearchParams, console, performance, location:new URL(href),
    atob, btoa, setTimeout, clearTimeout, setInterval, clearInterval,
    history:{replaceState(_, __, url){ if (url) env.location = new URL(url, env.location); }},
    localStorage:{
      setItem(k,v){data.set(k,String(v))}, getItem(k){return data.get(k)??null},
      removeItem(k){data.delete(k)}
    },
    document:{
      createElement(){return {}},
      head:{appendChild(el){ setImmediate(()=>el.onload?.()) }},
      addEventListener(){}, removeEventListener(){}
    },
    addEventListener(){}, removeEventListener(){},
    partyRender(state){ user.s = structuredClone(state); user.history.push(user.s); }
  };
  env.window = env;
  script.runInNewContext(env);
  user.action = (...args)=>env.partyAction(...args);
  user.show = (manual=1)=>env.Party.show(manual);
  user.send = msg=>env.Party.send(msg);
  user.poll = ()=>env.Party.poll();
  user.read = async (type, limit=2000) => {
    let msg;
    await until(()=>!!(msg=user.poll()), 'Unity ' + type, limit);
    assert.equal(msg[0], type, 'Expected ' + type + ', received ' + msg.slice(0,20));
    return msg.slice(1);
  };
  return user;
}

async function host(data) {
  const h = client(undefined,data);
  h.show();
  assert.equal(h.s.view, 'home');
  h.action('create', 'Cam');
  await until(()=>h.s.view==='room', 'creation');
  assert.match(h.s.code, /^[A-Z0-9]{8}$/);
  assert.ok(h.s.link.includes(h.s.code));
  assert.equal(h.s.players.length, 1);
  assert.ok(h.s.host);
  assert.equal(h.s.players[0].name, 'Cam');
  return h;
}
async function join(h, name, useLink=false, data) {
  const guest = client(useLink?h.s.link:undefined,data);
  const count = h.s.players.length + 1;
  guest.show(useLink ? 0 : 1);
  if (useLink) assert.equal(guest.s.code, h.s.code);
  guest.action('join', {name, code:h.s.code});
  await until(()=>guest.s.view==='room' && h.s.players.length===count, name+' joined');
  assert.equal(guest.s.players.length, count);
  assert.ok(!guest.s.host);
  return guest;
}

async function rejection(h, expected) {
  const late = client(h.s.link);
  late.show(0);
  late.action('join', {name:'Late', code:h.s.code});
  await until(()=>late.s.view==='home' && late.s.error, 'join rejection');
  assert.match(late.s.error, expected);
  late.action('leave');
}

async function fullHouse() {
  const h = await host();
  h.action('bots',7);
  const crew = [];
  for (let i=1; i<=7; i++) crew.push(await join(h, 'Pilot '+i, i===1));
  await until(()=>crew.every(g=>g.s.players.length===8), 'full roster');
  assert.equal(h.s.bots, 0);
  h.action('bots', 1);
  assert.equal(h.s.bots, 0);
  await rejection(h, /full/i);
  assert.equal(h.s.canStart, false);
  for (const g of crew.slice(0,5)) g.action('ready', true);
  await until(()=>h.s.players.filter(p=>p.ready).length===6, 'ready count');
  h.action('start');
  assert.equal(h.s.view, 'room');
  const departed = crew.pop();
  departed.action('leave');
  await until(()=>h.s.players.length===7, 'departure');
  assert.equal(h.s.canStart, false);
  const kicked = crew.pop();
  h.action('kick', kicked.s.self);
  await until(()=>kicked.s.view==='home' && h.s.canStart, 'kick');
  assert.match(kicked.s.error, /removed/i);
  assert.equal(h.s.players.length, 6);
  await until(()=>crew.every(g=>g.s.players.length===6 && g.s.canStart), 'kick sync');
  crew[0].action('ready',false);
  await until(()=>!h.s.canStart, 'unready');
  h.action('leave');
  await until(()=>crew.every(g=>g.s.view==='home' && /host/i.test(g.s.error)), 'host left room');
  assert.equal(peers.size,0);
  console.log('PASS  Room capacity, bot limits, host kick, ready toggle, departures');
}

// Render traffic is opaque to JS. Use the exact 14-byte Unity helm layout
// (flags, four axes, action, equip, handling, aim flag, vector, range, target).
const helm = flags => Buffer.from([
  flags,127,254,127,127,1,0,1,1,127,127,254,152,0
]).toString('base64');
const base64 = bytes=>Buffer.alloc(bytes,42).toString('base64');

async function eightPlayerRound(){
  const h = await host();
  const crew = [h];
  for (let i=1; i<=7; i++) crew.push(await join(h, 'Skiff '+i));
  for (const g of crew.slice(1)) g.action('ready',true);
  await until(()=>h.s.canStart, 'full house ready');
  h.action('start');
  await until(()=>crew.every(u=>u.s.view==='closed'),'full fleet launched');
  for (const [i,u] of crew.entries()) {
    const s=JSON.parse(await u.read('S'));
    assert.equal(s.viewer,i);
    assert.equal(s.names.length,8);
    assert.deepEqual(s.rats,[0,1,2,3,4,5,6,7]);
    assert.deepEqual(s.paints,s.rats);
    assert.deepEqual(s.kits,Array(8).fill(0));
    assert.equal(s.bots,0);
    if(i)u.send('I'+helm(i));
  }
  for (let i=1; i<=7; i++) assert.equal(await h.read('I'),i+helm(i));
  const packet=base64(5300);
  h.send('W'+packet);
  for(const u of crew.slice(1)) assert.equal(await u.read('W'),packet);
  // Simulate the host's tab closing ungracefully, with no lobby-leave packet.
  const peer=[...peers.values()].find(p=>p.id.endsWith(h.s.self));
  peer.destroy();
  for(const u of crew.slice(1)) {
    assert.equal(await u.read('H'),'');
    assert.match(u.s.error,/host/i);
  }
  assert.equal(peers.size,0);
  console.log('PASS  8-player launch, all inputs and snapshots, abrupt host loss');
}
async function rounds(){
  const h = await host();
  h.action('bots',0);
  assert.equal(h.s.canStart,false);
  const g = await join(h,'Leah',true);
  const extra = await join(h,'Maya');
  g.action('bots',5);
  g.action('map',1);
  g.action('rule',2);
  g.action('start');
  assert.equal(g.s.view,'room');
  assert.deepEqual([g.s.bots,g.s.map,g.s.rule],[0,0,0]);
  h.action('map',3);
  h.action('rule',1);
  h.action('bots',2);
  h.action('style',{rat:4,paint:2,kit:1});
  g.action('style',{rat:0,paint:7,kit:2});
  await until(()=>g.s.map===3&&g.s.rule===1&&g.s.bots===2,'arena/rules');
  g.action('ready',true);
  extra.action('ready',true);
  await until(()=>h.s.canStart,'all ready');
  h.action('start');
  const crew=[h,g,extra];
  await until(()=>crew.every(u=>u.s.view==='closed'),'round launched');
  for (const [viewer,user] of crew.entries()) {
    const packet=JSON.parse(await user.read('S'));
    assert.deepEqual(packet,{map:3,rule:1,bots:2,viewer,names:['Cam','Leah','Maya'],
      rats:[4,0,2],paints:[2,7,2],kits:[1,2,0]});
    user.action('style',{rat:7,paint:7,kit:2});
    assert.equal(user.poll(),'');
    assert.equal(user.s.view,'closed');
  }
  await rejection(h,/underway/i);
  g.send('I'+helm(16));
  extra.send('I'+helm(18));
  assert.equal(await h.read('I'),'1'+helm(16));
  assert.equal(await h.read('I'),'2'+helm(18));
  h.send('W'+base64(360));
  h.send('W'+base64(400));
  await new Promise(done=>setImmediate(done));
  assert.equal(await g.read('W'),base64(400));
  assert.equal(g.poll(),'');
  assert.equal(await extra.read('W'),base64(400));
  extra.send('L');
  assert.equal(await h.read('D'),'2');
  g.send('I'+helm(17));
  assert.equal(await h.read('I'),'1'+helm(17));
  console.log('PASS  Invitations, launch, room lock, slot-indexed input, latest snapshot, mid-round drop');
  h.send('E'+JSON.stringify({scores:[35,55,40,10,20],winner:1,final:'W'+base64(255)}));
  assert.equal(await g.read('W'),base64(255));
  assert.equal(await h.read('H',6500),'');
  assert.equal(await g.read('H'),'');
  for(const [viewer,u] of [h,g].entries()){
    assert.deepEqual(JSON.parse(await u.read('P')),{viewer,rats:[4,0],paints:[2,7],kits:[1,2]});
    assert.equal(u.s.view,'room');
    assert.equal(u.s.rounds,1);
    assert.equal(u.s.canStart,false);
    assert.deepEqual(u.s.players.map(p=>[p.name,p.score,p.wins,p.ready]),[
      ['Cam',35,0,true],['Leah',55,1,false]
    ]);
  }
  h.action('map',2);
  h.action('rule',2);
  g.action('ready',true);
  await until(()=>h.s.canStart,'rematch ready');
  h.action('start');
  for (const [viewer,user] of [h,g].entries())
    assert.deepEqual(JSON.parse(await user.read('S')),{map:2,rule:2,bots:2,viewer,names:['Cam','Leah'],
      rats:[4,0],paints:[2,7],kits:[1,2]});
  h.send('L');
  assert.equal(await g.read('H'),'');
  assert.equal(g.s.view,'home');
  assert.match(g.s.error,/host/i);
  assert.equal(peers.size,0);
  console.log('PASS  Final world, scores, readiness reset, rematch, host loss during play');
}

async function missingRoom(){
  const ghost = client();
  assert.equal(ghost.show(0),0);
  ghost.show();
  ghost.action('join',{name:'Gus', code:'DEADBEEF'});
  await until(()=>ghost.s.view==='home' && /not found/i.test(ghost.s.error),'missing room');
  ghost.action('create','Whoops');
  ghost.action('leave');
  await delay(20);
  assert.equal(ghost.s.view,'closed');
  assert.equal(peers.size,0);
  console.log('PASS  Missing room and canceled invitation');
}

const looks=p=>[p.rat,p.paint,p.kit];
const peerFor=u=>[...peers.values()].find(p=>p.id.endsWith(u.s.self));
async function dock(){
  const h=await host();
  assert.deepEqual(JSON.parse(await h.read('P')),{viewer:0,rats:[0],paints:[0],kits:[0]});
  assert.equal(h.poll(),'');
  const g=await join(h,'Leah',true);
  const start={rats:[0,1],paints:[0,1],kits:[0,0]};
  for (const [viewer,u] of [h,g].entries())assert.deepEqual(JSON.parse(await u.read('P')),{viewer,...start});
  g.action('ready',true);
  await until(()=>h.s.canStart&&g.s.canStart,'ready for style');
  g.action('style',{rat:1,paint:1,kit:0});
  assert.equal(g.s.players[1].ready,true,'picking same style keeps ready state');
  assert.equal(g.poll(),'','ready changes do not rebuild preview');
  h.action('style',{rat:6,paint:7,kit:2});
  assert.ok(h.s.canStart);
  g.action('style',{rat:3,paint:2,kit:0});
  assert.equal(g.s.players[1].ready,false);
  const before=g.history.length;
  g.action('style',{rat:4,paint:3,kit:1});
  g.action('style',{rat:5,paint:4,kit:2});
  assert.deepEqual(looks(g.s.players[1]),[5,4,2],'immediate selection');
  assert.deepEqual(JSON.parse(g.poll().slice(1)),{viewer:1,rats:[0,5],paints:[0,4],kits:[0,2]});
  assert.equal(g.poll(),'','multiple rapid clicks coalesce');
  await until(()=>g.s.players[1].revision===3,'latest look acknowledged');
  for(const frame of g.history.slice(before+1))assert.deepEqual(looks(frame.players[1]),[5,4,2]);
  const changed={rats:[6,5],paints:[7,4],kits:[2,2]};
  for(const [viewer,u] of [h,g].entries()){
    assert.equal(u.s.canStart,false);
    assert.deepEqual(JSON.parse(await u.read('P')),{viewer,...changed});
    assert.equal(u.poll(),'');
  }
  const duplicate=await join(h,'Maya',true,g.data);
  const late={rats:[6,5,5],paints:[7,4,4],kits:[2,2,2]};
  assert.deepEqual(JSON.parse(await duplicate.read('P')),{viewer:2,...late});
  assert.deepEqual(duplicate.s.players.map(looks),[[6,7,2],[5,4,2],[5,4,2]]);
  assert.ok(!duplicate.s.link.includes('broadside-style'));
  h.action('kick',g.s.self);
  await until(()=>g.s.view==='home'&&duplicate.s.players.length===2,'reindexed after kick');
  assert.equal(await g.read('H'),'');
  assert.equal(g.poll(),'','preview cannot leak through a kick');
  assert.deepEqual(JSON.parse(await duplicate.read('P')),{viewer:1,...changed});
  duplicate.action('ready',true);
  await until(()=>h.s.canStart,'reindexed kick-off');
  h.action('start');
  for (const [viewer,u] of [h,duplicate].entries()){
    assert.deepEqual(JSON.parse(await u.read('S')),{viewer,...changed,map:0,rule:0,bots:2,names:['Cam','Maya']});
    assert.equal(u.poll(),'','pending dock cleared on launch');
  }
  h.send('L');
  await duplicate.read('H');
  assert.equal(peers.size,0);
  const next=await host(h.data);
  assert.deepEqual(looks(next.s.players[0]),[6,7,2]);
  next.action('leave');
  assert.equal(await next.read('X'),'');
  assert.equal(next.poll(),'','preview cleared on exit');
  console.log('PASS  Live lineup, instant rapid changes, ready invalidation, duplicate selections, persistence, late join and seat reindex');
}

async function badStyle(){
  const h=await host(new Map([['broadside-style','not JSON']]));
  const guest=await join(h,'Piper',true,new Map([['broadside-style','{"rat":30,"paint":1,"kit":0}']]));
  const invalid=[null,[],{},'5',{rat:1,paint:1},{rat:7,paint:-1,kit:2},{rat:8,paint:0,kit:0},
    {rat:0,paint:8,kit:2},{rat:'5',paint:1,kit:1},{rat:1.7,paint:1,kit:0},{rat:1,paint:2,kit:3}];
  const wire=[...peerFor(guest).links][0];
  for(const value of invalid){
    h.action('style',value);
    guest.action('style',value);
    wire.send('C'+JSON.stringify({...value,revision:1}));
  }
  // A guest cannot target the host's boat or change any other property.
  wire.send('C'+JSON.stringify({rat:5,paint:2,kit:1,revision:4,slot:0,id:h.s.self,host:true,score:10000,ready:true}));
  wire.send('C'+JSON.stringify({rat:3,paint:7,kit:2,revision:3}));
  guest.action('ready',true);
  await until(()=>guest.s.canStart,'roster acknowledged');
  for(const u of [h,guest]){
    assert.deepEqual(u.s.players.map(looks),[[0,0,0],[5,2,1]]);
    assert.equal(u.s.players[1].score,0);
    assert.equal(u.s.players[1].host,false);
    assert.equal(u.s.players[1].id,guest.s.self);
  }
  const roster=h.s.players;
  roster[1].rat=8;
  wire.other.send('R'+JSON.stringify({map:0,rule:0,bots:0,rounds:0,players:roster}));
  await until(()=>guest.s.view==='home'&&h.s.players.length===1,'invalid host style rejected');
  h.action('leave');
  assert.equal(peers.size,0);
  console.log('PASS  Bad saved data, out-of-range styles, malformed host snapshot, stale edits and forged seat ignored');
}

async function pieRun(){
  const h=client('https://camluck.github.io/pierat-play/broadside/?mode=pie-run&mute=1');
  h.show();
  h.action('create','Rye');
  await until(()=>h.s.view==='room','Pie Run direct link');
  assert.equal(h.s.rules[h.s.rule],'Pie Run');
  const g=await join(h,'Mouse',true);
  assert.equal(g.s.rule,3);
  h.action('rule',0);
  await until(()=>g.s.rule===0,'switch to combat');
  h.action('map',1);
  h.action('rule',3);
  await until(()=>g.s.rule===3&&g.s.map===1,'switch to deliveries');
  g.action('rule',1);
  h.action('rule',5);
  assert.equal(h.s.rule,3);
  g.action('ready',true);
  await until(()=>h.s.canStart,'ready to serve');
  h.action('start');
  await until(()=>g.s.view==='closed','Pie Run launch');
  for(const user of [h,g]){
    const packet=JSON.parse(await user.read('S'));
    assert.equal(packet.rule,3);
    assert.equal(packet.map,1);
  }
  h.send('L');
  await until(()=>g.s.view==='home','end delivery test');
  assert.equal(peers.size,0);
  console.log('PASS  Pie Run direct link, room changes, host authority and synced launch');
}

async function teamRun(){
  const h=client('https://camluck.github.io/pierat-play/broadside/?mode=team-pie-run&mute=1');
  h.show();h.action('create','Rye');
  await until(()=>h.s.view==='room','Team Pie Run direct link');
  assert.equal(h.s.rules[h.s.rule],'Team Pie Run');
  assert.equal(h.s.bots,3);
  const g=await join(h,'Mouse',true);
  const sides=u=>u.s.players.map(p=>p.side);
  assert.deepEqual(sides(g),[0,1]);
  h.action('bots',0);
  g.action('sideSize',4);
  assert.equal(h.s.bots,2);
  g.action('ready',true);
  await until(()=>h.s.canStart,'guest ready');
  g.action('side',0);
  await until(()=>sides(h)[1]===0&&!h.s.canStart,'team change resets readiness');
  const r=await join(h,'Jelly');
  const s=await join(h,'Pip');
  assert.equal(h.s.bots,0);
  assert.deepEqual(sides(h),[0,0,1,1]);
  h.action('side',1);
  await until(()=>g.s.players[0].swap,'request switch');
  h.action('side',0);
  await until(()=>!g.s.players[0].swap,'withdraw switch');
  h.action('side',1);
  r.action('side',0);
  await until(()=>sides(s)[0]===1,'mutual swap');
  assert.deepEqual(sides(h),[1,0,0,1]);
  h.action('sideSize',3);
  const crew=[h,g,r,s];
  for(const u of crew.slice(1))u.action('ready',true);
  await until(()=>crew.every(u=>u.s.canStart),'3v3 ready');
  h.action('start');
  await until(()=>crew.every(u=>u.s.view==='closed'),'all team boats launched');
  for(const [viewer,u] of crew.entries()){
    const packet=JSON.parse(await u.read('S'));
    assert.deepEqual(packet.teams,[1,0,0,1,0,1]);
    assert.equal(packet.viewer,viewer);
    assert.equal(packet.rule,4);
    assert.equal(packet.bots,2);
  }
  h.send('E'+JSON.stringify({winner:1,scores:[5,10,15,40,0,0]}));
  await until(()=>crew.every(u=>u.s.rounds===1),'team rematch',6500);
  for(const u of crew){
    assert.equal(await u.read('H'),'');
    assert.deepEqual(u.s.players.map(p=>[p.score,p.wins]),[[5,1],[10,0],[15,0],[40,1]]);
    assert.deepEqual(sides(u),[1,0,0,1]);
  }
  h.action('sideSize',2);
  assert.equal(h.s.bots,0);
  for(const u of crew.slice(1))u.action('ready',true);
  await until(()=>h.s.canStart,'team rematch ready');
  h.action('start');
  await until(()=>crew.every(u=>u.s.view==='closed'),'all team boats launched');
  for(const u of crew)assert.deepEqual(JSON.parse(await u.read('S')).teams,[1,0,0,1]);
  h.send('L');
  await until(()=>peers.size===0,'team room closed');
  console.log('PASS  Team Pie Run direct link, team choice, reciprocal swaps, 3v3 bot fill, team wins and 2v2 rematch');
}
async function teamRoom(){
  const h=await host();
  const crew=[h,await join(h,'Pip')];
  h.action('rule',4);
  await until(()=>crew[1].s.teamMode,'team mode');
  h.action('sideSize',1);
  assert.equal(h.s.sideSize,2);
  for(let i=2;i<8;i++)crew.push(await join(h,'Pilot '+i));
  await until(()=>crew.every(u=>u.s.players.length===8),'full team game');
  h.action('sideSize',3);
  assert.equal(h.s.sideSize,4);
  assert.equal(h.s.bots,0);
  const wire=[...peerFor(crew[2]).links][0];
  wire.send('T3');wire.send('T1!');
  crew[3].action('side',0);
  await until(()=>h.s.players[3].swap,'swap in 4v4');
  crew[4].action('side',1);
  await until(()=>h.s.players[4].side===1,'4v4 swap accepted');
  for(const u of crew.slice(1))u.action('ready',true);
  await until(()=>h.s.canStart,'balanced teams ready');
  h.action('start');
  await until(()=>crew.every(u=>u.s.view==='closed'),'all team boats launched');
  for(const u of crew)assert.deepEqual(JSON.parse(await u.read('S')).teams,[0,1,0,0,1,1,0,1]);
  h.send('L');
  await until(()=>peers.size===0,'full team room closed');
  console.log('PASS  Team room scales to 4v4 with eight people, no overflow or invalid switches');
}

async function main(){
  await teamRoom();
  await teamRun();
  await pieRun();
  await dock();
  await badStyle();
  await missingRoom();
  await fullHouse();
  await eightPlayerRound();
  await rounds();
}
// The actual library keeps connection timeout timers alive after closing.
main().then(()=>process.exit(0), error=>{console.error(error);process.exit(1)});
