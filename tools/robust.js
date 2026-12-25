import { readFileSync } from 'node:fs'
import { Gait } from '../public/gait.js'
for (const name of ['demo', 'front', 'oblique', 'slow', 'control']) {
  const data = JSON.parse(readFileSync('results/poses/' + name + '.json'))
  for (const n of [1, 2, 3, 4]) {
    let bad = 0,
      mae = [],
      stops = [],
      starts = []
    for (let k = 0; k < n; k++) {
      const g = new Gait()
      let prev = false,
        events = []
      for (let i = k; i < data.length; i += n) {
        const [t, poses] = data[i]
        const r = g.sample(poses[0], t)
        const walk = r.state === 'walking'
        if (walk !== prev) events.push(t)
        prev = walk
        const rate =
          name === 'control'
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
        if (rate) mae.push(Math.abs(r.speed - (rate * 0.7) / 60))
      }
      const ideal =
        name === 'control' ? [] : name === 'slow' ? [1, 7] : [1, 5, 6.5, 10.5]
      if (
        events.length !== ideal.length ||
        g.steps !== (name === 'control' ? 0 : name === 'slow' ? 8 : 18)
      )
        bad++
      else events.forEach((t, j) => (j % 2 ? stops : starts).push(t - ideal[j]))
    }
    console.log(
      name,
      30 / n,
      'fps',
      bad + '/' + n,
      'failed',
      'max',
      Math.round(1000 * Math.max(0, ...starts)),
      Math.round(1000 * Math.max(0, ...stops)),
      mae.length ? (mae.reduce((a, b) => a + b, 0) / mae.length).toFixed(3) : '-',
    )
  }
}
