// A short, independent image check for a stationary lower body between pose inferences.
// Only use distinct video frames. Noise or camera movement disables this shortcut.
export class Stillness {
  constructor() {
    this.canvas = document.createElement('canvas')
    this.canvas.width = 160
    this.canvas.height = 120
    this.ctx = this.canvas.getContext('2d', { willReadFrequently: true })
    this.reset()
  }
  reset() {
    this.reference = null
    this.since = null
  }
  sample(video, points, t, ms) {
    if (!ms || !points) {
      this.reset()
      return false
    }
    const joints = [23, 24, 25, 26, 27, 28, 31, 32].map((i) => points[i])
    const xs = joints.map((p) => p.x * 160),
      ys = joints.map((p) => p.y * 120)
    const margin = Math.max(5, (Math.max(...ys) - Math.min(...ys)) * 0.18)
    const left = Math.max(0, Math.floor(Math.min(...xs) - margin))
    const right = Math.min(160, Math.ceil(Math.max(...xs) + margin))
    // Exclude arms and torso sway. Measure movement around the shoes.
    const top = Math.max(0, Math.floor(Math.max(...ys) - margin * 1.65))
    const bottom = Math.min(120, Math.ceil(Math.max(...ys) + margin))
    this.ctx.drawImage(video, 0, 0, 160, 120)
    const current = this.ctx.getImageData(0, 0, 160, 120).data
    let changed = 0
    if (this.reference) {
      for (let y = top; y < bottom; y++)
        for (let x = left; x < right; x++) {
          const i = (y * 160 + x) * 4
          if (Math.abs(current[i + 1] - this.reference[i + 1]) > 23) changed++
        }
    }
    if (
      !this.reference ||
      changed > Math.max(6, (right - left) * (bottom - top) * 0.021)
    ) {
      this.reference = current
      this.since = t
    }
    return (t - this.since) * 1000 >= ms
  }
}
