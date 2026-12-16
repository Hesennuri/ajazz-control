(() => {
  const languages=['en','tr','zh','hi','es','ar','fr']
  const select=document.getElementById('language')
  const source=new WeakMap()
  const attributes=['placeholder','title','aria-label','label']
  const normalize=text=>text.trim().replace(/\s+/g,' ')
  const aliases={
    'Makrolar üçün klaviatura qoşulmalıdır':'Əvvəlcə klaviaturanı qoşun',
    'Profil seçin':'Əvvəlcə profil seçin',
    'Klaviatura qoşulmayıb':'Klaviatura tapılmadı','Siçan qoşulmayıb':'Siçan tapılmadı',
    'İşıqlar söndürüldü.':'İşıqlar söndürüldü',
    'Siçan məlumatı yeniləndi':'Yeniləndi','Bütün düymələr yeniləndi':'Yeniləndi',
    'Klaviatura rəngi tətbiq olundu; siçan rejimi yeniləndi (rəng firmware ilə sabitdir).':'Tətbiq olundu',
    'Senkron rəng tətbiq olundu':'Tətbiq olundu',
    'Left click':'Sol klik','Right click':'Sağ klik','Middle click':'Orta klik'
  }
  let column
  function word(key){
    const row=uiStrings[aliases[key]||key]
    return Array.isArray(row)?row[column]:key
  }
  function translate(raw){
    if(column<0) return raw
    const key=normalize(raw)
    if(!key) return raw
    let result=word(key)
    if(result===key && !Object.hasOwn(uiStrings,key)){
      // Only translate fixed labels in parameterized messages. Preserve files, names and IDs.
      result=key
        .replace(/^(Profil|Slot|Düymə|pillə) (?=\d)/,(_,k)=>word(k)+' ')
        .replace(/^(\d+) nəticə$/,(_,n)=>n+' '+word('nəticə'))
        .replace(/^(Cari rejim|İşləyir|Profil yazıldı|Profil yükləndi|Profil silindi|Animasiya başladı): (.*)$/,(_,k,v)=>word(k)+': '+(k.startsWith('Profil')?v:word(v)))
        .replace(/^(Veb panel|Arxiv|Mümkün model|Seçilmişlərdən çıxar|Seçilmişlərə əlavə et) · /,(_,k)=>word(k)+' · ')
        .replace(/ seçildi$/, ' '+word('seçildi'))
        .replace(/ yeniləndi$/, ' · '+word('Yeniləndi'))
        .replace(/ simvol dəstəklənmir$/, ' '+word('simvol dəstəklənmir'))
        .replace(/^Makro cihaza yazıldı \(slot /,word('Makro cihaza yazıldı')+' ('+word('Slot')+' ')
        .replace(/^Siçan — /,word('Siçan')+' — ')
        .replace(/^(Xüsusi) \(/,word('Xüsusi')+' (')
        .replace(/(\d+%) (\(şarj olunur\))$/,(_,n,k)=>n+' '+word(k))
        .replace('DPI (pillə ','DPI ('+word('pillə')+' ')
        .replace(/ (boş|addım|zavod parametrləri|təsadüfi basmalar azalır|ən yumşaq rejim|tam RT, çox həssas|kadrlar USB ilə göndərilir \(~7 fps\))$/,(_,k)=>' '+word(k))
        .replace('· digər ','· '+word('digər')+' ')
      if(key.endsWith(' tətbiq olundu'))result=word('Tətbiq olundu')
      if(key.startsWith('Qismən tətbiq olundu —')) result=key.split(' — ').map(s=>s.split(' · ').map(word).join(' · ')).join(' — ')
    }
    return result===key?raw:raw.replace(/\S[\s\S]*\S|\S/,()=>result)
  }
  function localize(node){
    const text=node.nodeType===Node.TEXT_NODE
    const el=text?node.parentElement:node
    if(!el || el.nodeType!==1 || el.closest('script,style,svg,#language option,.keyboard,#profilesPath,#results strong,#found .entryText:not(:has(small)),#endpoints h3'))return
    if(el.closest('#profileFiles') && el.value)return
    if(text){
      const raw=source.get(node)??node.data
      const value=translate(raw)
      if(value!==node.data){source.set(node,raw);node.data=value}
      return
    }
    for(const key of attributes){
      if(!el.hasAttribute(key)) continue
      const fields=source.get(el)||{}
      const raw=fields[key]??el.getAttribute(key)
      const next=translate(raw)
      if(next!==el.getAttribute(key)){
        fields[key]=raw
        source.set(el,fields)
        el.setAttribute(key,next)
      }
    }
    for(const child of el.childNodes)localize(child)
  }
  // Render live HID updates in the current language without reloading the bridge.
  const observer=new MutationObserver(records=>{
    if(column<0)return
    for(const record of records)
      for(const node of record.addedNodes)if(node.isConnected)localize(node)
  })
  function apply(lang){
    if(!languages.includes(lang))lang='az'
    column=languages.indexOf(lang)
    select.value=lang
    document.documentElement.lang=lang
    document.documentElement.dir=lang==='ar'?'rtl':'ltr'
    localize(document.body)
  }
  select.addEventListener('change',()=>{
    localStorage.setItem('ajazz.language',select.value)
    apply(select.value)
  })
  apply(localStorage.getItem('ajazz.language'))
  observer.observe(document.body,{subtree:true,childList:true})
})()

