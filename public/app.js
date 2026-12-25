import { record } from './log.js'
import { Stillness } from './stillness.js'
import { Gait, defaults } from './gait.js'
import { Tracker } from './tracker.js'
import { overlay, chart } from './display.js'

const $ = (s) => document.querySelector(s),
  video = $('video')
const stillness = new Stillness()
const gait = new Gait()
let tracker = new Tracker(),
  mode = 'demo',
  stream,
  url,
  ready = false,
  busy = false,
  running = false,
  epoch = 0,
  sourceId = 0
let lastFrame = -1,
  lastUpdate = 0,
  history = [],
  people = [],
  person = null,
  countOwner = null,
  frames = [],
  preview = true,
  ws
const labels = {
  walking: '歩行中',
  idle: '静止',
  lost: '未検出',
  paused: '停止中',
}
const endpoint = 'ws://' + location.host
$('#url').textContent = endpoint + '/ws'
function connect() {
  ws = new WebSocket(endpoint + '/publish')
  ws.onopen = () => {
    $('#socket').textContent = '● WebSocket 接続済み'
    $('#socket').className = 'ok'
  }
  ws.onclose = (e) => {
    $('#socket').className = ''
    $('#socket').textContent =
      e.code === 4001 ? '別タブが送信中' : '○ WebSocket 再接続中'
    setTimeout(connect, 1800)
  }
}
connect()
$('#socket').onclick = () => {
  $('#connection').open = true
  $('#connection').scrollIntoView({ behavior: 'smooth' })
}
function notice(s = '') {
  $('#notice').textContent = s
  $('#notice').hidden = !s
}
const settings = [
  ['stride', '一歩の長さ', 0.25, 1.4, 0.01, ' m'],
  ['initial', '初期歩調', 50, 200, 5, ' 歩/分'],
  ['start', '開始の高低差', 0.025, 0.2, 0.005, '%'],
  ['rest', '接地の高低差', 0.01, 0.1, 0.001, '%'],
  ['still', '映像静止判定', 0, 300, 10, ' ms'],
  ['delay', '接地判定時間', 80, 500, 10, ' ms'],
  ['hold', '片足静止の上限', 300, 1200, 50, ' ms'],
  ['visibility', '可視度の下限', 0.2, 0.95, 0.05, '%'],
  ['smooth', '歩調の更新比率', 0.1, 1, 0.05, '%'],
]
let saved = {}
try {
  saved = JSON.parse(localStorage.stride || '{}') || {}
} catch {}
for (const [key, title, min, max, step, unit] of settings) {
  const label = document.createElement('label')
  label.innerHTML =
    '<span class="row">' +
    title +
    '<output></output></span><input type="range" aria-label="' +
    title +
    '">'
  const input = label.querySelector('input')
  Object.assign(input, {
    min,
    max,
    step,
    value: saved[key] ?? defaults[key],
    id: 'param-' + key,
  })
  gait.cfg[key] = +input.value
  input.oninput = () => {
    gait.cfg[key] = +input.value
    syncConfig()
  }
  $('#settings').append(label)
}
function syncConfig() {
  gait.cfg.rest = Math.min(gait.cfg.rest, gait.cfg.start - 0.005)
  for (const [key, , , , , unit] of settings) {
    const input = $('#param-' + key)
    input.value = gait.cfg[key]
    input.previousElementSibling.querySelector('output').textContent =
      (unit === '%' ? +(100 * input.value).toFixed(1) : input.value) + unit
  }
  try {
    localStorage.stride = JSON.stringify(gait.cfg)
  } catch {}
}
syncConfig()
$('#reset').onclick = () => {
  Object.assign(gait.cfg, defaults)
  syncConfig()
}
function draw() {
  overlay($('#bones'), video, people, person, {
    skel: $('#skel').checked,
    box: $('#box').checked,
    flip: $('#flip').checked,
  })
  chart($('#plot'), history, history.at(-1)?.t || 0)
}
for (const s of ['#skel', '#box', '#flip'])
  $(s).onchange = () => {
    $('.view').classList.toggle('mirror', $('#flip').checked)
    draw()
  }
