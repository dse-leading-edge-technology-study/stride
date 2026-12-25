// Sample consumer. Ignore demo/file frames by default, and zero on stale data.
import WebSocket from 'ws'
const endpoint = process.env.STRIDE_URL || 'ws://127.0.0.1:3000/ws'
const demo = process.argv.includes('--include-demo')
let previous, watchdog
function setSpeed(value) {
  if (value !== previous)
    console.log(new Date().toISOString(), value.toFixed(3), 'm/s')
  previous = value
}
function connect() {
  const socket = new WebSocket(endpoint)
  socket.on('message', (raw) => {
    clearTimeout(watchdog)
    watchdog = setTimeout(() => setSpeed(0), 500)
    try {
      const m = JSON.parse(raw)
      const allow =
        (demo || m.source === 'camera') &&
        m.state === 'walking' &&
        Date.now() - m.sentAt < 500
      setSpeed(
        allow && Number.isFinite(m.speed) && m.speed >= 0 && m.speed <= 8
          ? m.speed
          : 0,
      )
    } catch {
      setSpeed(0)
    }
  })
  socket.on('error', () => setSpeed(0))
  socket.on('close', () => {
    setSpeed(0)
    setTimeout(connect, 1000)
  })
}
setSpeed(0)
connect()
