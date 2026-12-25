import { FilesetResolver, PoseLandmarker } from './vision_bundle.mjs'
export async function load(count = 2) {
  const files = await FilesetResolver.forVisionTasks('/wasm')
  return PoseLandmarker.createFromOptions(files, {
    baseOptions: { modelAssetPath: '/pose.task', delegate: 'CPU' },
    runningMode: 'VIDEO',
    numPoses: count,
    minPoseDetectionConfidence: 0.45,
    minPosePresenceConfidence: 0.45,
    minTrackingConfidence: 0.5,
  })
}
