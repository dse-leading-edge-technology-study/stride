const list = document.querySelector('tbody')
const buffer = new Array(10000)
let total = 0,
  previous = ''
export function record(data, label) {
  buffer[total++ % buffer.length] = [
    Date.now(),
    data.source,
    data.time,
    data.person,
    data.state,
    data.speed,
    data.cadence,
    Number(data.provisional),
    Number(data.held),
  ]
  const key = [
    data.source,
    data.person,
    data.state,
    data.provisional,
    data.held,
  ].join()
  if (key === previous) return
  previous = key
  const row = list.insertRow(0)
  for (const v of [
    data.time.toFixed(3),
    data.person ? 'ID ' + data.person : '—',
    label + (data.held ? ' (保持)' : data.provisional ? ' *' : ''),
    data.speed.toFixed(2),
    Math.round(data.cadence),
  ])
    row.insertCell().textContent = v
  if (list.rows.length > 12) list.deleteRow(-1)
}
document.querySelector('#clear').onclick = () => {
  buffer.fill(null)
  total = 0
  previous = ''
  list.replaceChildren()
}
document.querySelector('#csv').onclick = () => {
  const csv = [
    'timestamp_ms,source,video_s,person,state,speed_m_s,cadence_spm,provisional,held',
  ]
  for (let i = Math.max(0, total - buffer.length); i < total; i++)
    csv.push(buffer[i % buffer.length].join(','))
  const link = document.createElement('a')
  link.download = 'stride-' + Date.now() + '.csv'
  link.href = URL.createObjectURL(
    new Blob([csv.join('\r\n')], { type: 'text/csv' }),
  )
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 2000)
}
