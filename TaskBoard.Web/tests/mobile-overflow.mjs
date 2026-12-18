// Prueba automática: ninguna pantalla debe desplazarse en horizontal en móvil.
// Recorre las pantallas con anchos de 360, 390 y 412 px y falla si scrollWidth > clientWidth.
//
// Uso (con la API en :5057 y la web en :4300, ver README):
//   npm run test:mobile
// Variables: BASE_URL, API_URL, TEST_EMAIL, TEST_PASSWORD, BROWSER_PATH (Edge/Chrome), WIDTHS="360,390,412", SHOTS_DIR
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import path from 'node:path';

const BASE = process.env.BASE_URL ?? 'http://localhost:4300';
const API = process.env.API_URL ?? 'http://localhost:5057/api';
const EMAIL = process.env.TEST_EMAIL ?? 'fase1@test.local';
const PASSWORD = process.env.TEST_PASSWORD ?? 'Prueba12345';
const WIDTHS = (process.env.WIDTHS ?? '360,390,412').split(',').map(Number);
const SHOTS = process.env.SHOTS_DIR;
const BROWSER =
  process.env.BROWSER_PATH ??
  ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Google/Chrome/Application/chrome.exe'].find(p => fs.existsSync(p));

async function call(token, route, method = 'GET', body) {
  const r = await fetch(API + route, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: 'Bearer ' + token } : {}) },
    body: body ? JSON.stringify(body) : undefined
  });
  const text = await r.text();
  return { status: r.status, data: text ? JSON.parse(text) : null };
}

// ── Sesión de prueba (se registra si no existe) ──
let auth = await call(null, '/auth/register', 'POST', { email: EMAIL, password: PASSWORD });
if (auth.status !== 200) auth = await call(null, '/auth/login', 'POST', { email: EMAIL, password: PASSWORD });
if (auth.status !== 200) throw new Error('No se pudo iniciar sesión con el usuario de prueba');
const token = auth.data.token;

// Un entreno en curso con una rutina, para ver también la barra y el detalle
let active = (await call(token, '/workoutsessions/active')).data;
let startedHere = false;
// Un entreno de otro día saca el aviso "¿Terminaste el entreno de ayer?", que tapa los botones
if (active?.startedAt && Date.now() - Date.parse(active.startedAt) > 12 * 3600 * 1000) {
  await call(token, `/workoutsessions/${active.id}/finish`, 'POST', {});
  active = null;
}
if (!active) {
  const routines = (await call(token, '/routines')).data ?? [];
  const started = await call(token, '/workoutsessions/start', 'POST', { routineIds: routines.slice(0, 2).map(r => r.id) });
  active = started.data;
  startedHere = started.status === 201;
}
const finished = (await call(token, '/workoutsessions')).data?.find(s => s.status === 'Finished');

// El entreno en curso con ejercicios en los tres estados (hecho, saltado y a medias) y uno pendiente
if (active) {
  const full = (await call(token, `/workoutsessions/${active.id}`)).data;
  const known = new Set(full.exercises.map(e => e.exerciseId));
  for (const e of ((await call(token, '/exercises')).data ?? []).filter(e => e.type === 'Strength' && !known.has(e.id))) {
    if (full.exercises.length >= 4) break;
    full.exercises.push((await call(token, `/workoutsessions/${active.id}/exercises`, 'POST', { exerciseId: e.id })).data);
  }
  const [one, two, three] = full.exercises.sort((x, y) => x.order - y.order);
  const strength = { weight: 60, reps: 8 };
  if (one && !one.sets.length) await call(token, `/workoutsessions/${active.id}/exercises/${one.id}/sets`, 'POST', strength);
  if (three && !three.sets.length) await call(token, `/workoutsessions/${active.id}/exercises/${three.id}/sets`, 'POST', strength);
  if (one) await call(token, `/workoutsessions/${active.id}/exercises/${one.id}/status`, 'PUT', { status: 'Done' });
  if (two) await call(token, `/workoutsessions/${active.id}/exercises/${two.id}/status`, 'PUT', { status: 'Skipped' });
}
const exercises = (await call(token, '/exercises')).data ?? [];

