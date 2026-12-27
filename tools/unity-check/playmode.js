// Start Unity Test Framework in a disposable project, without touching a user's XR scene.
import { execFileSync, spawnSync } from 'node:child_process'
import {
  existsSync,
  mkdirSync,
  mkdtempSync,
  readFileSync,
  realpathSync,
  rmSync,
  writeFileSync,
} from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const here = fileURLToPath(new URL('.', import.meta.url))
const source = resolve(here, '../../unity')
const editorPath = process.argv[2] || process.env.UNITY_EDITOR

function verifyResults(report) {
  const cases = report.match(/<test-case\b[^>]*>/g) || []
  const minimum = { StrideTests: 36, StrideTrackingTests: 6, StrideRigTests: 3, StrideXRTests: 6 }
  for (const [name, count] of Object.entries(minimum)) {
    const found = cases.filter((test) => test.includes('Dse.Stride.Tests.' + name + '.')).length
    if (found < count) throw Error(name + ' のテストが不足しています。' + found + ' / ' + count + ' 件')
  }
  if (!/<test-run\b[^>]*\bresult="Passed"/.test(report) ||
      cases.some((test) => !test.includes('result="Passed"')))
    throw Error('未成功のテストがあります。results.xml を確認してください。')
  return cases.length
}

function run() {
  if (!editorPath || !existsSync(editorPath))
    throw Error('Unity Editor の実行ファイルを引数か UNITY_EDITOR に指定してください。')

  const editor = realpathSync(editorPath)
  const version = execFileSync(editor, ['-version'], { encoding: 'utf8' })
    .match(/\b\d{4}\.\d+\.\d+[abfp]\d+\b/)?.[0]
  if (!version) throw Error('Unity Editor のバージョンを取得できませんでした。')
  const data = resolve(editor, process.platform === 'darwin' ? '../..' : '../Data')
  const framework = join(
    data,
    'Resources/PackageManager/BuiltInPackages/com.unity.test-framework/package.json',
  )
  const testFramework = existsSync(framework)
    ? JSON.parse(readFileSync(framework, 'utf8')).version
    : '1.1.33'

  const results = join(here, 'TestResults')
  mkdirSync(results, { recursive: true })
  const out = mkdtempSync(join(results, version + '-'))
  const xml = join(out, 'results.xml')
  const log = join(out, 'Editor.log')
  const project = mkdtempSync(join(tmpdir(), 'stride-playmode-'))
  console.log('Unity ' + version + ' / Test Framework ' + testFramework)
  console.log('結果とログ  ' + out)
  try {
    for (const dir of ['Assets', 'Packages', 'ProjectSettings'])
      mkdirSync(join(project, dir))
    writeFileSync(
      join(project, 'ProjectSettings/ProjectVersion.txt'),
      'm_EditorVersion: ' + version + '\n',
    )
    const manifest = {
      dependencies: {
        'com.dse.stride': 'file:' + source.replaceAll('\\', '/'),
        'com.unity.test-framework': testFramework,
      },
      testables: ['com.dse.stride'],
    }
    writeFileSync(join(project, 'Packages/manifest.json'), JSON.stringify(manifest, null, 2))
    const run = spawnSync(editor, [
      '-batchmode', '-nographics', '-projectPath', project,
      '-runTests', '-testPlatform', 'PlayMode', '-assemblyNames', 'Dse.Stride.Tests',
      '-testResults', xml, '-logFile', log,
    ], { stdio: 'inherit' })
    if (run.error) throw run.error
    if (!existsSync(xml)) {
      if (existsSync(log) && readFileSync(log, 'utf8').includes('No valid Unity Editor license'))
        throw Error('有効な Unity Editor ライセンスが必要です。Unity Hub のライセンスを確認してください。')
      throw Error('Unity Test Runner が完了しませんでした。Editor.log を確認してください。')
    }

    const passed = verifyResults(readFileSync(xml, 'utf8'))
    if (run.status !== 0) throw Error('Unity が異常終了しました。Editor.log を確認してください。')
    console.log('Play Mode 成功  ' + passed + ' 件')
  } finally {
    rmSync(project, { recursive: true, force: true, maxRetries: 3 })
  }
}

try {
  run()
} catch (error) {
  console.error(error.message)
  process.exitCode = 1
}
