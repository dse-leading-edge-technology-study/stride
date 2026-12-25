let model
onmessage = async ({ data: { bitmap, time } }) => {
  try {
    if (!bitmap) {
      model = await (await import('./pose.js')).load()
      postMessage({ ready: true })
    } else {
      const poses = model.detectForVideo(bitmap, time).landmarks
      postMessage({ poses, time })
    }
  } catch (error) {
    postMessage({ error: String(error) })
  } finally {
    bitmap?.close()
  }
}
