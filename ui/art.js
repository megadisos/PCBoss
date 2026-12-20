const paths = {
  monitor:
    '<rect x="2" y="4" width="20" height="14" rx="2"/><path d="M12 18v3M8 21h8M8 11h8M13 8l3 3-3 3"/>',
  mic: '<rect x="9" y="2" width="6" height="13" rx="3"/><path d="M5 10v2a7 7 0 0014 0v-2M12 19v3"/>',
  phone: '<rect x="5.5" y="2" width="13" height="20" rx="3"/><path d="M11 18h2"/>',
  gear: '<circle cx="12" cy="12" r="3"/><path d="M9 4l1-2h4l1 2 2 1 3 .2 2 3.5-1.7 2v2.7l1.7 2-2 3.5-3 .1-2 1-1 2h-4l-1-2-2-1-3-.1-2-3.5 1.7-2v-2.7l-1.7-2L4 5.2 7 5Z"/>',
  mini: '<path d="M5 12h14"/>',
  close: '<path d="M6 6l12 12M6 18L18 6"/>',
  add: '<path d="M12 4v16M4 12h16"/>',
  dots: '<path stroke-width="3.2" d="M5 12h.01M12 12h.01M19 12h.01"/>',
  arrow: '<path d="M5 19L18 6M6 6h12v12"/>',
  left: '<path d="M15 5l-7 7 7 7"/>',
  right: '<path d="M9 5l7 7-7 7"/>',
  grid: '<path d="M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z"/>',
  reload: '<path d="M20 10a8 8 0 10-.5 6M20 4v6h-6"/>',
  folder: '<path d="M2 6q0-2 2-2h5l3 3h8q2 0 2 2v9q0 2-2 2H4q-2 0-2-2z"/>',
  file: '<path d="M5 2h9l5 5v15H5zM14 2v6h5"/>',
  move: '<path d="M12 2v20M2 12h20M8 6l4-4 4 4M8 18l4 4 4-4M6 8l-4 4 4 4M18 8l4 4-4 4"/>',
  pulse: '<path d="M2 12h5l3-8 4 16 3-8h5"/>',
}
const icon = (k, w = 19) =>
  '<svg aria-hidden="true" width="' +
  w +
  '" height="' +
  w +
  '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">' +
  paths[k] +
  '</svg>'
