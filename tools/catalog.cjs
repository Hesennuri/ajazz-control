const fs = require('node:fs')
const {execFileSync} = require('node:child_process')
const {gunzipSync} = require('node:zlib')
const base = 'https://www.a-jazz.com/en/'
function read(file, path) {
  const bytes = process.argv.includes('--cached') ? fs.readFileSync('.work/'+file) :
    execFileSync('curl.exe',['-fsSL','--max-time','45','--retry','2',base+path],{maxBuffer:5000000})
  return (bytes[0] === 31 ? gunzipSync(bytes) : bytes).toString()
}
const entries = []
const types = ['mouse','pad','mouse','pad','kit','keyboard','keyboard','audio']
const client = read('site','col.jsp?id=159')
const groups = [...client.matchAll(/"prop3":(\[\{"fileId".*?\}\])/g)]
if(groups.length!==types.length) throw Error('Check AJAZZ categories')
groups.forEach((g,i)=>{
  for(const f of JSON.parse(g[1])) {
    if(!/^\/\/download\.s21i\.co99\.net\/25789609\//.test(f.filePath)) throw Error('Unexpected download host')
    const name=f.fileName.replaceAll('&amp;','&').replace(/_/g,' ').replace(/Tripe mode/ig,'Tri-mode').replace(/\s+/g,' ').trim()
    entries.push({name,type:types[i],kind:'file',size:f.size,url:'https:'+f.filePath})
  }
})
function category(name) {
  if(/^(AKP|NKP|ajazz N1)/i.test(name)) return 'pad'
  return /^(AJ\d|NJ\d|T520)/i.test(name)?'mouse':'keyboard'
}
for(const id of [160,161]) {
  const html=read(id===160?'web160':'hub','h-col-'+id+'.html').split('<body').pop().split('</body>')[0].replace(/<script[^>]*>[\s\S]*?<\/script>/gi,'')
  let url
  for(const m of html.matchAll(/href="(https?:[^"]+)"|【([^】]+)】/g)) {
    if(m[1]) { url=m[1].replace(/^http:/,"https:"); continue }
    if(!url || url.startsWith(base)) throw Error(m[2])
    let name=m[2].replace(/\s+/g,' ').trim()
    if(url.endsWith('/mac')||url.endsWith('/win')) name+=' · '+url.slice(-3)
    if(!entries.some(e=>e.name===name && e.url===url))
      entries.push({name,type:category(name),kind:'web',url})
  }
}
if(entries.length<300) throw Error('Incomplete AJAZZ data')
console.table([...new Set(entries.filter(e=>e.kind==='web').map(e=>e.url))].map(url=>({url,models:entries.filter(e=>e.url===url).map(e=>e.name.split(' ')[0]).join(' ')})))
console.log(entries.length)
fs.writeFileSync('app/ui/drivers.json',JSON.stringify(entries,null,2))

