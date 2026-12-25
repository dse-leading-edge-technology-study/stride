import test from 'node:test'
import assert from 'node:assert/strict'
import { Gait } from '../public/gait.js'
import { Tracker } from '../public/tracker.js'

function pose(lift = 0, x = 0.5) {
  const p = Array.from({ length: 33 }, () => ({ x, y: 0.2, visibility: 0.97 }))
  for (const i of [23, 24]) p[i].y = 0.5
  for (const i of [25, 26]) p[i].y = 0.7
  for (const i of [27, 28]) p[i].y = 0.9
  p[lift > 0 ? 27 : 28].y -= Math.abs(lift) * 0.4
  return p
}
test('first step is immediate, next foot sets cadence, neutral stops', () => {
  const g = new Gait()
  assert.equal(g.sample(pose(), 0).speed, 0)
  const r = g.sample(pose(0.16), 0.1)
  assert.ok(r.provisional && r.speed > 0)
  g.sample(pose(0.15), 0.4)
  g.sample(pose(), 0.5)
  const next = g.sample(pose(-0.16), 0.6)
  assert.equal(next.provisional, false)
  assert.ok(Math.abs(next.speed - 1.4) < 0.001)
  assert.equal(next.steps, 2)
  assert.equal(g.sample(pose(), 0.9).state, 'walking')
  assert.equal(g.sample(pose(), 1.15).state, 'idle')
})
test('holding one leg up cannot repeatedly restart the stream', () => {
  const g = new Gait()
  for (let i = 0; i < 100; i++) g.sample(pose(0.16), i / 30)
  assert.equal(g.steps, 1)
  assert.equal(g.cadence, 0)
})
test('lost landmarks or unreliable ankles zero the output immediately', () => {
  const clipped = pose()
  clipped[27].y = 1.1
  const hidden = pose()
  hidden[27].visibility = 0.2
  for (const broken of [null, clipped, hidden]) {
    const g = new Gait()
    g.sample(pose(0.18), 0)
    assert.equal(g.sample(broken, 0.1).state, 'lost')
    assert.equal(g.cadence, 0)
  }
})
test('sway and subthreshold fluctuations do not start', () => {
  const g = new Gait()
  for (let i = 0; i < 90; i++)
    assert.equal(g.sample(pose(0.016 * Math.sin(i)), i / 30).speed, 0)
})
test('identity follows position across order changes and a lock never jumps to the other person', () => {
  const tr = new Tracker()
  const { target } = tr.update([pose(0, 0.3), pose(0, 0.75)], 0)
  tr.select(target.id)
  assert.equal(tr.update([pose(0, 0.75), pose(0, 0.32)], 0.2).target.x, 0.32)
  assert.equal(tr.update([pose(0, 0.75)], 0.3).target, undefined)
  assert.equal(tr.update([pose(0, 0.32), pose(0, 0.75)], 1.5).target, undefined)
})

test('known raised ankle briefly occluded does not add a second step', () => {
  const g = new Gait()
  g.sample(pose(), 0)
  g.sample(pose(0.18), 0.1)
  g.sample(pose(), 0.4)
  g.sample(pose(-0.18), 0.6)
  const partial = pose(-0.18)
  partial[28].visibility = 0.37
  const held = g.sample(partial, 0.77)
  assert.equal(held.state, 'walking')
  assert.equal(held.held, true)
  assert.equal(held.steps, 2)
  assert.equal(g.sample(partial, 0.87).speed, 0)
})
test('complete disappearance immediately cancels cadence even during an occlusion', () => {
  const g = new Gait()
  g.sample(pose(), 0)
  g.sample(pose(0.18), 0.1)
  g.sample(pose(), 0.4)
  g.sample(pose(-0.18), 0.6)
  assert.equal(g.sample(null, 0.67).speed, 0)
})
test('slow alternating lifts survive a quarter second of double support', () => {
  const g = new Gait()
  g.sample(pose(), 0)
  g.sample(pose(0.18), 0.12)
  g.sample(pose(0.18), 0.38)
  g.sample(pose(), 0.55)
  assert.equal(g.sample(pose(), 0.81).state, 'walking')
  assert.equal(g.sample(pose(-0.18), 0.9).steps, 2)
  g.sample(pose(-0.18), 1.2)
  g.sample(pose(), 1.4)
  assert.equal(g.sample(pose(), 1.79).speed, 0)
})

test('a gap invalidates cadence and keeps the same track’s count until rewind', () => {
  const g = new Gait()
  g.sample(pose(), 0)
  g.sample(pose(0.22), 0.12)
  g.sample(pose(), 0.48)
  assert.equal(g.sample(pose(-0.20), 0.64).steps, 2)
  const quiet = g.sample(pose(), 1.15)
  assert.equal(quiet.speed, 0)
  assert.equal(quiet.steps, 2)
  assert.equal(g.sample(pose(0.16), 1.25).steps, 3)
  assert.equal(g.sample(pose(), 0).steps, 0)
})
