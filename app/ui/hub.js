const icons = {
 home:'M3 4h7v7H3z M14 4h7v7h-7z M3 15h7v6H3z M14 15h7v6h-7z',
 drivers:'M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5',
 audio:'M3 17v-5a9 9 0 0 1 18 0v5M3 13h4v7H5q-2 0-2-3M21 13h-4v7h2q2 0 2-3',
 sync:'M4 10a8 8 0 0 1 14-4l2 3m0-5v5h-5M20 14a8 8 0 0 1-14 4l-2-3m0 5v-5h5',
 lighting:'M9 21h6m-6-4c0-4-4-4-4-9a7 7 0 0 1 14 0c0 5-4 5-4 9z',
 magnetic:'M3 5h18v14H3zM7 10h.1m5 0h.1m5 0h.1M8 15h8',
 mouse:'M5 10a7 7 0 0 1 14 0v5a7 7 0 0 1-14 0zM12 3v7',
 macros:'M5 3v12q0 4 4 4h10M5 9h10m-3-3 3 3-3 3m4 4 3 3-3 3',
 overview:'M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20M12 11v6m0-10v.3',
 settings:'M3 7h5m4 0h9M3 17h10m4 0h4M8 5h4v4H8zm5 10h4v4h-4z',
 test:'M2 12h5l3-9 4 18 3-9h5'
}
for(const b of $$('.nav-item')) {
  b.querySelector('span')?.remove()
  b.insertAdjacentHTML('afterbegin','<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+icons[b.dataset.tab]+'"/></svg>')
}
function themeLabel(){
  $('#theme').textContent=document.documentElement.dataset.theme==='dark'?'Gündüz rejimi':'Gecə rejimi'
}
$('#theme').onclick=()=>{
  localStorage.theme=document.documentElement.dataset.theme==='dark'?'light':'dark'
  document.documentElement.dataset.theme=localStorage.theme
  themeLabel()
}
themeLabel()

function part(tag,text,cls=''){
  const el=document.createElement(tag)
  el.className=cls
  el.textContent=text
  return el
}
function action(label,run){
  const b=part('button',label,'btn small')
  b.onclick=run
  return b
}
const fold=s=>s.toLowerCase().replace(/[^a-z0-9]/g,'')
let drivers=[]
const saved=new Set(JSON.parse(localStorage.savedDrivers||'[]'))
function browse(model=''){
  showTab('drivers')
  $('#query').value=model
  $('#kind').value=$('#type').value=''
  renderDrivers()
  $('#query').focus()
}
$('#browse').onclick=()=>browse()
function renderDrivers(){
  const q=fold($('#query').value), type=$('#type').value, kind=$('#kind').value
  const root=$('#results')
  root.replaceChildren()
  const matches=drivers.filter(d=>(!type||type===d.type) && d.search.includes(q) &&
    (!kind || (kind==='saved'?saved.has(d.key):d.kind===kind)))
  matches.sort((a,b)=>Number(saved.has(b.key))-Number(saved.has(a.key)) || b.kind.localeCompare(a.kind) || a.name.localeCompare(b.name, 'en',{numeric:true}))
  $('#total').textContent=matches.length+' nəticə'
  if(!matches.length) root.append(part('p',kind==='saved'?'Seçilmiş sürücü tapılmadı':'Uyğun sürücü tapılmadı. Model nömrəsini yoxlayın.'))
  for(const d of matches){
    const web=d.kind==='web'
    const row=part('div','','entry')
    const body=part('div','','entryText')
    body.append(part('strong',d.name),part('small',web?'Veb panel · '+new URL(d.url).hostname:'Arxiv · '+(d.size/1048576).toFixed(1)+' MB'))
    const pin=action(saved.has(d.key)?'★':'☆',()=>{
      if(saved.has(d.key)) saved.delete(d.key)
      else saved.add(d.key)
      localStorage.savedDrivers=JSON.stringify([...saved])
      renderDrivers()
    })
    pin.className='pin'
    pin.title=saved.has(d.key)?'Seçilmişlərdən çıxar':'Seçilmişlərə əlavə et'
    pin.setAttribute('aria-label',pin.title+' · '+d.name)
    const open=action(web?'Paneli aç':'Endir',async()=>{
      try { await rpc('openDriver',{index:d.index}) }
      catch(e){toast(e.message,'err')}
    })
    open.title=d.url
    row.append(pin,body,open)
    root.append(row)
  }
}
for(const id of ['#type','#kind','#query']) $(id).oninput=renderDrivers
fetch('drivers.json').then(r=>r.json()).then(rows=>{
  drivers=rows.map((d,index)=>({...d,index,search:fold(d.name),key:d.name+'|'+d.url}))
  renderDrivers()
}).catch(()=>$('#total').textContent='Kataloq açılmadı')
const modelHints=fetch('models.json').then(r=>r.json()).catch(()=>({}))
async function scanDevices(){
  const root=$('#found')
  try {
    const [rows,hints]=await Promise.all([rpc('devices'),modelHints])
    root.replaceChildren()
    if(!rows.length) root.append(part('p','HID cihazı tapılmadı'))
    for(const d of rows){
      const row=part('div','','entry')
      const tab={'0C45:8033':'magnetic','A8A5:2255':'mouse'}[d.key]
      const model=(d.name||'').match(/(?:AKP?|AJ|MK|AH[MW]|ALUX|T|NK|NJ)\d{2,4}/i)?.[0]||''
      const choices=hints[d.key]||[]
      const label=part('span',d.name||d.maker||'HID','entryText')
      if(!tab && choices.length) label.append(part('small','Mümkün model · '+choices.join(' / ')))
      row.append(part('kbd',d.key),label,
        action(tab?'Tənzimlə':'Sürücü tap',()=>tab?showTab(tab):browse(model || (choices.length===1?choices[0]:''))))
      root.append(row)
    }
  } catch(e){root.textContent=e.message}
}
$('#scan').onclick=scanDevices
scanDevices()

async function readAudio(){
  const root=$('#endpoints')
  try {
    const rows=await rpc('audio')
    root.replaceChildren()
    if(!rows.length) root.append(part('p','Aktiv səs cihazı tapılmadı'))
    for(const d of rows){
      const box=part('div','','card endpoint')
      const range=part('input','')
      range.type='range'
      range.setAttribute('aria-label',d.name)
      range.value=d.level
      const label=part('output',d.level+'%')
      range.oninput=()=>label.textContent=range.value+'%'
      const update=async params=>{
        try { await rpc('audioSet',{id:d.id,...params}) }
        catch(e){toast(e.message,'err')}
        await readAudio()
      }
      range.onchange=()=>update({level:Number(range.value)})
      const mute=action(d.mute?'Səsi aç':'Susdur',()=>update({mute:!d.mute}))
      const row=part('div','','heading')
      row.append(range,label,mute)
      box.append(part('small',d.flow?'Mikrofon':'Səs çıxışı'),part('h3',d.name),row)
      root.append(box)
    }
  }catch(e){root.textContent=e.message}
}
$('#reloadAudio').onclick=readAudio
if(location.hash==='#audio')readAudio()
for(const color of ['#ee1c25','#fa8832','#edbb39','#25b986','#418be3','#976de2']){
  const bar=part('i','')
  bar.style.background=color
  $('.spectrum').append(bar)
}


async function readInputs(){
  const root=$('#inputs')
  try {
    const current=await rpc('inputs')
    root.replaceChildren()
    for(const [field,title,min,max] of [
      ['pointer','Kursor sürəti',1,20],
      ['repeat','Düymənin təkrar sürəti',0,31],
      ['delay','İlk təkrara qədər vaxt',0,3]
    ]){
      const row=part('div','','inputRow')
      const range=part('input','')
      range.type='range'
      range.min=min
      range.max=max
      range.value=current[field]
      range.setAttribute('aria-label',title)
      const amount=part('output','')
      const apply=action('Tətbiq et',async()=>{
        apply.disabled=true
        try{
          const next=await rpc('inputSet',{field,value:Number(range.value)})
          current[field]=next[field]
          range.value=next[field]
          toast('Windows ayarı saxlanıldı','ok')
        }catch(e){toast(e.message,'err')}
        range.oninput()
      })
      range.oninput=()=>{
        amount.textContent=field==='delay'?((1+Number(range.value))*250)+' ms':range.value+' / '+max
        apply.disabled=Number(range.value)===current[field]
      }
      range.oninput()
      row.append(part('span',title),range,amount,apply)
      root.append(row)
    }
  }catch(e){root.textContent=e.message}
}
readInputs()

