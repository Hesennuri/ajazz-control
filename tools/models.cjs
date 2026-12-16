const fs=require('fs')
const source=fs.readFileSync(process.argv[2],'utf8')
const hex=n=>Number(n).toString(16).toUpperCase().padStart(4,'0')
const map={}
for(const [,vid,pid,name] of source.matchAll(/vendorId:(\d+),productId:(\d+),supplierName:`ajazz`,name:`([^`]+)`/ig)){
  const model=name.replace(/^AJAZZ /i,'').match(/^(?:AK|SK|ALUX|QS|MJ)\d+/i)?.[0]
  if(!model) continue
  const key=hex(vid)+':'+hex(pid)
  map[key]=[...new Set([...(map[key]||[]),model])]
}
console.log(Object.keys(map).length, map)
fs.writeFileSync('app/ui/models.json',JSON.stringify(map,null,2))
