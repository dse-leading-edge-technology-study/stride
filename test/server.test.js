import { test } from 'node:test'
import assert from 'node:assert/strict'
import { on, once } from 'node:events'
import { spawn } from 'node:child_process'
import { WebSocket } from 'ws'
test(
  'WebSocket relay handles consumer fanout, timeout, invalid values and competing tabs',
  { timeout: 5000 },
  async (t) => {
    const port = 31897
    const server = spawn(process.execPath, ['server.js'], {
      env: { ...process.env, PORT: String(port) },
    })
    t.after(() => server.kill())
    await once(server.stdout, 'data')
    const connect = (path) => {
      const client = new WebSocket('ws://127.0.0.1:' + port + path)
      t.after(() => client.terminate())
      return client
    }
    const receive = (c) => once(c, 'message').then(([raw]) => JSON.parse(raw))
    const a = connect('/ws'),
      b = connect('/ws'),
      p = connect('/publish')
    const [snapshot] = await Promise.all([
      receive(a),
      receive(b),
      once(p, 'open'),
    ])
    const headset = connect('/ws?clock=1')
    const packets = on(headset, 'message')
    await once(headset, 'open')
    headset.send('clock')
    const time = JSON.parse((await packets.next()).value[0])
    assert.ok(Number.isSafeInteger(time) && time > 0)
    const { monoMs, ...cached } = JSON.parse((await packets.next()).value[0])
    assert.ok(monoMs > 0 && monoMs <= time)
    assert.deepEqual(cached, snapshot)
    await packets.return()

    const invalid = connect('/ws?clock=1')
    await once(invalid, 'open')
    invalid.send('publish')
    assert.equal((await once(invalid, 'close'))[0], 4002)

    const duplicate = connect('/publish')
    assert.equal((await once(duplicate, 'close'))[0], 4001)
    const consumers = Promise.all([receive(a), receive(b), receive(headset)])
    const message = {
      state: 'walking',
      speed: 1.25,
      cadence: 110,
      person: 2,
      source: 'camera',
      time: 7.8,
    }
    p.send(JSON.stringify(message))
    const rows = await consumers
    assert.equal('monoMs' in rows[0], false)
    assert.ok(rows[2].monoMs >= time)
    assert.equal(rows[2].sentAt, rows[0].sentAt)
    for (const row of rows) {
      assert.equal(row.speed, 1.25)
      assert.equal(row.person, 2)
      assert.ok(row.seq > 0)
    }
    const stale = await receive(a)
    assert.equal(stale.state, 'offline')
    assert.equal(stale.speed, 0)
    p.send(JSON.stringify({ ...message, speed: -1 }))
    assert.equal((await once(p, 'close'))[0], 4002)
  },
)

test(
  'wall clock steps do not affect relay time or the silence watchdog',
  { timeout: 5000 },
  async (t) => {
    const port = 31898
    const server = spawn(
      process.execPath,
      [
        '--input-type=module',
        '-e',
        `
    let wall = 1700000000000
    Date.now = () => wall
    process.on('message', offset => { wall += offset; process.send(wall) })
    await import('./server.js')
  `,
      ],
      {
        env: { ...process.env, PORT: String(port) },
        stdio: ['ignore', 'pipe', 'inherit', 'ipc'],
      },
    )
    t.after(() => server.kill())
    await once(server.stdout, 'data')
    const socket = new WebSocket('ws://127.0.0.1:' + port + '/ws?clock=1')
    const publisher = new WebSocket('ws://127.0.0.1:' + port + '/publish')
    t.after(() => {
      socket.terminate()
      publisher.terminate()
    })
    const packets = on(socket, 'message')
    const read = async () => JSON.parse((await packets.next()).value[0])
    await Promise.all([once(socket, 'open'), once(publisher, 'open')])
    socket.send('clock')
    const start = await read()
    assert.equal((await read()).state, 'offline')
    let previous = start
    for (const offset of [60000, -120000]) {
      server.send(offset)
      const [wall] = await once(server, 'message')
      publisher.send(
        JSON.stringify({
          state: 'walking',
          speed: 1,
          cadence: 120,
          person: 1,
          source: 'camera',
        }),
      )
      const frame = await read()
      assert.equal(frame.sentAt, wall)
      assert.ok(frame.monoMs >= previous && frame.monoMs - start < 5000)
      previous = frame.monoMs
    }
    // Date.now() remains frozen. Silence must still stop the stream.
    const stop = await read()
    assert.equal(stop.state, 'offline')
    assert.ok(stop.monoMs - previous >= 500)
    await packets.return()
  },
)
