'use strict';

const readline = require('node:readline');
const bundledTools = require('./tools.json');
const { version } = require('./manifest.json');

const page = 'http://localhost:5210';
const address = 'http://127.0.0.1:5210/mcp';
const protocolVersions = ['2025-11-25', '2025-06-18', '2025-03-26', '2024-11-05'];

const notRunning =
  'Brollo is not running on this computer. Ask the user to start Brollo and then try again. Nothing else has to be set up.';
const notReady = `Brollo is running but not ready to search. Ask the user to open ${page}, finish the setup there and then try again.`;
const unexpected =
  'Brollo gave an unexpected answer. Ask the user to restart Brollo and then try again.';

class BrolloError extends Error {}

const running = new Map();
let nextId = 1;

async function post(message, signal) {
  try {
    return await fetch(address, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Accept: 'application/json, text/event-stream',
        'MCP-Protocol-Version': protocolVersions[0],
      },
      body: JSON.stringify(message),
      redirect: 'error',
      signal,
    });
  } catch (error) {
    throw new BrolloError(error.cause?.code === 'ECONNREFUSED' ? notRunning : unexpected);
  }
}

async function readAnswer(response, id) {
  if (response.status === 404 || response.status === 405) {
    throw new BrolloError(notReady);
  }

  if (!response.ok) {
    throw new BrolloError(unexpected);
  }

  try {
    const text = await response.text();
    const messages = response.headers.get('content-type')?.startsWith('text/event-stream')
      ? text
          .split(/\r?\n\r?\n/)
          .map(readEvent)
          .filter(Boolean)
          .map((data) => JSON.parse(data))
      : [JSON.parse(text)];
    const answer = messages.find((message) => message.id === id);
    if (answer) {
      return answer;
    }
  } catch {
    // Brollo stopped halfway, or another program uses its port.
  }

  throw new BrolloError(unexpected);
}

function readEvent(event) {
  return event
    .split(/\r?\n/)
    .filter((line) => line.startsWith('data:'))
    .map((line) => line.slice(5).trimStart())
    .join('\n');
}

async function ask(method, params, signal) {
  const id = nextId++;
  return readAnswer(await post({ jsonrpc: '2.0', id, method, params }, signal), id);
}

async function answer({ method, params }, signal) {
  switch (method) {
    case 'initialize':
      return {
        result: {
          protocolVersion: protocolVersions.includes(params?.protocolVersion)
            ? params.protocolVersion
            : protocolVersions[0],
          capabilities: { tools: {} },
          serverInfo: { name: 'brollo', title: 'Brollo', version },
        },
      };
    case 'ping':
      return { result: {} };
    case 'tools/list':
      try {
        const { result } = await ask(method, params, signal);
        return { result: { tools: result.tools.map(withoutOutputSchema) } };
      } catch {
        return { result: { tools: bundledTools } };
      }
    case 'tools/call':
      try {
        const { result, error } = await ask(method, params, signal);
        return error ? { error } : { result };
      } catch (error) {
        return { result: { content: [{ type: 'text', text: messageOf(error) }], isError: true } };
      }
    default:
      return { error: { code: -32601, message: `Method not found: ${method}` } };
  }
}

// Brollo 0.1 writes dates without a time zone, and an assistant that checks them would refuse the whole answer.
function withoutOutputSchema({ outputSchema, ...tool }) {
  return tool;
}

function messageOf(error) {
  return error instanceof BrolloError ? error.message : unexpected;
}

function send(message) {
  process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', ...message })}\n`);
}

async function receive(line) {
  let message;
  try {
    message = JSON.parse(line);
  } catch {
    send({ id: null, error: { code: -32700, message: 'Parse error' } });
    return;
  }

  if (message?.method === 'notifications/cancelled') {
    running.get(message.params?.requestId)?.abort();
    return;
  }

  if (!message?.method || message.id === undefined) {
    return;
  }

  const controller = new AbortController();
  running.set(message.id, controller);
  const reply = await answer(message, controller.signal);
  running.delete(message.id);
  if (!controller.signal.aborted) {
    send({ id: message.id, ...reply });
  }
}

readline.createInterface({ input: process.stdin }).on('line', (line) => {
  if (line.trim()) {
    receive(line);
  }
});
