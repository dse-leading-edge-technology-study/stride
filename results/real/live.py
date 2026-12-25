from playwright.sync_api import sync_playwright
import json, sys, shutil, os, pathlib
port=os.environ.get("PORT","3000")
out=pathlib.Path(os.environ.get('OUT','trial1'))
out.mkdir(exist_ok=True)
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox','--autoplay-policy=no-user-gesture-required'])
 page=b.new_page(viewport={'width':1420,'height':1020})
 page.on('pageerror',lambda e:print('ERROR',e,flush=True))
 page.goto('http://127.0.0.1:'+port+'/')
 page.wait_for_selector('#socket.ok',timeout=5000)
 page.evaluate("""()=>{window.rows=[];window.v=document.querySelector('video');window.sock=new WebSocket('ws://'+location.host+'/ws');sock.onmessage=e=>{const d=JSON.parse(e.data);rows.push({...d,video:v.currentTime,received:Date.now(),steps:+document.getElementById('steps').textContent,conf:document.querySelector('meter').value,lift:document.getElementById('lift').textContent,pose:document.getElementById('pose').textContent})}}""")
 for name in sys.argv[1:]:
    page.set_input_files('#file',name+'.mp4')
    page.wait_for_function("v.readyState>1&&document.getElementById('perf').textContent.indexOf('ms')>=0",timeout=9500)
    print(name,page.locator('#notice').text_content(),page.locator('#perf').text_content(),flush=True)
    page.evaluate('rows=[]')
    page.click('#play')
    goals={'in-place':[8,17.2,28.2,37.2],'forward':[18,34.2],'frog':[16,31.8]}.get(name,[2,6])
    for mark in goals:
      if page.evaluate('v.duration')>mark:
       page.wait_for_function('v.currentTime>='+str(mark),timeout=45000)
       page.screenshot(path=out/(name+'-'+str(mark)+'.png'),full_page=True)
    page.wait_for_function('v.ended',timeout=65000)
    page.wait_for_timeout(200)
    rows=page.evaluate('rows')
    json.dump(rows,open(out/(name+'-ws.json'),'w'),ensure_ascii=False)
    print(name,len(rows),[(r['state'],round(r['video'],3),r['steps']) for i,r in enumerate(rows) if not i or r['state']!=rows[i-1]['state']][:40],flush=True)
