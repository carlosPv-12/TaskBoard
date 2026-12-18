// «Terminar ejercicio»: terminar, saltar y reabrir, propuesta al llegar a las series, progreso arriba y en la
// barra, aviso al terminar con pendientes, y sin conexión. Con la API en :5057 y la web en :4300:
//   node tests/terminar-ejercicio.mjs      (SHOTS_DIR=carpeta guarda la captura de los tres estados)
import { chromium } from 'playwright-core';
import path from 'node:path';

const WEB = process.env.BASE_URL ?? 'http://localhost:4300';
const API = process.env.API_URL ?? 'http://localhost:5057/api';
const EMAIL = process.env.TEST_EMAIL ?? 'fase1@test.local';
const PASSWORD = process.env.TEST_PASSWORD ?? 'Prueba12345';
const BROWSER = process.env.BROWSER_PATH ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const SHOTS = process.env.SHOTS_DIR;
let failures = 0;
const check = (ok, text) => { console.log(`${ok ? 'ok   ' : 'FALLA'} ${text}`); if (!ok) failures++; };
const sleep = ms => new Promise(r => setTimeout(r, ms));

const call = async (token, route, method = 'GET', body) => {
  const r = await fetch(API + route, { method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: 'Bearer ' + token } : {}) }, body: body ? JSON.stringify(body) : undefined });
  const text = await r.text();
  return { status: r.status, data: text ? JSON.parse(text) : null };
};

const auth = (await call(null, '/auth/login', 'POST', { email: EMAIL, password: PASSWORD })).data;
const token = auth.token;
const stale = (await call(token, '/workoutsessions/active')).data;
if (stale) await call(token, `/workoutsessions/${stale.id}/finish`, 'POST', {});

// Un entreno de cuatro ejercicios de fuerza con objetivo de 2 series (rutina propia de la prueba)
const catalog = (await call(token, '/exercises')).data.filter(e => e.type === 'Strength' && e.loadMode === 'External').slice(0, 4);
// Rutinas de pruebas anteriores que se quedaron a medias
for (const r of (await call(token, '/routines')).data.filter(r => r.name.startsWith('Prueba terminar') || r.name.startsWith('AAA prueba'))) await call(token, `/routines/${r.id}`, 'DELETE');
const made = [];
while (catalog.length < 4) {
  const e = (await call(token, '/exercises', 'POST', { name: `Ejercicio de prueba ${catalog.length + 1}`, muscleGroup: 'Pecho', type: 'Strength' })).data;
  made.push(e.id); catalog.push(e);
}
const routine = (await call(token, '/routines', 'POST', {
  name: 'Prueba terminar ejercicio',
  exerciseIds: catalog.map(e => e.id),
  targets: catalog.map(() => ({ targetSets: 2, targetRepsMin: 8, targetRepsMax: 8 }))
}));
if (routine.status >= 300) throw new Error('No se pudo crear la rutina de prueba: ' + JSON.stringify(routine.data));
const session = (await call(token, '/workoutsessions/start', 'POST', { routineIds: [routine.data.id] })).data;

const browser = await chromium.launch({ executablePath: BROWSER });
const ctx = await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'es-ES' });
await ctx.addInitScript(a => {
  localStorage.setItem('taskboard_token', a.token); localStorage.setItem('taskboard_refresh_token', a.refreshToken);
  localStorage.setItem('taskboard_email', a.email);
}, auth);
const page = await ctx.newPage();
page.on('pageerror', e => console.log('pageerror:', e.message.slice(0, 300)));
await page.goto(WEB + `/gym/sessions/${session.id}`);
await page.waitForSelector('app-session-exercise-card');

const cards = () => page.locator('app-session-exercise-card');
const state = i => cards().nth(i).locator('article').getAttribute('data-state');
const text = (sel = 'body') => page.locator(sel).first().innerText();
const addSet = async (i, weight, reps) => {
  const card = cards().nth(i);
  await card.locator('input[formcontrolname="weight"]').fill(String(weight));
  await card.locator('input[formcontrolname="reps"]').fill(String(reps));
  await card.getByRole('button', { name: /serie/i }).last().click();
  await sleep(500);
};

