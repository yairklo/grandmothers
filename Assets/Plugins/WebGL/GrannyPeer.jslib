mergeInto(LibraryManager.library, {
  // The template owns DOM focus and touch events. Unity consumes each press once.
  Granny_Action: function () {
    var action = window.GrannyUI.action();
    if (!action) return 0;
    var size = lengthBytesUTF8(action) + 1;
    var ptr = _malloc(size);
    stringToUTF8(action, ptr, size);
    return ptr;
  },

  Granny_Pad: function (player) {
    return window.GrannyUI.pad(player);
  },

  Granny_Screen: function (mode, text) {
    window.GrannyUI.screen(UTF8ToString(mode), UTF8ToString(text));
  },

  // Who a player on this device wants to be: seat 0, or 1 for the second one in local play.
  Granny_Character: function (seat) {
    return window.GrannyUI.character ? window.GrannyUI.character(seat) | 0 : 0;
  },

  // Who every snapshot slot really plays, -1 for an empty one.
  Granny_Characters: function (list) {
    if (window.GrannyUI.characters) window.GrannyUI.characters(UTF8ToString(list));
  },

  // Player name chosen on this device: seat 0, or 1 for player 2 in local play.
  Granny_Name: function (seat) {
    var name = window.GrannyUI.name ? window.GrannyUI.name(seat) : '';
    if (!name) return 0;
    var size = lengthBytesUTF8(name) + 1;
    var ptr = _malloc(size);
    stringToUTF8(name, ptr, size);
    return ptr;
  },

  // Resolved names for all 8 slots as a JSON array.
  Granny_Names: function (json) {
    if (window.GrannyUI.names) window.GrannyUI.names(UTF8ToString(json));
  },

  // End-of-round stats, session totals and awards as JSON.
  Granny_Stats: function (json) {
    if (window.GrannyUI.stats) window.GrannyUI.stats(UTF8ToString(json));
  },

  // Team rooms: roster, sides and winner for the lobby, HUD and end screen.
  Granny_Team: function (info) {
    window.GrannyUI.team(UTF8ToString(info));
  },

  // Empty code creates a room. Only the browser needs to know PeerJS IDs.
  // A host with capacity > 1 runs a team room: up to that many guests, each
  // reported to Unity as join:<id>, data:<id>:<message> and left:<id>.
  Granny_Connect: function (codePtr, capacity) {
    var code = UTF8ToString(codePtr);
    var host = !code;
    var limit = 2048; // WorldSnapshot.PacketLimit
    capacity = host ? capacity | 0 : 1;
    var room = {
      peer: null, channel: null, events: [], failed: false,
      members: capacity > 1 ? [] : null, nextId: 0
    };
    Module['grannyRoom'] = room;

    function active() {
      return Module['grannyRoom'] === room && !room.failed;
    }

    function fail(reason) {
      if (!active()) return;
      room.failed = true;
      room.events = ['error:' + reason];
    }
    room.fail = fail;

    function randomId(length) {
      var alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
      var bytes = window.crypto.getRandomValues(new Uint8Array(length));
      var result = '';
      for (var i = 0; i < length; i++) result += alphabet[bytes[i] % alphabet.length];
      return result;
    }

    function refuse(channel) {
      channel.on('open', function () { channel.send('full'); });
      window.setTimeout(function () { channel.close(); }, 3000);
    }

    function admit(channel) {
      if (room.members.length >= capacity) return refuse(channel);
      var member = { id: ++room.nextId, channel: channel, seated: false };
      room.members.push(member);
      function gone() {
        var index = room.members.indexOf(member);
        if (index < 0) return;
        room.members.splice(index, 1);
        if (active()) room.events.push('left:' + member.id);
      }
      channel.on('open', function () {
        if (active() && room.members.indexOf(member) >= 0) room.events.push('join:' + member.id);
      });
      channel.on('data', function (data) {
        if (!active() || room.members.indexOf(member) < 0 || typeof data !== 'string' || data.length > limit) return;
        if (room.events.length >= 512) {
          fail('The connection fell behind. Please reconnect.');
          return;
        }
        room.events.push('data:' + member.id + ':' + data);
      });
      channel.on('close', gone);
      channel.on('error', function () { gone(); channel.close(); });
    }

    function attach(channel) {
      if (!active() || channel.label !== 'granny-v2' || channel.serialization !== 'raw') {
        channel.close();
        return;
      }
      if (room.members) return admit(channel);

      // Reserve the slot during negotiation, before a second offer can arrive.
      if (room.channel) return refuse(channel);

      room.channel = channel;
      room.events.push('connecting');
      channel.on('open', function () {
        if (active()) room.events.push('open');
      });
      channel.on('data', function (data) {
        if (!active() || typeof data !== 'string' || data.length > limit) return;
        if (!host && data === 'full') {
          fail('That room is full. Try another code.');
          return;
        }
        if (room.events.length >= 128) {
          fail('The connection fell behind. Please reconnect.');
          return;
        }
        room.events.push('data:' + data);
      });
      channel.on('close', function () { fail('The other player left the room.'); });
      channel.on('error', function () { fail('The connection was interrupted.'); });
    }

    function start() {
      if (!active()) return;
      try {
        if (host) code = randomId(6);
        // The version goes up with the snapshot format (WorldSnapshot), so that a page
        // from a browser's cache finds no room instead of one it cannot read.
        var roomId = 'granny-crossing-v3-' + code;
        var id = host ? roomId : 'granny-guest-' + randomId(16);
        // PeerJS Cloud signaling and PeerJS's default ICE servers.
        var peer = room.peer = new window.Peer(id, { secure: true });
        peer.on('open', function () {
          if (!active()) return;
          if (host) {
            room.events.push('room:' + code);
          } else {
            try {
              var channel = peer.connect(roomId, {
                label: 'granny-v2', serialization: 'raw', reliable: true
              });
              if (channel) attach(channel);
              else fail('Could not reach the host.');
            } catch (error) {
              fail('Could not open a WebRTC connection.');
            }
          }
        });
        peer.on('connection', function (channel) {
          if (host) attach(channel);
          else channel.close();
        });
        peer.on('error', function (error) {
          // Signaling is no longer needed once the data channel is open.
          if (room.channel && room.channel.open) return;
          if (room.members && room.members.length && error.type !== 'unavailable-id') return;
          if (error.type === 'peer-unavailable') fail('Room not found. Check the code, or reload the game on both devices.');
          else if (error.type === 'unavailable-id') fail('Room code taken. Please try again.');
          else fail('Could not connect. Check your network and try again.');
        });
        peer.on('disconnected', function () {
          if (room.members && active()) {
            // A team room keeps playing and tries to take newcomers again.
            try { peer.reconnect(); } catch (error) { if (!room.members.length) fail('Lost the connection to PeerJS.'); }
            return;
          }
          if (!room.channel || !room.channel.open) fail('Lost the connection to PeerJS.');
        });
        peer.on('close', function () { fail('The room closed.'); });
      } catch (error) {
        fail('Could not start online play in this browser.');
      }
    }

    if (!window.RTCPeerConnection || !window.crypto) {
      fail('This browser does not support WebRTC.');
    } else if (window.Peer) {
      start();
    } else {
      // Load only on demand. Local play works without a CDN or signaling.
      var script = room.script = document.createElement('script');
      script.src = 'https://cdn.jsdelivr.net/npm/peerjs@1.5.5/dist/peerjs.min.js';
      script.integrity = 'sha384-x0YgkOr/3UOZP2CRDxGW9e0Q+2Qjyr3uJrm4xU32Y7ZCNAo7Cc7bjhrZMi/dwczu';
      script.crossOrigin = 'anonymous';
      script.onload = start;
      script.onerror = function () { fail('Could not load PeerJS. Check your connection.'); };
      document.head.appendChild(script);
    }
  },

  Granny_Receive: function () {
    var room = Module['grannyRoom'];
    if (!room || !room.events.length) return 0;
    var message = room.events.shift();
    // IL2CPP frees the returned UTF-8 string after marshaling it.
    var size = lengthBytesUTF8(message) + 1;
    var ptr = _malloc(size);
    stringToUTF8(message, ptr, size);
    return ptr;
  },

  Granny_Send: function (dataPtr) {
    var room = Module['grannyRoom'];
    if (room && !room.failed && room.members) {
      // Team host: every guest the host has seated (sent a Seat: message to).
      var data = UTF8ToString(dataPtr);
      room.members.slice().forEach(function (member) {
        if (!member.seated || !member.channel.open) return;
        try { member.channel.send(data); } catch (error) { member.channel.close(); }
      });
      return;
    }
    if (!room || room.failed || !room.channel || !room.channel.open) return;
    try {
      room.channel.send(UTF8ToString(dataPtr));
    } catch (error) {
      room.fail('The connection was interrupted.');
    }
  },

  Granny_SendTo: function (id, dataPtr) {
    var room = Module['grannyRoom'];
    if (!room || room.failed || !room.members) return;
    room.members.slice().forEach(function (member) {
      if (member.id !== id || !member.channel.open) return;
      member.seated = true;
      try { member.channel.send(UTF8ToString(dataPtr)); } catch (error) { member.channel.close(); }
    });
  },

  Granny_Drop: function (id) {
    var room = Module['grannyRoom'];
    if (!room || !room.members) return;
    room.members.slice().forEach(function (member) {
      if (member.id === id) member.channel.close();
    });
  },

  Granny_Close: function () {
    var room = Module['grannyRoom'];
    Module['grannyRoom'] = null;
    if (!room) return;
    if (room.script) {
      room.script.onload = room.script.onerror = null;
      room.script.remove();
    }
    if (room.peer) room.peer.destroy();
  }
});