// El diálogo de clasificar solo sale si queda algún ejercicio por clasificar
if (!(await call(token, '/exercises/auto-classify?dryRun=true', 'POST')).data?.length) {
  await call(token, '/exercises', 'POST', { name: 'Flexiones de prueba', muscleGroup: 'Pecho', type: 'Strength' });
}

// Una tarea larga con pasos y área, para ver las tarjetas y el detalle
let longTask = (await call(token, '/tasks')).data?.find(t => t.kind !== 'Simple');
if (!longTask) {
  const areas = (await call(token, '/areas')).data;
  longTask = (await call(token, '/tasks', 'POST', {
    title: 'Curso de prueba con un título bastante largo para comprobar que no desborda', kind: 'Course',
    areaId: areas[0].id, targetMinutes: 2400, dueDate: '2027-03-01', url: 'https://example.com/curso',
    description: 'Notas de prueba'
  })).data;
  await call(token, '/tasks', 'POST', { title: 'Módulo uno', parentId: longTask.id });
}

// Un horario de hoy con un bloque de cada clase, para ver la línea de tiempo
const todayMadrid = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Madrid' }).format(new Date());
if (!(await call(token, `/day/${todayMadrid}`)).data?.blocks.length) {
  for (const block of [
    { start: '09:00', end: '11:30', title: 'Ciberseguridad con un título bastante largo para comprobar', kind: 'Study', areaId: (await call(token, '/areas')).data[0].id, details: 'Módulo 1, vídeo y ejercicios' },
    { start: '11:30', end: '12:00', title: 'Descanso', kind: 'Break' },
    { start: '18:00', end: '19:00', title: 'Gimnasio', kind: 'Gym' }
  ]) await call(token, `/day/${todayMadrid}/blocks`, 'POST', block);
}

const screens = [
  ['inicio', '/home'],
  // Con la API apuntando a tests/fake-github.mjs (sin él, salen como «sin conectar»)
  ['cerebro', '/brain/today'], ['cerebro-capturas', '/brain/captures'],
  ['cerebro-nota', '/brain/note?path=20-Notas%2FCriptografia.md'],
  ['hoy', `/day/${todayMadrid}`], ['hoy-vacio', '/day/2030-01-01'],
  ['tareas-detalle', `/tasks/${longTask.id}`],
  ['tareas', '/tasks/list'], ['tareas-estadisticas', '/tasks/stats'],
  ['habitos', '/habits/week'], ['habitos-estadisticas', '/habits/stats'],
  ['gym-entreno', '/gym/today'], ['gym-calendario', '/gym/calendar'], ['gym-rutinas', '/gym/routines'], ['gym-ejercicios', '/gym/exercises'],
  ['gym-progreso-resumen', '/gym/progress?tab=overview'],
  ['gym-progreso-ejercicio', `/gym/progress?tab=exercise&exercise=${exercises[0]?.id ?? 0}`],
  ['gym-progreso-musculos', '/gym/progress?tab=muscles'], ['gym-progreso-cuerpo', '/gym/progress?tab=body'],
  ['gym-progreso-tiempo', '/gym/progress/time'],
  ['gym-entreno-en-curso', `/gym/sessions/${active?.id}`],
  ...(finished ? [['gym-resumen', `/gym/sessions/${finished.id}/summary`], ['gym-entreno-terminado', `/gym/sessions/${finished.id}`]] : []),
  ['ajustes', '/settings'], ['ajustes-cuerpo', '/settings/body'], ['ajustes-entreno', '/settings/gym'],
  ['ajustes-notificaciones', '/settings/notifications'], ['ajustes-conexiones', '/settings/connections'], ['ajustes-contrasena', '/settings/password']
];

