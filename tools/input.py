"""Camera-path and local file integration checks using Chromium's virtual webcam."""
import json,shutil,subprocess,tempfile,pathlib
from playwright.sync_api import sync_playwright
with tempfile.TemporaryDirectory() as tmp,sync_playwright() as p:
 cam=pathlib.Path(tmp)/'test.y4m'
 subprocess.run(['ffmpeg','-loglevel','error','-i','public/demo.mp4','-vf','scale=640:480','-pix_fmt','yuv420p',str(cam)],check=True)
 b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox','--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream','--use-file-for-fake-video-capture='+str(cam)])
 page=b.new_page(viewport={'width':1360,'height':940})
 errors=[]
 page.on('pageerror',lambda e: errors.append(str(e)))
 page.goto('http://127.0.0.1:3000')
 page.wait_for_function("document.querySelector('#count').textContent==='1'",timeout=8000)
 page.evaluate("""()=>{window.log=[];window.sock=new WebSocket('ws://127.0.0.1:3000/ws');sock.onmessage=e=>log.push(JSON.parse(e.data))}""")
 page.click('[data-mode=camera]')
 page.wait_for_timeout(3350)
 print('camera',page.locator('#notice').text_content(),page.locator('#perf').text_content(),flush=True)
 page.screenshot(path='results/camera.png',full_page=True)
 page.wait_for_timeout(8250)
 page.click('#play')
 page.wait_for_timeout(150)
 rows=page.evaluate("log.filter(x=>x.source==='camera')")
 print('camera events',[(r['state'],r['time']) for i,r in enumerate(rows) if not i or r['state']!=rows[i-1]['state']],flush=True)
 json.dump(rows,open('results/camera-ws.json','w'))
 assert any(r['speed']>0 for r in rows) and rows[-1]['speed']==0
 assert page.evaluate("document.querySelector('video').srcObject===null")
 page.set_input_files('#file','public/pair.mp4')
 page.wait_for_function("document.querySelector('#count').textContent==='2'",timeout=8000)
 page.screenshot(path='results/pair.png',full_page=True)
 print('IDs',page.locator('#target').inner_text(),flush=True)
 page.select_option('#target',index=2)
 page.click('#play')
 page.wait_for_timeout(2100)
 page.screenshot(path='results/pair-walk.png',full_page=True)
 page.wait_for_timeout(1750)
 page.screenshot(path='results/pair-hidden.png',full_page=True)
 page.click('#play')
 page.locator('#events summary').click()
 with page.expect_download() as download:
    page.click('#csv')
 text=download.value.path().read_text()
 assert 'camera' in text and ',file,' in text and 'walking' in text
 page.click('#clear')
 assert page.locator('tbody tr').count()==0
 assert page.locator('#speed').inner_text()=='0.00'
 page.locator('#param-stride').fill('0.85')
 page.reload()
 assert page.locator('#param-stride').input_value()=='0.85'
 page.click('#reset')
 assert page.locator('#param-stride').input_value()=='0.7'
 page.set_viewport_size({'width':390,'height':844})
 page.wait_for_timeout(1800)
 page.screenshot(path='results/mobile.png',full_page=True)
 assert page.evaluate('document.documentElement.scrollWidth<=innerWidth')
 assert not errors,errors
 print('PASS')
