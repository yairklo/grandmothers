// Run with node --test Tests/GrannyPeer.test.cjs. No Unity or live signaling required.
const test = require('node:test');
const assert = require('node:assert/strict');
const { EventEmitter } = require('node:events');
const { webcrypto } = require('node:crypto');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const vm = require('node:vm');

const source = readFileSync(join(__dirname, '../Assets/Plugins/WebGL/GrannyPeer.jslib'), 'utf8');

class Channel extends EventEmitter {
    constructor(options = { label: 'granny-v2', serialization: 'raw' }) {
        super();
        Object.assign(this, options);
    }
    start() { this.open = true; this.emit('open'); }
    send(data) { this.last = data; }
    close() { this.open = false; this.emit('close'); }
}

function browser() {
    const library = {};
    const window = { crypto: webcrypto, RTCPeerConnection: class {}, setTimeout() {} };
    let peer, script;
    class Peer extends EventEmitter {
        constructor(id) { super(); this.id = id; peer = this; }
        connect(id, options) { this.target = id; return this.channel = new Channel(options); }
        destroy() { this.destroyed = true; this.emit('close'); }
    }
    vm.runInNewContext(source, {
        LibraryManager: { library }, mergeInto: Object.assign, Module: {}, window,
        document: {
            createElement: () => ({ remove() {} }),
            head: { appendChild(element) { script = element; } }
        },
        UTF8ToString: s => s, lengthBytesUTF8: Buffer.byteLength, _malloc: Buffer.alloc,
        stringToUTF8: (s, buffer) => buffer.write(s)
    });
    return {
        get peer() { return peer; },
        get script() { return script; },
        open(code = '', capacity) {
            library.Granny_Connect(code, capacity);
            if (!window.Peer) { window.Peer = Peer; script.onload(); }
            peer.emit('open');
            return peer;
        },
        receive: () => library.Granny_Receive().toString().replace(/\0$/, ''),
        ...library
    };
}

test('host advertises after registration and reserves one slot during negotiation', () => {
    const app = browser();
    const peer = app.open();
    const room = app.receive();
    assert.match(room, /^room:[A-HJ-NP-Z2-9]{6}$/);
    assert.equal(peer.id, 'granny-crossing-v3-' + room.slice(5));
    const guest = new Channel(), extra = new Channel();
    peer.emit('connection', guest);
    peer.emit('connection', extra);
    extra.start();
    assert.equal(extra.last, 'full');
    extra.close();
    guest.start();
    assert.equal(app.receive(), 'connecting');
    assert.equal(app.receive(), 'open');
    guest.emit('data', 'error:fake');
    assert.equal(app.receive(), 'data:error:fake');
    app.Granny_Send('snapshot');
    assert.equal(guest.last, 'snapshot');
    guest.close();
    assert.match(app.receive(), /^error:/);
});

test('guest connects by code and a full room never delivers game state', () => {
    const app = browser();
    const peer = app.open('HG7UE2');
    assert.equal(peer.target, 'granny-crossing-v3-HG7UE2');
    assert.equal(peer.channel.reliable, true);
    peer.channel.start();
    peer.channel.emit('data', 'full');
    assert.match(app.receive(), /^error:.*full/);
    assert.equal(app.Granny_Receive(), 0);
});

test('a page with another snapshot format never gets into a room', () => {
    const app = browser();
    const peer = app.open();
    app.receive();
    const old = new Channel({ label: 'granny-v1', serialization: 'raw' });
    peer.emit('connection', old);
    assert.equal(old.open, false);
    assert.equal(app.Granny_Receive(), 0);
});

test('cancel and retry isolate late script and channel callbacks', () => {
    const app = browser();
    app.Granny_Connect('');
    const lateLoad = app.script.onload;
    app.Granny_Close();
    const old = app.open('HG7UE2');
    old.channel.start();
    app.Granny_Close();
    assert.ok(old.destroyed);
    const current = app.open();
    lateLoad();
    old.channel.emit('data', 'Up');
    old.channel.close();
    assert.equal(app.peer, current);
    assert.match(app.receive(), /^room:/);
    assert.equal(app.Granny_Receive(), 0);
});

test('CDN and signaling failures surface an error and allow another attempt', () => {
    const app = browser();
    app.Granny_Connect('');
    app.script.onerror();
    assert.match(app.receive(), /^error:.*PeerJS/);
    app.Granny_Close();
    app.open('BAD123').emit('error', { type: 'peer-unavailable' });
    assert.match(app.receive(), /^error:Room not found/);
});

test('the bridge bounds incoming messages and reports a stalled consumer', () => {
    const app = browser();
    const { channel } = app.open('HG7UE2');
    channel.start();
    assert.equal(app.receive(), 'connecting');
    assert.equal(app.receive(), 'open');
    const atLimit = '='.repeat(2048); // WorldSnapshot.PacketLimit: a full team frame
    channel.emit('data', atLimit + 'x');
    channel.emit('data', new Uint8Array(3));
    channel.emit('data', atLimit);
    assert.equal(app.receive(), 'data:' + atLimit);
    assert.equal(app.Granny_Receive(), 0);
    for (let i = 0; i < 129; i++) channel.emit('data', '.');
    assert.match(app.receive(), /^error:.*fell behind/);
    assert.equal(app.Granny_Receive(), 0);
});

test('a team host seats several guests, broadcasts to seated ones and keeps playing when one leaves', () => {
    const app = browser();
    const peer = app.open('', 3);
    assert.match(app.receive(), /^room:/);
    const guests = [new Channel(), new Channel(), new Channel()];
    for (const guest of guests) peer.emit('connection', guest);
    const extra = new Channel();
    peer.emit('connection', extra);
    extra.start();
    assert.equal(extra.last, 'full');
    for (const guest of guests) guest.start();
    assert.deepEqual([app.receive(), app.receive(), app.receive()], ['join:1', 'join:2', 'join:3']);
    // Snapshots go only to guests the host has seated, so a Seat always comes first.
    app.Granny_Send('=frame');
    assert.ok(guests.every(guest => guest.last === undefined));
    app.Granny_SendTo(1, 'Seat:R1');
    app.Granny_SendTo(3, 'Seat:C-1');
    app.Granny_Send('=frame');
    assert.deepEqual(guests.map(guest => guest.last), ['=frame', undefined, '=frame']);
    guests[1].emit('data', 'UFire');
    guests[2].emit('data', 'Pick2');
    assert.equal(app.receive(), 'data:2:UFire');
    assert.equal(app.receive(), 'data:3:Pick2');
    guests[0].close();
    assert.equal(app.receive(), 'left:1');
    app.Granny_Drop(3);
    assert.equal(guests[2].open, false);
    assert.equal(app.receive(), 'left:3');
    // A freed seat lets a newcomer in, with a fresh id. Losing signaling keeps the room.
    const late = new Channel();
    peer.emit('connection', late);
    late.start();
    assert.equal(late.last, undefined);
    assert.equal(app.receive(), 'join:4');
    peer.reconnect = () => { peer.reconnected = true; };
    peer.emit('disconnected');
    peer.emit('error', { type: 'network' });
    assert.ok(peer.reconnected);
    app.Granny_SendTo(4, 'Seat:R2');
    assert.equal(late.last, 'Seat:R2');
    assert.equal(app.Granny_Receive(), 0);
});

test('an empty team room still reports signaling failures', () => {
    const app = browser();
    const peer = app.open('', 7);
    assert.match(app.receive(), /^room:/);
    peer.emit('error', { type: 'network' });
    assert.match(app.receive(), /^error:/);
});
