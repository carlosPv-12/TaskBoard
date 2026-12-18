// «Cambiar por otro», editar un ejercicio y descanso por defecto. Con la API en :5057 y la web en :4300:
//   node tests/cambiar-ejercicio.mjs
import { chromium } from 'playwright-core';

const WEB = process.env.BASE_URL ?? 'http://localhost:4300';
const API = process.env.API_URL ?? 'http://localhost:5057/api';
const EMAIL = process.env.TEST_EMAIL ?? 'fase1@test.local';
const PASSWORD = process.env.TEST_PASSWORD ?? 'Prueba12345';
const BROWSER = process.env.BROWSER_PATH ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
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
// Restos de una ejecución anterior que se cortó
for (const s of (await call(token, '/workoutsessions')).data) {
  const full = (await call(token, `/workoutsessions/${s.id}`)).data;
  if (full.exercises.some(e => e.exerciseName.startsWith('Zzz '))) await call(token, `/workoutsessions/${s.id}`, 'DELETE');
}
for (const r of (await call(token, '/routines')).data.filter(r => r.name.startsWith('Prueba cambiar'))) await call(token, `/routines/${r.id}`, 'DELETE');

for (const e of (await call(token, '/exercises')).data.filter(e => e.name.startsWith('Zzz '))) await call(token, `/exercises/${e.id}`, 'DELETE');
// Catálogo de la prueba: ejercicios propios (se borran al final)
const made = [];
const make = async (name, group = 'Pecho') => { const e = (await call(token, '/exercises', 'POST', { name, muscleGroup: group, type: 'Strength' })).data; made.push(e.id); return e; };
const bench = await make('Zzz Press banca prueba');
const curl = await make('Zzz Curl de prueba', 'Bíceps');
const machine = await make('Zzz Press en máquina prueba');
const routine = (await call(token, '/routines', 'POST', {
  name: 'Prueba cambiar ejercicio', exerciseIds: [bench.id, curl.id],
  targets: [{ targetSets: 3, targetRepsMin: 8, targetRepsMax: 8, restSeconds: 90 }, { targetSets: 3, targetRepsMin: 10, targetRepsMax: 10 }]
})).data;
await call(token, '/gym/settings', 'PUT', { gymHabitId: null, restBasicSeconds: 120, restOtherSeconds: 75 });

const browser = await chromium.launch({ executablePath: BROWSER });
const ctx = await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, locale: 'es-ES' });
await ctx.addInitScript(a => {
  localStorage.setItem('taskboard_token', a.token); localStorage.setItem('taskboard_refresh_token', a.refreshToken);
  localStorage.setItem('taskboard_email', a.email);
}, auth);
const page = await ctx.newPage();
page.on('pageerror', e => console.log('pageerror:', e.message.slice(0, 300)));

// ── 1. En la pestaña Ejercicios, tocar un ejercicio abre «Editar» ──
await page.goto(WEB + '/gym/exercises');
await page.getByRole('button', { name: 'Editar Zzz Curl de prueba' }).click();
await page.locator('mat-dialog-container').waitFor();
check((await page.locator('mat-dialog-container').innerText()).includes('Editar') && await page.locator('mat-dialog-container input').first().inputValue() === 'Zzz Curl de prueba', 'tocar un ejercicio abre «Editar» con su nombre');
await page.locator('mat-dialog-container input').first().fill('Zzz Curl con barra prueba');
await page.getByRole('button', { name: /guardar/i }).click();
await sleep(800);
check((await call(token, '/exercises')).data.some(e => e.name === 'Zzz Curl con barra prueba'), 'el nombre cambiado se guarda');
curl.name = 'Zzz Curl con barra prueba';

