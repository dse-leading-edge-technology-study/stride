import { readFileSync } from 'node:fs'
import { Gait } from '../public/gait.js'

const dir = new URL('../results/real/', import.meta.url)
const read = (name) => JSON.parse(readFileSync(new URL(name, dir)))
export const reference = read('reference.json')

// Numerical hip, knee and ankle observations sampled at 10 Hz. No images are needed.
export function* footage(name) {
  if (!Object.hasOwn(reference, name)) throw Error('Unknown clip')
  const gait = new Gait()
  for (const [t, values] of read('replay/' + name + '.json')) {
    const points =
      values &&
      Array(23)
        .fill(null)
        .concat(values.map(([x, y, visibility]) => ({ x, y, visibility })))
    const r = gait.sample(points, t)
    yield {
      source: 'file',
      person: points ? 1 : null,
      state: r.state,
      time: t,
      speed: +r.speed.toFixed(3),
      cadence: +r.cadence.toFixed(1),
      provisional: !!r.provisional,
      held: !!r.held,
      steps: gait.steps,
    }
  }
}
