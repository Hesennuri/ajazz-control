const {chromium}=require('playwright'),assert=require('node:assert')
require('fs').mkdirSync('.work',{recursive:true})
;(async()=>{
const browser=await chromium.launch({channel:'msedge',headless:true})
try{
const p=await browser.newPage({viewport:{width:1150,height:712},deviceScaleFactor:0.8})
let errors=[]
p.on('pageerror',e=>{console.error(e);errors.push(e)})
await p.route('https://app.local/**',r=>r.fulfill({path:'app/ui/'+new URL(r.request().url()).pathname.slice(1)}))
await p.addInitScript(()=>{
 const handlers=[]
 window.notifyDevices=()=>handlers.forEach(cb=>cb({data:'devicesChanged'}))
 window.rows=[{key:'1234:9999',name:'Generic HID'}]
 window.chrome.webview={addEventListener:(type,cb)=>handlers.push(cb),postMessage:({id,method,params})=>{
 let result=({inputs:{pointer:10,repeat:31,delay:1},status:{keyboard:window.rows.find(d=>d.key==='0C45:8033'),mouse:window.rows.find(d=>d.key==='A8A5:2255')},devices:window.rows,audio:[{name:'Test',id:'1',level:32,mute:false}]})[method]||[]
 if(method==='openDriver')window.requested=params.index
 setTimeout(()=>handlers.forEach(cb=>cb({data:{id,result,ok:true}})),0)
 }}
})
await p.goto('https://app.local/index.html')
p.setDefaultTimeout(4500)
await p.waitForSelector('#welcome')
assert.equal(await p.locator('#connected .product').count(),0)
assert.equal(await p.locator('[data-tab=mouse]').isVisible(),false)
assert.equal(await p.locator('[data-tab=sync]').isVisible(),false)
await p.waitForTimeout(250)
await p.screenshot({path:'.work/first-start.png'})
await p.fill('#homeQuery','AJ159 PRO')
await p.press('#homeQuery','Enter')
assert.equal(await p.inputValue('#query'),'AJ159 PRO')
await p.locator('#results .entry').filter({hasText:/^☆AJ159 PRO/}).first().getByRole('button',{name:'Əlavə et',exact:true}).click()
await p.waitForSelector('#manualList .entry')
assert.equal(await p.evaluate(()=>window.requested),undefined)
await p.reload()
await p.waitForSelector('#manualList .entry')
await p.click('#manualList .ghost')
await p.waitForSelector('#welcome')
async function connect(rows){
  await p.evaluate(rows=>{window.rows=rows;window.notifyDevices()},rows)
}
await connect([{key:'1234:1111',name:'AJAZZ AJ159 PRO'},{key:'0C45:8029',name:'AJAZZ AK980'}])
await p.waitForSelector('#connected .product:nth-child(2)')
await p.waitForTimeout(250)
await p.screenshot({path:'.work/other-models.png'})
assert.equal(await p.locator('#connected').innerText().then(s=>/AK820|AJ139/.test(s)),false)
await p.locator('#connected .product').first().click()
assert.equal(await p.evaluate(()=>drivers[window.requested].name),'AJ159 PRO')
await p.locator('#connected .product').last().click()
assert.equal(await p.inputValue('#query'),'AK980')
await p.locator('#results .entry').first().getByRole('button',{name:'Əlavə et',exact:true}).click()
await p.waitForSelector('#manualList .entry')
assert.equal(await p.locator('#connected .product').last().locator('.pick-sub').textContent(),'Əl ilə seçilib')
await p.reload()
await p.waitForSelector('#manualList .entry')
await connect([{key:'0C45:8029',name:'AJAZZ AK980'}])
await p.waitForSelector('#connected .product')
assert.equal(await p.locator('#connected .pick-sub').textContent(),'Əl ilə seçilib')
await p.click('#manualList .ghost')
assert.equal(await p.locator('#connected .pick-sub').textContent(),'Klaviatura')
await connect([{key:'0C45:8009',name:'USB Keyboard'}])
await p.waitForSelector('#connected .product:only-child button:nth-child(2)')
assert.equal(await p.locator('#connected button').count(),2)
assert.equal(await p.isVisible('[data-tab=magnetic]'),false)
await connect([{key:'0C45:8033',name:'AK820MAX'},{key:'A8A5:2255',name:'AJAZZ 2.4G'}])
await p.waitForSelector('#pair')
await p.waitForTimeout(300)
await p.screenshot({path:'.work/home.png'})
assert.equal(await p.locator('#inputs button:disabled').count(),3)
await p.click('#theme')

await p.evaluate(()=>document.querySelector('#profileName').value='Test 123')
for(const lang of ['en','tr','zh','hi','es','fr','ar','az']){
 await p.selectOption('#language',lang)
 assert.equal(await p.locator('html').getAttribute('dir'),lang==='ar'?'rtl':'ltr')
 const result=await p.evaluate(()=>{
   const nodes=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT)
   const left=new Set()
   while(nodes.nextNode()){
     const n=nodes.currentNode
     if(!n.parentElement.closest('script,style,.keyboard,#language,#results strong') && /[əğıİŞşçöü]/.test(n.data))left.add(n.data.trim())
   }
   return [document.querySelector('h1').textContent,document.querySelector('#total').textContent,[...left].slice(0,25)]
 })
 console.log(lang,...result.slice(0,2))
 if(lang==='en') assert.deepEqual(result[2],[])
 assert.equal(await p.inputValue('#profileName'),'Test 123')
 if(lang==='ar'||lang==='az')await p.screenshot({path:'.work/'+lang+'.png'})
}
await p.selectOption('#language','en')
await p.screenshot({path:'.work/dashboard.png'})
assert.equal(await p.evaluate(()=>Array.from(document.images).every(i=>i.naturalWidth>0)),true)
await p.click('[data-tab="sync"]')
await p.waitForTimeout(300)
await p.screenshot({path:'.work/sync.png'})
await p.click('#syncSwatches .sw:first-child')
assert.equal(await p.textContent('#syncHex'),'#FF2D55')
await p.click('[data-sm="breath"]')
assert.equal(await p.textContent('#syncMouseMode'),'Breathing')
await p.locator('#syncBright').evaluate(el=>{el.value='3';el.dispatchEvent(new Event('input'))})
assert.equal(await p.locator('#syncKeys').evaluate(el=>el.style.opacity),'0.5')
assert.equal(await p.locator('.sync-mouse').evaluate(el=>getComputedStyle(el).filter),'none')
await p.click('[data-tab="home"]')
await p.selectOption('#language','tr')
await p.reload()
await p.waitForFunction(()=>drivers.length>0)
assert.equal(await p.locator('#language').inputValue(),'tr')
await p.selectOption('#language','az')
await p.click('#allModels')
assert.equal(await p.locator('#results .entry').count(),require('../app/ui/drivers.json').length)
await p.fill('#query','AK 980')
await p.waitForTimeout(250)
await p.screenshot({path:'.work/drivers.png'})
await p.locator('.pin').first().click()
await p.selectOption('#kind','saved')
assert.equal(await p.locator('#results .entry').count(),1)
await p.locator('#results .btn').last().click()
assert.equal(await p.evaluate(()=>drivers[window.requested].name.includes('AK980')),true)
await p.reload(); await p.waitForSelector('#welcome');await connect([{key:'0C45:8033',name:'AK820MAX'},{key:'A8A5:2255',name:'AJAZZ 2.4G'}]);await p.waitForSelector('#pair')
assert.equal(await p.locator('html').getAttribute('data-theme'),'dark')
await p.setViewportSize({width:964,height:600})
for(const tab of await p.locator('.nav-item').all()){
 await tab.click()
 console.log(await tab.textContent(),await p.evaluate(()=>[document.querySelector('.main').scrollWidth-document.querySelector('.main').clientWidth,document.querySelector('.sidebar').scrollHeight-document.querySelector('.sidebar').clientHeight]))
}
const backup=await p.evaluate(async()=>{
  const before=rpc, prompt=window.confirm
  const calls=[]
  try{
    S.connected=true
    window.confirm=()=>false
    rpc=async method=>{
      calls.push(method)
      if(method==='readAll')return {axisRT:[{}],keys:[{}],led:{},gameMode:{}}
      return []
    }
    const cancelled=await prepareWrite('keyboard')
    window.confirm=()=>true
    const saved=await prepareWrite('keyboard')
    rpc=async()=>{throw Error('simulated read failure')}
    const failed=await prepareWrite('keyboard')
    return {calls,cancelled,saved,failed}
  }finally{rpc=before;window.confirm=prompt;S.connected=false}
})
assert.deepEqual(backup.calls.slice(0,2),['readAll','profileSave'])
assert.equal(backup.saved,true)
assert.equal(backup.cancelled,false)
assert.equal(backup.failed,false)
await connect([])
await p.waitForSelector('#welcome')
assert.equal(await p.isVisible('#devCard'),false)
assert.equal(await p.isVisible('#msCard'),false)
assert.equal(errors.length,0)
}finally{await browser.close()}
})()






