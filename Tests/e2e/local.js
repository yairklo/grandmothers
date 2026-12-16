// Same-origin transport only. No changes to the game, UI or packet contents.
(() => {
  window.framesQA = [];
  class Events {
    listeners = {};
    on(key, fn) { (this.listeners[key] ??= []).push(fn); }
    emit(key, arg) { for (const fn of this.listeners[key] || []) fn(arg); }
  }
  class Channel extends Events {
    open = false;
    constructor(peer, to, options) {
      super();
      Object.assign(this, options);
      this.post = (type, data) => peer.bus.postMessage({from:peer.id, to, type, data});
    }
    record(dir, data) {
      if (/^[!=]/.test(data)) framesQA.push([dir, Date.now(), data]);
    }
    send(data) { this.post('data', data); this.record('out', data); }
    close() { if (this.open) { this.open = false; this.post('close'); this.emit('close'); } }
  }
  window.Peer = class extends Events {
    peers = new Map();
    bus = new BroadcastChannel('granny-qa');
    constructor(id) {
      super();
      window.qaId = this.id = id;
      this.bus.onmessage = ({data: {to, from, type, data}}) => {
        if (to !== id) return;
        let c = this.peers.get(from);
        if (type === 'connect') {
          c = new Channel(this, from, data);
          this.peers.set(from, c);
          this.emit('connection', c);
          c.post('open');
          type = 'open';
        }
        if (!c) return;
        if (type === 'open') c.open = true;
        if (type === 'close') c.open = false;
        if (type === 'data') c.record('in', data);
        c.emit(type, data);
      };
      window.dropQA = () => this.destroy();
      setTimeout(() => this.emit('open', id), 0);
    }
    connect(to, options) {
      const c = new Channel(this, to, options);
      this.peers.set(to, c);
      c.post('connect', options);
      return c;
    }
    destroy() {
      for (const c of this.peers.values()) c.close();
      this.bus.close();
    }
  };
})();
