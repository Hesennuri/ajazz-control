/* =====================================================================
   AJAZZ Control — UI logic
   ===================================================================== */

const LAYOUT = [
  [ {n:'Esc',v:0}, {n:'F1',v:1}, {n:'F2',v:2}, {n:'F3',v:3}, {n:'F4',v:4},
    {n:'F5',v:5}, {n:'F6',v:6}, {n:'F7',v:7}, {n:'F8',v:8}, {n:'F9',v:9},
    {n:'F10',v:10}, {n:'F11',v:11}, {n:'F12',v:12}, {n:'Del',v:106} ],
  [ {n:'` ~',v:16}, {n:'1',v:17}, {n:'2',v:18}, {n:'3',v:19}, {n:'4',v:20},
    {n:'5',v:21}, {n:'6',v:22}, {n:'7',v:23}, {n:'8',v:24}, {n:'9',v:25},
    {n:'0',v:26}, {n:'-',v:27}, {n:'=',v:28}, {n:'Backspace',v:92,w:2},
    {n:'Home',v:104} ],
  [ {n:'Tab',v:32,w:1.5}, {n:'Q',v:33}, {n:'W',v:34}, {n:'E',v:35}, {n:'R',v:36},
    {n:'T',v:37}, {n:'Y',v:38}, {n:'U',v:39}, {n:'I',v:40}, {n:'O',v:41},
    {n:'P',v:42}, {n:'[',v:43}, {n:']',v:44}, {n:'\\',v:60,w:1.5}, {n:'PgUp',v:105} ],
  [ {n:'Caps',v:48,w:1.75}, {n:'A',v:49}, {n:'S',v:50}, {n:'D',v:51}, {n:'F',v:52},
    {n:'G',v:53}, {n:'H',v:54}, {n:'J',v:55}, {n:'K',v:56}, {n:'L',v:57},
    {n:';',v:58}, {n:"'",v:59}, {n:'Enter',v:76,w:2.25}, {n:'PgDn',v:108} ],
  [ {n:'L-Shift',v:64,w:2.25}, {n:'Z',v:65}, {n:'X',v:66}, {n:'C',v:67}, {n:'V',v:68},
    {n:'B',v:69}, {n:'N',v:70}, {n:'M',v:71}, {n:',',v:72}, {n:'.',v:73},
    {n:'/',v:74}, {n:'R-Shift',v:75,w:1.75}, {n:'↑',v:90}, {n:'End',v:107} ],
  [ {n:'L-Ctrl',v:80,w:1.25}, {n:'L-Win',v:81,w:1.25}, {n:'L-Alt',v:82,w:1.25},
    {n:'Space',v:83,w:6.25}, {n:'R-Alt',v:84,w:1.25}, {n:'Fn',v:85,w:1.25},
    {n:'R-Ctrl',v:87,w:1.25}, {n:'←',v:88}, {n:'↓',v:89}, {n:'→',v:91} ]
];

const EFFECTS = [
  { v:1,   n:'Statik' },
  { v:2,   n:'Tək yanma' },
  { v:3,   n:'Tək sönmə' },
  { v:4,   n:'Ulduzlar' },
  { v:5,   n:'Qar' },
  { v:6,   n:'Çiçəklər' },
  { v:7,   n:'Nəfəs' },
  { v:8,   n:'Spektr' },
  { v:9,   n:'Rəng bulağı' },
  { v:10,  n:'Şaquli axın' },
  { v:11,  n:'Dalğa' },
  { v:12,  n:'Dağ yolu' },
  { v:13,  n:'Tətik parıltısı' },
  { v:14,  n:'Ripple' },
  { v:15,  n:'Yayılan dalğa' },
  { v:16,  n:'Axın' },
  { v:17,  n:'Zirvələr' },
  { v:18,  n:'Çiskin' },
  { v:19,  n:'Mekik' },
  { v:128, n:'Fərdi (per-key)' }
];

const KEY_NAME = {};
LAYOUT.forEach(r => r.forEach(k => KEY_NAME[k.v] = k.n));

const S = {
  connected: false,
  info: {}, gameMode: {}, led: {}, triggers: [], axisRT: [],
  keys: [], keyBase: null, strokeBase: null, mode: null,
  selected: null,
  liveTimer: null,
  macros: [], macroSlot: 0, macroNames: {}, macroKeys: null, macrosLoaded: false,
  mouse: { connected: false, info: {}, config: {}, keys: [], catalog: null }
};

/* ------------------------- RPC ------------------------- */
let _rid = 1;
const _pending = new Map();

function rpc(method, params) {
  return new Promise((resolve, reject) => {
    const id = _rid++;
    _pending.set(id, { resolve, reject });
    window.chrome.webview.postMessage({ id, method, params: params || {} });
    setTimeout(() => {
      if (_pending.has(id)) { _pending.delete(id); reject(new Error('timeout: ' + method)); }
    }, 15000);
  });
}

window.chrome.webview.addEventListener('message', ev => {
  const msg = ev.data;
  const p = _pending.get(msg.id);
  if (!p) return;
  _pending.delete(msg.id);
  if (msg.ok) p.resolve(msg.result);
  else p.reject(new Error(msg.error || 'xəta'));
});

/* ------------------------- helpers ------------------------- */
const $ = s => document.querySelector(s);
const $$ = s => Array.from(document.querySelectorAll(s));

let toastTimer = null;
function toast(text, kind) {
  const t = $('#toast');
  t.textContent = text;
  t.className = 'toast show' + (kind ? ' ' + kind : '');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => t.className = 'toast', 2600);
}

function hexToRgb(hex) {
  const m = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(hex);
  if (!m) return { r: 255, g: 255, b: 255 };
  return { r: parseInt(m[1], 16), g: parseInt(m[2], 16), b: parseInt(m[3], 16) };
}
function rgbToHex(r, g, b) {
  const h = x => ('0' + Math.max(0, Math.min(255, x | 0)).toString(16)).slice(-2);
  return '#' + h(r) + h(g) + h(b);
}
const mm = v => (Number(v) || 0).toFixed(2) + ' mm';
/* slider 10..400 -> 0.10 .. 4.00 mm */
const sliderToMm = v => (parseInt(v, 10) || 0) / 100;
const mmToSlider = v => Math.round((Number(v) || 0) * 100);

/* ------------------------- tabs ------------------------- */
function showTab(name) {
  const nav = $('.nav-item[data-tab="' + name + '"]');
  if (!nav || !$('#tab-' + name)) return false;
  $$('.nav-item').forEach(b => b.classList.remove('active'));
  nav.classList.add('active');
  $$('.tab').forEach(t => t.classList.remove('active'));
  $('#tab-' + name).classList.add('active');
  if (name === 'audio' && typeof readAudio === 'function') readAudio();
  if (name === 'macros') maybeLoadMacros();
  const main = $('.main');
  if (main) main.scrollTop = 0;
  return true;
}

/* home cards -> tabs */
$$('.pick-card').forEach(card => {
  card.addEventListener('click', () => showTab(card.dataset.goto));
});

function maybeLoadMacros() {
  if (S.macrosLoaded) return;
  if (!S.connected) { toast('Makrolar üçün klaviatura qoşulmalıdır', 'err'); return; }
  S.macrosLoaded = true;
  macroRead();
}

$$('.nav-item').forEach(btn => {
  btn.addEventListener('click', () => showTab(btn.dataset.tab));
});

if (location.hash.length > 1) showTab(location.hash.slice(1));

/* ------------------------- device ------------------------- */
async function refreshStatus() {
  try {
    const st = await rpc('status');
    const kb = st.keyboard;
    const dot = $('#devDot');
    if (kb) {
      dot.className = 'dot ' + (kb.connected ? 'on' : 'wait');
      $('#devName').textContent = 'AK820 Max Ultra';
      $('#devMeta').textContent = kb.key + ' · USB';
    } else {
      dot.className = 'dot';
      $('#devName').textContent = 'Klaviatura tapılmadı';
      $('#devMeta').textContent = 'USB kabeli ilə qoşun';
    }

    const ms = st.mouse;
    if (ms) {
      $('#msDot').className = 'dot ' + (ms.connected ? 'on' : 'wait');
      $('#msName').textContent = 'AJ139 V2 MC';
      $('#msMeta').textContent = ms.key + ' · 2.4G';
    } else {
      $('#msDot').className = 'dot';
      $('#msName').textContent = 'Siçan tapılmadı';
      $('#msMeta').textContent = '2.4G adapterini qoşun';
    }

    // home tab quick status
    if ($('#qKbDot')) {
      $('#qKbDot').className = 'dot ' + (kb ? (kb.connected ? 'on' : 'wait') : '');
      $('#qKbName').textContent = kb ? 'AK820 Max Ultra' : 'Klaviatura tapılmadı';
      $('#qKbMeta').textContent = kb ? 'Qoşulub' : 'USB kabeli ilə qoşun';
    }
    if ($('#qMsDot')) {
      $('#qMsDot').className = 'dot ' + (ms ? (ms.connected ? 'on' : 'wait') : '');
      $('#qMsName').textContent = ms ? 'AJ139 V2 MC' : 'Siçan tapılmadı';
      $('#qMsMeta').textContent = ms ? 'Qoşulub' : '2.4G adapterini qoşun';
    }
    return st;
  } catch (e) {
    toast('Status alınmadı: ' + e.message, 'err');
    return null;
  }
}

