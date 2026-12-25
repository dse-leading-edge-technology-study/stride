const edges = [
  [11, 12],
  [11, 13],
  [13, 15],
  [12, 14],
  [14, 16],
  [11, 23],
  [12, 24],
  [23, 24],
  [23, 25],
  [25, 27],
  [24, 26],
  [26, 28],
  [27, 31],
  [28, 32],
]
function setup(canvas) {
  const w = canvas.clientWidth,
    h = canvas.clientHeight
  const d = window.devicePixelRatio || 1
  if (
    canvas.width !== Math.round(w * d) ||
    canvas.height !== Math.round(h * d)
  ) {
    canvas.width = w * d
    canvas.height = h * d
  }
  const ctx = canvas.getContext('2d')
  ctx.setTransform(d, 0, 0, d, 0, 0)
  ctx.clearRect(0, 0, w, h)
  return { ctx, w, h }
}
export function overlay(canvas, video, people, id, options) {
  const { ctx, w, h } = setup(canvas)
  if (!video.videoWidth) return
  const scale = Math.min(w / video.videoWidth, h / video.videoHeight)
  const dw = scale * video.videoWidth,
    dh = scale * video.videoHeight
  for (const p of people) {
    const active = p.id === id
    const color = active ? '#b8ff77' : '#ffda88'
    const pts = p.points.map(({ x, y, visibility }) =>
      visibility > 0.42
        ? [
            (w - dw) / 2 + (options.flip ? 1 - x : x) * dw,
            (h - dh) / 2 + y * dh,
          ]
        : null,
    )
    ctx.lineCap = 'round'
    ctx.lineWidth = 2.5
    ctx.strokeStyle = color
    ctx.shadowColor = '#00241f80'
    ctx.shadowBlur = 3
    if (options.skel) {
      for (const [i, j] of edges)
        if (pts[i] && pts[j]) {
          ctx.beginPath()
          ctx.moveTo(...pts[i])
          ctx.lineTo(...pts[j])
          ctx.stroke()
        }
      for (const i of new Set(edges.flat()))
        if (pts[i]) {
          ctx.beginPath()
          ctx.arc(...pts[i], 3.7, 0, Math.PI * 2)
          ctx.fillStyle = '#15372f'
          ctx.fill()
          ctx.stroke()
        }
    }
    if (options.box) {
      const xs = pts.filter(Boolean).map((v) => v[0]),
        ys = pts.filter(Boolean).map((v) => v[1])
      if (!xs.length) continue
      const left = Math.max(3, Math.min(...xs) - 18),
        top = Math.max(6, Math.min(...ys) - dh * 0.105)
      const right = Math.min(w - 4, Math.max(...xs) + 18),
        bottom = Math.min(h - 4, Math.max(...ys) + 14)
      ctx.lineWidth = 1.5
      ctx.strokeRect(left, top, right - left, bottom - top)
      ctx.fillStyle = color
      ctx.fillRect(left, top, 57, 22)
      ctx.shadowBlur = 0
      ctx.fillStyle = '#102e29'
      ctx.font = 'bold 12px monospace'
      ctx.fillText('ID ' + String(p.id).padStart(2, '0'), left + 9, top + 15)
    }
  }
}
export function chart(canvas, history, now) {
  const { ctx, w, h } = setup(canvas)
  const max = Math.max(2.5, ...history.map((r) => r.speed * 1.15))
  ctx.strokeStyle = '#ffffff22'
  ctx.lineWidth = 1
  ctx.setLineDash([4, 4])
  for (let i = 0; i < 4; i++) {
    const y = 3 + ((h - 6) * i) / 3
    ctx.beginPath()
    ctx.moveTo(0, y)
    ctx.lineTo(w, y)
    ctx.stroke()
  }
  if (!history.length) return
  const x = (t) => w - 4 + ((t - now) * w) / 10000,
    y = (v) => h - 4 - ((h - 9) * v) / max
  ctx.setLineDash([])
  ctx.lineWidth = 2.5
  ctx.strokeStyle = '#c0fb90'
  ctx.beginPath()
  history.forEach((r) => ctx.lineTo(x(r.t), y(r.speed)))
  ctx.stroke()
  const end = history.at(-1)
  ctx.lineTo(x(end.t), h)
  ctx.lineTo(x(history[0].t), h)
  ctx.closePath()
  const grad = ctx.createLinearGradient(0, 0, 0, h)
  grad.addColorStop(0, '#b8fe8f55')
  grad.addColorStop(1, '#b8fe8f00')
  ctx.fillStyle = grad
  ctx.fill()
  ctx.beginPath()
  ctx.arc(x(end.t), y(end.speed), 4, 0, Math.PI * 2)
  ctx.fillStyle = '#c0fb90'
  ctx.fill()
}
