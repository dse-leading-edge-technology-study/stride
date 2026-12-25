import { readFileSync } from 'node:fs'
import { Gait } from '../public/gait.js'
import { Tracker } from '../public/tracker.js'
for (const name of process.argv.slice(2)) {
  const data = JSON.parse(readFileSync('results/poses/' + name + '.json'))
  const g = new Gait(),
    tr = new Tracker()
  let prev = '',
    events = [],
    errors = [],
    lost = 0
  for (const [t, poses] of data) {
    const { target } = tr.update(poses, t)
    const r = g.sample(target?.points, t)
    if (r.state !== prev) events.push([+t.toFixed(3), r.state])
    prev = r.state
    if (prev === 'lost') lost++
    const rate =
      name === 'control' || name === 'burst'
        ? 0
        : name === 'slow'
          ? t >= 2 && t < 7
            ? 80
            : 0
          : t >= 2 && t < 5
            ? 120
            : t >= 7.5 && t < 10.5
              ? 150
              : 0
    if (rate) errors.push(Math.abs(r.speed - (rate * 0.7) / 60))
  }
  console.log(
    name,
    g.steps,
    lost,
    events.slice(0, 12),
    errors.length
      ? (errors.reduce((a, b) => a + b, 0) / errors.length).toFixed(3)
      : '-',
  )
}
