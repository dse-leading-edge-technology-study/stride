import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { Gait } from '../public/gait.js'

// Independent 10 Hz pose replay. One low closing shuffle is easy to miss
// on the forward/back clip. Report actual browser trials separately.
const dir = new URL('../results/real/', import.meta.url)
const read = (name) => JSON.parse(readFileSync(new URL(name, dir)))
for (const [name, truth] of Object.entries(read('reference.json'))) {
  test('real footage with hips, knees and ankles: ' + name, () => {
    const series = read('replay/' + name + '.json')
    const g = new Gait(),
      transitions = []
    let previous = false
    for (const [t, values] of series) {
      const points =
        values &&
        Array(23)
          .fill(null)
          .concat(values.map(([x, y, visibility]) => ({ x, y, visibility })))
      const result = g.sample(points, t)
      const moving = result.state === 'walking'
      if (moving !== previous) transitions.push(t)
      previous = moving
    }
    assert.equal(transitions.length, 2)
    assert.ok(Math.abs(transitions[0] - truth.first / truth.fps) < 0.35)
    assert.ok(Math.abs(transitions[1] - truth.last / truth.fps) < 0.6)
    assert.ok(
      Math.abs(g.steps - truth.peaks.length) <= (name === 'forward' ? 1 : 0),
    )
  })
}