// Diálogos y pantallas que se abren con un clic: [nombre, url, función que abre]
const text = (re) => (p) => p.getByRole('button', { name: re }).first().click();
const dialogs = [
  ['dialogo-idea', '/home', async p => {
    // Con un entreno en curso el botón se oculta: aquí se simula que no lo hay
    await p.route(/api\/workoutsessions\/active/i, r => r.fulfill({ status: 204 }));
    await p.reload();
    await p.getByRole('button', { name: 'Apuntar una idea' }).click();
    await p.getByRole('radio', { name: 'Enlace' }).click();
  }],
  ['cerebro-buscar', '/brain/search', async p => {
    await p.getByRole('searchbox').fill('cripto');
    await p.locator('.result').first().waitFor();
  }],
  ['inicio-edicion', '/home', p => p.getByRole('button', { name: 'Editar Inicio' }).click()],
  ['dialogo-widget', '/home', async p => {
    await p.getByRole('button', { name: 'Editar Inicio' }).click();
    await p.getByRole('button', { name: /añadir widget/i }).click();
  }],
  ['dialogo-apuntar-tiempo', `/tasks/${longTask.id}`, p => p.getByRole('button', { name: /apuntar tiempo/i }).click()],
  ['dialogo-bloque', `/day/${todayMadrid}`, p => p.getByRole('button', { name: /añadir bloque/i }).click()],
  ['dialogo-tarea-nueva', '/tasks/list', async p => {
    await p.getByRole('button', { name: /nueva tarea/i }).click();
    await p.getByRole('radio', { name: /curso/i }).click();
  }],
  ['dialogo-medicion', '/settings/body', p => p.locator('button.add').first().click()],
  ['dialogo-terminar-entreno', `/gym/sessions/${active?.id}`, p => p.locator('.finish-btn').click()],
  ['dialogo-cambiar-ejercicio', `/gym/sessions/${active?.id}`, async p => {
    // Un pendiente sin series: si está plegado el primer toque lo abre; el segundo abre el menú
    const title = p.locator('app-session-exercise-card:has(article[data-state="pending"]) .title').first();
    await title.click();
    if (!(await p.getByRole('menuitem', { name: /Cambiar por otro/ }).isVisible().catch(() => false))) await title.click();
    await p.getByRole('menuitem', { name: /Cambiar por otro/ }).click();
  }],
  ['dialogo-editar-desde-entreno', `/gym/sessions/${active?.id}`, async p => {
    const title = p.locator('app-session-exercise-card:has(article[data-state="pending"]) .title').first();
    await title.click();
    if (!(await p.getByRole('menuitem', { name: /Editar ejercicio/ }).isVisible().catch(() => false))) await title.click();
    await p.getByRole('menuitem', { name: /Editar ejercicio/ }).click();
  }],
  ['dialogo-ejercicio-tocar-fila', '/gym/exercises', p => p.locator('button.main').first().click()],
  ['dialogo-ejercicio-editar', '/gym/exercises', async p => {
    await p.locator('button[aria-label^="Acciones para"]').first().click();
    await p.getByRole('menuitem', { name: /editar/i }).first().click();
  }],
  ['rutina-editar', '/gym/routines', async p => {
    await p.locator('.routine-card button[aria-label="Más acciones"]').first().click();
    await p.getByRole('menuitem', { name: /editar/i }).first().click();
  }],
  ['dialogo-token', '/settings/connections', p => p.getByRole('button', { name: /crear token/i }).click()],
  ['dialogo-ejercicio-nuevo', '/gym/routines', async p => {
    await p.getByPlaceholder('Busca por nombre o grupo muscular').fill('zzz');
    await p.getByRole('option', { name: /crear ejercicio nuevo/i }).click();
  }],
  ['ajustes-entreno-desplegable', '/settings/gym', p => p.locator('app-gym-settings mat-form-field').first().click({ position: { x: 100, y: 25 } })],
  ['dialogo-clasificar', '/gym/exercises', p => p.getByRole('button', { name: /clasificar/i }).first().click()]
];

