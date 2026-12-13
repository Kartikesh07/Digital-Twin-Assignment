mergeInto(LibraryManager.library, {
  $zoneSockets: { next: 1, open: {} },

  ZoneSocketOpen__deps: ['$zoneSockets'],
  ZoneSocketOpen: function (urlPointer) {
    var url = UTF8ToString(urlPointer);
    var id = zoneSockets.next++;
    var link = { queue: [], socket: null, closed: false };
    zoneSockets.open[id] = link;
    var connect = function () {
      if (link.closed) return;
      link.socket = new WebSocket(url);
      link.socket.onmessage = function (event) { link.queue.push(event.data); };
      link.socket.onclose = function () { setTimeout(connect, 2000); };
    };
    connect();
    return id;
  },

  ZoneSocketReceive__deps: ['$zoneSockets'],
  ZoneSocketReceive: function (id) {
    var link = zoneSockets.open[id];
    var message = link && link.queue.length ? link.queue.shift() : '';
    var size = lengthBytesUTF8(message) + 1;
    var pointer = _malloc(size);
    stringToUTF8(message, pointer, size);
    return pointer;
  },

  ZoneSocketSend__deps: ['$zoneSockets'],
  ZoneSocketSend: function (id, messagePointer) {
    var link = zoneSockets.open[id];
    if (link && link.socket && link.socket.readyState === 1) link.socket.send(UTF8ToString(messagePointer));
  },

  ZoneSocketClose__deps: ['$zoneSockets'],
  ZoneSocketClose: function (id) {
    var link = zoneSockets.open[id];
    if (!link) return;
    link.closed = true;
    if (link.socket) link.socket.close();
    delete zoneSockets.open[id];
  }
});
