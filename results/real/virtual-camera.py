from playwright.sync_api import sync_playwright
import subprocess,shutil,json,pathlib,tempfile
with tempfile.TemporaryDirectory() as d:
 f=pathlib.Path(d)/'in-place.y4m'
 subprocess.run(['ffmpeg','-nostdin','-loglevel','error','-i','in-place.mp4','-an','-vf','scale=960:540','-pix_fmt','yuv420p',str(f)],check=True)
 with sync_playwright() as p:
    b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox','--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream','--use-file-for-fake-video-capture='+str(f)])
    page=b.new_page(viewport={'width':1380,'height':980})
    page.goto('http://127.0.0.1:3000/')
    page.wait_for_selector('#socket.ok',timeout=4500)
    page.wait_for_function("document.querySelector('#count').textContent==='1'",timeout=9000)
    page.evaluate("""()=>{window.rows=[];window.v=document.querySelector('video');window.sock=new WebSocket('ws://'+location.host+'/ws');sock.onmessage=e=>{const d=JSON.parse(e.data);if(d.source==='camera')rows.push({...d,video:v.currentTime,received:Date.now(),steps:+document.getElementById('steps').textContent})}}""")
    page.click('[data-mode=camera]')
    page.wait_for_function('v.currentTime>=23',timeout=32000)
    page.screenshot(path='webcam.png',full_page=True)
    page.wait_for_function('v.currentTime>=37.35',timeout=21000)
    rows=page.evaluate('rows')
    page.click('#play')
    page.wait_for_timeout(180)
    assert page.evaluate("v.srcObject===null && rows.at(-1).speed===0")
    print(len(rows),[(r['state'],round(r['video'],3),r['steps']) for i,r in enumerate(rows) if not i or r['state']!=rows[i-1]['state']])
    json.dump(rows,open('webcam.json','w'))
