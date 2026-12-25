import { test } from 'node:test'
import assert from 'node:assert/strict'
import { once } from 'node:events'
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
    await Promise.all([receive(a), receive(b), once(p, 'open')])
    const duplicate = connect('/publish')
    assert.equal((await once(duplicate, 'close'))[0], 4001)
    const both = Promise.all([receive(a), receive(b)])
    const message = {
      state: 'walking',
      speed: 1.25,
      cadence: 110,
      person: 2,
      source: 'camera',
      time: 7.8,
    }
    p.send(JSON.stringify(message))
    for (const row of await both) {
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
