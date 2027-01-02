import { createServer } from 'node:http'
import { readFile } from 'node:fs/promises'
import { WebSocketServer } from 'ws'
import { extname } from 'node:path'
const port = Number(process.env.PORT || 3000)
const allowed = (host) =>
  ['localhost', '127.0.0.1'].some((h) => host === h + ':' + port)
const types = {
  '.js': 'text/javascript',
  '.mjs': 'text/javascript',
  '.html': 'text/html',
  '.wasm': 'application/wasm',
  '.css': 'text/css',
  '.mp4': 'video/mp4',
  '.task': 'application/octet-stream',
}
const server = createServer(async (req, res) => {
  if (!allowed(req.headers.host)) {
    res.writeHead(403).end()
    return
  }
  let path = req.url.split('?')[0]
  if (path === '/') path = '/index.html'
  const vendor =
    /^\/(vision_bundle\.mjs|wasm\/vision_wasm_(nosimd_)?internal\.(js|wasm))$/.test(
      path,
    )
  if (!vendor && !/^\/[a-zA-Z0-9_-]+\.(html|css|js|mp4|task)$/.test(path)) {
    res.writeHead(404).end()
    return
  }
  try {
    const data = await readFile(
      new URL(
        (vendor ? './node_modules/@mediapipe/tasks-vision' : './public') + path,
        import.meta.url,
      ),
    )
    res.setHeader('Content-Type', types[extname(path)])
    res.setHeader('Cross-Origin-Resource-Policy', 'same-origin')
    res.setHeader('X-Frame-Options', 'DENY')
    const range = req.headers.range?.match(/^bytes=(\d+)-(\d*)$/)
    if (range) {
      const start = +range[1],
        end = Math.min(data.length - 1, Number(range[2] || data.length - 1))
      if (start > end) {
        res.writeHead(416).end()
        return
      }
      res.writeHead(206, {
        'Content-Range': 'bytes ' + start + '-' + end + '/' + data.length,
        'Content-Length': end - start + 1,
      })
      res.end(data.subarray(start, end + 1))
    } else res.end(data)
  } catch {
    res.writeHead(404).end()
  }
})
const hub = new WebSocketServer({ noServer: true, maxPayload: 8192 })
server.on('upgrade', (req, socket, head) => {
  if (
    !allowed(req.headers.host) ||
    !['/ws', '/ws?clock=1', '/publish'].includes(req.url) ||
    (req.headers.origin && req.headers.origin !== 'http://' + req.headers.host)
  )
    return socket.destroy()
  hub.handleUpgrade(req, socket, head, (ws) => hub.emit('connection', ws, req))
})
let producer,
  last,
  lastSynced,
  updated = 0,
  seq = 0
// Both the clock reply and synced frames use the relay's monotonic process time.
// sentAt remains Unix time for existing consumers and diagnostics.
const relayTime = () => Math.ceil(performance.now())
function broadcast(data) {
  const monoMs = relayTime()
  updated = data.state === 'offline' ? 0 : monoMs
  const frame = { ...data, seq: ++seq, sentAt: Date.now() }
  last = JSON.stringify(frame)
  lastSynced = JSON.stringify({ ...frame, monoMs })
  for (const c of hub.clients)
    if (c.listener && c.readyState === 1) {
      if (c.bufferedAmount > 16384) c.terminate()
      else c.send(c.synced ? lastSynced : last)
    }
}
function stop() {
  broadcast({
    state: 'offline',
    speed: 0,
    cadence: 0,
    person: null,
    source: null,
  })
}
stop()
hub.on('connection', (c, req) => {
  c.on('error', () => c.terminate())
  if (req.url === '/ws' || req.url === '/ws?clock=1') {
    const subscribe = () => {
      c.listener = true
      c.send(c.synced ? lastSynced : last)
    }
    if (req.url === '/ws') return subscribe()
    // The headset timestamps this request after opening the socket. Do not
    // interleave live frames with the clock response and the cached snapshot.
    return c.once('message', (buf, binary) => {
      if (binary || buf.toString() !== 'clock') return c.close(4002)
      c.synced = true
      c.send(String(relayTime()))
      subscribe()
    })
  }
  if (producer) return c.close(4001, 'busy')
  producer = c
  c.on('close', () => {
    if (producer === c) {
      producer = null
      stop()
    }
  })
  c.on('message', (buf) => {
    let m
    try {
      m = JSON.parse(buf)
    } catch {
      return c.close(4002)
    }
    if (
      !['walking', 'idle', 'lost', 'paused'].includes(m?.state) ||
      !Number.isFinite(m.speed) ||
      m.speed < 0 ||
      m.speed > 8 ||
      !Number.isFinite(m.cadence) ||
      m.cadence < 0 ||
      m.cadence > 360
    )
      return c.close(4002)
    const moving = m.state === 'walking'
    broadcast({
      state: m.state,
      speed: moving ? m.speed : 0,
      cadence: moving ? m.cadence : 0,
      person: Number.isInteger(m.person) ? m.person : null,
      source: ['camera', 'demo', 'file'].includes(m.source) ? m.source : null,
      time: Number.isFinite(m.time) ? m.time : null,
      provisional: !!m.provisional,
      held: moving && !!m.held,
    })
  })
})
setInterval(() => {
  if (updated && relayTime() - updated > 500) stop()
}, 50).unref()
server.listen(port, '127.0.0.1', () => console.log('http://127.0.0.1:' + port))
