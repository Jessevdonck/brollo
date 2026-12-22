'use strict';

const assert = require('node:assert/strict');
const { spawn } = require('node:child_process');
const { once } = require('node:events');
const http = require('node:http');
const path = require('node:path');
const readline = require('node:readline');
const { test } = require('node:test');

test('works without Brollo and connects once it runs', async (t) => {
  const port = await findFreePort();
  const extension = start(t, port);

  const greeting = await extension.ask('initialize', { protocolVersion: '2025-06-18' });
  const tools = await extension.ask('tools/list');
  const refused = await extension.ask('tools/call', { name: 'list_people' });
  await serve(t, port, (request, response) =>
    sendEvent(response, { id: request.id, result: request.params }),
  );
  const answered = await extension.ask('tools/call', { name: 'list_people' });

  assert.equal(greeting.result.protocolVersion, '2025-06-18');
  assert.equal(tools.result.tools.length, 5);
  assert.equal(refused.result.isError, true);
  assert.match(refused.result.content[0].text, /not running/);
  assert.deepEqual(answered.result, { name: 'list_people' });
});

test('explains that Brollo is not set up yet', async (t) => {
  const port = await findFreePort();
  await serve(t, port, (_, response) => response.writeHead(404).end());
  const extension = start(t, port);

  const { result } = await extension.ask('tools/call', { name: 'list_people' });

  assert.equal(result.isError, true);
  assert.match(result.content[0].text, /finish the setup/);
});

test('survives a program that is not Brollo', async (t) => {
  const port = await findFreePort();
  await serve(t, port, (_, response) => response.end('hello'));
  const extension = start(t, port);

  const { result } = await extension.ask('tools/call', { name: 'list_people' });

  assert.match(result.content[0].text, /unexpected answer/);
});

test('passes errors on and answers what it does not know', async (t) => {
  const port = await findFreePort();
  const error = { code: -32602, message: 'Unknown tool' };
  await serve(t, port, (request, response) => sendEvent(response, { id: request.id, error }));
  const extension = start(t, port);

  assert.deepEqual((await extension.ask('tools/call', { name: 'other' })).error, error);
  assert.equal((await extension.ask('prompts/list')).error.code, -32601);
});

test('stops a search that was cancelled', async (t) => {
  const port = await findFreePort();
  const extension = start(t, port);
  const closed = new Promise((resolve) => {
    serve(t, port, (request, response) => {
      response.on('close', resolve);
      extension.send({ method: 'notifications/cancelled', params: { requestId: 99 } });
    }).then(() =>
      extension.send({ id: 99, method: 'tools/call', params: { name: 'search_media' } }),
    );
  });

  await closed;

  assert.deepEqual((await extension.ask('ping')).result, {});
});

test('ignores a line without a message', async (t) => {
  const extension = start(t, await findFreePort());

  extension.sendLine('null');

  assert.deepEqual((await extension.ask('ping')).result, {});
});

function start(t, port) {
  const child = spawn(
    process.execPath,
    ['--require', path.join(__dirname, 'fake-port.js'), path.join(__dirname, 'server.js')],
    { env: { ...process.env, TEST_PORT: port }, stdio: ['pipe', 'pipe', 'inherit'] },
  );
  t.after(() => child.kill());
  const lines = readline.createInterface({ input: child.stdout });
  const sendLine = (line) => child.stdin.write(`${line}\n`);
  const send = (message) => sendLine(JSON.stringify({ jsonrpc: '2.0', ...message }));
  let id = 0;
  return {
    send,
    sendLine,
    async ask(method, params) {
      const answer = once(lines, 'line');
      send({ id: ++id, method, params });
      const message = JSON.parse((await answer)[0]);
      assert.equal(message.id, id);
      return message;
    },
  };
}

async function serve(t, port, handle) {
  const server = http.createServer(async (request, response) => {
    const parts = await request.toArray();
    handle(JSON.parse(Buffer.concat(parts)), response);
  });
  t.after(() => {
    server.closeAllConnections();
    server.close();
  });
  server.listen(port, '127.0.0.1');
  await once(server, 'listening');
}

function sendEvent(response, message) {
  response.writeHead(200, { 'Content-Type': 'text/event-stream' });
  response.end(`event: message\ndata: ${JSON.stringify({ jsonrpc: '2.0', ...message })}\n\n`);
}

async function findFreePort() {
  const server = http.createServer().listen(0, '127.0.0.1');
  await once(server, 'listening');
  const { port } = server.address();
  server.close();
  await once(server, 'close');
  return port;
}