async function measure(page) {
  return page.evaluate(() => {
    const doc = document.documentElement;
    const vw = doc.clientWidth;
    const offenders = [];
    const insideFixed = (el) => {
      for (let n = el; n && n !== document.body; n = n.parentElement) if (getComputedStyle(n).position === 'fixed') return true;
      return false;
    };
    const insideScroller = (el) => {
      for (let p = el.parentElement; p && p !== document.body; p = p.parentElement) {
        const o = getComputedStyle(p).overflowX;
        if (o === 'auto' || o === 'scroll') return true;
      }
      return false;
    };
    for (const el of document.querySelectorAll('body *')) {
      const r = el.getBoundingClientRect();
      if (r.width === 0 || r.height === 0) continue;
      if (r.right <= vw + 1 && r.left >= -1) continue;
      if (insideFixed(el) || insideScroller(el)) continue;
      const cls = typeof el.className === 'string' ? el.className.trim().split(/\s+/).slice(0, 2).join('.') : '';
      const parent = el.parentElement ? el.parentElement.tagName.toLowerCase() : '';
      offenders.push({ right: r.right, text: `${parent} > ${el.tagName.toLowerCase()}${cls ? '.' + cls : ''} [${Math.round(r.left)}→${Math.round(r.right)}]` });
    }
    offenders.sort((x, y) => y.right - x.right);
    const smallFields = [...document.querySelectorAll('input:not([type=hidden]):not([type=checkbox]):not([type=radio]), select, textarea')]
      .filter(el => el.getBoundingClientRect().width > 0 && parseFloat(getComputedStyle(el).fontSize) < 16)
      .map(el => `${el.tagName.toLowerCase()}${el.getAttribute('formcontrolname') ? '[' + el.getAttribute('formcontrolname') + ']' : ''} ${getComputedStyle(el).fontSize}`);
    // Las pestañas de una sección deben verse todas, sin desplazar la barra
    const hiddenTabs = [...document.querySelectorAll('.tb-segmented')].some(el => el.scrollWidth > el.clientWidth + 1);
    return { hiddenTabs, smallFields, scrollWidth: doc.scrollWidth, clientWidth: vw, bodyScrollWidth: document.body.scrollWidth, offenders: offenders.slice(0, 8).map(o => o.text) };
  });
}

const browser = await chromium.launch({ executablePath: BROWSER });
const failures = [];
let checked = 0;

