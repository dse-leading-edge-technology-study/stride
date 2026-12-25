from playwright.sync_api import sync_playwright
import shutil
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--no-sandbox'])
 page=b.new_page()
 page.add_init_script("""(()=>{
 const post=Worker.prototype.postMessage
 window.stall=false
 Worker.prototype.postMessage=function(payload,transfer){
   if (window.stall && payload.bitmap) {
     window.stall=false;setTimeout(()=>post.call(this,payload,transfer),452);return
   }
   return post.call(this,payload,transfer)
 }
 })()""")
 page.goto('http://127.0.0.1:3000')
 page.wait_for_selector('#socket.ok')
 page.set_input_files('#file','in-place.mp4')
 page.wait_for_function("document.querySelector('#count').textContent==='1'")
 page.locator('#seek').fill('9')
 page.click('#play')
 page.wait_for_function("+document.querySelector('#steps').textContent>=3",timeout=5500)
 old=page.locator('#steps').text_content()
 page.evaluate('stall=true')
 page.wait_for_selector('#state.lost',timeout=2100)
 assert page.locator('#speed').text_content()=='0.00'
 assert int(page.locator('#steps').text_content())>=int(old)
 print('timeout',old,page.locator('#steps').text_content())
 page.wait_for_selector('#state.walking',timeout=2600)
 resumed=page.locator('#steps').text_content()
 print('resumed',resumed)
 assert int(resumed)>=int(old)
