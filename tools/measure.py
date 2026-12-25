from pathlib import Path
import json,sys,shutil
from playwright.sync_api import sync_playwright
Path('results/poses').mkdir(exist_ok=True, parents=True)
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox'])
 page=b.new_page()
 page.on('pageerror',lambda e: print(e))
 page.goto('http://127.0.0.1:3000/pose.js')
 for name in sys.argv[1:]:
    result=page.evaluate("""async name=>{
      const model=await (await import('/pose.js')).load()
      const v=document.createElement('video')
      v.muted=true;v.src='/'+name+'.mp4'
      await new Promise((r,e)=>{v.onloadeddata=r;v.onerror=e})
      const rows=[]
      for(let i=0;i<Math.round(v.duration*30);i++){
        await new Promise(r=>{v.onseeked=r;v.currentTime=(i+.2)/30})
        const t=performance.now()
        let poses=model.detectForVideo(v,i*1000/30).landmarks
        rows.push([i/30,poses,performance.now()-t])
      }
      model.close()
      return rows
    }""",name)
    print(name,len(result),sum(bool(r[1]) for r in result),sum(r[2] for r in result)/len(result),flush=True)
    json.dump(result,open('results/poses/'+name+'.json','w'))