window.onresize = draw
function render(r, time, send = true) {
  const now = performance.now()
  const data = {
    source: mode,
    person,
    state: r.state,
    time: +time.toFixed(3),
    speed: +r.speed.toFixed(3),
    cadence: +r.cadence.toFixed(1),
    provisional: !!r.provisional,
    held: !!r.held,
  }
  if (send) record(data, labels[r.state])
  if (send && ws.readyState === 1 && ws.bufferedAmount < 2048)
    ws.send(JSON.stringify(data))
  $('#json').textContent = JSON.stringify(data, null, 2)
  $('#state').textContent =
    labels[r.state] + (r.held ? ' · 保持' : r.provisional ? ' · 暫定' : '')
  $('#state').className = r.state
  $('#speed').textContent = r.speed.toFixed(2)
  $('#km').textContent = (r.speed * 3.6).toFixed(1) + ' km/h'
  $('#steps').textContent = r.steps ?? gait.steps
  $('#rate').textContent = Math.round(r.cadence)
  $('#count').textContent = people.length
  $('#id').textContent = person
    ? 'ID ' + String(person).padStart(2, '0')
    : '対象なし'
  $('#pose').textContent =
    r.lift == null
      ? '—'
      : r.state === 'idle' && Math.abs(r.lift) < gait.cfg.start
        ? '両足接地'
        : Math.abs(r.lift) < gait.cfg.rest
          ? '両足接地'
          : r.lift > 0
            ? '左足上げ'
            : '右足上げ'
  $('#lift').textContent =
    r.lift == null ? '—' : (100 * Math.abs(r.lift)).toFixed(1) + ' %'
  $('meter').value = Math.round(100 * (r.confidence || 0))
  $('#conf').textContent = r.confidence ? $('meter').value + ' %' : '—'
  const ids = people.map((p) => p.id)
  if (tracker.lock && !ids.includes(tracker.selected))
    ids.push(tracker.selected)
  const key = ids.join(',')
  if ($('#target').dataset.ids !== key) {
    $('#target').dataset.ids = key
    $('#target').replaceChildren(
      new Option('自動選択', ''),
      ...ids.map((id) => new Option('ID ' + id, id)),
    )
    $('#target').value = tracker.lock ? tracker.selected : ''
  }
  history.push({ t: now, speed: r.speed })
  history = history.filter((h) => now - h.t <= 10000)
  draw()
}
function zero(state = 'paused') {
  render({ state, speed: 0, cadence: 0 }, video.currentTime || 0)
}
function reset() {
  epoch++
  stillness.reset()
  tracker = new Tracker()
  countOwner = null
  people = []
  person = null
  gait.reset()
  history = []
  frames = []
  lastFrame = -1
  lastUpdate = 0
  $('#target').value = ''
  $('#perf').textContent = '— FPS'
  zero()
}
$('#target').onchange = (e) => {
  epoch++
  tracker.select(+e.target.value || null)
  countOwner = null
  gait.reset()
  person = null
  zero()
}
const worker = new Worker('/worker.js')
let sent
$('#play').disabled = true
worker.postMessage({})
function fail(error) {
  pause()
  $('#loading').hidden = true
  notice('処理を続けられません。' + error)
}
worker.onerror = (e) => fail(e.message)
worker.onmessage = ({ data }) => {
  if (data.error) {
    busy = false
    fail(data.error)
    return
  }
  if (data.ready) {
    ready = true
    $('#play').disabled = false
    $('#loading').hidden = true
    infer()
    return
  }
  busy = false
  if (sent.epoch !== epoch) return
  const now = performance.now()
  if (running && now - sent.at > 450) {
    gait.reset(true)
    zero('lost')
    return
  }
  lastUpdate = now
  frames = frames.filter((t) => now - t < 1000)
  frames.push(now)
  $('#perf').textContent =
    frames.length + ' FPS · ' + Math.round(now - sent.at) + ' ms'
  const { current, target } = tracker.update(data.poses, sent.t)
  people = current
  if (person !== target?.id && target) {
    gait.reset(countOwner === target.id)
    countOwner = target.id
    stillness.reset()
  }
  person = target?.id ?? null
  const r = gait.sample(target?.points, sent.t)
  lastResult = r
  if (!running) {
    r.state = 'paused'
    r.speed = r.cadence = 0
    r.provisional = false
    gait.reset()
  }
  render(r, sent.t, running)
}
let lastResult
function schedule() {
  if (video.requestVideoFrameCallback) video.requestVideoFrameCallback(tick)
  else requestAnimationFrame(tick)
}
async function tick(now, metadata) {
  schedule()
  if (running && ready && metadata) {
    const points = people.find((p) => p.id === person)?.points
    if (
      stillness.sample(
        video,
        points,
        video.currentTime,
        gait.cfg.still &&
          Math.min(gait.cfg.still + 110, gait.contactTime(gait.cfg.still)),
      ) &&
      gait.side &&
      lastResult &&
      Math.abs(lastResult.lift) < gait.cfg.start &&
      performance.now() - lastUpdate < 300 &&
      video.currentTime - gait.lastTime < 0.30
    ) {
      gait.stop()
      epoch++
      render(
        {
          ...lastResult,
          state: 'idle',
          speed: 0,
          cadence: 0,
          provisional: false,
          held: false,
        },
        video.currentTime,
      )
    }
  }
  await infer()
}
async function infer() {
  if (
    !ready ||
    busy ||
    video.readyState < 2 ||
    video.seeking ||
    (!running && !preview) ||
    video.currentTime === lastFrame
  )
    return
  const at = performance.now(),
    t = video.currentTime
  lastFrame = t
  preview = false
  busy = true
  sent = { at, t, epoch }
  try {
    const scale = Math.min(
      1,
      512 / Math.max(video.videoWidth, video.videoHeight),
    )
    const bitmap = await createImageBitmap(video, {
      resizeWidth: Math.round(video.videoWidth * scale),
      resizeHeight: Math.round(video.videoHeight * scale),
      resizeQuality: 'low',
    })
    if (sent.epoch !== epoch) {
      bitmap.close()
      busy = false
      return
    }
    worker.postMessage({ bitmap, time: at }, [bitmap])
  } catch (e) {
    busy = false
    if (sent.epoch !== epoch) return
    if (e.name === 'InvalidStateError' && !running) {
      preview = true
      lastFrame = -1
      return
    }
    fail(e.message)
  }
}
schedule()
setInterval(() => {
  if (running && lastUpdate && performance.now() - lastUpdate > 420) {
    epoch++
    stillness.reset()
    lastUpdate = 0
    people = []
    person = null
    gait.reset(true)
    zero('lost')
  }
}, 50)
function pause() {
  stillness.reset()
  epoch++
  running = false
  video.pause()
  $('#play').textContent = '▶ 開始'
  if (stream) {
    stream.getTracks().forEach((t) => t.stop())
    video.srcObject = null
    stream = null
    people = []
    person = null
    sourceId++
  }
  gait.stop()
  zero()
}
async function start() {
  if (running) return
  const id = ++sourceId
  try {
    notice()
    if (mode === 'camera') {
      if (!navigator.mediaDevices)
        throw Error('localhost で開き、カメラの使用を許可してください。')
      const deviceId = $('#cameras').value
      const camera = await navigator.mediaDevices.getUserMedia({
        video: {
          width: { ideal: 960 },
          height: { ideal: 720 },
          frameRate: { ideal: 30 },
          ...(deviceId ? { deviceId: { exact: deviceId } } : {}),
        },
        audio: false,
      })
      if (id !== sourceId || document.hidden) {
        camera.getTracks().forEach((t) => t.stop())
        return
      }
      stream = camera
      video.srcObject = stream
      stream.getVideoTracks()[0].onended = () => {
        if (stream === camera) fail('カメラが切断されました。')
      }
      const devices = await navigator.mediaDevices.enumerateDevices()
      if (id !== sourceId) return
      $('#cameras').replaceChildren(
        ...devices
          .filter((d) => d.kind === 'videoinput')
          .map((d) => new Option(d.label, d.deviceId)),
      )
      $('#cameras').value = stream.getVideoTracks()[0].getSettings().deviceId
      reset()
    }
    if (video.ended) {
      video.currentTime = 0
      reset()
    }
    if (!ready) {
      notice('モデルの準備が終わるまでお待ちください。')
      pause()
      return
    }
    await video.play()
    if (id !== sourceId) return
    lastUpdate = performance.now()
    running = true
    $('#play').textContent = mode === 'camera' ? '■ 停止' : 'Ⅱ 一時停止'
  } catch (e) {
    if (id === sourceId) fail(e.message)
  }
}
function change(next, file) {
  sourceId++
  pause()
  reset()
  notice()
  if (url) URL.revokeObjectURL(url)
  url = file ? URL.createObjectURL(file) : null
  mode = next
  for (const b of document.querySelectorAll('[data-mode]'))
    b.classList.toggle('on', b.dataset.mode === mode)
  $('#clips').hidden = mode !== 'demo'
  $('#cameras').hidden = mode !== 'camera'
  $('.timeline').hidden = mode === 'camera'
  $('#source').textContent = mode.toUpperCase()
  video.removeAttribute('src')
  video.load()
  if (mode !== 'camera') {
    video.src = url || '/' + $('#clips').value + '.mp4'
    preview = true
  } else if (ready) start()
}
for (const b of document.querySelectorAll('[data-mode]'))
  b.onclick = () =>
    b.dataset.mode === 'file' ? $('#file').click() : change(b.dataset.mode)
