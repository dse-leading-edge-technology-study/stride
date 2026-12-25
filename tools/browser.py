import shutil,sys,json
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox','--autoplay-policy=no-user-gesture-required'])
 page=b.new_page(viewport={'width':1400,'height':980})
 page.on('pageerror',lambda e: print('ERROR',e,flush=True))
 page.on('console',lambda m: print(m.text[:200],flush=True) if m.type=='error' else None)
 page.goto('http://127.0.0.1:3000')
 page.evaluate("""()=>{window.log=[];window.sock=new WebSocket('ws://127.0.0.1:3000/ws');sock.onmessage=e=>log.push({...JSON.parse(e.data),video:document.querySelector('video').currentTime,received:Date.now()})}""")
 for name in sys.argv[1:] or ['demo']:
    page.select_option('#clips',name)
    page.wait_for_timeout(1600)
    print(page.locator('#notice').text_content(),page.locator('#perf').text_content(),flush=True)
    page.evaluate('log=[]')
    page.click('#play')
    page.wait_for_timeout(3660)
    page.screenshot(path='results/'+name+'-ui.png',full_page=True)
    page.wait_for_timeout(8800)
    rows=page.evaluate('log')
    json.dump(rows,open('results/'+name+'-ws.json','w'))
    print(name,len(rows),[(r['state'],round(r['video'],3),r.get('time')) for i,r in enumerate(rows) if not i or r['state']!=rows[i-1]['state']],flush=True)