// ── 2. Desde el entreno: tocar el nombre → Editar ejercicio / Cambiar por otro (con conexión) ──
const session = (await call(token, '/workoutsessions/start', 'POST', { routineIds: [routine.id] })).data;
await page.goto(WEB + `/gym/sessions/${session.id}`);
await page.waitForSelector('app-session-exercise-card');
const cards = () => page.locator('app-session-exercise-card');
await cards().first().locator('.title').click();
const menu = await page.locator('.mat-mdc-menu-panel').innerText();
check(menu.includes('Editar ejercicio') && menu.includes('Cambiar por otro'), 'tocar el nombre abre «Editar ejercicio» y «Cambiar por otro»');
await page.getByRole('menuitem', { name: /Cambiar por otro/ }).click();
await page.locator('mat-dialog-container').waitFor();
await page.locator('mat-dialog-container input').fill('máquina');
await page.locator('mat-dialog-container .options button', { hasText: 'Zzz Press en máquina prueba' }).click();
await sleep(800);
check((await cards().first().innerText()).includes('Zzz Press en máquina prueba'), 'con conexión: la tarjeta pasa a «Press en máquina»');
const swapped = (await call(token, `/workoutsessions/${session.id}`)).data.exercises.sort((a, b) => a.order - b.order);
check(swapped[0].exerciseId === machine.id && swapped[0].restSeconds === 90 && swapped[0].targetSets === 3, 'en el servidor: mismo sitio, descanso 90 s y objetivo 3 series');

// ── 3. Descanso por defecto: el segundo no tiene descanso de rutina → 75 s (curl); un básico → 120 s ──
const addSet = async (i, w, r) => {
  const card = cards().nth(i);
  await card.locator('input[formcontrolname="weight"]').fill(String(w));
  await card.locator('input[formcontrolname="reps"]').fill(String(r));
  await card.getByRole('button', { name: /serie/i }).last().click();
  await sleep(600);
};
const restTotal = () => page.evaluate(() => JSON.parse(localStorage.getItem('taskboard_rest_timer') ?? 'null')?.total ?? null);
await cards().first().getByRole('button', { name: 'Terminar ejercicio' }).count();
await addSet(0, 50, 8);
check(await restTotal() === 90, `con objetivo de la rutina manda su descanso (${await restTotal()} s)`);
await cards().first().getByRole('button', { name: 'Terminar ejercicio' }).click();
await sleep(500);
await page.evaluate(() => localStorage.removeItem('taskboard_rest_timer'));
await addSet(1, 20, 10);
check(await restTotal() === 75, `sin descanso de rutina, ejercicio de aislamiento: 75 s (${await restTotal()})`);
await cards().nth(1).getByRole('button', { name: 'Terminar ejercicio' }).click();
await sleep(500);
// Un básico añadido a mano al entreno
const squat = await make('Zzz Sentadilla prueba', 'Piernas');
await page.reload();
await page.waitForSelector('app-session-exercise-card');
await page.locator('input[placeholder^="Busca en el catálogo"]').fill('Zzz Sentadilla');
await page.getByRole('option', { name: /Zzz Sentadilla prueba/ }).click();
await sleep(800);
await page.evaluate(() => localStorage.removeItem('taskboard_rest_timer'));
await addSet(2, 80, 5);
check(await restTotal() === 120, `básico añadido a mano: 120 s (${await restTotal()})`);

// Se configura en Ajustes → Entreno
await page.goto(WEB + '/settings/gym');
const fields = page.locator('app-gym-settings input[type=number]');
await fields.nth(0).fill('150'); await fields.nth(0).blur();
await sleep(600);
await fields.nth(1).fill('45'); await fields.nth(1).blur();
await sleep(800);
const saved = (await call(token, '/gym/settings')).data;
check(saved.restBasicSeconds === 150 && saved.restOtherSeconds === 45, `Ajustes → Entreno guarda el descanso (${saved.restBasicSeconds}/${saved.restOtherSeconds})`);
await call(token, '/gym/settings', 'PUT', { gymHabitId: null, restBasicSeconds: 120, restOtherSeconds: 75 });
await call(token, `/workoutsessions/${session.id}/finish`, 'POST', {});

