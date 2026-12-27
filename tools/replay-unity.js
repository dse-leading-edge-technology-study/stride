import { once } from 'node:events'
import { setTimeout as delay } from 'node:timers/promises'
import WebSocket from 'ws'
import { footage, reference } from './footage.js'

const name = process.argv[2] ?? 'in-place'
if (!Object.hasOwn(reference, name)) {
  console.error('npm run replay:unity -- ' + Object.keys(reference).join(' | '))
  process.exitCode = 1
} else {
  const port = Number(process.env.PORT || 3000)
  const socket = new WebSocket('ws://127.0.0.1:' + port + '/publish', {
    handshakeTimeout: 3000,
  })
  const closed = new Promise((resolve) => socket.once('close', resolve))
  socket.on('error', () => {
    process.exitCode = 1
  })
  try {
    await once(socket, 'open')
    const start = performance.now()
    let previous, count
    for (const frame of footage(name)) {
      await delay(Math.max(0, start + frame.time * 1000 - performance.now()))
      if (socket.readyState !== WebSocket.OPEN || socket.bufferedAmount > 2048)
        throw Error('送信を停止しました。')
      // Do not burst old walking commands after a long scheduling pause.
      if (performance.now() - start - frame.time * 1000 > 200)
        throw Error('再生が遅延したので停止しました。')
      socket.send(JSON.stringify(frame))
      if (frame.state !== previous || frame.steps !== count)
        console.log(
          frame.time.toFixed(1) + ' s',
          frame.state,
          frame.steps + ' 歩',
          frame.speed.toFixed(2) + ' m/s',
        )
      previous = frame.state
      count = frame.steps
    }
    socket.send(
      JSON.stringify({ source: 'file', state: 'paused', speed: 0, cadence: 0 }),
    )
    socket.close()
  } catch (error) {
    // ws can enter CLOSING before its close code is available.
    if (socket.readyState === WebSocket.OPEN) socket.terminate()
    const code = await Promise.race([closed, delay(500)])
    console.error(
      code === 4001
        ? '別の送信元が接続中です。Stride のブラウザタブを閉じてください。'
        : 'node server.js と PORT の設定を確認してください。' + error.message,
    )
    socket.terminate()
    process.exitCode = 1
  }
}