const colors = {
  shop: '#28d9ff',
  google: '#58afff',
  insta: '#ff4eb6',
  fb: '#468cff',
  pc: '#44edce',
  play: '#a77bff',
  notes: '#ffc55a',
  mail: '#ff606a',
  cam: '#20e5d8',
  files: '#ffb443',
  chat: '#50e9b4',
  web: '#4db8ff',
  app: '#a78bff',
}
function art(k, id) {
  const c = colors[k],
    arts = {
      shop: '<path d="M-21-34l-26 15 11 19 10-5v39h52V-5l10 5 11-19-26-15-9-2Q0-18-12-36Z" fill="url(#shade)" stroke="#c2faff" stroke-width="1.7" stroke-linejoin="round"/><path d="M-13-35Q0-10 13-35M-26-5l2-13m50 13-2-13M-25 29h50" fill="none" stroke="#ccffff" opacity=".6"/><path d="M11-8a14 14 0 100 21L4 6a5 5 0 110-7z" fill="#f4ffff"/><path d="M11-14v10m-5-5h10" stroke="#fff" stroke-width="2"/>',
      google: [
        [-36, 31, '#4285ff'],
        [-16, 55, '#ff4945'],
        [4, 41, '#ffbf12'],
        [24, 71, '#25df89'],
      ]
        .map(
          ([x, h, f]) =>
            '<g transform="translate(' +
            x +
            ',' +
            (33 - h) +
            ')"><rect width="15" height="' +
            h +
            '" rx="4" fill="' +
            f +
            '"/><path d="M1 5Q1 1 6 1H12" stroke="white" fill="none" opacity=".52" stroke-width="2"/><path d="M12 4v' +
            (h - 8) +
            '" stroke="#0003" stroke-width="4"/></g>',
        )
        .join(''),
      insta:
        '<rect x="-36" y="-36" width="72" height="72" rx="21" fill="url(#ig)" stroke="#ffabdb" stroke-width="1.2"/><g stroke="white" stroke-width="4.7" fill="none"><rect x="-24" y="-24" width="48" height="48" rx="14"/><circle r="11.4"/></g><circle cx="14" cy="-14" r="3.3" fill="white"/>',
      fb: '<circle r="37" fill="url(#fb)" stroke="#74cfff" stroke-width="1.6"/><path d="M-6 36V8h-9V-3h9v-7Q-6-25 10-25l9 1v10h-8q-5 0-5 6v5h12L16 8H6v28Q0 38-6 36" fill="#fff"/>',
      play: '<path d="M-10-20C-35-33-41-8-45 18c-2 16 9 21 19 10l12-12h28l12 12c10 11 21 6 19-10C41-8 35-33 10-20z" fill="url(#shade)" stroke="#dfc4ff" stroke-width="2.5"/><path d="M-31-2h18m-9-9V7" stroke="white" stroke-width="5" stroke-linecap="round"/><circle cx="18" cy="3" r="4" fill="#52ffff"/><circle cx="28" cy="-7" r="4" fill="#ff91f7"/><path d="M-6 6h12" stroke="white" stroke-width="2"/>',
      notes:
        '<path d="M-30-28q0-6 6-6h48q6 0 6 6v46L13 35h-37q-6 0-6-6Z" fill="url(#gold)" stroke="#fff0ba" stroke-width="1.5"/><path d="M13 35V24q0-6 6-6h11" fill="#fff3c9"/><path d="M-16-15h32m-32 12h32m-32 12h17" stroke="#9e4b11" stroke-width="4" stroke-linecap="round"/>',
      mail: '<path fill="#fff" d="M-35-19h70v46h-70z"/><path fill="#4285f4" d="M-41-13l16 11v30h-10q-6 0-6-6Z"/><path fill="#34c87b" d="M41-13L25-2v30h10q6 0 6-6Z"/><path fill="#fa4940" d="M-41-11v-9q0-14 13-7L0-6l28-21q13-7 13 7v9L0 14Z"/><path d="M25-25l4-3q12-6 12 8v9L25 1Z" fill="#ffbd13"/><path d="M-25-25l-4-3q-12-6-12 8v9l16 12Z" fill="#bc2531"/>',
      files:
        '<path d="M-41-23q0-6 6-6h22l9 9h38q6 0 6 6v39h-81Z" fill="#ff9c16" stroke="#ffd980" stroke-width="2"/><rect x="-34" y="-15" width="68" height="36" fill="#fff5c9" rx="3"/><path d="M-42-4q0-6 6-6h72q6 0 6 6l-3 28q0 6-6 6h-66q-6 0-6-6Z" fill="url(#gold)" stroke="#fff4bc" stroke-width="1.5"/>',
      cam: '<path d="M22 5v16h16m0-12v25" stroke="#89d6db" stroke-width="8" fill="none" stroke-linecap="round" stroke-linejoin="round"/><g transform="rotate(-20) translate(0 -6)"><rect x="-34" y="-17" width="70" height="39" rx="12" fill="url(#shade)" stroke="#c9ffff" stroke-width="2"/><ellipse cx="-27" cy="2" rx="14" ry="19" fill="#072437" stroke="#baffff" stroke-width="3"/><ellipse cx="-27" cy="2" rx="8" ry="12" stroke="#22ffef" stroke-width="3" fill="#00404f"/><ellipse cx="-29" cy="-2" rx="2" ry="3" fill="white"/><path d="M-45-7l7-12q2-5 10-5h59l8 17H-6l-8-10h-16z" fill="#bfffff"/><circle cx="22" cy="5" r="3" fill="white"/></g>',
      chat: Array.from(
        { length: 6 },
        (_, i) =>
          '<path transform="rotate(' +
          i * 60 +
          ')" d="M-11-6v-15a16 16 0 0 1 29-9l4 6M-11-6L9 6" fill="none" stroke="#a9ffdf" stroke-width="5.5" stroke-linejoin="round"/>',
      ).join(''),
      web: '<g fill="none" stroke="#aefaff" stroke-width="3"><circle r="34"/><ellipse rx="16" ry="34"/><path d="M-34 0h68M-29-17h58M-29 17h58"/></g>',
      app: '<g stroke="#e6daff" stroke-width="3" fill="url(#shade)"><rect x="-38" y="-27" width="76" height="48" rx="6"/><path d="M0 21v10m-20 1h40"/></g>',
    }
  const grad = (n, stops, attr = 'x2="0" y2="1"') =>
    '<linearGradient id="' +
    n +
    '" ' +
    attr +
    '>' +
    stops
      .map((s, i) => '<stop offset="' + i / (stops.length - 1) + '" stop-color="' + s + '"/>')
      .join('') +
    '</linearGradient>'
  return (
    '<svg class="art" viewBox="-135 -61 270 132"><defs>' +
    grad('shade', ['#efffff', c, '#32327a'], 'x2=".75" y2="1"') +
    grad(
      'ig',
      ['#ffda51', '#ff5c2c', '#fb1b84', '#8725ed', '#485cf3'],
      'x1="0" y1="1" x2=".68" y2="0"',
    ) +
    grad('gold', ['#ffe995', '#ffbd36', '#fd8d12']) +
    grad('fb', ['#22acff', '#1051ee']) +
    '<radialGradient id="base"><stop stop-color="' +
    c +
    '" stop-opacity=".65"/><stop offset="1" stop-color="' +
    c +
    '" stop-opacity="0"/></radialGradient></defs><g fill="none" stroke="' +
    c +
    '"><ellipse cy="48" rx="86" ry="11" opacity=".18" stroke-dasharray="14 8 33 9"/><ellipse cy="48" rx="67" ry="8" opacity=".32"/><ellipse cy="48" rx="50" ry="5.5" opacity=".58"/><ellipse cy="48" rx="66" ry="9" stroke="none" fill="url(#base)"/></g><g transform="translate(0 -6)" style="filter:drop-shadow(0 3px 1px #03061580) drop-shadow(0 0 12px ' +
    c +
    '66)">' +
    arts[k] +
    '</g></svg>'
  ).replace(/id="|url\(#/g, (s) => s + id + '-')
}
