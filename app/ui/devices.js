// Manual choices are catalog shortcuts, never authority to send HID commands.
const manualKeys=new Set(JSON.parse(localStorage.getItem('ajazz.devices')||'[]'))
const assigned=JSON.parse(localStorage.getItem('ajazz.assignments')||'{}')
let assigning=null
function findFor(device,model){
  browse(model)
  assigning=device.key||null
  if(assigning) {
    $('#targetDevice').textContent=(device.name||device.label||'HID')+' · '+assigning
    $('#targetDevice').hidden=false
    renderDrivers()
  }
}
const categoryNames={keyboard:'Klaviatura',mouse:'Siçan',pad:'İdarəetmə paneli',audio:'Qulaqlıq',kit:'Dəst'}
const nativeTabs={magnetic:'keyboard',lighting:'keyboard',macros:'keyboard',overview:'keyboard',settings:'keyboard',test:'keyboard',mouse:'mouse',sync:'both'}
let attached=[],inventory=[],scanPromise,scanAgain=false,scanTimer
function driverAction(driver){
  const open=action(driver.kind==='web'?'Paneli aç':'Endir',async()=>{
    try{await rpc('openDriver',{index:driver.index})}
    catch(e){toast(e.message,'err')}
  })
  open.title=driver.url
  return open
}
function saveDevice(driver,adding=false){
  if(!adding){
    manualKeys.delete(driver.key)
    for(const key of Object.keys(assigned))if(assigned[key]===driver.key)delete assigned[key]
  }else{
    manualKeys.add(driver.key)
    if(assigning&&inventory.some(d=>d.key===assigning))assigned[assigning]=driver.key
  }
  assigning=null
  $('#targetDevice').hidden=true
  localStorage.setItem('ajazz.assignments',JSON.stringify(assigned))
  localStorage.setItem('ajazz.devices',JSON.stringify([...manualKeys]))
  renderDrivers()
  renderHome()
  showTab('home')
}
function manualRow(d){
  const row=part('div','','entry')
  const title=part('div','','entryText')
  title.append(part('strong',d.name),part('small',d.kind==='web'?'Veb panel':'Arxiv'))
  const remove=action('Siyahıdan çıxar',()=>saveDevice(d))
  remove.classList.add('ghost')
  row.append(title)
  if(d.type==='audio')row.append(action('Səs',()=>showTab('audio')))
  row.append(driverAction(d),remove)
  return row
}
function modelNumber(value){
  return value.toUpperCase().match(/(?:^|[^A-Z0-9])((?:AKP?|AJ|MK|AHM|AHW|ALUX|NKP?|NJ|SK|PIXEL|BLUE|T|AF|QS|MJ)\s*\d{2,4})(?!\d)/)?.[1].replace(/\s/g,'')
}
function identify(d,hints){
  const name=(d.name||'').trim()
  const choices=hints[d.key]||[]
  const brand=/a[ -]?jazz|nacodex/i.test(name+' '+d.maker)
  const model=modelNumber(name)
  const family=model&&drivers.filter(entry=>modelNumber(entry.name)===model)
  // Avoid mistaking unrelated devices with similar prefixes or shared USB IDs for AJAZZ.
  if(!brand&&!choices.length&&!(family?.length&&/^A(K|J|HM|HW|LUX)/.test(model)))return
  const clean=name.replace(/^(?:a[ -]?jazz|nacodex)\s*/i,'').trim()
  const possible=choices.length&&!model
  const query=model||(choices.length===1?choices[0]:'')
  const candidates=family||drivers.filter(entry=>query&&modelNumber(entry.name)===query)
  const exact=candidates.filter(entry=>entry.kind==='web'&&entry.search===fold(clean))
  const type=d.audio?'audio':candidates[0]?.type||(choices.length?'keyboard':null)
  return {
    ...d,type,query,driver:exact.length===1?exact[0]:null,
    label:possible?choices.join(' / '):clean||name||d.maker,
    hint:possible?'Mümkün model':categoryNames[type]||'HID',
    choices:possible?choices:[]
  }
}
function displayCard(device){
  const card=part('article','','pick-card product')
  const kb=device.type==='keyboard'
  const stage=part('div','','studio '+(kb?'keys':'pointer'))
  if(kb||device.type==='mouse'){
    const image=part('img','')
    image.src=kb?'img/panel-keys.svg':'img/panel-mouse.svg'
    image.alt=''
    stage.append(image)
  }else{
    const shape=device.type==='audio'?icons.audio:icons.home
    stage.innerHTML='<svg width="80" height="80" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="#282d34" stroke-width="1.2" stroke-linecap="round"><path d="'+shape+'"/></svg>'
  }
  const body=part('div','','product-info')
  const text=part('div','','identity')
  const name=part('div',device.label,'pick-name')
  name.dir='ltr'
  text.append(name,part('div',device.hint,'pick-sub'))
  const actions=part('div','','device-actions')
  if(device.tab){
    actions.append(action('Tənzimlə',()=>showTab(device.tab)))
  }else{
    if(device.type==='audio')actions.append(action('Səs',()=>showTab('audio')))
    if(device.driver)actions.append(driverAction(device.driver))
    else if(device.choices?.length>1){
      for(const option of device.choices)actions.append(action(option,()=>findFor(device,option)))
    }else actions.append(action('Sürücü tap',()=>findFor(device,device.query)))
  }
  body.append(text,actions)
  card.append(stage,body)
  if(actions.children.length===1){
    actions.firstElementChild.classList.add('configure')
    card.onclick=e=>{if(!e.target.closest('button'))actions.firstElementChild.click()}
  }else card.style.cursor='default'
  return card
}
function renderHome(){
  const manual=drivers.filter(d=>manualKeys.has(d.key))
  const cards=[...attached]
  for(const row of inventory){
    const saved=manual.find(d=>d.key===assigned[row.key])
    if(!saved)continue
    const index=cards.findIndex(d=>d.key===row.key)
    if(index>=0&&cards[index].tab)continue
    // A user-selected match is only a shortcut to the exact catalog entry.
    const choice={...row,label:saved.name,type:saved.type,hint:'Əl ilə seçilib',driver:saved}
    if(index<0)cards.push(choice)
    else cards[index]=choice
  }
  $('#manual').hidden=!manual.length
  $('#manualList').replaceChildren(...manual.map(manualRow))
  $('#connected').replaceChildren(...cards.map(displayCard))
  $('#connected').hidden=!cards.length
  $('#welcome').hidden=!!(attached.length||manual.length)
  $('#browse').hidden=!$('#welcome').hidden
  const native=new Set(attached.filter(d=>d.tab).map(d=>d.type))
  $('#devCard').hidden=!native.has('keyboard')
  $('#msCard').hidden=!native.has('mouse')
  $('#btnReconnect').hidden=!native.size
  $('#pair').hidden=native.size!==2
  for(const [tab,need] of Object.entries(nativeTabs)){
    const button=$('.nav-item[data-tab="'+tab+'"]')
    button.hidden=need==='both'?native.size!==2:!native.has(need)
    if(button.hidden&&button.classList.contains('active'))showTab('home')
  }
  const root=$('#found')
  root.replaceChildren()
  if(!inventory.length)root.append(part('p','HID cihazı tapılmadı'))
  for(const d of inventory){
    const row=part('div','','entry')
    const known=attached.find(x=>x.key===d.key)
    row.append(part('kbd',d.key),part('span',d.name||d.maker||'HID','entryText'),
      known?.tab?action('Tənzimlə',()=>showTab(known.tab)):action('Sürücü tap',()=>findFor(d,known?.query||'')))
    root.append(row)
  }
}
async function discover(reconnect){
  const [rows,hints,status,audio]=await Promise.all([
    rpc('devices'),modelHints,refreshStatus(),rpc('audio').catch(()=>[])
  ])
  if(!status)throw Error('HID')
  inventory=rows
  const found=[]
  if(status.keyboard)found.push({key:status.keyboard.key,label:'AK820 Max Ultra',type:'keyboard',tab:'magnetic',hint:'Maqnit klaviatura'})
  if(status.mouse)found.push({key:status.mouse.key,label:'AJ139 V2 MC',type:'mouse',tab:'mouse',hint:'Simsiz oyun siçanı'})
  for(const row of rows){
    if(found.some(d=>d.key===row.key))continue
    const device=identify(row,hints)
    if(device)found.push(device)
  }
  for(const endpoint of audio){
    const model=modelNumber(endpoint.name)
    if(!/a[ -]?jazz/i.test(endpoint.name)&&!drivers.some(d=>d.type==='audio'&&model&&modelNumber(d.name)===model))continue
    if(found.some(d=>d.type==='audio'&&d.query===(model||'')))continue
    const device=identify({name:model||'AJAZZ',maker:'AJAZZ',audio:true},hints)
    if(device)found.push(device)
  }
  const previous=attached
  attached=found
  $('#scanState').hidden=true
  renderHome()
  if((!status.keyboard||reconnect)&&(S.connected||previous.some(d=>d.tab==='magnetic'))){
    stopLive()
    S.connected=false
    S.keys=[]; S.keyBase=null; S.axisRT=[]; S.selected=null; S.macrosLoaded=false; S.macros=[]
    await rpc('disconnect')
  }
  if((!status.mouse||reconnect)&&(S.mouse.connected||previous.some(d=>d.tab==='mouse'))){
    S.mouse.connected=false
    await rpc('mouseDisconnect')
  }
  if(status.keyboard&&!S.connected)await connectAndLoad()
  if(status.mouse&&!S.mouse.connected)await mouseConnectAndLoad()
}
async function scanDevices(reconnect=false){
  if(scanPromise){scanAgain=true;return scanPromise}
  $('#scan').disabled=true
  $('#btnReconnect').disabled=true
  scanPromise=discover(reconnect).catch(()=>{
    $('#scanState').textContent='Axtarış alınmadı. Yenidən yoxla.'
    $('#scanState').hidden=false
    renderHome()
  })
  await scanPromise
  scanPromise=null
  $('#scan').disabled=false
  $('#btnReconnect').disabled=false
  if(scanAgain){scanAgain=false;return scanDevices()}
}
$('#allModels').onclick=()=>browse()
$('#lookup').onsubmit=e=>{e.preventDefault();browse($('#homeQuery').value.trim())}
$('#scan').onclick=()=>scanDevices()
$('#systemRefresh').onclick=()=>{scanDevices();readInputs()}
$('#btnReconnect').onclick=()=>scanDevices(true)
function scheduleDiscovery(){
  clearTimeout(scanTimer)
  scanTimer=setTimeout(()=>scanDevices(),650)
}
Promise.all([appReady,catalogReady,modelHints]).then(async()=>{
  if(drivers.length)renderDrivers()
  window.chrome.webview.addEventListener('message',ev=>{
    if(ev.data==='devicesChanged')scheduleDiscovery()
  })
  window.addEventListener('focus',scheduleDiscovery)
  await scanDevices()
  if(/^#[a-z]+$/.test(location.hash))showTab(location.hash.slice(1))
})