async function connectAndLoad() {
  try {
    const st = await refreshStatus();
    if (!st || !st.keyboard) { toast('Klaviatura tapılmadı', 'err'); return; }
    const info = await rpc('connect');
    S.connected = true;
    S.info = info;
    renderInfo();
    await reloadAll();
    await refreshStatus();
    toast('Qoşuldu', 'ok');
  } catch (e) {
    toast(e.message, 'err');
  }
}

async function reloadAll() {
  const d = await rpc('readAll');
  S.info = d.info || S.info;
  S.gameMode = d.gameMode || {};
  S.led = d.led || {};
  S.triggers = d.triggers || [];
  S.axisRT = d.axisRT || [];
  S.keys = d.keys || S.keys;
  S.strokeBase = null;
  if (!S.keyBase) S.keyBase = JSON.parse(JSON.stringify(S.keys));
  try {
    const a = await rpc('animStatus');
    animRunning = !!(a && a.running);
    if (a && a.name) animName = a.name;
  } catch (e) { animRunning = false; }
  renderInfo();
  renderLed();
  renderSettings();
  renderModes();
  renderKeyboard();
  if (S.selected != null) selectKey(S.selected);
  renderAnims();
  setAnimStatus();
}

/* ------------------------- overview ------------------------- */
const MODES = { 0: 'USB', 1: '2.4G', 2: 'Bluetooth', 15: 'USB' };

function renderInfo() {
  const i = S.info || {};
  $('#i-model').textContent = 'AK820 Max Ultra';
  $('#i-vidpid').textContent = (i.vid ? '0x' + i.vid.toString(16).toUpperCase().padStart(4, '0') : '—')
    + ':' + (i.pid ? '0x' + i.pid.toString(16).toUpperCase().padStart(4, '0') : '—');
  $('#i-fw').textContent = i.version ? 'v' + i.version : '—';
  $('#i-mode').textContent = MODES[i.workMode] || ('rejim ' + i.workMode);
  $('#i-bat').textContent = (i.battery != null ? i.battery + '%' : '—')
    + (i.chargeStatus ? ' (şarj olunur)' : '');
  $('#i-profile').textContent = (i.currentProfile != null ? (i.currentProfile + 1) : '—');

  const bat = i.battery || 0;
  $('#batFill').style.width = Math.max(2, Math.min(100, bat)) + '%';
  $('#batText').textContent = bat ? bat + '%' : '—';
}

$('#btnReconnect').addEventListener('click', async () => {
  const st = await refreshStatus();
  if (st?.keyboard) await connectAndLoad();
  if (st?.mouse) await mouseConnectAndLoad();
  await scanDevices();
});

$$('#profileRow .btn').forEach(b => {
  b.addEventListener('click', async () => {
    try {
      await rpc('setProfile', { index: parseInt(b.dataset.profile) });
      toast('Profil ' + (parseInt(b.dataset.profile) + 1) + ' seçildi', 'ok');
    } catch (e) { toast(e.message, 'err'); }
  });
});

