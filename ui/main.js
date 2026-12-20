'use strict'
const $ = (s) => document.querySelector(s),
  main = $('main'),
  dlg = $('dialog'),
  tools = $('#tools')
const native = window.chrome?.webview
const send = (action, fields = {}) => native?.postMessage({ action, ...fields })
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => '&#' + c.charCodeAt(0) + ';')
const btn = (id, k, t = '', cl = '', title = t) =>
  '<button id="' +
  id +
  '" class="' +
  cl +
  '" title="' +
  esc(title) +
  '" aria-label="' +
  esc(title) +
  '">' +
  (k ? icon(k) : '') +
  (t ? '<span>' + esc(t) + '</span>' : '') +
  '</button>'
const norm = (s) =>
  s
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9 ]/g, ' ')
    .trim()
    .replace(/\s+/g, ' ')
const defaults = [
  ['shop', 'Customania', 'https://www.customania.com.co/'],
  ['google', 'Search Console', 'https://search.google.com/search-console/'],
  ['insta', 'Instagram', 'https://www.instagram.com/customaniacolombia/'],
  ['fb', 'Facebook', 'https://www.facebook.com/'],
  ['pc', 'Estado del PC'],
  ['play', 'Dónde Jugar', 'https://dondejugar.com.co/proximamente/'],
  ['notes', 'Notas'],
  ['mail', 'Correo', 'https://mail.google.com/'],
  ['cam', 'Cámaras', 'http://127.0.0.1:8765/'],
  ['files', 'Explorador de archivos'],
  ['chat', 'ChatGPT', 'https://chatgpt.com/'],
].map(([id, name, url]) => ({ id, name, url, kind: id === 'cam' ? 'cam' : url ? 'web' : id, art: id }))
let state = { items: [...defaults], notes: '', minimize: true, previews: true, light: true },
  page = 0,
  current = null,
  organize = false,
  voice = false,
  remote = null,
  shot = {},
  stats = {},
  timer,
  drag = null,
  opened = '',
  chosen = '',
  folder = '',
  listing = [],
  camFrame = '',
  camTime = 0
const pages = () => Math.max(1, Math.ceil(state.items.length / 12))
const get = (id) => state.items.find((x) => x.id === id)
const alias = {
  shop: 'customania custom mania custom manía custo manía costa manía tienda',
  google: 'google consola de google consola google consola search console google search console',
  insta: 'instagram insta',
  fb: 'facebook face feis',
  pc: 'estado del pc estado pc sistema computador ordenador rendimiento',
  play: 'donde jugar juegos',
  notes: 'notas nota bloc de notas',
  mail: 'correo correo electrónico gmail mail',
  cam: 'cámaras cámara seguridad visor',
  files: 'archivos explorador explorador de archivos carpetas',
  chat: 'chat gpt chatgpt asistente chat g p t chat jefe te',
}
const synonyms = {
  shop: [
    'custo mania',
    'custom mania',
    'costa mania',
    'custom mani a',
    'custom mania tienda',
    'tienda',
    'customania',
  ],
  google: ['google', 'consola de google', 'consola google', 'consola', 'google search console'],
  insta: ['insta'],
  fb: ['face', 'feis'],
  pc: ['estado', 'estado pc', 'sistema', 'computador', 'ordenador', 'rendimiento'],
  play: ['juegos'],
  notes: ['nota', 'bloc de notas'],
  mail: ['correo electronico', 'gmail', 'mail'],
  cam: ['camara', 'seguridad', 'visor'],
  files: ['archivos', 'explorador', 'carpetas'],
  chat: ['chat gpt', 'asistente', 'chat', 'chat g p t', 'chat jefe te', 'chat ge pe te'],
}
let nums =
  'cero uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece catorce quince dieciséis diecisiete dieciocho diecinueve veinte'
    .split(' ')
    .map(norm)
