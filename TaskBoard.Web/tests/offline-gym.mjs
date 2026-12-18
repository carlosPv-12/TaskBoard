// Gimnasio sin conexión: empezar, apuntar una serie y terminar sin cobertura; al volver la conexión se envía
// una sola vez. Con la API en :5057 y la web en :4300:  node tests/offline-gym.mjs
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
const active = (await call(token, '/workoutsessions/active')).data;
if (active) await call(token, `/workoutsessions/${active.id}/finish`, 'POST', {});
let before = (await call(token, '/workoutsessions')).data.map(s => s.id);
if (!(await call(token, '/routines')).data.length) throw new Error('El usuario de prueba necesita al menos una rutina');

const browser = await chromium.launch({ executablePath: BROWSER });
const ctx = await browser.newContext({ viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true, locale: 'es-ES' });
await ctx.addInitScript(a => {
  localStorage.setItem('taskboard_token', a.token); localStorage.setItem('taskboard_refresh_token', a.refreshToken);
  localStorage.setItem('taskboard_email', a.email);
}, auth);
const page = await ctx.newPage();
page.on('console', m => m.type() === 'error' && console.log('console:', m.text().slice(0, 200)));
page.on('pageerror', e => console.log('pageerror:', e.message.slice(0, 300)));

// 1. Con conexión se guardan las rutinas y el catálogo para usarlos después
await page.goto(WEB + '/gym/today');
await page.waitForSelector('.big, button:has-text("Elegir rutina")', { timeout: 10000 });
await sleep(500);

// En el navegador de desarrollo las pantallas se descargan al abrirlas (en la app van dentro del APK):
// se abre antes la del entreno para que sin conexión ya esté cargada
const warm = (await call(token, '/workoutsessions/start', 'POST', { routineIds: [] })).data;
await page.goto(WEB + `/gym/sessions/${warm.id}`);
await page.waitForSelector('.finish-btn');
await call(token, `/workoutsessions/${warm.id}/finish`, 'POST', {});
await page.getByRole('link', { name: 'Inicio' }).first().click(); // navegación dentro de la app: no recarga las pantallas
await page.getByRole('link', { name: 'Gimnasio' }).first().click();
await page.waitForSelector('button[mat-stroked-button][aria-haspopup="menu"]');
before.push(warm.id);

// 2. Sin cobertura: empezar
await ctx.setOffline(true);
await page.evaluate(() => window.dispatchEvent(new Event('offline')));
await page.locator('button[mat-stroked-button][aria-haspopup="menu"]').click();
await page.getByRole('menuitem').first().click();
await page.waitForURL(/\/gym\/sessions\/-\d+/, { timeout: 8000 }).catch(async e => {
  console.log('keys:', await page.evaluate(() => Object.keys(localStorage)), 'menu:', await page.getByRole('menuitem').allInnerTexts());
  console.log('snackbar:', await page.locator('.mat-mdc-snack-bar-container').allInnerTexts(), 'url:', page.url());
  throw e;
});
check(true, `empieza sin conexión: ${new URL(page.url()).pathname}`);
check(await page.locator('.offline-notice').isVisible(), 'aviso discreto de «sin conexión»');

// 3. Apuntar una serie
const card = page.locator('app-session-exercise-card').first();
await card.waitFor();
const reps = card.locator('input[formcontrolname=reps]');
if (await reps.count()) {
  const weight = card.locator('input[formcontrolname=weight]');
  if (await weight.count()) await weight.fill('50');
  await reps.fill('8');
} else {
  await card.locator('input[formcontrolname=minutes]').fill('1');
  await card.locator('input[formcontrolname=seconds]').fill('30');
}
await card.locator('button.add-set').click();
await sleep(600);
check(await card.locator('li, tr, .set-row, .set').count() > 0 || (await card.innerText()).includes('8'), 'la serie queda apuntada en pantalla');

// 4. Terminar
await page.locator('.finish-btn').click();
// Con ejercicios sin terminar primero pregunta «Te quedan N ejercicios»
await page.getByRole('button', { name: 'Terminar igualmente' }).click({ timeout: 3000 }).catch(() => undefined);
await page.getByRole('button', { name: 'Terminar', exact: true }).click();
await page.waitForURL(/\/gym$|\/gym\/today/, { timeout: 8000 });
const pendingBefore = await page.evaluate(() => localStorage.getItem('taskboard_offline_workout'));
check(!!pendingBefore, 'el entreno terminado queda guardado en el móvil');
check((await page.locator('.offline-notice').innerText()).includes('Entreno guardado en el móvil'), 'el aviso dice que se enviará solo');
check(((await call(token, '/workoutsessions')).data.length) === before.length, 'el servidor aún no lo tiene');

// 5. Vuelve la conexión: se envía solo
await ctx.setOffline(false);
await page.evaluate(() => window.dispatchEvent(new Event('online')));
let created = [];
for (let i = 0; i < 30 && created.length === 0; i++) {
  await sleep(1000);
  created = (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id));
}
check(created.length === 1, `se envía solo al volver la conexión (${created.length} entreno nuevo)`);
const sent = created[0] && (await call(token, `/workoutsessions/${created[0].id}`)).data;
check(sent?.status === 'Finished' && sent.exercises.some(e => e.sets.length === 1), 'llega terminado y con la serie apuntada');

// 6. Sin duplicar: más envíos (recarga, evento online, esperar al temporizador) no crean otro
await page.reload();
await page.evaluate(() => window.dispatchEvent(new Event('online')));
await sleep(5000);
const after = (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id));
check(after.length === 1, 'no se duplica');
check(!(await page.evaluate(() => localStorage.getItem('taskboard_offline_workout'))), 'el móvil ya no guarda el entreno pendiente');

// 7. Si se pierde la respuesta del envío, el reenvío tampoco duplica
const clientId = '11111111-2222-3333-4444-555555555555';
const bundle = { date: sent.date, startedAt: sent.startedAt, finishedAt: sent.finishedAt, routineIds: [], exercises: sent.exercises.map(e => ({ exerciseId: e.exerciseId, sets: e.sets.map(s => ({ weight: s.weight, reps: s.reps, durationSeconds: s.durationSeconds })) })) };
const one = await call(token, `/workoutsessions/offline/${clientId}`, 'PUT', bundle);
const two = await call(token, `/workoutsessions/offline/${clientId}`, 'PUT', bundle);
check(one.status === 200 && two.status === 200 && one.data.id === two.data.id, 'reenviar el mismo entreno devuelve el mismo, no otro');

for (const s of (await call(token, '/workoutsessions')).data.filter(s => !before.includes(s.id))) await call(token, `/workoutsessions/${s.id}`, 'DELETE');
await browser.close();
console.log(failures ? `\n${failures} fallos` : '\ntodo correcto');
process.exit(failures ? 1 : 0);
