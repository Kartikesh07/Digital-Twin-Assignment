// Publishes the simulated CNC cell over WebSocket. Needs only Node.js, no packages.
//   node server.js [port] [secondsPerSimulatedMinute]
'use strict';

const http = require('http');
const crypto = require('crypto');
const { createCell } = require('./machines');
const { runScenario } = require('./whatif');

const port = Number(process.argv[2]) || 8765;
const secondsPerMinute = Number(process.argv[3]) || 1.5;
const cell = createCell();
const clients = new Set();

// One unmasked text frame, as a server sends it.
function encode(message) {
  const body = Buffer.from(JSON.stringify(message));
  let header;
  if (body.length < 126) {
    header = Buffer.from([0x81, body.length]);
  } else if (body.length < 65536) {
    header = Buffer.from([0x81, 126, body.length >> 8, body.length & 255]);
  } else {
    header = Buffer.alloc(10);
    header[0] = 0x81;
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(body.length), 2);
  }
  return Buffer.concat([header, body]);
}

// Splits what a client sends into text messages; null means it asked to close.
function reader(receive) {
  let buffer = Buffer.alloc(0);
  return data => {
    buffer = Buffer.concat([buffer, data]);
    while (buffer.length >= 2) {
      let length = buffer[1] & 127;
      let offset = 2;
      if (length === 126) {
        if (buffer.length < 4) return;
        length = buffer.readUInt16BE(2);
        offset = 4;
      }
      // Requests are tiny, so anything longer, or unmasked, is not from the twin.
      if (length === 127 || length > 4096 || !(buffer[1] & 128)) return receive(null);
      if (buffer.length < offset + 4 + length) return;
      const mask = buffer.subarray(offset, offset + 4);
      const body = Buffer.from(buffer.subarray(offset + 4, offset + 4 + length));
      for (let i = 0; i < body.length; i++) body[i] ^= mask[i % 4];
      const opcode = buffer[0] & 0x0f;
      buffer = buffer.subarray(offset + 4 + length);
      if (opcode === 8) return receive(null);
      if (opcode === 1) receive(body.toString('utf8'));
    }
  };
}

const server = http.createServer((request, response) => {
  response.writeHead(426, { 'Content-Type': 'text/plain' });
  response.end('CNC simulator: connect with a WebSocket.\n');
});

server.on('upgrade', (request, socket) => {
  const key = request.headers['sec-websocket-key'];
  if (!key) return socket.destroy();
  const accept = crypto.createHash('sha1')
    .update(key + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${accept}\r\n\r\n`);
  socket.write(encode(cell.history()));
  clients.add(socket);
  console.log(`Twin connected (${clients.size} open)`);

  const drop = () => {
    if (clients.delete(socket)) console.log(`Twin disconnected (${clients.size} open)`);
    socket.destroy();
  };
  // The twin listens, and now and then asks "what if". The answer goes only to the one that asked.
  const read = reader(message => {
    if (message === null) return drop();
    let request;
    try {
      request = JSON.parse(message);
    } catch {
      return;
    }
    if (request && request.type === 'whatif') socket.write(encode(runScenario(request)));
  });
  socket.on('data', read);
  socket.on('error', drop);
  socket.on('close', drop);
});

setInterval(() => {
  const data = encode(cell.step());
  for (const socket of clients) socket.write(data);
}, secondsPerMinute * 1000);

server.on('error', error => {
  console.error(error.code === 'EADDRINUSE' ? `Port ${port} is already in use.` : error.message);
  process.exit(1);
});

server.listen(port, '127.0.0.1', () =>
  console.log(`CNC simulator on ws://127.0.0.1:${port} (1 simulated minute every ${secondsPerMinute} s)`));
