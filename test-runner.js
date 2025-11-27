const net = require('net');

const PIPE_NAME = '\\\\.\\pipe\\DvdrRunnerCtl';

let requestId = 0;

function sendRequest(client, method, params) {
  const id = ++requestId;
  const request = {
    jsonrpc: '2.0',
    id,
    method,
    params: params || {}
  };

  console.log(`\n→ Sending: ${method}`);
  console.log(JSON.stringify(request, null, 2));

  client.write(JSON.stringify(request) + '\n');

  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => {
      reject(new Error('Request timeout'));
    }, 5000);

    const handler = (data) => {
      const lines = data.toString().split('\n').filter(l => l.trim());
      for (const line of lines) {
        try {
          const response = JSON.parse(line);
          if (response.id === id) {
            clearTimeout(timeout);
            client.off('data', handler);
            console.log(`\n← Response:`);
            console.log(JSON.stringify(response, null, 2));
            resolve(response);
            return;
          }
        } catch (err) {
          console.error('Parse error:', line, err.message);
        }
      }
    };

    client.on('data', handler);
  });
}

async function test() {
  const client = net.connect(PIPE_NAME);

  client.on('connect', async () => {
    console.log('✓ Connected to Runner Service');

    try {
      // Test 1: Start a simple process
      console.log('\n=== TEST 1: Start cmd.exe echo ===');
      const startResponse = await sendRequest(client, 'Runner.Start', {
        exe: 'cmd.exe',
        args: ['/c', 'echo', 'Hello', 'World'],
        mode: 'auto'  // Test auto mode (should use pipes now)
      });

      if (startResponse.error) {
        console.error('✗ Start failed:', startResponse.error);
        client.end();
        return;
      }

      console.log(`✓ Process started: PID ${startResponse.result.pid}, runId ${startResponse.result.runId}`);

      // Wait a bit for the process to complete
      await new Promise(resolve => setTimeout(resolve, 2000));

      // Test 2: List runs
      console.log('\n=== TEST 2: List runs ===');
      const listResponse = await sendRequest(client, 'Runner.ListRuns', {});
      console.log(`✓ Active runs:`, listResponse.result?.runs?.length || 0);

      // Test 3: Try to get logs
      console.log('\n=== TEST 3: Get logs ===');
      const logsResponse = await sendRequest(client, 'Logs.GetRange', {
        runId: startResponse.result.runId,
        fromSeq: 0,
        toSeq: 100
      });
      console.log(`✓ Logs:`, logsResponse.result?.lines?.length || 0, 'lines');

      if (logsResponse.result?.lines?.length > 0) {
        console.log('\nLog output:');
        logsResponse.result.lines.forEach(line => {
          console.log(`  [${line.stream}] ${line.data.trimEnd()}`);
        });
      }

      console.log('\n✓ All tests complete');
      client.end();
    } catch (err) {
      console.error('✗ Test failed:', err.message);
      client.end();
    }
  });

  client.on('error', (err) => {
    console.error('✗ Connection error:', err.message);
  });

  client.on('end', () => {
    console.log('\n✓ Disconnected from Runner Service');
    process.exit(0);
  });
}

console.log('DVD Runner Test Suite');
console.log('====================\n');
console.log(`Connecting to: ${PIPE_NAME}`);

test().catch(err => {
  console.error('Fatal error:', err);
  process.exit(1);
});