// ── 4. «Cambiar por otro» en un entreno sin conexión ──
const warm = (await call(token, '/workoutsessions/start', 'POST', { routineIds: [] })).data;
await page.goto(WEB + `/gym/sessions/${warm.id}`);
await page.waitForSelector('.finish-btn');
await call(token, `/workoutsessions/${warm.id}/finish`, 'POST', {});
await page.getByRole('link', { name: 'Inicio' }).first().click();
await page.getByRole('link', { name: 'Gimnasio' }).first().click();
await page.waitForSelector('button[mat-stroked-button][aria-haspopup="menu"]');
await sleep(800);
const before = (await call(token, '/workoutsessions')).data.map(s => s.id);

await ctx.setOffline(true);
await page.evaluate(() => window.dispatchEvent(new Event('offline')));
await page.locator('button[mat-stroked-button][aria-haspopup="menu"]').click();
await page.getByRole('menuitem', { name: /Prueba cambiar ejercicio/ }).click();
await page.waitForURL(/\/gym\/sessions\/-\d+/, { timeout: 8000 });
await page.waitForSelector('app-session-exercise-card');
await cards().first().locator('.title').click();
await page.getByRole('menuitem', { name: /Cambiar por otro/ }).click();
await page.locator('mat-dialog-container').waitFor();
await page.locator('mat-dialog-container .options button', { hasText: 'Zzz Press en máquina prueba' }).click();
await sleep(700);
check((await cards().first().innerText()).includes('Zzz Press en máquina prueba'), 'sin conexión: el primer ejercicio pasa a «Press en máquina»');
check(await page.locator('.offline-notice').isVisible(), 'aviso de «sin conexión» visible');
await addSet(0, 45, 10);
// Con series ya no se puede cambiar
await cards().first().locator('.title').click();
check(await page.getByRole('menuitem', { name: /Cambiar por otro/ }).isDisabled(), 'con series, «Cambiar por otro» queda desactivado');
await page.keyboard.press('Escape');
await cards().nth(1).locator('.title').click(); // plegado: se abre al tocarlo
await addSet(1, 20, 10);
await page.locator('.finish-btn').click();
await page.getByRole('button', { name: 'Terminar igualmente' }).click({ timeout: 3000 }).catch(() => undefined);
await page.getByRole('button', { name: 'Terminar', exact: true }).click();
await page.waitForURL(/\/gym$|\/gym\/today/, { timeout: 8000 });
check((await call(token, '/workoutsessions')).data.length === before.length, 'el servidor aún no lo tiene');

await ctx.setOffline(false);
await page.evaluate(() => window.dispatchEvent(new Event('online')));
let created = [];
for (let i = 0; i < 30 && created.length === 0; i++) {
  await sleep(1000);
  created = (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id));
}
check(created.length === 1, `se envía solo al volver la conexión (${created.length} nuevo)`);
const sent = created[0] && (await call(token, `/workoutsessions/${created[0].id}`)).data;
const names = sent?.exercises.sort((a, b) => a.order - b.order).map(e => e.exerciseName).join(' | ');
check(sent?.exercises.length === 2 && sent.exercises[0].exerciseId === machine.id, `llega el cambio, sin dejar el ejercicio antiguo: ${names}`);
check(sent?.exercises[0].restSeconds === 90 && sent.exercises[0].targetSets === 3, 'conserva el hueco, el descanso y el objetivo de la rutina');
await page.reload();
await sleep(3000);
check((await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id)).length === 1, 'no se duplica');

// Limpieza
for (const s of (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id) || s.id === session.id)) await call(token, `/workoutsessions/${s.id}`, 'DELETE');
await call(token, `/routines/${routine.id}`, 'DELETE');
for (const id of made) await call(token, `/exercises/${id}`, 'DELETE');
await browser.close();
console.log(failures ? `\n${failures} fallos` : '\ntodo correcto');
process.exit(failures ? 1 : 0);
