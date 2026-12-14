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

  // Empty code creates a room. Only the browser needs to know PeerJS IDs.
  Granny_Connect: function (codePtr) {
    var code = UTF8ToString(codePtr);
    var host = !code;
    var room = { peer: null, channel: null, events: [], failed: false };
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

    function attach(channel) {
      if (!active() || channel.label !== 'granny-v1' || channel.serialization !== 'raw') {
        channel.close();
        return;
      }

      // Reserve the slot during negotiation, before a second offer can arrive.
      if (room.channel) {
        channel.on('open', function () { channel.send('full'); });
        window.setTimeout(function () { channel.close(); }, 3000);
        return;
      }

      room.channel = channel;
      room.events.push('connecting');
      channel.on('open', function () {
        if (active()) room.events.push('open');
      });
      channel.on('data', function (data) {
        if (!active() || typeof data !== 'string' || data.length > 512) return;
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
        // Different peer namespace from the prototype, same PeerJS channel.
        var roomId = 'granny-crossing-v2-' + code;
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
                label: 'granny-v1', serialization: 'raw', reliable: true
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
          if (error.type === 'peer-unavailable') fail('Room not found. Check the code.');
          else if (error.type === 'unavailable-id') fail('Room code taken. Please try again.');
          else fail('Could not connect. Check your network and try again.');
        });
        peer.on('disconnected', function () {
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
    if (!room || room.failed || !room.channel || !room.channel.open) return;
    try {
      room.channel.send(UTF8ToString(dataPtr));
    } catch (error) {
      room.fail('The connection was interrupted.');
    }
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