function command(text, fromPhone = false) {
  if (dlg.open) {
    if (fromPhone && $('#qr')) dlg.close()
    else return
  }
  let s = norm(text).replace(/ por favor$/, '')
  if (
    /^(vuelve|volver|regresa|regresar|ir|muestra|abre|salir)( a| al)?( el)? (mosaico|inicio|panel)$/.test(
      s,
    ) ||
    ['mosaico', 'inicio', 'volver', 'regresa', 'vuelve'].includes(s)
  )
    return home()
  if (['siguiente', 'siguiente pagina', 'pagina siguiente'].includes(s)) return change(1)
  if (['anterior', 'pagina anterior', 'anterior pagina'].includes(s)) return change(-1)
  if (!fromPhone && !/^(abre|abrir|muestra|ver|ventana) /.test(s)) return
  s = s
    .replace(/^(abre|abrir|muestra|ver) /, '')
    .replace(/^(la |el )?(ventana |pantalla )?(de )?(la |el )?(numero )?/, '')
  const index = /^\d+$/.test(s) ? Number(s) : nums.indexOf(s)
  const item =
    state.items.find((x) => norm(x.name) === s) ||
    state.items.find((x) => synonyms[x.id]?.includes(s)) ||
    state.items[index - 1]
  if (item) openTile(item)
  else notify('No encontré esa ventana. Prueba con su número.')
}
function save() {
  send('save', { data: JSON.stringify(state) })
  sync()
}
function sync() {
  send('sync', {
    catalog: JSON.stringify({
      items: state.items.map(({ id, name }) => ({ id, name })),
      current: current?.id || '',
      page: page + 1,
      pages: pages(),
    }),
    light: state.light,
    previews: state.previews,
    minimize: state.minimize,
  })
}
function notify(t) {
  const a = $('aside')
  a.textContent = t
  a.style.display = 'block'
  clearTimeout(timer)
  timer = setTimeout(() => (a.style.display = 'none'), 3900)
}
function globalBar() {
  $('#global').innerHTML =
    btn(
      'mic',
      'mic',
      current ? '' : voice ? 'Escuchando' : 'Voz',
      voice ? 'soft on' : 'soft',
      voice ? 'Desactivar micrófono' : 'Activar micrófono del PC',
    ) +
    (!current
      ? btn('phone', 'phone', 'Control móvil', remote ? 'soft on' : 'soft') +
        btn('prefs', 'gear', '', '', 'Ajustes')
      : '') +
    btn('min', 'mini', '', '', 'Minimizar') +
    btn('quit', 'close', '', '', 'Cerrar PCBoss')
  $('#mic').onclick = () => {
    send('voice', {
      on: !voice,
      words: state.items.map((x) => x.name).join(' ') + ' ' + Object.values(alias).join(' '),
    })
  }
  $('#min').onclick = () => send('min')
  $('#quit').onclick = () => send('quit')
  if (!current) {
    $('#phone').onclick = phone
    $('#prefs').onclick = settings
  }
}
function meters() {
  return ['CPU', 'RAM', 'Disco']
    .map((n, i) => {
      const v = [stats.cpu, stats.ram, stats.disk][i]
      return (
        '<div class="meter"><div class="ring" style="--tone:' +
        ['#49fcd5', '#5eb4ff', '#bd93ff'][i] +
        ';--v:' +
        (v || 0) +
        '%"><b>' +
        (v == null ? '–' : v + '%') +
        '</b></div><small>' +
        n +
        '</small></div>'
      )
    })
    .join('')
}
function updatePC() {
  document.querySelectorAll('.metrics').forEach((e) => (e.innerHTML = meters()))
  if ($('#hardware'))
    $('#hardware').textContent = stats.model
      ? stats.model +
        '  ·  ' +
        stats.total +
        ' GB de RAM  ·  ' +
        stats.free +
        ' GB libres en ' +
        stats.drive
      : 'Consultando Windows…'
}
function caption(x) {
  return (
    {
      pc: 'Rendimiento en tiempo real',
      notes: state.notes ? state.notes.length + ' caracteres' : 'Bloc personal',
      files: 'Este equipo',
      app: 'Aplicación de Windows',
      cam: camFrame ? 'Visor VTA+ · Vista periódica' : 'Visor VTA+',
    }[x.kind] || (shot[x.id] ? 'Última vista · ' : '') + new URL(x.url).hostname.replace(/^www\./, '')
  )
}
function tileContent(x) {
  if (x.kind === 'pc') return '<div class="metrics miniStats">' + meters() + '</div>'
  if (x.kind === 'notes' && state.notes)
    return '<div class="note">' + esc(state.notes.slice(0, 230)) + '</div>'
  const pic = x.kind === 'cam' ? camFrame : shot[x.id]
  return pic && state.previews
    ? '<img class="preview" alt="" src="data:image/jpeg;base64,' + pic + '">'
    : art(x.art, x.id)
}
function home() {
  if (dlg.open) dlg.close()
  if (current) send('hide')
  current = null
  opened = ''
  page = Math.min(page, pages() - 1)
  document.body.className = ''
  tools.innerHTML = ''
  globalBar()
  main.innerHTML = ''
  const visible = state.items.slice(page * 12, page * 12 + 12)
  visible.forEach((x, i) => {
    const n = page * 12 + i,
      e = document.createElement('section')
    e.className = 'tile'
    e.style.setProperty('--c', colors[x.art])
    e.dataset.id = x.id
    e.innerHTML =
      '<button class="open" aria-label="' +
      esc(x.name) +
      '"><div class="visual">' +
      tileContent(x) +
      '</div><span class="num">' +
      String(n + 1).padStart(2, '0') +
      '</span><div class="caption"><b>' +
      esc(x.name) +
      '</b><small>' +
      esc(caption(x)) +
      '</small></div><span class="go">' +
      icon(organize ? 'move' : 'arrow') +
      '</span></button>' +
      btn('edit' + n, 'dots', '', 'dots', 'Editar ' + x.name)
    e.querySelector('.dots').onclick = () => edit(x)
    e.querySelector('.open').onclick = () => (organize ? edit(x) : openTile(x))
    e.draggable = organize
    e.ondragstart = (ev) => {
      drag = n
      ev.dataTransfer.setData('text/plain', String(n))
    }
    e.ondragover = (ev) => {
      if (drag !== null) {
        ev.preventDefault()
        e.classList.add('over')
      }
    }
    e.ondragleave = () => e.classList.remove('over')
    e.ondrop = (ev) => {
      ev.preventDefault()
      if (drag !== null) {
        state.items.splice(n, 0, ...state.items.splice(drag, 1))
        drag = null
        save()
        home()
      }
    }
    e.ondragend = () => {
      drag = null
      e.classList.remove('over')
    }
    main.append(e)
  })
  if (visible.length < 12) {
    main.insertAdjacentHTML(
      'beforeend',
      '<button class="add" id="add"><span>' + icon('add', 29) + '</span><b>Añadir ventana</b></button>',
    )
    $('#add').onclick = () => edit()
  }
  $('footer').innerHTML =
    '<div class="row"><i class="dot"></i><span>' +
    state.items.length +
    ' ventanas</span> · <time></time><span id="date" class="optional"></span></div><div class="row">' +
    btn('prev', 'left', '', '', 'Página anterior') +
    '<span>' +
    (page + 1) +
    ' / ' +
    pages() +
    '</span>' +
    btn('next', 'right', '', '', 'Página siguiente') +
    '</div><div class="row">' +
    btn('order', 'move', organize ? 'Listo' : 'Organizar', organize ? 'on' : '') +
    btn('more', 'add', 'Añadir', 'soft') +
    '</div>'
  $('#prev').disabled = !page
  $('#next').disabled = page === pages() - 1
  $('#prev').onclick = () => change(-1)
  $('#next').onclick = () => change(1)
  $('#more').onclick = () => edit()
  $('#order').onclick = () => {
    organize = !organize
    home()
    if (organize) notify('Arrastra una ventana o cambia su posición desde el menú de tres puntos.')
  }
  clock()
  sync()
}
function clock() {
  if ($('time')) {
    let d = new Date()
    $('time').textContent = d.toLocaleTimeString('es-CO', {
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
    })
    $('#date').textContent = d.toLocaleDateString('es-CO', {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
    })
  }
}
function change(n) {
  page = Math.max(0, Math.min(pages() - 1, page + n))
  home()
}
function refresh(id) {
  let e = document.querySelector('[data-id="' + CSS.escape(id) + '"]'),
    x = get(id)
  if (e && x) {
    e.querySelector('.visual').innerHTML = tileContent(x)
    e.querySelector('small').textContent = caption(x)
  }
}
function openTile(x) {
  if (!x) return
  if (dlg.open) dlg.close()
  if (current) send('hide')
  page = Math.floor(state.items.indexOf(x) / 12)
  current = x
  organize = false
  document.body.className = 'focus'
  globalBar()
  tools.innerHTML = btn('back', 'grid', 'Mosaico', 'soft') + '<b>' + esc(x.name) + '</b>'
  $('#back').onclick = home
  main.innerHTML = ''
  sync()
  if (x.kind === 'web' || x.kind === 'cam') {
    opened = x.url
    tools.insertAdjacentHTML(
      'beforeend',
      btn('hist', 'left', '', '', 'Atrás') +
        btn('reload', 'reload', '', '', 'Recargar') +
        '<div class="url"></div>' +
        btn('external', 'arrow', 'Navegador', 'soft', 'Abrir en navegador predeterminado'),
    )
    $('.url').textContent = new URL(opened).origin
    $('#hist').onclick = () => send('back')
    $('#reload').onclick = () => openTile(x.kind === 'cam' ? x : current)
    $('#external').onclick = () => send('external', { url: opened })
    main.innerHTML = '<p>Abriendo ' + esc(x.name) + '…</p>'
    send('web', {
      id: x.id,
      url: x.url,
      cam: x.kind === 'cam',
      top: Math.round($('header').getBoundingClientRect().height * devicePixelRatio),
    })
  } else if (x.kind === 'notes') {
    main.innerHTML =
      '<section class="pad"><div class="between"><h2>Mis notas</h2><small id="saved">Guardado local</small></div><textarea maxlength="250000" placeholder="Escribe aquí…"></textarea></section>'
    let a = $('textarea')
    a.value = state.notes
    a.oninput = () => {
      state.notes = a.value
      $('#saved').textContent = 'Guardando…'
      send('save', { data: JSON.stringify(state) })
    }
    a.focus()
  } else if (x.kind === 'pc') {
    main.innerHTML =
      '<section class="big" style="text-align:center"><h2>Estado del PC</h2><p id="hardware"></p><div class="metrics" style="margin-top:6vh"></div><p>Uso de CPU, memoria y almacenamiento del sistema</p></section>'
    updatePC()
  } else if (x.kind === 'files') {
    main.innerHTML =
      '<section class="pad"><div class="row">' +
      btn('root', 'grid', 'Equipo', 'soft') +
      btn('parent', 'left', 'Subir', 'soft') +
      '<input id="filter" placeholder="Filtrar carpeta">' +
      btn('explore', 'folder', 'Windows', 'soft') +
      '</div><b id="dir"></b><div id="listing"></div></section>'
    $('#root').onclick = () => browse('')
    $('#filter').oninput = showFiles
    $('#explore').onclick = () => send('explorer', { path: folder })
    browse(folder)
  } else {
    main.innerHTML =
      '<section class="box"><h2>' +
      esc(x.name) +
      '</h2><p>Usa Ctrl + Alt + M o el botón flotante para regresar al mosaico.</p>' +
      btn('again', 'arrow', 'Abrir aplicación', 'soft') +
      '</section>'
    $('#again').onclick = () => send('launch', { id: x.id })
    $('#again').click()
  }
}
function browse(path) {
  $('#filter').value = ''
  $('#listing').textContent = 'Cargando…'
  send('list', { path })
}
function showFiles() {
  const list = $('#listing')
  list.innerHTML = ''
  for (const f of listing.filter((f) => norm(f.name).includes(norm($('#filter').value)))) {
    const b = document.createElement('button')
    b.className = 'entry'
    b.innerHTML = icon(f.dir ? 'folder' : 'file') + esc(f.name) + '<small>' + esc(f.size) + '</small>'
    b.onclick = () => (f.dir ? browse(f.path) : send('explorer', { path: f.path }))
    list.append(b)
  }
  if (!list.children.length) list.textContent = 'No hay elementos para mostrar.'
}
function modal(title, html) {
  dlg.innerHTML =
    '<div class="between"><h2>' +
    esc(title) +
    '</h2>' +
    btn('cancel', 'close', '', '', 'Cerrar') +
    '</div>' +
    html +
    '<p id="error" style="color:#ffadb5;margin-bottom:0"></p>'
  $('#cancel').onclick = () => dlg.close()
  if (!dlg.open) dlg.showModal()
}
function edit(x) {
  chosen = x?.path || ''
  modal(
    x ? 'Editar ventana' : 'Añadir ventana',
    '<label>Nombre</label><input id="name" maxlength="40" placeholder="Ej. WhatsApp" value="' +
      esc(x?.name) +
      '">' +
      (!x
        ? '<label>Tipo de ventana</label><select id="kind"><option value="web">Página web</option><option value="app">Aplicación de Windows</option></select>'
        : '') +
      '<div id="detail"></div>' +
      (x
        ? '<label>Posición</label><input type="number" id="pos" min="1" max="' +
          state.items.length +
          '" value="' +
          (state.items.indexOf(x) + 1) +
          '">'
        : '') +
      '<div class="actions">' +
      (x ? btn('remove', null, 'Quitar', 'danger') : '') +
      btn('ok', null, 'Guardar', 'primary') +
      '</div>',
  )
  const kind = () => x?.kind || $('#kind').value
  function detail() {
    $('#detail').innerHTML =
      kind() === 'web'
        ? '<label>Dirección</label><input id="address" placeholder="https://…" value="' +
          esc(x?.url) +
          '">'
        : kind() === 'app'
          ? '<p id="picked" style="word-break:break-all">' +
            esc(chosen || 'Selecciona un programa instalado en tu equipo.') +
            '</p>' +
            btn('choose', 'folder', 'Elegir .exe', 'soft')
          : kind() === 'cam'
            ? '<p>Visor VTA+ · 127.0.0.1:8765</p>' +
              btn('link', 'folder', 'Vincular Visor VTA+', 'soft')
            : ''
    if ($('#choose')) $('#choose').onclick = () => send('pick')
    if ($('#link')) $('#link').onclick = () => send('link')
  }
  if (!x) $('#kind').onchange = detail
  detail()
  $('#ok').onclick = () => {
    const err = (t) => ($('#error').textContent = t),
      name = $('#name').value.trim()
    if (!norm(name) || state.items.some((y) => x !== y && norm(y.name) === norm(name)))
      return err('Escribe un nombre único para esta ventana.')
    let y = x ? { ...x } : { id: 'u' + Date.now(), art: kind(), kind: kind() }
    y.name = name
    if (kind() === 'web') {
      try {
        let v = $('#address').value.trim()
        if (!v) throw 0
        let u = new URL(v.includes('://') ? v : 'https://' + v)
        if (!/^https?:$/.test(u.protocol) || u.username || u.password) throw 0
        y.url = u.href
      } catch {
        return err('Usa una dirección web HTTP o HTTPS sin contraseñas.')
      }
    }
    if (kind() === 'app') {
      if (!chosen) return err('Elige el programa.')
      y.path = chosen
    }
    let n = x ? Number($('#pos').value) - 1 : state.items.length
    if (!Number.isInteger(n) || n < 0 || (x && n >= state.items.length))
      return err('Posición incorrecta.')
    if (x) {
      state.items.splice(state.items.indexOf(x), 1)
      delete shot[x.id]
      send('forget', { id: x.id })
    }
    state.items.splice(n, 0, y)
    page = Math.floor(n / 12)
    save()
    home()
  }
  if (x)
    $('#remove').onclick = () => {
      modal(
        '¿Quitar ' + x.name + '?',
        '<p>Se quitará el acceso del panel. Podrás agregarlo otra vez.</p>' +
          btn('yes', null, 'Quitar ventana', 'danger soft'),
      )
      $('#yes').onclick = () => {
        state.items = state.items.filter((y) => x.id !== y.id)
        send('forget', { id: x.id })
        save()
        home()
      }
    }
  if (!x) {
    const missing = defaults.filter((d) => !get(d.id))
    if (missing.length) {
      dlg.insertAdjacentHTML(
        'beforeend',
        '<label>Recuperar una ventana original</label><select id="restore"><option value="">Selecciona…</option>' +
          missing.map((d) => '<option value="' + d.id + '">' + esc(d.name) + '</option>').join('') +
          '</select>',
      )
      $('#restore').onchange = (e) => {
        let d = missing.find((d) => d.id === e.target.value)
        if (d) {
          state.items.push({ ...d })
          page = pages() - 1
          save()
          home()
        }
      }
    }
  }
}
function settings() {
  modal(
    'Ajustes',
    '<p>PCBoss · Windows x64</p>' +
      [
        ['light', 'Ahorrar RAM al volver al mosaico'],
        ['previews', 'Mostrar miniaturas de páginas y cámaras'],
        ['minimize', 'Minimizar otras aplicaciones al iniciar'],
      ]
        .map(
          ([key, t]) =>
            '<label><input id="' +
            key +
            '" type="checkbox" ' +
            (state[key] ? 'checked' : '') +
            '>' +
            t +
            '</label>',
        )
        .join('') +
      '<p>Con el ahorro activo se cierran las vistas web al salir. Guarda los formularios antes de cambiar de ventana. Las miniaturas se mantienen solo en memoria.</p><h3>Comandos de voz</h3><p>«Abre ventana cámaras», «abre el asistente», «abre ventana tres» o «vuelve a mosaico». En el PC, activa Voz para escuchar sin conexión. Para Customania también puedes decir «abre tienda».</p><p>Esc vuelve al mosaico. Ctrl + Alt + M también funciona desde otras aplicaciones.</p>' +
      btn('ok', null, 'Guardar', 'primary wide'),
  )
  $('#ok').onclick = () => {
    for (const k of ['light', 'previews', 'minimize']) state[k] = $('#' + k).checked
    if (!state.previews) {
      shot = {}
      camFrame = ''
    }
    save()
    home()
  }
}
function phone() {
  modal(
    'Control móvil',
    remote
      ? '<img id="qr" src="data:image/png;base64,' +
          remote.qr +
          '"><p>Escanea el QR con la cámara de Android y toca <b>Abrir PCBoss Voz</b>. También puedes conectar la app manualmente.</p><div style="text-align:center"><code>' +
          esc(remote.host) +
          '</code><br><code>' +
          esc(remote.key) +
          '</code></div><p>La clave cambia al desconectar. No la compartas.</p><label><input type="checkbox" id="share" ' +
          (remote.share ? 'checked' : '') +
          '>Compartir el mosaico y la ventana activa</label><p></p>' +
          btn('stop', null, 'Desconectar', 'danger soft wide')
      : '<p>Conecta el PC y el celular a la misma red privada. El control puede abrir las ventanas configuradas y regresar al mosaico.</p><p>Selecciona la IP de tu red de confianza o la dirección 100.x de Tailscale para usarlo fuera de casa. El servidor usa HTTP sin cifrar dentro de esa red.</p><label><input type="checkbox" id="share">Permitir ver el mosaico y la ventana activa</label><p>Puede mostrar cámaras, notas, archivos y sesiones privadas a quien tenga la clave. Para compartir imágenes usa Tailscale.</p><select id="adapters"></select><br><br>' +
          btn('start', 'phone', 'Generar QR', 'primary wide'),
  )
  if (remote)
    $('#share').onchange = () => {
      remote.share = $('#share').checked
      send('share', { share: remote.share })
    }
  if (remote)
    $('#stop').onclick = () => {
      send('stop')
      remote = null
      dlg.close()
      globalBar()
    }
  else {
    send('adapters')
    $('#start').onclick = () => send('start', { ip: $('#adapters').value, share: $('#share').checked })
  }
}
function receive(m) {
  switch (m.type) {
    case 'ready':
      if (m.data) state = { ...state, ...JSON.parse(m.data) }
      home()
      break
    case 'saved':
      if ($('#saved')) $('#saved').textContent = 'Guardado en el PC'
      break
    case 'stats':
      stats = m
      updatePC()
      break
    case 'voice':
      voice = m.on
      globalBar()
      if (m.text) notify(m.text)
      break
    case 'speech':
      command(m.text, m.mobile)
      break
    case 'home':
      home()
      break
    case 'remote':
      if (dlg.open && !$('#qr')) return
      if (dlg.open) dlg.close()
      if (m.id === 'home') home()
      else if (m.id === 'prev' || m.id === 'next') change(m.id === 'prev' ? -1 : 1)
      else openTile(get(m.id))
      break
    case 'paired':
      remote = m
      globalBar()
      phone()
      break
    case 'adapters':
      if ($('#adapters'))
        $('#adapters').innerHTML = m.ips.map((ip) => '<option>' + esc(ip) + '</option>').join('')
      break
    case 'picked':
      chosen = m.path
      if ($('#picked')) {
        $('#picked').textContent = chosen
        if (!$('#name').value) $('#name').value = m.name
      }
      break
    case 'message':
      if (dlg.open) $('#error').textContent = m.text
      else notify(m.text)
      break
    case 'location':
      if (current?.id === m.id && $('.url')) {
        opened = m.url
        $('.url').textContent = new URL(m.url).origin
        $('#reload').onclick = () => send('reload')
      }
      break
    case 'shot':
      if (state.previews && get(m.id)) {
        shot[m.id] = m.data
        refresh(m.id)
      }
      break
    case 'camera':
      if (state.previews) {
        camFrame = m.data
        camTime = Date.now()
        refresh('cam')
      }
      break
    case 'fail':
      if (current?.id !== m.id) return
      main.innerHTML =
        '<div class="box"><h2>' +
        esc(current.name) +
        '</h2><p>' +
        esc(m.text) +
        '</p><div class="actions">' +
        (current.kind === 'cam' ? btn('link', 'folder', 'Vincular visor', 'soft') : '') +
        btn('retry', 'reload', 'Reintentar', 'primary') +
        '</div></div>'
      $('#retry').onclick = () => openTile(current)
      if ($('#link')) $('#link').onclick = () => send('link')
      break
    case 'files':
      if (!$('#listing')) return
      folder = m.path
      listing = m.list
      $('#dir').textContent = m.label
      $('#parent').disabled = !folder
      $('#parent').onclick = () => browse(m.parent)
      showFiles()
      break
  }
}
document.onkeydown = (e) => {
  if (dlg.open) return
  if (e.key === 'Escape' && current) home()
  if (!current) {
    if (e.key === 'ArrowRight') change(1)
    if (e.key === 'ArrowLeft') change(-1)
    if (/^[1-9]$/.test(e.key)) openTile(state.items[page * 12 + Number(e.key) - 1])
  }
}
setInterval(() => {
  clock()
  if (camFrame && Date.now() - camTime > 12500) {
    camFrame = ''
    refresh('cam')
  }
}, 1000)
if (native) {
  native.addEventListener('message', (e) => receive(e.data))
  send('ready')
} else home()