$('#file').onchange = (e) => {
  if (e.target.files[0]) change('file', e.target.files[0])
  e.target.value = ''
}
$('#clips').onchange = () => change('demo')
$('#cameras').onchange = () => {
  pause()
  start()
}
$('#play').onclick = () => (running ? pause() : start())
$('#restart').onclick = () => {
  video.currentTime = 0
  reset()
  preview = true
}
$('#seek').oninput = (e) => {
  video.currentTime = +e.target.value
  reset()
  preview = true
}
video.onended = pause
video.onerror = () =>
  fail('動画を読み込めません。再生可能な形式を選んでください。')
video.onloadeddata = () => {
  preview = true
  infer()
}
video.onloadedmetadata = () => {
  $('#frameSize').textContent = video.videoWidth + ' × ' + video.videoHeight
}
const clock = (t) =>
  [Math.floor(t / 60), Math.floor(t % 60)]
    .map((n) => String(n).padStart(2, '0'))
    .join(':')
video.ontimeupdate = () => {
  if (Number.isFinite(video.duration)) {
    $('#seek').max = video.duration
    $('#seek').value = video.currentTime
    $('time').textContent =
      clock(video.currentTime) + ' / ' + clock(video.duration)
  }
}
document.onvisibilitychange = () => {
  if (document.hidden && (running || stream)) {
    sourceId++
    pause()
  }
}
window.onpagehide = () => {
  pause()
  ws.close()
}
change('demo')
