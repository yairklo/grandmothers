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
    constructor(options = { label: 'granny-v1', serialization: 'raw' }) {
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
        open(code = '') {
            library.Granny_Connect(code);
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
    assert.equal(peer.id, 'granny-crossing-v2-' + room.slice(5));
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
    assert.equal(peer.target, 'granny-crossing-v2-HG7UE2');
    assert.equal(peer.channel.reliable, true);
    peer.channel.start();
    peer.channel.emit('data', 'full');
    assert.match(app.receive(), /^error:.*full/);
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
    const atLimit = '='.repeat(512);
    channel.emit('data', atLimit + 'x');
    channel.emit('data', new Uint8Array(3));
    channel.emit('data', atLimit);
    assert.equal(app.receive(), 'data:' + atLimit);
    assert.equal(app.Granny_Receive(), 0);
    for (let i = 0; i < 129; i++) channel.emit('data', '.');
    assert.match(app.receive(), /^error:.*fell behind/);
    assert.equal(app.Granny_Receive(), 0);
});
