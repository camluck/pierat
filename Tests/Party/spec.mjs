'use strict';
/*
 * node Broadside/Tests/Party/spec.mjs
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

function client(href='https://camluck.github.io/pierat-play/broadside/?v=test&mute=1') {
  const user = {s:{}};
  const data = new Map();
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
    partyRender(state){ user.s = structuredClone(state); }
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

async function host() {
  const h = client();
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
async function join(h, name, useLink=false) {
  const guest = client(useLink?h.s.link:undefined);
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
  for (const [i,u] of crew.entries()) {
    const s=JSON.parse(await u.read('S'));
    assert.equal(s.viewer,i);
    assert.equal(s.names.length,8);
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
  await until(()=>g.s.map===3&&g.s.rule===1&&g.s.bots===2,'arena/rules');
  g.action('ready',true);
  extra.action('ready',true);
  await until(()=>h.s.canStart,'all ready');
  h.action('start');
  const crew=[h,g,extra];
  for (const [viewer,user] of crew.entries()) {
    const packet=JSON.parse(await user.read('S'));
    assert.deepEqual(packet,{map:3,rule:1,bots:2,viewer,names:['Cam','Leah','Maya']});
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
  for(const u of [h,g]){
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
    assert.deepEqual(JSON.parse(await user.read('S')),{map:2,rule:2,bots:2,viewer,names:['Cam','Leah']});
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

async function main(){
  await missingRoom();
  await fullHouse();
  await eightPlayerRound();
  await rounds();
}
// The actual library keeps connection timeout timers alive after closing.
main().then(()=>process.exit(0), error=>{console.error(error);process.exit(1)});