// 1. Progreso arriba y el primero abierto
check((await text('.progress')).includes('Ejercicio 1 de 4 · quedan 3'), 'arriba: «Ejercicio 1 de 4 · quedan 3»');
check(await cards().nth(0).locator('input[formcontrolname="reps"]').count() === 1, 'el primero está abierto');
check(await cards().nth(1).locator('input[formcontrolname="reps"]').count() === 0, 'los demás pendientes están plegados');

// 2. Propuesta al llegar a las series objetivo (y no se termina solo)
await addSet(0, 60, 8);
check(!(await text()).includes('¿Terminar ejercicio?'), 'con 1 de 2 series no se propone');
await addSet(0, 60, 8);
check((await text()).includes('¿Terminar ejercicio?'), 'con 2 de 2 series se propone «¿Terminar ejercicio?»');
check(await state(0) === 'partial', 'sigue sin terminar: nunca se termina solo');

// 3. Terminar: se pliega con ✓ y resumen, y se abre el siguiente
await cards().nth(0).getByRole('button', { name: 'Terminar ejercicio' }).click();
await sleep(600);
check(await state(0) === 'done', 'el primero queda terminado');
check((await cards().nth(0).innerText()).includes('✓ 2 × 8 · 60 kg'), 'resumen plegado «✓ 2 × 8 · 60 kg»');
check(await cards().nth(1).locator('input[formcontrolname="reps"]').count() === 1, 'el siguiente pendiente se abre solo');
check((await text('.progress')).includes('Ejercicio 2 de 4 · quedan 2'), 'arriba: «Ejercicio 2 de 4 · quedan 2»');

// 4. La barra fija enseña lo mismo
await page.getByRole('link', { name: 'Inicio' }).first().click();
await page.waitForSelector('.active-bar');
check((await text('.active-bar')).includes('Ejercicio 2 de 4 · quedan 2'), 'barra «Entreno en curso»: «Ejercicio 2 de 4 · quedan 2»');
await page.locator('.active-link').click();
await page.waitForSelector('app-session-exercise-card');

// 5. Saltar y reabrir
await cards().nth(1).getByRole('button', { name: 'Saltar ejercicio' }).click();
await sleep(600);
check(await state(1) === 'skipped', 'el segundo queda saltado');
check((await cards().nth(1).innerText()).includes('Saltado'), 'la tarjeta dice «Saltado»');
await cards().nth(1).locator('.title').click();
await cards().nth(1).getByRole('button', { name: 'Reabrir' }).click();
await sleep(600);
check(await state(1) === 'pending', 'reabrir lo deja pendiente');
await cards().nth(1).getByRole('button', { name: 'Saltar ejercicio' }).click();
await sleep(600);

// 6. Un ejercicio a medias (el tercero con una serie) y captura de los tres estados
await addSet(2, 40, 10);
if (SHOTS) {
  await page.setViewportSize({ width: 390, height: 1500 }); // alto: nada tapado por las barras fijas
  await page.evaluate(() => window.scrollTo(0, 0));
  await sleep(400);
  await page.screenshot({ path: path.join(SHOTS, 'entreno-tres-estados.png') });
  await page.setViewportSize({ width: 390, height: 844 });
}
check(await state(0) === 'done' && await state(1) === 'skipped' && await state(2) === 'partial', 'hay un ejercicio hecho, uno saltado y uno a medias');

// 7. Terminar el entreno con pendientes pregunta
await page.locator('.finish-btn').click();
const dialog = page.locator('mat-dialog-container');
await dialog.waitFor();
const asked = await dialog.innerText();
check(/Te quedan 2 ejercicios/.test(asked), 'pregunta «Te quedan 2 ejercicios»');
check(asked.includes('A medias') && asked.includes('Sin empezar: 1'), 'distingue a medias y sin empezar');
await dialog.getByRole('button', { name: 'Terminar igualmente' }).click();
await page.getByRole('button', { name: 'Terminar', exact: true }).click();
await page.waitForURL(/summary/, { timeout: 8000 });
await sleep(800);
const summary = await text();
check(/1 hecho/.test(summary) && /1 a medias/.test(summary) && /1 saltado/.test(summary), 'el resumen distingue hechos, a medias y saltados');

// 8. El conector (API) devuelve el estado de cada ejercicio
const saved = (await call(token, `/workoutsessions/${session.id}`)).data;
check(saved.exercises.map(e => e.status).join() === 'Done,Skipped,Pending,Pending', 'estados guardados en el servidor: Done, Skipped, Pending, Pending');

