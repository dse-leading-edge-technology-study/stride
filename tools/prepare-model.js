// Download the version validated with Stride only when it is absent.
import { createHash } from 'node:crypto'
import { readFile, writeFile } from 'node:fs/promises'
import http from 'node:http'

const model = new URL('../public/pose.task', import.meta.url)
const url =
  'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task'
const expected =
  '59929e1d1ee95287735ddd833b19cf4ac46d29bc7afddbbf6753c459690d574a'
function verify(bytes) {
  if (createHash('sha256').update(bytes).digest('hex') !== expected) {
    throw new Error(
      'モデルが検証済みの版と異なります。public/pose.task を退避してから再実行してください。',
    )
  }
}

try {
  verify(await readFile(model))
} catch (error) {
  if (error.code !== 'ENOENT') throw error
  console.log('Pose Landmarker Lite を取得します。', url)
  http.setGlobalProxyFromEnv?.()
  const response = await fetch(url, { signal: AbortSignal.timeout(90000) })
  if (!response.ok)
    throw new Error('モデルの取得に失敗しました。HTTP ' + response.status)
  const bytes = Buffer.from(await response.arrayBuffer())
  verify(bytes)
  await writeFile(model, bytes, { flag: 'wx' })
}
