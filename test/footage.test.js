import { test } from 'node:test'
import assert from 'node:assert/strict'
import { footage, reference } from '../tools/footage.js'

// Independent 10 Hz pose replay. One low closing shuffle is easy to miss
// on the forward/back clip. Report actual browser trials separately.
for (const [name, truth] of Object.entries(reference)) {
  test('real footage with hips, knees and ankles: ' + name, () => {
    const transitions = []
    let previous = false,
      steps = 0
    for (const frame of footage(name)) {
      assert.equal(frame.source, 'file')
      const moving = frame.state === 'walking'
      if (moving !== previous) transitions.push(frame.time)
      if (!moving) assert.equal(frame.speed, 0)
      previous = moving
      steps = frame.steps
    }
    assert.equal(transitions.length, 2)
    assert.ok(Math.abs(transitions[0] - truth.first / truth.fps) < 0.35)
    assert.ok(Math.abs(transitions[1] - truth.last / truth.fps) < 0.6)
    assert.ok(
      Math.abs(steps - truth.peaks.length) <= (name === 'forward' ? 1 : 0),
    )
  })
}