for (const width of WIDTHS) {
  const ctx = await browser.newContext({
    viewport: { width, height: 800 }, deviceScaleFactor: 2, isMobile: true, hasTouch: true, locale: 'es-ES'
  });
  await ctx.addInitScript(a => {
    localStorage.setItem('taskboard_token', a.token); localStorage.setItem('taskboard_refresh_token', a.refreshToken);
    localStorage.setItem('taskboard_email', a.email);
  }, auth.data);
  const page = await ctx.newPage();

  // El desplegable de Ajustes → Entreno: el campo ocupa la tarjeta y el panel no es más estrecho que el campo
  const checkSelectPanel = async (w) => {
    const m = await page.evaluate(() => {
      const field = document.querySelector('app-gym-settings mat-form-field').getBoundingClientRect();
      const card = document.querySelector('app-gym-settings .group').getBoundingClientRect();
      const panel = document.querySelector('.mat-mdc-select-panel').getBoundingClientRect();
      const options = [...document.querySelectorAll('.mat-mdc-select-panel mat-option')].map(o => o.scrollWidth > o.clientWidth + 1);
      return { field: field.width, card: card.width, panel: panel.width, clipped: options.filter(Boolean).length };
    });
    const ok = m.field >= m.card - 40 && m.panel >= m.field - 1 && m.panel >= 200 && m.clipped === 0;
    console.log(`${ok ? 'ok   ' : 'FALLA'} ${w}px desplegable: tarjeta ${Math.round(m.card)}, campo ${Math.round(m.field)}, panel ${Math.round(m.panel)}, opciones cortadas ${m.clipped}`);
    checked++;
    if (!ok) failures.push(`${w}px desplegable de Ajustes → Entreno`);
  };

  const check = async (name) => {
    await page.waitForTimeout(900);
    const m = await measure(page);
    checked++;
    const bad = m.scrollWidth > m.clientWidth || m.bodyScrollWidth > m.clientWidth;
    if (m.smallFields.length) { console.log(`FALLA ${width}px ${name}: campos con letra < 16 px: ${m.smallFields.join(', ')}`); failures.push(`${width}px ${name} (letra)`); }
    console.log(`${bad ? 'FALLA' : 'ok   '} ${width}px ${name}: scrollWidth ${m.scrollWidth} / clientWidth ${m.clientWidth}${bad && m.offenders.length ? '\n        ' + m.offenders.join('\n        ') : ''}`);
    if (bad) failures.push(`${width}px ${name}`);
    if (m.hiddenTabs) { console.log(`FALLA ${width}px ${name}: hay pestañas ocultas`); failures.push(`${width}px ${name} (pestañas)`); }
    if (name === 'ajustes-entreno-desplegable') await checkSelectPanel(width);
    if (SHOTS && width === 360) await page.screenshot({ path: path.join(SHOTS, `movil-${name}-360.png`), fullPage: false });
  };

  for (const [name, url] of screens) {
    await page.goto(BASE + url);
    await check(name);
  }
  for (const [name, url, open] of dialogs) {
    await page.unrouteAll();
    await page.goto(BASE + url);
    await page.waitForTimeout(700);
    // Solo «editar rutina» no abre diálogo: rellena el editor de la propia página
    const opened = { 'rutina-editar': 'app-routine-builder .edit-note', 'inicio-edicion': '.grid.editing', 'dialogo-idea': '.mat-bottom-sheet-container', 'cerebro-buscar': '.result', 'ajustes-entreno-desplegable': '.mat-mdc-select-panel' }[name] ?? '.mat-mdc-dialog-container';
    try { await open(page); await page.waitForSelector(opened, { timeout: 4000 }); }
    catch { console.log(`salta ${width}px ${name}: no se pudo abrir`); continue; }
    await check(name);
  }
  // Versión en Ajustes
  await page.goto(BASE + '/settings');
  await page.waitForTimeout(700);
  const version = await page.locator('.version').innerText();
  checked++;
  if (!/^TaskBoard \d+\.\d+ · web$/.test(version.trim())) { console.log(`FALLA ${width}px versión en Ajustes: «${version}»`); failures.push(`${width}px versión`); }
  else console.log(`ok   ${width}px versión en Ajustes: ${version.trim()}`);

  // Dictado: con una API de voz de mentira, el botón del micrófono añade el texto dictado
  const voice = await ctx.newPage();
  await voice.addInitScript(() => {
    const Fake = class {
      start() { setTimeout(() => { this.onresult({ results: [[{ transcript: 'comprar pilas para el mando' }]] }); this.onend(); }, 50); }
      stop() {}
    };
    window.SpeechRecognition = Fake;
    window.webkitSpeechRecognition = Fake;
  });
  await voice.route(/api\/workoutsessions\/active/i, r => r.fulfill({ status: 204 }));
  await voice.goto(BASE + '/home');
  await voice.getByRole('button', { name: 'Apuntar una idea' }).click();
  await voice.getByRole('button', { name: 'Dictar' }).click();
  checked++;
  try {
    await voice.waitForFunction(() => document.querySelector('app-capture-sheet textarea')?.value.includes('comprar pilas'), null, { timeout: 4000 });
    console.log(`ok   ${width}px dictado: el texto dictado llega a la idea`);
  } catch { console.log(`FALLA ${width}px dictado`); failures.push(`${width}px dictado`); }
  await voice.close();

  await ctx.close();
}

if (startedHere) await call(token, `/workoutsessions/${active.id}/finish`, 'POST', {});
await browser.close();
console.log(`\n${checked} comprobaciones, ${failures.length} con desplazamiento horizontal`);
process.exit(failures.length ? 1 : 0);
