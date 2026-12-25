// Short-lived IDs based on torso position and scale. No face recognition.
export class Tracker {
  constructor() {
    this.next = 1
    this.tracks = []
    this.selected = null
    this.lock = false
  }
  select(id) {
    this.selected = id
    this.lock = id !== null
  }
  update(poses, t) {
    this.tracks = this.tracks.filter((p) => t - p.time < 0.7)
    const current = poses.map((points) => {
      const torso = [11, 12, 23, 24].map((i) => points[i])
      const avg = (key) => torso.reduce((s, p) => s + p[key], 0) / 4
      return {
        x: avg('x'),
        y: avg('y'),
        size: Math.max(
          0.05,
          (points[23].y + points[24].y - points[11].y - points[12].y) / 2,
        ),
        points,
        time: t,
      }
    })
    const pairs = this.tracks.flatMap((old) =>
      current.map((p) => ({
        p,
        old,
        cost:
          Math.hypot(old.x - p.x, old.y - p.y) / old.size +
          0.35 * Math.abs(Math.log(old.size / p.size)),
      })),
    )
    const used = new Set()
    for (const { old, p, cost } of pairs.sort((a, b) => a.cost - b.cost)) {
      if (cost > 0.95 || used.has(old) || p.id) continue
      used.add(old)
      p.id = old.id
      Object.assign(old, p)
    }
    for (const p of current)
      if (!p.id) {
        p.id = this.next++
        this.tracks.push({ ...p })
      }
    if (!this.lock && !this.tracks.some((p) => p.id === this.selected))
      this.selected =
        [...current].sort((a, b) => b.size - a.size)[0]?.id ?? null
    return { current, target: current.find((p) => p.id === this.selected) }
  }
}
