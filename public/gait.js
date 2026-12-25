export const defaults = {
  stride: 0.7,
  start: 0.095,
  rest: 0.035,
  delay: 250,
  still: 130,
  visibility: 0.55,
  initial: 110,
  smooth: 0.6,
  hold: 650,
}
const median = (a) => {
  const b = [...a].sort((x, y) => x - y)
  return (b[Math.floor(b.length / 2)] + b[Math.floor((b.length - 1) / 2)]) / 2
}
export class Gait {
  constructor(settings = {}) {
    this.cfg = { ...defaults, ...settings }
    this.reset()
  }
  reset(keepSteps = false) {
    this.previous = null
    this.lastGood = null
    this.zero = null
    this.blocked = 0
    if (!keepSteps) this.steps = 0
    this.lastTime = null
    this.stop()
  }
  stop() {
    this.side = 0
    this.periods = []
    this.cadence = 0
    this.lastStep = null
    this.quiet = null
    this.anchor = null
  }
  contactTime(baseMs) {
    // Slow marching spends longer with both feet on the ground.
    const stepMs = this.periods.length ? 60000 / this.cadence : 735
    return baseMs + Math.min(160, Math.max(0, (stepMs - 600) * 0.65))
  }
  sample(points, t) {
    const c = this.cfg
    // Drop old timing on a stalled stream without erasing the same person's count.
    if (this.lastTime !== null && t <= this.lastTime) this.reset()
    else if (this.lastTime !== null && t - this.lastTime > 0.45) this.reset(true)
    this.lastTime = t
    const confidence = points
      ? Math.min(
          ...[23, 24, 25, 26, 27, 28].map((j) => points[j].visibility ?? 0),
        )
      : 0
    const y = (j) => points[j].y
    const length = points ? (y(27) + y(28) - y(23) - y(24)) / 2 : 0
    const missing =
      !points ||
      length < 0.09 ||
      [27, 28].some(
        (j) => y(j) > 1 || y(j) < 0 || points[j].x < 0 || points[j].x > 1,
      )
    // A raised knee can briefly occlude the foot. Keep the previous measured
    // cadence only for a short dip in visibility within the same track.
    if (
      !missing &&
      confidence < c.visibility &&
      confidence >= 0.23 &&
      this.side &&
      this.periods.length &&
      this.lastGood !== null &&
      t - this.lastGood <= 0.26 &&
      this.previous &&
      [23, 24, 25, 26].every((i) => points[i].visibility >= c.visibility) &&
      Math.abs(this.previous.lift) > c.start &&
      ((y(28) - y(27)) * this.side) / length > c.start
    ) {
      return {
        state: 'walking',
        lift: this.previous.lift,
        confidence,
        steps: this.steps,
        speed: (this.cadence * c.stride) / 60,
        cadence: this.cadence,
        held: true,
        provisional: false,
      }
    }
    if (missing || confidence < c.visibility) {
      this.stop()
      this.previous = null
      this.blocked = 0
      this.zero = null
      return {
        state: 'lost',
        speed: 0,
        cadence: 0,
        confidence,
        steps: this.steps,
      }
    }
    this.lastGood = t
    const diff = (i) => (y(i + 1) - y(i)) / length
    const raw = 0.75 * diff(27) + 0.25 * diff(25)
    this.zero ??= Math.abs(raw) < c.start ? raw : 0
    const lift = raw - this.zero
    const mag = Math.abs(lift),
      side = Math.sign(lift)
    if (!this.side && mag < c.rest) this.zero += 0.04 * lift
    if (!this.anchor || Math.abs(this.anchor.lift - lift) > c.rest * 0.75)
      this.anchor = { lift, t }
    if (mag <= c.rest || side !== this.blocked) this.blocked = 0
    if (mag >= c.start && side !== this.side && !this.blocked) {
      // Estimate when the threshold was crossed, even if inference skipped a frame.
      const prev = this.previous
      const ratio = prev ? (mag - c.start) / (mag - prev.lift * side) : 0
      const crossing =
        prev && ratio >= 0 && ratio <= 1
          ? t - ratio * Math.min(0.15, t - prev.t)
          : t
      const gap = this.lastStep == null ? Infinity : crossing - this.lastStep
      if (gap >= 0.22) {
        if (this.side && gap < 1.35) {
          this.periods.push(gap)
          if (this.periods.length > 3) this.periods.shift()
          const rate = 60 / median(this.periods)
          this.cadence =
            this.periods.length === 1
              ? rate
              : this.cadence * (1 - c.smooth) + c.smooth * rate
        } else {
          this.periods = []
          this.cadence = c.initial
        }
        this.steps++
        this.side = side
        this.lastStep = crossing
      }
    }
    if (this.side) {
      // Measure from the first observed neutral sample, never from the preceding raised foot.
      // A small residual offset after landing is common on real cameras.
      // Once contact starts, wait for clear upward motion to cancel it.
      const rising =
        side !== this.side &&
        mag > c.rest &&
        this.previous &&
        side * (lift - this.previous.lift) > c.rest * 0.45
      if (
        mag > (this.quiet === null ? c.rest : Math.max(c.rest, c.start * 0.8))
      )
        this.quiet = null
      else this.quiet ??= t
      if (
        (!rising &&
          this.quiet !== null &&
          t - this.quiet + 1e-9 >= this.contactTime(c.delay) / 1000) ||
        t - this.anchor.t >= c.hold / 1000 ||
        t - this.lastStep > 1.35
      ) {
        this.blocked = mag > c.rest && side === this.side ? side : 0
        this.stop()
      }
    }
    this.previous = { t, lift }
    return {
      state: this.side ? 'walking' : 'idle',
      lift,
      confidence,
      steps: this.steps,
      speed: (this.cadence * c.stride) / 60,
      cadence: this.cadence,
      provisional: !!this.side && !this.periods.length,
    }
  }
}