$('#btnCalOn').addEventListener('click', async () => {
  if(!await prepareWrite('keyboard')) return;
  try { await rpc('calibration', { on: true }); toast('Kalibrasiya başladı — bütün düymələri basın', 'ok'); }
  catch (e) { toast(e.message, 'err'); }
});
$('#btnCalOff').addEventListener('click', async () => {
  try { await rpc('calibration', { on: false }); toast('Kalibrasiya dayandırıldı', 'ok'); }
  catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- profiles (disk) ------------------------- */
async function refreshProfiles() {
  try {
    const dir = await rpc('profilesDir');
    $('#profilesPath').textContent = dir;
    const list = await rpc('profileList');
    const sel = $('#profileFiles');
    sel.innerHTML = '';
    if (!list.length) {
      const o = document.createElement('option');
      o.value = '';
      o.textContent = '(profil yoxdur)';
      sel.appendChild(o);
      return;
    }
    list.forEach(f => {
      const o = document.createElement('option');
      o.value = f.name;
      o.textContent = f.name + '  ·  ' + f.modified;
      sel.appendChild(o);
    });
  } catch (e) { /* ignore */ }
}

// Read the device before bulk edits. Cached UI values may already contain edits.
const writeWarnings = {
  az:'Cihaz ayarları dəyişəcək. Davam etməzdən əvvəl yerli ehtiyat nüsxə yaradılsın və dəyişiklik tətbiq edilsin?',
  en:'This changes device settings. Save a local backup and apply the change?',
  tr:'Cihaz ayarları değişecek. Yerel yedek oluşturup değişiklik uygulansın mı?',
  zh:'设备设置将更改。要保存本地备份并应用更改吗？',
  hi:'डिवाइस सेटिंग बदलेंगी। स्थानीय बैकअप सहेजकर बदलाव लागू करें?',
  es:'Se modificarán los ajustes del dispositivo. ¿Guardar una copia local y aplicar el cambio?',
  ar:'ستتغير إعدادات الجهاز. هل تريد حفظ نسخة محلية وتطبيق التغيير؟',
  fr:'Les paramètres de l’appareil vont changer. Enregistrer une sauvegarde locale et appliquer la modification ?'
};
let backupPending=false;
async function prepareWrite(target) {
  if(backupPending) return false;
  const keyboard=target!=='mouse' && S.connected;
  const mouse=(target==='mouse'||target==='both') && S.mouse.connected;
  if(!keyboard && !mouse) {
    toast(target==='mouse'?'Siçan tapılmadı':'Klaviatura tapılmadı','err');
    return false;
  }
  const warning=writeWarnings[document.documentElement.lang]||writeWarnings.en;
  if(!confirm((target==='macro'?'Experimental · Macro\n':'')+warning)) return false;
  backupPending=true;
  try {
    const data={app:'AJAZZ Control',schema:2,savedAt:new Date().toISOString()};
    if(keyboard) {
      data.keyboard=await rpc('readAll');
      const kb=data.keyboard;
      if(!kb.axisRT?.length||!kb.gameMode||!kb.led||!kb.keys?.length) throw Error('Incomplete keyboard backup');
      if(target==='macro') kb.macros=await rpc('readMacros');
    }
    if(mouse) {
      data.mouse=await rpc('mouseReadAll');
      if(!data.mouse.config||!data.mouse.keys?.length) throw Error('Incomplete mouse backup');
    }
    await rpc('profileSave',{name:'auto-'+data.savedAt.replace(/[:.]/g,'-'),data});
    await refreshProfiles();
    return true;
  } catch(error) {
    toast('Backup failed · '+error.message,'err');
    return false;
  } finally {backupPending=false}
}

function currentSnapshot() {
  return {
    app: 'AJAZZ Control',
    schema: 2,
    savedAt: new Date().toISOString(),
    keyboard: { info: S.info, gameMode: S.gameMode, led: S.led, triggers: S.triggers, axisRT: S.axisRT },
    mouse: { info: S.mouse.info, config: S.mouse.config, keys: S.mouse.keys }
  };
}

$('#btnSaveLocal').addEventListener('click', async () => {
  const name = ($('#profileName').value || '').trim()
    || ('profil-' + new Date().toISOString().slice(0, 10));
  try {
    const r = await rpc('profileSave', { name: name, data: currentSnapshot() });
    $('#profileName').value = r.name;
    await refreshProfiles();
    $('#profileFiles').value = r.name;
    toast('Profil yazıldı: ' + r.name, 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnLoadLocal').addEventListener('click', async () => {
  const name = $('#profileFiles').value;
  if (!name) { toast('Əvvəlcə profil seçin', 'err'); return; }
  try {
    const d = await rpc('profileLoad', { name: name });
    if(!await prepareWrite('both')) return;
    const kb = d.keyboard || {};
    const ms = d.mouse || {};
    const notes = [];

    if (S.connected) {
      if (kb.led) await rpc('setLed', kb.led);
      if (kb.axisRT && kb.axisRT.length) await rpc('setAxisRT', { rows: kb.axisRT });
      if (kb.gameMode) await rpc('setGameMode', kb.gameMode);
      await reloadAll();
    } else notes.push('klaviatura qoşulmayıb');

    if (S.mouse.connected) {
      if (ms.config) await rpc('mouseSetConfig', ms.config);
      if (ms.keys && ms.keys.length) await rpc('mouseSetKeys', { rows: ms.keys });
      await mouseReload();
    } else notes.push('siçan qoşulmayıb');

    toast('Profil yükləndi: ' + name + (notes.length ? ' (' + notes.join(', ') + ')' : ''), 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnDelLocal').addEventListener('click', async () => {
  const name = $('#profileFiles').value;
  if (!name) { toast('Profil seçin', 'err'); return; }
  try {
    await rpc('profileDelete', { name: name });
    await refreshProfiles();
    toast('Profil silindi: ' + name, 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnOpenProfiles').addEventListener('click', async () => {
  try { await rpc('openProfilesFolder'); } catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- lighting ------------------------- */
/* The firmware reports the effect colour as white/rainbow even when a fixed
   colour is active, so the UI keeps its own copy of the user's choice. */
const LED_PREF_KEY = 'ajazz.led';

function loadLedPrefs() {
  try {
    const raw = localStorage.getItem(LED_PREF_KEY);
    if (raw) return JSON.parse(raw);
  } catch (e) { /* ignore */ }
  return null;
}

function saveLedPrefs() {
  try {
    localStorage.setItem(LED_PREF_KEY, JSON.stringify({
      color: $('#ledColor').value,
      color2: $('#ledColor2').value,
      colorMode: S.colorMode,
      brightness: parseInt($('#brightness').value, 10) || 3
    }));
  } catch (e) { /* ignore */ }
}

function renderEffects() {
  const wrap = $('#effectList');
  wrap.innerHTML = '';
  EFFECTS.forEach(e => {
    const d = document.createElement('div');
    d.className = 'eff' + (S.led && S.led.mode === e.v ? ' active' : '');
    d.textContent = e.n;
    d.dataset.mode = e.v;
    d.addEventListener('click', async () => {
      $$('#effectList .eff').forEach(x => x.classList.remove('active'));
      d.classList.add('active');
      S.led.mode = e.v;
      updateEffectControls();
      if (S.connected) await applyLed(true);   // effekt dərhal tətbiq olunur
    });
    wrap.appendChild(d);
  });
}

function updateEffectControls() {
  const mode = S.led.mode || 1;
  const noSpeed = mode === 1 || mode === 128 || mode === 20;
  const noDir = [1,2,3,4,5,6,7,8,9,13,14,15,17,19,128,20].indexOf(mode) >= 0;
  $('#speed').disabled = noSpeed;
  $('#direction').disabled = noDir;
  $('#lblSpeed').style.opacity = noSpeed ? .4 : 1;
  $('#lblDir').style.opacity = noDir ? .4 : 1;
}

function renderColorMode() {
  $$('#colorModeSeg .seg-btn').forEach(b => {
    b.classList.toggle('active', parseInt(b.dataset.cm, 10) === (S.colorMode | 0));
  });
}

function renderLed() {
  const l = S.led || {};
  const prefs = loadLedPrefs() || {};
  renderEffects();

  if (prefs.color) $('#ledColor').value = prefs.color;
  else $('#ledColor').value = rgbToHex(l.red || 255, l.green || 45, l.blue || 85);
  if (prefs.color2) $('#ledColor2').value = prefs.color2;
  else $('#ledColor2').value = rgbToHex(l.secondaryRed || 10, l.secondaryGreen || 132, l.secondaryBlue || 255);

  S.colorMode = (prefs.colorMode != null) ? (prefs.colorMode | 0) : 0;

  const bright = prefs.brightness || l.brightness || 3;
  $('#brightness').value = bright;
  $('#speed').value = l.speed || 3;
  $('#direction').value = l.direction || 0;
  $('#vBright').textContent = bright;
  $('#vSpeed').textContent = l.speed || 3;

  renderColorMode();
  updateEffectControls();
}

$('#brightness').addEventListener('input', e => { $('#vBright').textContent = e.target.value; saveLedPrefs(); });
$('#speed').addEventListener('input', e => $('#vSpeed').textContent = e.target.value);
$('#ledColor').addEventListener('change', saveLedPrefs);
$('#ledColor2').addEventListener('change', saveLedPrefs);
$$('#colorModeSeg .seg-btn').forEach(b => {
  b.addEventListener('click', () => {
    S.colorMode = parseInt(b.dataset.cm, 10);
    renderColorMode();
    saveLedPrefs();
    if (S.connected) applyLed(true);
  });
});

$('#btnApplyLed').addEventListener('click', () => applyLed());
$('#btnReloadLed').addEventListener('click', async () => {
  try { await reloadAll(); toast('Yeniləndi', 'ok'); } catch (e) { toast(e.message, 'err'); }
});

/* Solid colour that is guaranteed to show: this firmware stores the actual
   per-key colours in the 0x24 block and plays them back in "custom" mode
   (mode 20). Writing the effect block alone only sets animation + speed. */
$('#btnSolidLed').addEventListener('click', async () => {
  try {
    if (animRunning) await stopAnim(true);
    const c = hexToRgb($('#ledColor').value);
    const bright = parseInt($('#brightness').value, 10) || 3;
    const scale = bright / 6;
    await rpc('setSolidColor', {
      red: Math.round(c.r * scale),
      green: Math.round(c.g * scale),
      blue: Math.round(c.b * scale),
      brightness: bright
    });
    S.led.mode = 20;
    S.led.red = c.r; S.led.green = c.g; S.led.blue = c.b;
    renderEffects();
    toast('Sabit rəng tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

/* Night mode: the firmware's animated effects (wave, meteor, …) really do
   switch individual LEDs off, and no effect field can raise their floor.
   The only reliable way to keep every key visible in the dark is a static
   per-key fill at low intensity. */
$('#btnNightLed').addEventListener('click', async () => {
  try {
    if (animRunning) await stopAnim(true);
    const c = hexToRgb($('#ledColor').value);
    const k = 0.22;                    // ~22% intensity
    await rpc('setSolidColor', {
      red: Math.round(c.r * k),
      green: Math.round(c.g * k),
      blue: Math.round(c.b * k),
      brightness: 2
    });
    S.led.mode = 20;
    renderEffects();
    updateEffectControls();
    toast('Gecə rejimi: zəif sabit işıq', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

/* ---------------- software animations ----------------
   The firmware effects switch LEDs fully off. These animations are rendered
   on the PC and streamed to the per-key block, so a "night" floor can keep
   every key visible. Frame rate is limited by USB (~5-6 fps for a full
   frame), which is why only changed chunks are sent. */
const ANIM_PREF = 'ajazz.anim';
const ANIMS = [
  { id: 'wave',      n: 'Dalğa',           d: 'yanlara yayılan işıq' },
  { id: 'rainbow',   n: 'Göy qurşağı',     d: 'rəng çalarları' },
  { id: 'breath',    n: 'Nəfəs',           d: 'yumşaq nəbz' },
  { id: 'heartbeat', n: 'Ürək döyüntüsü',  d: 'ikiqat döyüntü' },
  { id: 'comet',     n: 'Kometa',          d: 'quyruqlu ulduz' },
  { id: 'ripple',    n: 'Ripple',          d: 'mərkəzdən halqalar' },
  { id: 'stars',     n: 'Ulduzlar',        d: 'parıldayan düymələr' },
  { id: 'rain',      n: 'Yağış',           d: 'aşağı düşən damcılar' },
  { id: 'sunset',    n: 'Gün batımı',      d: 'isti qradient' }
];

let animName = 'wave';
let animRunning = false;

function animLabel(id) {
  const a = ANIMS.find(x => x.id === id);
  return a ? a.n : id;
}

function loadAnimPrefs() {
  try { return JSON.parse(localStorage.getItem(ANIM_PREF) || '{}'); } catch (e) { return {}; }
}

function saveAnimPrefs() {
  try {
    localStorage.setItem(ANIM_PREF, JSON.stringify({
      name: animName,
      speed: parseInt($('#animSpeed').value, 10) || 3,
      brightness: parseInt($('#animBright').value, 10) || 4,
      night: $('#animNightOn').checked,
      floor: parseInt($('#animNight').value, 10) || 22
    }));
  } catch (e) { /* ignore */ }
}

function renderAnims() {
  const wrap = $('#animList');
  if (!wrap) return;
  wrap.innerHTML = '';
  ANIMS.forEach(a => {
    const d = document.createElement('div');
    d.className = 'anim' + (a.id === animName ? ' active' : '');
    const t = document.createElement('b');
    t.textContent = a.n;
    const s = document.createElement('span');
    s.textContent = a.d;
    d.appendChild(t);
    d.appendChild(s);
    d.addEventListener('click', () => {
      animName = a.id;
      $$('#animList .anim').forEach(x => x.classList.remove('active'));
      d.classList.add('active');
      saveAnimPrefs();
      if (animRunning) startAnim(true);
      else setAnimStatus();
    });
    wrap.appendChild(d);
  });
}

function setAnimStatus() {
  const st = $('#animState');
  st.textContent = animRunning ? 'işləyir' : 'dayanıb';
  st.className = 'anim-state' + (animRunning ? ' on' : '');
  $('#btnAnimStart').textContent = animRunning ? 'Yenidən başlat' : 'Başlat';
  $('#animNote').textContent = animRunning
    ? 'İşləyir: ' + animLabel(animName) + ' · kadrlar USB ilə göndərilir (~7 fps)'
    : 'Animasiya dayanıb. «Başlat» klaviaturanın öz effektini əvəz edir; proqram bağlananda son kadr qalır.';
}

async function startAnim(silent) {
  if (!S.connected) { toast('Əvvəlcə klaviaturanı qoşun', 'err'); return; }
  try {
    const c = hexToRgb($('#ledColor').value);
    await rpc('animStart', {
      name: animName,
      red: c.r, green: c.g, blue: c.b,
      speed: parseInt($('#animSpeed').value, 10) || 3,
      brightness: parseInt($('#animBright').value, 10) || 4,
      night: $('#animNightOn').checked,
      floor: parseInt($('#animNight').value, 10) || 22
    });
    animRunning = true;
    S.led.mode = 20;
    renderEffects();
    updateEffectControls();
    saveAnimPrefs();
    setAnimStatus();
    if (!silent) toast('Animasiya başladı: ' + animLabel(animName), 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

async function stopAnim(silent) {
  if (!animRunning) { setAnimStatus(); return; }
  try { await rpc('animStop'); } catch (e) { /* ignore */ }
  animRunning = false;
  setAnimStatus();
  if (!silent) toast('Animasiya dayandırıldı', 'ok');
}

function initAnim() {
  const prefs = loadAnimPrefs();
  if (prefs.name && ANIMS.some(a => a.id === prefs.name)) animName = prefs.name;
  if (prefs.speed) $('#animSpeed').value = prefs.speed;
  if (prefs.brightness) $('#animBright').value = prefs.brightness;
  if (prefs.floor) $('#animNight').value = prefs.floor;
  if (prefs.night != null) $('#animNightOn').checked = !!prefs.night;
  $('#vAnimSpeed').textContent = $('#animSpeed').value;
  $('#vAnimBright').textContent = $('#animBright').value;
  $('#vAnimNight').textContent = $('#animNight').value;
  renderAnims();
  setAnimStatus();
}

$('#animSpeed').addEventListener('input', e => {
  $('#vAnimSpeed').textContent = e.target.value;
  saveAnimPrefs();
});
$('#animSpeed').addEventListener('change', () => { if (animRunning) startAnim(true); });
$('#animBright').addEventListener('input', e => {
  $('#vAnimBright').textContent = e.target.value;
  saveAnimPrefs();
});
$('#animBright').addEventListener('change', () => { if (animRunning) startAnim(true); });
$('#animNight').addEventListener('input', e => {
  $('#vAnimNight').textContent = e.target.value;
  saveAnimPrefs();
});
$('#animNight').addEventListener('change', () => { if (animRunning) startAnim(true); });
$('#animNightOn').addEventListener('change', () => {
  saveAnimPrefs();
  if (animRunning) startAnim(true);
});
$('#btnAnimStart').addEventListener('click', () => startAnim(false));
$('#btnAnimStop').addEventListener('click', () => stopAnim(false));

async function applyLed(silent) {
  try {
    if (animRunning) await stopAnim(true);
    const c = hexToRgb($('#ledColor').value);
    const c2 = hexToRgb($('#ledColor2').value);
    const bright = parseInt($('#brightness').value, 10) || 3;
    const mode = S.led.mode || 1;

    const payload = {
      mode: mode,
      red: c.r, green: c.g, blue: c.b,
      secondaryRed: c2.r, secondaryGreen: c2.g, secondaryBlue: c2.b,
      colorMode: S.colorMode | 0,
      brightness: bright,
      speed: parseInt($('#speed').value, 10),
      direction: parseInt($('#direction').value, 10),
      effectModeType: S.led.effectModeType || 0
    };
    await rpc('setLed', payload);
    S.led = Object.assign(S.led, payload);
    saveLedPrefs();

    if (!silent) toast('İşıqlandırma tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

/* swatches */
const SW = ['#ff2d55', '#ff9f0a', '#ffd60a', '#30d158', '#64d2ff', '#0a84ff', '#bf5af2', '#ffffff'];
SW.forEach(c => {
  const d = document.createElement('div');
  d.className = 'sw';
  d.style.background = c;
  d.addEventListener('click', () => $('#ledColor').value = c);
  $('#swatches').appendChild(d);
});

/* ------------------------- keyboard / magnetic ------------------------- */
function renderKeyboard() {
  const kb = $('#keyboard');
  if (kb.childElementCount) {
    // just refresh selection/remap marks
    $$('#keyboard .key').forEach(el => {
      const v = parseInt(el.dataset.v);
      el.classList.toggle('sel', S.selected === v);
      const rt = S.axisRT[v];
      el.classList.toggle('remapped', !!(rt && rt.stroke != null && Math.abs(rt.stroke - strokeBaseline()) > 0.001));
      const b = S.keyBase && S.keyBase[v];
      const c = S.keys[v];
      el.classList.toggle('mapped', !!(b && c && (b.pageType !== c.pageType || b.param1 !== c.param1
        || b.param2 !== c.param2 || b.param3 !== c.param3)));
    });
    renderZoneMarks();
    return;
  }
  LAYOUT.forEach(row => {
    const r = document.createElement('div');
    r.className = 'kb-row';
    row.forEach(k => {
      const el = document.createElement('div');
      el.className = 'key' + (k.n.length > 5 ? ' small' : '');
      el.style.width = (42 * (k.w || 1) + 6 * ((k.w || 1) - 1)) + 'px';
      el.style.flex = '0 0 ' + el.style.width;
      el.textContent = k.n;
      el.dataset.v = k.v;
      el.addEventListener('click', () => selectKey(k.v));
      r.appendChild(el);
    });
    kb.appendChild(r);
  });
  renderKeyboard();
}

function assignValue(k) {
  return k.pageType + ':' + k.param1 + ':' + k.param2 + ':' + k.param3;
}

/* ------------------------- keyboard modes ------------------------- */
/* Per-key zones for the game preset (the user's own tuning table):
     WASD                 0.5 mm actuation, 0.1 mm rapid trigger
     Space / Ctrl / Shift 1.0 mm actuation
     everything else      1.5 mm actuation                                     */
const GAME_ZONES = [
  { keys: [34, 49, 50, 51],                 stroke: 0.5, pressRT: 0.10, releaseRT: 0.10, wholeFast: true,  tag: 'wasd' },
  { keys: [83, 80, 87, 64, 75],             stroke: 1.0, pressRT: 0,    releaseRT: 0,    wholeFast: false, tag: 'mid'  }
];
const GAME_BASE = { stroke: 1.5, pressRT: 0, releaseRT: 0, wholeFast: false };

function zoneFor(v) {
  for (let i = 0; i < GAME_ZONES.length; i++)
    if (GAME_ZONES[i].keys.indexOf(v) >= 0) return GAME_ZONES[i];
  return null;
}

const KB_MODES = [
  { id: 'standard', name: 'Standart',     stroke: 1.5, pressRT: 0,    releaseRT: 0,
    wholeFast: false, gameMode: 0, nkro: 0, desc: '1.5 mm · zavod parametrləri' },
  { id: 'game',    name: 'Oyun',          zones: GAME_ZONES, base: GAME_BASE,
    gameMode: 1, nkro: 1, desc: 'WASD 0.5 mm + RT 0.1 · Space/Ctrl/Shift 1.0 mm · digər 1.5 mm' },
  { id: 'typing',  name: 'Yazı',          stroke: 2.0, pressRT: 0,    releaseRT: 0,
    wholeFast: false, gameMode: 0, nkro: 0, desc: '2.0 mm · təsadüfi basmalar azalır' },
  { id: 'office',  name: 'Ofis / sakit',  stroke: 2.5, pressRT: 0,    releaseRT: 0,
    wholeFast: false, gameMode: 0, nkro: 0, desc: '2.5 mm · ən yumşaq rejim' },
  { id: 'rapid',   name: 'Rapid trigger', stroke: 1.2, pressRT: 0.05, releaseRT: 0.05,
    wholeFast: true,  gameMode: 0, nkro: 0, desc: '1.2 mm · tam RT, çox həssas' }
];

function isSwitch(r) {
  return !!r && r.axisType === 1;      // 1 = real magnetic switch, 0 = empty slot, 108 = Fn/system
}

/* values a mode assigns to one key index */
function modeValuesFor(m, v) {
  if (m.zones) {
    const z = zoneFor(v);
    const src = z || m.base || GAME_BASE;
    return { stroke: src.stroke, pressRT: src.pressRT, releaseRT: src.releaseRT, wholeFast: !!src.wholeFast };
  }
  return { stroke: m.stroke, pressRT: m.pressRT, releaseRT: m.releaseRT, wholeFast: !!m.wholeFast };
}

function rowMatches(m, r, v) {
  const w = modeValuesFor(m, v);
  return Math.abs(r.stroke - w.stroke) < 0.005 &&
         Math.abs((r.pressRT || 0) - w.pressRT) < 0.005 &&
         Math.abs((r.releaseRT || 0) - w.releaseRT) < 0.005;
}

function detectMode() {
  const rows = [];
  (S.axisRT || []).forEach((r, i) => { if (isSwitch(r) && r.stroke != null) rows.push({ r: r, i: i }); });
  if (!rows.length) return null;
  for (let k = 0; k < KB_MODES.length; k++) {
    const m = KB_MODES[k];
    let hit = true;
    for (let i = 0; i < rows.length; i++) {
      if (!rowMatches(m, rows[i].r, rows[i].i)) { hit = false; break; }
    }
    if (hit) return m;
  }
  return null;
}

function renderModes() {
  const wrap = $('#modeList');
  if (!wrap) return;
  const cur = detectMode();
  S.mode = cur ? cur.id : null;
  wrap.innerHTML = '';
  KB_MODES.forEach(m => {
    const d = document.createElement('div');
    d.className = 'mode-card' + (cur && cur.id === m.id ? ' active' : '');
    d.innerHTML = '<div class="mode-name">' + m.name + '</div>' +
                  '<div class="mode-desc">' + m.desc + '</div>';
    d.addEventListener('click', () => applyMode(m));
    wrap.appendChild(d);
  });
  $('#modeNow').textContent = cur
    ? 'Cari rejim: ' + cur.name
    : (S.axisRT.length ? 'Cari rejim: xüsusi (əl ilə tənzimlənib)' : 'Cari rejim: —');
  renderZoneMarks();
}

/* colour the WASD / Space-Ctrl-Shift zones on the on-screen keyboard */
function renderZoneMarks() {
  const on = S.mode === 'game';
  $$('#keyboard .key').forEach(el => {
    const v = parseInt(el.dataset.v);
    el.classList.remove('zone-wasd', 'zone-mid');
    if (!on) return;
    const z = zoneFor(v);
    if (z) el.classList.add('zone-' + z.tag);
  });
}

async function applyMode(m) {
  try {
    if (!S.axisRT.length) { toast('Əvvəlcə klaviaturanı qoşun', 'err'); return; }
    if(!await prepareWrite('keyboard')) return;
    S.axisRT = S.axisRT.map((r, i) => {
      if (!isSwitch(r)) return r;      // empty slots and Fn/system rows stay untouched
      return Object.assign({}, r, { index: i }, modeValuesFor(m, i));
    });
    await rpc('setAxisRT', { rows: S.axisRT });

    if (m.gameMode != null) {
      const gm = Object.assign({}, S.gameMode, { gameMode: m.gameMode, nkroSwitch: m.nkro });
      await rpc('setGameMode', gm);
      S.gameMode = gm;
    }

    S.strokeBase = null;
    renderModes();
    renderKeyboard();
    if (S.selected != null) selectKey(S.selected);
    toast(m.name + ' rejimi tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

function renderAssignOptions() {
  const sel = $('#keyAssign');
  if (!sel || !S.mouse.catalog) return;
  const groups = catalogActions(S.mouse.catalog);
  sel.innerHTML = '';

  const kbOpt = document.createElement('optgroup');
  kbOpt.label = 'Klaviatura';
  const mdOpt = document.createElement('optgroup');
  mdOpt.label = 'Media';

  groups.forEach(g => {
    const target = g.label === 'Media' ? mdOpt : (g.label === 'Siçan funksiyaları' ? null : kbOpt);
    if (!target) return;
    g.items.forEach(it => {
      const o = document.createElement('option');
      o.value = it.value;
      o.textContent = it.name;
      target.appendChild(o);
    });
  });
  if (kbOpt.childElementCount) sel.appendChild(kbOpt);
  if (mdOpt.childElementCount) sel.appendChild(mdOpt);
}

function strokeBaseline() {
  if (S.strokeBase != null) return S.strokeBase;
  const counts = {};
  (S.axisRT || []).forEach(r => {
    if (!r || r.axisType === 108) return;      // skip non-switch slots
    const k = String(r.stroke);
    counts[k] = (counts[k] || 0) + 1;
  });
  let best = null, bestN = -1;
  Object.keys(counts).forEach(k => { if (counts[k] > bestN) { bestN = counts[k]; best = Number(k); } });
  S.strokeBase = best != null ? best : 1.5;
  return S.strokeBase;
}

function selectKey(v) {
  S.selected = v;
  $$('#keyboard .key').forEach(el => el.classList.toggle('sel', parseInt(el.dataset.v) === v));
  const rt = S.axisRT[v] || {};
  const stroke = rt.stroke != null ? rt.stroke : strokeBaseline();
  const press = rt.pressRT || 0;
  const release = rt.releaseRT || 0;

  $('#selTitle').textContent = KEY_NAME[v] || ('Düymə ' + v);
  $('#strokeMm').value = mmToSlider(stroke);
  $('#pressRT').value = mmToSlider(press);
  $('#relRT').value = mmToSlider(release);
  $('#wholeFast').checked = !!rt.wholeFast;
  $('#rampage').checked = !!rt.rampage;
  $('#vTrig').textContent = mm(stroke);
  $('#vPress').textContent = mm(press);
  $('#vRelease').textContent = mm(release);

  const k = S.keys[v];
  const sel = $('#keyAssign');
  if (k && sel && sel.options.length) {
    const want = assignValue(k);
    let found = false;
    for (let i = 0; i < sel.options.length; i++) if (sel.options[i].value === want) { found = true; break; }
    if (!found) {
      const o = document.createElement('option');
      o.value = want;
      o.textContent = 'Xüsusi (' + want + ')';
      sel.appendChild(o);
    }
    sel.value = want;
  }
}

function currentAxisValues() {
  return {
    stroke: sliderToMm($('#strokeMm').value),
    pressRT: sliderToMm($('#pressRT').value),
    releaseRT: sliderToMm($('#relRT').value),
    wholeFast: $('#wholeFast').checked,
    rampage: $('#rampage').checked
  };
}

$('#btnAssignKey').addEventListener('click', async () => {
  if (S.selected == null) { toast('Əvvəlcə düymə seçin', 'err'); return; }
  const v = S.selected;
  const sel = $('#keyAssign');
  const q = (sel.value || '').split(':').map(Number);
  if (q.length !== 4 || q.some(isNaN)) { toast('Təyinat seçilməyib', 'err'); return; }
  try {
    if(!await prepareWrite('keyboard')) return;
    S.keys[v] = { index: v, pageType: q[0], param1: q[1], param2: q[2], param3: q[3] };
    await rpc('writeKeys', { rows: S.keys });
    renderKeyboard();
    const label = sel.selectedOptions.length ? sel.selectedOptions[0].textContent : q.join(':');
    toast((KEY_NAME[v] || v) + ' → ' + label, 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#strokeMm').addEventListener('input', e => $('#vTrig').textContent = mm(sliderToMm(e.target.value)));
$('#pressRT').addEventListener('input', e => $('#vPress').textContent = mm(sliderToMm(e.target.value)));
$('#relRT').addEventListener('input', e => $('#vRelease').textContent = mm(sliderToMm(e.target.value)));
$('#bulkTrig').addEventListener('input', e => $('#bulkTrigTxt').textContent = mm(sliderToMm(e.target.value)));
$('#bulkRT').addEventListener('input', e => $('#bulkRTTxt').textContent = mm(sliderToMm(e.target.value)));

$('#btnApplyKey').addEventListener('click', async () => {
  if (S.selected == null) { toast('Əvvəlcə düymə seçin', 'err'); return; }
  try {
    const v = S.selected;
    if(!await prepareWrite('keyboard')) return;
    S.axisRT[v] = Object.assign({ index: v, axisType: 1 }, S.axisRT[v], currentAxisValues());
    await rpc('setAxisRT', { rows: S.axisRT });
    S.strokeBase = null;
    renderKeyboard();
    toast((KEY_NAME[v] || v) + ' yeniləndi', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnApplyAll').addEventListener('click', async () => {
  if(!await prepareWrite('keyboard')) return;
  try {
    const vals = currentAxisValues();
    S.axisRT = S.axisRT.map((t, i) => isSwitch(t) ? Object.assign({}, t, vals, { index: i }) : t);
    await rpc('setAxisRT', { rows: S.axisRT });
    S.strokeBase = null;
    renderKeyboard();
    toast('Bütün düymələrə tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnBulkApply').addEventListener('click', async () => {
  if(!await prepareWrite('keyboard')) return;
  try {
    const stroke = sliderToMm($('#bulkTrig').value);
    const rt = sliderToMm($('#bulkRT').value);
    S.axisRT = S.axisRT.map((t, i) => isSwitch(t) ? Object.assign({}, t, {
      index: i, stroke: stroke, pressRT: rt, releaseRT: rt
    }) : t);
    await rpc('setAxisRT', { rows: S.axisRT });
    S.strokeBase = null;
    renderKeyboard();
    if (S.selected != null) selectKey(S.selected);
    toast('Bütün düymələr yeniləndi', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- mouse ------------------------- */
const MOUSE_BTN_NAMES = ['Sol klik', 'Sağ klik', 'Orta klik', 'Geri', 'İrəli', 'DPI', 'Scroll +', 'Scroll −'];
const DPI_COLORS = ['#ff0000', '#00ff00', '#0000ff', '#00ffff', '#ffff00', '#800080'];
const MOUSE_DEFAULTS = [
  { type: 32, code1: 1,  code2: 0,   code3: 0 },
  { type: 32, code1: 2,  code2: 0,   code3: 0 },
  { type: 32, code1: 4,  code2: 0,   code3: 0 },
  { type: 32, code1: 8,  code2: 0,   code3: 0 },
  { type: 32, code1: 16, code2: 0,   code3: 0 },
  { type: 33, code1: 85, code2: 0,   code3: 0 },
  { type: 33, code1: 56, code2: 1,   code3: 0 },
  { type: 33, code1: 56, code2: 255, code3: 0 }
];

async function loadCatalog() {
  if (S.mouse.catalog) return S.mouse.catalog;
  const res = await fetch('mouse-keys.json');
  if (!res.ok) throw new Error('mouse-keys.json yüklənmədi');
  S.mouse.catalog = await res.json();
  return S.mouse.catalog;
}

function catalogActions(cat) {
  const groups = [];
  cat.mouse.B.p.forEach(g => {
    groups.push({
      label: g.type === 'mouse' ? 'Siçan funksiyaları' : 'Media',
      items: g.keycodes.map(k => ({
        value: k.type + ':' + k.code1 + ':' + k.code2 + ':' + k.code3,
        name: k.name
      }))
    });
  });
  groups.push({
    label: 'Klaviatura düymələri',
    items: cat.keyboard.V.map(k => ({
      value: k.type + ':' + k.code1 + ':' + k.code2 + ':' + k.code3,
      name: k.name
    }))
  });
  return groups;
}

function renderDpi() {
  const c = S.mouse.config || {};
  const active = c.dpiIndex != null ? (c.dpiIndex | 0) : 0;
  const wrap = $('#dpiList');
  wrap.innerHTML = '';
  for (let i = 0; i < 6; i++) {
    const val = c['dpi' + (i + 1)] || [400, 800, 1200, 1600, 2400, 3200][i];
    const row = document.createElement('div');
    row.className = 'dpi-row' + (i === active ? ' on' : '');
    row.innerHTML =
      '<div class="stage">' + (i + 1) + '</div>' +
      '<input type="number" min="100" max="26000" step="50" value="' + val + '" data-i="' + i + '">' +
      '<div class="row" style="gap:8px">' +
        '<span class="dotc" style="background:' + DPI_COLORS[i] + '"></span>' +
        '<span class="tiny" style="margin:0">pillə ' + (i + 1) + '</span>' +
      '</div>' +
      '<div class="pick"><input type="radio" name="dpiActive" value="' + i + '"></div>';
    wrap.appendChild(row);
  }
  // set the checked state through the property, after every radio is in the
  // document — a "checked" attribute can be ignored when a group is rebuilt
  const pick = wrap.querySelector('input[name=dpiActive][value="' + active + '"]');
  if (pick) pick.checked = true;
}

function renderMouseKeys() {
  const wrap = $('#mouseKeys');
  if (!S.mouse.catalog) return;
  const groups = catalogActions(S.mouse.catalog);
  const rows = S.mouse.keys && S.mouse.keys.length
    ? S.mouse.keys
    : MOUSE_DEFAULTS.map((d, i) => Object.assign({ index: i }, d));

  wrap.innerHTML = '';
  rows.forEach((k, i) => {
    const d = document.createElement('div');
    d.className = 'btnmap-row';

    const nm = document.createElement('div');
    nm.className = 'nm';
    nm.textContent = MOUSE_BTN_NAMES[i] || ('Düymə ' + (i + 1));

    const sel = document.createElement('select');
    groups.forEach(g => {
      const og = document.createElement('optgroup');
      og.label = g.label;
      g.items.forEach(it => {
        const o = document.createElement('option');
        o.value = it.value;
        o.textContent = it.name;
        og.appendChild(o);
      });
      sel.appendChild(og);
    });
    const want = k.type + ':' + k.code1 + ':' + k.code2 + ':' + k.code3;
    sel.value = want;
    if (!sel.value) sel.selectedIndex = 0;

    d.appendChild(nm);
    d.appendChild(sel);
    wrap.appendChild(d);
  });
}

function renderMouse() {
  const i = S.mouse.info || {};
  const c = S.mouse.config || {};

  $('#m-version').textContent = i.version ? 'v' + i.version : '—';
  $('#m-bat').textContent = (i.battery != null ? i.battery + '%' : '—')
    + (i.charging ? ' (şarj olunur)' : '');

  const idx = c.dpiIndex | 0;
  const cur = c['dpi' + (idx + 1)];
  $('#m-activeDpi').textContent = cur ? cur + ' DPI (pillə ' + (idx + 1) + ')' : '—';

  $('#m-reportRate').value = c.reportRateIndex != null ? c.reportRateIndex : 3;
  $('#m-lod').value = c.lod || 1;

  const bat = i.battery || 0;
  $('#msBatFill').style.width = Math.max(2, Math.min(100, bat)) + '%';
  $('#msBatText').textContent = bat ? bat + '%' : '—';

  renderDpi();
  renderMouseKeys();
  renderMsLight(true);
}

/* ------------------------- mouse lighting ------------------------- */
const MS_LIGHTS = [
  { v: 0, n: 'Söndürülüb', desc: 'LED işığı yanmır' },
  { v: 1, n: 'Sabit', desc: 'İşıq daim yanır (rəng firmware ilə sabitdir)' },
  { v: 2, n: 'Nəfəs', desc: 'İşıq yumşaq şəkildə açılıb-sönür' }
];
let msLightMode = 1;

function renderMsLight(fromDevice) {
  const wrap = $('#msLightModes');
  if (!wrap) return;
  if (!wrap.childElementCount) {
    MS_LIGHTS.forEach(m => {
      const d = document.createElement('div');
      d.className = 'mode-card';
      d.dataset.mode = m.v;
      d.innerHTML = '<div class="mode-name">' + m.n + '</div>' +
                    '<div class="mode-desc">' + m.desc + '</div>';
      d.addEventListener('click', () => {
        msLightMode = m.v;
        renderMsLight(false);
        if (S.mouse.connected) msApplyLight({}, true);
      });
      wrap.appendChild(d);
    });
  }
  if (fromDevice) {
    const c = S.mouse.config || {};
    if (c.lightMode != null) msLightMode = c.lightMode;
  }
  $$('#msLightModes .mode-card').forEach(d => {
    d.classList.toggle('active', parseInt(d.dataset.mode) === msLightMode);
  });
}

function msLightPayload(extra) {
  return Object.assign({ mode: msLightMode }, extra || {});
}

async function msApplyLight(extra, silent) {
  try {
    await rpc('mouseSetLight', msLightPayload(extra));
    if (!silent) toast('Siçan işığı tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

$('#btnMsLightApply').addEventListener('click', () => msApplyLight());
$('#btnMsLightOff').addEventListener('click', () => {
  msLightMode = 0;
  renderMsLight();
  msApplyLight({ mode: 0 });
});

/* ------------------------- sync RGB ------------------------- */
let syncMode = 'steady';

// Positions in the square keyboard illustration, normalized to a 480-unit viewBox.
function buildSyncKeys() {
  const rows = [
    [166,48,74,101,124,147,174,199,222,245,273,298,321,344,372,400],
    [195,48,71,94,117,141,164,188,211,234,258,281,304,327,351,400],
    [218,48,83,106,129,152,176,199,222,245,269,292,315,339,362,400],
    [242,48,88,112,135,158,182,205,228,251,275,298,321,345,400],
    [265,48,100,123,147,170,193,216,239,263,286,310,333,376],
    [289,48,77,106,136,281,304,327,352]
  ];
  const group = $('#syncKeys');
  function key(x,y,width) {
    const rect = document.createElementNS('http://www.w3.org/2000/svg','rect');
    for (const [attr,value] of Object.entries({x:x+1,y:y+1,width:width-3,height:21,rx:3}))
      rect.setAttribute(attr,value);
    group.appendChild(rect);
  }
  for(const [y,...edges] of rows)
    for(let i=1;i<edges.length;i++) key(edges[i-1],y,edges[i]-edges[i-1]);
  for(const y of [195,218,242,265]) key(409,y,24);
  for(const x of [356,380,404]) key(x,294,24);
  key(380,270,24);
}
buildSyncKeys();

function renderSyncPreview() {
  const c = $('#syncColor').value;
  $$('#syncSwatches .sw').forEach(d => {
    d.classList.toggle('on', d.dataset.c.toLowerCase() === c.toLowerCase());
  });
  const keys = $('#syncKeys');
  keys.style.setProperty('--led', c);
  keys.style.opacity = Number($('#syncBright').value) / 6;
  keys.classList.toggle('breath', syncMode === 'breath');
  $('#syncChip').style.backgroundColor = c;
  $('#syncHex').textContent = c.toUpperCase();
  $('#syncMouseMode').textContent = syncMode === 'breath' ? 'Nəfəs' : 'Sabit';
}

SW.forEach(c => {
  const d = document.createElement('div');
  d.className = 'sw';
  d.dataset.c = c;
  d.style.background = c;
  d.addEventListener('click', () => {
    $('#syncColor').value = c;
    renderSyncPreview();
    saveSyncPrefs();
  });
  $('#syncSwatches').appendChild(d);
});

function saveSyncPrefs() {
  try {
    localStorage.setItem('ajazz.sync', JSON.stringify({
      color: $('#syncColor').value,
      mode: syncMode,
      brightness: parseInt($('#syncBright').value, 10) || 5
    }));
  } catch (e) { /* ignore */ }
}

function loadSyncPrefs() {
  try {
    const raw = localStorage.getItem('ajazz.sync');
    if (!raw) return;
    const p = JSON.parse(raw);
    if (p.color) $('#syncColor').value = p.color;
    if (p.mode) syncMode = p.mode;
    if (p.brightness) $('#syncBright').value = p.brightness;
  } catch (e) { /* ignore */ }
}

$$('#syncModeSeg .seg-btn').forEach(b => {
  b.addEventListener('click', () => {
    syncMode = b.dataset.sm;
    renderSyncPreview();
    $$('#syncModeSeg .seg-btn').forEach(x => x.classList.toggle('active', x === b));
    saveSyncPrefs();
  });
});

$('#syncColor').addEventListener('input', renderSyncPreview);
$('#syncColor').addEventListener('change', saveSyncPrefs);
$('#syncBright').addEventListener('input', e => {
  $('#vSyncBright').textContent = e.target.value;
  renderSyncPreview();
  saveSyncPrefs();
});

async function applySync() {
  const c = hexToRgb($('#syncColor').value);
  const bright = parseInt($('#syncBright').value, 10) || 5;
  const notes = [];

  // keyboard
  if (S.connected) {
    try {
      if (syncMode === 'breath') {
        // Nəfəs: firmware animasiyası, seçilmiş rəngdə (colorMode 0)
        await rpc('setLed', {
          mode: 7, red: c.r, green: c.g, blue: c.b,
          secondaryRed: c.r, secondaryGreen: c.g, secondaryBlue: c.b,
          colorMode: 0, brightness: bright, speed: 3, direction: 0, effectModeType: 0
        });
      } else {
        // Sabit: dəqiq rəng yalnız per-key blok + mode 20 ilə alınır
        const k = bright / 6;
        await rpc('setSolidColor', {
          red: Math.round(c.r * k), green: Math.round(c.g * k), blue: Math.round(c.b * k),
          brightness: bright
        });
      }
    } catch (e) { notes.push('klaviatura: ' + e.message); }
  } else notes.push('klaviatura qoşulmayıb');

  // mouse — this model only accepts a mode byte, colour is fixed in firmware
  if (S.mouse.connected) {
    try {
      await rpc('mouseSetLight', { mode: syncMode === 'breath' ? 2 : 1 });
    } catch (e) { notes.push('siçan: ' + e.message); }
  } else notes.push('siçan qoşulmayıb');

  $('#syncNote').textContent = notes.length
    ? 'Qismən tətbiq olundu — ' + notes.join(' · ')
    : 'Klaviatura rəngi tətbiq olundu; siçan rejimi yeniləndi (rəng firmware ilə sabitdir).';
  toast(notes.length ? 'Qismən tətbiq olundu' : 'Senkron rəng tətbiq olundu', notes.length ? 'err' : 'ok');
}

$('#btnSyncApply').addEventListener('click', applySync);

$('#btnSyncOff').addEventListener('click', async () => {
  const notes = [];
  if (S.connected) {
    try { await rpc('setSolidColor', { red: 0, green: 0, blue: 0, brightness: 0 }); }
    catch (e) { notes.push('klaviatura: ' + e.message); }
  } else notes.push('klaviatura qoşulmayıb');
  if (S.mouse.connected) {
    try { await rpc('mouseSetLight', { mode: 0 }); }
    catch (e) { notes.push('siçan: ' + e.message); }
  } else notes.push('siçan qoşulmayıb');
  $('#syncNote').textContent = notes.length ? notes.join(' · ') : 'İşıqlar söndürüldü.';
  toast(notes.length ? 'Qismən söndürüldü' : 'İşıqlar söndürüldü', notes.length ? 'err' : 'ok');
});

async function mouseConnectAndLoad() {
  try {
    await loadCatalog();
    const d = await rpc('mouseConnect');
    S.mouse.connected = true;
    S.mouse.info = d.info || {};
    S.mouse.config = d.config || {};
    S.mouse.keys = d.keys || [];
    renderMouse();
    await refreshStatus();
    toast('Siçan qoşuldu', 'ok');
  } catch (e) {
    toast(e.message, 'err');
  }
}

async function mouseReload() {
  try {
    const d = await rpc('mouseReadAll');
    S.mouse.info = d.info || S.mouse.info;
    S.mouse.config = d.config || S.mouse.config;
    S.mouse.keys = d.keys || S.mouse.keys;
    renderMouse();
    toast('Siçan məlumatı yeniləndi', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

$('#btnMouseConnect').addEventListener('click', mouseConnectAndLoad);
$('#btnMouseReload').addEventListener('click', mouseReload);

$('#btnApplySensor').addEventListener('click', async () => {
  if(!await prepareWrite('mouse')) return;
  try {
    const cfg = await rpc('mouseSetConfig', {
      reportRateIndex: parseInt($('#m-reportRate').value),
      lod: parseInt($('#m-lod').value)
    });
    S.mouse.config = cfg;
    renderMouse();
    toast('Sensor parametrləri tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnApplyDpi').addEventListener('click', async () => {
  if(!await prepareWrite('mouse')) return;
  try {
    const p = { dpiCount: 6 };
    $$('#dpiList input[type=number]').forEach(inp => {
      const v = parseInt(inp.value);
      if (v >= 100 && v <= 26000) p['dpi' + (parseInt(inp.dataset.i) + 1)] = v;
    });
    const act = $('#dpiList input[name=dpiActive]:checked');
    if (act) p.dpiIndex = parseInt(act.value);
    const cfg = await rpc('mouseSetConfig', p);
    S.mouse.config = cfg;
    renderMouse();
    toast('DPI pillələri tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnApplyMouseKeys').addEventListener('click', async () => {
  if(!await prepareWrite('mouse')) return;
  try {
    const rows = [];
    $$('#mouseKeys select').forEach((sel, i) => {
      const q = sel.value.split(':').map(Number);
      rows.push({ index: i, type: q[0], code1: q[1], code2: q[2], code3: q[3] });
    });
    await rpc('mouseSetKeys', { rows });
    S.mouse.keys = rows;
    toast('Düymələr tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

$('#btnResetMouseKeys').addEventListener('click', async () => {
  if(!await prepareWrite('mouse')) return;
  try {
    const rows = MOUSE_DEFAULTS.map((d, i) => Object.assign({ index: i }, d));
    await rpc('mouseSetKeys', { rows });
    S.mouse.keys = rows;
    renderMouseKeys();
    toast('Düymələr susmaya qaytarıldı', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- macros ------------------------- */
function macroKeyOptions() {
  if (S.macroKeys) return S.macroKeys;
  const out = [];
  if (S.mouse.catalog) {
    const cat = S.mouse.catalog;
    cat.keyboard.V.forEach(k => {
      if (k.type === 16) out.push({ v: '1:' + k.code2, n: k.name });
      else if (k.type === 48) out.push({ v: '3:' + k.code1, n: 'Media: ' + k.name });
    });
  }
  S.macroKeys = out;
  return out;
}

function renderMacroSlots() {
  const sel = $('#macroSlot');
  sel.innerHTML = '';
  for (let i = 0; i < 100; i++) {
    const acts = (S.macros[i] && S.macros[i].actions) ? S.macros[i].actions : [];
    const o = document.createElement('option');
    o.value = i;
    o.textContent = 'Slot ' + i + (acts.length ? '  ·  ' + acts.length + ' addım' : '  ·  boş');
    sel.appendChild(o);
  }
  sel.value = S.macroSlot;
}

function renderMacroSteps() {
  const wrap = $('#macroSteps');
  const acts = (S.macros[S.macroSlot] && S.macros[S.macroSlot].actions) || [];
  $('#macroCount').textContent = acts.length ? '(' + acts.length + ')' : '';
  $('#macroName').value = S.macroNames[S.macroSlot] || '';
  wrap.innerHTML = '';

  if (!acts.length) {
    const p = document.createElement('div');
    p.className = 'muted tiny';
    p.textContent = 'Addım yoxdur. "Addım əlavə et" düyməsi ilə başlayın.';
    wrap.appendChild(p);
    return;
  }

  const keys = macroKeyOptions();
  acts.forEach((a, i) => {
    const row = document.createElement('div');
    row.className = 'mstep';

    const keySel = document.createElement('select');
    keys.forEach(k => {
      const o = document.createElement('option');
      o.value = k.v;
      o.textContent = k.n;
      keySel.appendChild(o);
    });
    const want = a.actionType + ':' + a.keyCode;
    keySel.value = want;
    if (!keySel.value) {
      const o = document.createElement('option');
      o.value = want;
      o.textContent = 'Xüsusi (' + want + ')';
      keySel.appendChild(o);
      keySel.value = want;
    }
    keySel.addEventListener('change', () => {
      const q = keySel.value.split(':').map(Number);
      a.actionType = q[0];
      a.keyCode = q[1];
    });

    const pressSel = document.createElement('select');
    [['1', 'bas'], ['0', 'burax']].forEach(p => {
      const o = document.createElement('option');
      o.value = p[0];
      o.textContent = p[1];
      pressSel.appendChild(o);
    });
    pressSel.value = a.isPress ? '1' : '0';
    pressSel.addEventListener('change', () => { a.isPress = pressSel.value === '1'; });

    const delay = document.createElement('input');
    delay.type = 'number';
    delay.min = '0';
    delay.max = '5000';
    delay.value = a.delay || 0;
    delay.addEventListener('input', () => { a.delay = parseInt(delay.value) || 0; });

    const del = document.createElement('button');
    del.className = 'btn small ghost';
    del.textContent = '×';
    del.addEventListener('click', () => {
      acts.splice(i, 1);
      renderMacroSteps();
      renderMacroSlots();
    });

    row.appendChild(keySel);
    row.appendChild(pressSel);
    row.appendChild(delay);
    row.appendChild(del);
    wrap.appendChild(row);
  });
}

function ensureMacro(slot) {
  if (!S.macros[slot]) S.macros[slot] = { macroId: slot, actions: [] };
  if (!S.macros[slot].actions) S.macros[slot].actions = [];
  return S.macros[slot];
}

function charToKey(ch) {
  const keys = macroKeyOptions();
  let name = ch;
  if (ch === ' ') name = 'Space';
  else if (/[a-z]/.test(ch)) name = ch.toUpperCase();
  for (let i = 0; i < keys.length; i++) if (keys[i].n === name) return keys[i];
  return null;
}

async function macroRead() {
  try {
    const list = await rpc('readMacros');
    S.macros = list;
    renderMacroSlots();
    renderMacroSteps();
    toast('Makrolar oxundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

$('#macroSlot').addEventListener('change', e => {
  S.macroSlot = parseInt(e.target.value) || 0;
  renderMacroSteps();
});

$('#macroName').addEventListener('input', e => {
  S.macroNames[S.macroSlot] = e.target.value;
});

$('#btnMacroNew').addEventListener('click', () => {
  let slot = -1;
  for (let i = 0; i < 100; i++) {
    const acts = S.macros[i] && S.macros[i].actions;
    if (!acts || !acts.length) { slot = i; break; }
  }
  if (slot < 0) { toast('Boş slot yoxdur', 'err'); return; }
  S.macroSlot = slot;
  ensureMacro(slot);
  renderMacroSlots();
  renderMacroSteps();
});

$('#btnMacroClear').addEventListener('click', () => {
  ensureMacro(S.macroSlot).actions = [];
  renderMacroSteps();
  renderMacroSlots();
});

$('#btnMacroAdd').addEventListener('click', () => {
  ensureMacro(S.macroSlot).actions.push({ delay: 30, keyCode: 4, actionType: 1, isPress: true });
  renderMacroSteps();
  renderMacroSlots();
});

$('#btnMacroFromText').addEventListener('click', () => {
  const txt = $('#macroText').value || '';
  if (!txt) { toast('Mətn boşdur', 'err'); return; }
  const acts = ensureMacro(S.macroSlot).actions;
  let skipped = 0;
  for (let i = 0; i < txt.length; i++) {
    const k = charToKey(txt[i]);
    if (!k) { skipped++; continue; }
    const q = k.v.split(':').map(Number);
    acts.push({ delay: 20, keyCode: q[1], actionType: q[0], isPress: true });
    acts.push({ delay: 20, keyCode: q[1], actionType: q[0], isPress: false });
  }
  $('#macroText').value = '';
  renderMacroSteps();
  renderMacroSlots();
  toast(skipped ? skipped + ' simvol dəstəklənmir' : 'Addımlar əlavə olundu', skipped ? 'err' : 'ok');
});

$('#btnMacroRead').addEventListener('click', macroRead);

$('#btnMacroApply').addEventListener('click', async () => {
  if(!await prepareWrite('macro')) return;
  try {
    // re-read first so untouched slots are preserved
    const fresh = await rpc('readMacros');
    const edited = ensureMacro(S.macroSlot);
    fresh[S.macroSlot] = { macroId: S.macroSlot, actions: edited.actions };
    const rows = fresh.filter(m => m.actions && m.actions.length);
    await rpc('writeMacros', { rows: rows });
    S.macros = fresh;
    renderMacroSlots();
    renderMacroSteps();
    toast('Makro cihaza yazıldı (slot ' + S.macroSlot + ')', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- settings ------------------------- */
function renderSettings() {
  const g = S.gameMode || {};
  $('#reportRate').value = g.reportRate || 0;
  $('#sleepTime').value = g.sleepTime != null ? g.sleepTime : 10;
  $('#keyDelay').value = g.keyDelay || 0;
  $('#stability').checked = !!g.stabilityMode;
  $('#autoCalib').checked = !!g.autoCalibration;
  $('#topDz').value = Math.round((g.topDeadZone || 0) * 100);
  $('#botDz').value = Math.round((g.bottomDeadZone || 0) * 100);
  $('#vTop').textContent = (g.topDeadZone || 0).toFixed(2);
  $('#vBot').textContent = (g.bottomDeadZone || 0).toFixed(2);
}

$('#topDz').addEventListener('input', e => $('#vTop').textContent = (e.target.value / 100).toFixed(2));
$('#botDz').addEventListener('input', e => $('#vBot').textContent = (e.target.value / 100).toFixed(2));

$('#btnApplySettings').addEventListener('click', async () => {
  if(!await prepareWrite('keyboard')) return;
  try {
    const payload = Object.assign({}, S.gameMode, {
      reportRate: parseInt($('#reportRate').value),
      sleepTime: parseInt($('#sleepTime').value),
      keyDelay: parseInt($('#keyDelay').value),
      stabilityMode: $('#stability').checked ? 1 : 0,
      autoCalibration: $('#autoCalib').checked ? 1 : 0,
      topDeadZone: parseInt($('#topDz').value) / 100,
      bottomDeadZone: parseInt($('#botDz').value) / 100
    });
    await rpc('setGameMode', payload);
    S.gameMode = payload;
    toast('Parametrlər tətbiq olundu', 'ok');
  } catch (e) { toast(e.message, 'err'); }
});
$('#btnReloadSettings').addEventListener('click', async () => {
  try { await reloadAll(); toast('Yeniləndi', 'ok'); } catch (e) { toast(e.message, 'err'); }
});

/* ------------------------- live test ------------------------- */
function startLive() {
  if (S.liveTimer) return;
  const keys = [0, 16, 32, 48, 64, 80, 83, 33, 49, 65]; // Esc, `, Tab, Caps, LShift, LCtrl, Space, Q, A, Z
  const list = $('#liveList');
  list.innerHTML = '';
  keys.forEach(k => {
    const d = document.createElement('div');
    d.className = 'live-item';
    d.innerHTML = '<div class="name">' + (KEY_NAME[k] || k) + '</div>'
      + '<div class="bar"><i></i></div>'
      + '<div class="tiny val">adc: — · stroke: —</div>';
    d.dataset.k = k;
    list.appendChild(d);
  });

  S.liveTimer = setInterval(async () => {
    try {
      const rows = await rpc('readMagnetic', { keys });
      rows.forEach(r => {
        const el = list.querySelector('.live-item[data-k="' + r.keyValue + '"]');
        if (!el) return;
        const stroke = r.currentStroke;
        el.querySelector('.bar i').style.width = Math.min(100, (stroke / 400) * 100) + '%';
        el.querySelector('.val').textContent = 'adc: ' + r.adcValue + ' · stroke: ' + stroke;
      });
    } catch (e) { /* ignore */ }
  }, 120);
}

function stopLive() {
  if (S.liveTimer) { clearInterval(S.liveTimer); S.liveTimer = null; }
}

$('#btnLiveStart').addEventListener('click', startLive);
$('#btnLiveStop').addEventListener('click', stopLive);

/* ------------------------- boot ------------------------- */
(async function boot() {
  loadSyncPrefs();
  $('#vSyncBright').textContent = $('#syncBright').value;
  $$('#syncModeSeg .seg-btn').forEach(b => b.classList.toggle('active', b.dataset.sm === syncMode));
  renderSyncPreview();

  renderKeyboard();
  initAnim();
  try { await loadCatalog(); } catch (e) { toast('Düymə kataloqu yüklənmədi', 'err'); }
  renderMouse();
  renderAssignOptions();
  renderModes();
  renderMacroSlots();
  renderMacroSteps();

  const st = await refreshStatus();
  if (st && st.keyboard) await connectAndLoad();


  if (st && st.mouse) await mouseConnectAndLoad();
  await refreshProfiles();
})();