await call(token, `/routines/${routine.data.id}`, 'DELETE');
await call(token, `/workoutsessions/${session.id}`, 'DELETE');

// 9. Sin conexión: hecho y saltado con la red cortada; se envía una sola vez al volver y con sus estados
const warm = (await call(token, '/workoutsessions/start', 'POST', { routineIds: [] })).data;
await page.goto(WEB + `/gym/sessions/${warm.id}`);
await page.waitForSelector('.finish-btn');
await call(token, `/workoutsessions/${warm.id}/finish`, 'POST', {});
const routine2 = (await call(token, '/routines', 'POST', {
  name: 'AAA prueba sin conexión',
  exerciseIds: catalog.slice(0, 3).map(e => e.id),
  targets: catalog.slice(0, 3).map(() => ({ targetSets: 1, targetRepsMin: 5, targetRepsMax: 5 }))
})).data;
await page.getByRole('link', { name: 'Inicio' }).first().click();
await page.getByRole('link', { name: 'Gimnasio' }).first().click();
await page.waitForSelector('button[mat-stroked-button][aria-haspopup="menu"]');
await sleep(800); // las rutinas se guardan en el móvil al abrir la pestaña
const before = (await call(token, '/workoutsessions')).data.map(s => s.id);

await ctx.setOffline(true);
await page.evaluate(() => window.dispatchEvent(new Event('offline')));
await page.locator('button[mat-stroked-button][aria-haspopup="menu"]').click();
await page.getByRole('menuitem', { name: /AAA prueba sin conexión/ }).click();
await page.waitForURL(/\/gym\/sessions\/-\d+/, { timeout: 8000 });
await page.waitForSelector('app-session-exercise-card');
await addSet(0, 50, 5);
await cards().nth(0).getByRole('button', { name: 'Terminar ejercicio' }).click();
await sleep(500);
await cards().nth(1).getByRole('button', { name: 'Saltar ejercicio' }).click();
await sleep(500);
check(await state(0) === 'done' && await state(1) === 'skipped', 'sin conexión: uno hecho y otro saltado en el móvil');
check((await text('.progress')).includes('Ejercicio 3 de 3 · es el último'), 'sin conexión: «Ejercicio 3 de 3 · es el último»');
check((await text('.active-bar, .progress')).length > 0 && await page.locator('.offline-notice').isVisible(), 'aviso de «sin conexión» visible');

await page.locator('.finish-btn').click();
await page.locator('mat-dialog-container').getByRole('button', { name: 'Terminar igualmente' }).click();
await page.getByRole('button', { name: 'Terminar', exact: true }).click();
await page.waitForURL(/\/gym$|\/gym\/today/, { timeout: 8000 });
check(!!(await page.evaluate(() => localStorage.getItem('taskboard_offline_workout'))), 'el entreno queda guardado en el móvil');
check((await call(token, '/workoutsessions')).data.length === before.length, 'el servidor aún no lo tiene');

await ctx.setOffline(false);
await page.evaluate(() => window.dispatchEvent(new Event('online')));
let created = [];
for (let i = 0; i < 30 && created.length === 0; i++) {
  await sleep(1000);
  created = (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id));
}
check(created.length === 1, `se envía solo al volver la conexión (${created.length} entreno nuevo)`);
const sent = created[0] && (await call(token, `/workoutsessions/${created[0].id}`)).data;
check(sent?.exercises.map(e => e.status).join() === 'Done,Skipped,Pending', `llegan los estados: ${sent?.exercises.map(e => e.status).join()}`);
await page.reload();
await page.evaluate(() => window.dispatchEvent(new Event('online')));
await sleep(4000);
check((await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id)).length === 1, 'no se duplica');

for (const x of (await call(token, '/workoutsessions')).data.filter(x => !before.includes(x.id))) await call(token, `/workoutsessions/${x.id}`, 'DELETE');
await call(token, `/routines/${routine2.id}`, 'DELETE');
for (const id of made) await call(token, `/exercises/${id}`, 'DELETE');
await browser.close();
console.log(failures ? `\n${failures} fallos` : '\ntodo correcto');
process.exit(failures ? 1 : 0);
