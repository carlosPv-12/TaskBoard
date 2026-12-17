// La sesión no se pierde (ADR 0004): peticiones en paralelo, dos pestañas y respuesta perdida.
// Con la API en :5057 y la web en :4300:  node tests/session-refresh.mjs   (tarda unos 3 minutos)
// La caducidad del access token se simula devolviendo 401 a todo lo que lleve ESE token.
import { chromium } from 'playwright-core';

const WEB = process.env.BASE_URL ?? 'http://localhost:4300';
const API = process.env.API_URL ?? 'http://localhost:5057/api';
const CREDS = {
  email: process.env.TEST_EMAIL ?? 'fase1@test.local',
  password: process.env.TEST_PASSWORD ?? 'Prueba12345'
};
const BROWSER = process.env.BROWSER_PATH ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const sleep = ms => new Promise(r => setTimeout(r, ms));
let failures = 0;
const check = (ok, text) => {
  console.log(`${ok ? 'ok   ' : 'FALLA'} ${text}`);
  if (!ok) failures++;
};

const post = async (path, body, headers = {}) =>
  fetch(API + path, { method: 'POST', headers: { 'Content-Type': 'application/json', ...headers }, body: JSON.stringify(body) });

/** Otro dispositivo (el móvil): devuelve cómo comprobar que sigue dentro. */
async function otherDevice() {
  const headers = { 'X-Device-Id': 'prueba-movil-0000000000' };
  let { refreshToken } = await (await post('/Auth/login', CREDS, headers)).json();
  return async () => {
    const response = await post('/Auth/refresh', { refreshToken }, headers);
    if (response.ok) refreshToken = (await response.json()).refreshToken;
    return response.ok;
  };
}

const browser = await chromium.launch({ executablePath: BROWSER });

async function session() {
  const ctx = await browser.newContext({ viewport: { width: 1200, height: 900 }, locale: 'es-ES' });
  const state = { expired: new Set(), refreshes: [], idle: null };
  await ctx.route('**/api/**', route => {
    if (state.idle && route.request().frame().page() === state.idle) return route.abort();
    const auth = route.request().headers()['authorization'];
    return auth && state.expired.has(auth.slice(7)) ? route.fulfill({ status: 401 }) : route.fallback();
  });
  ctx.on('response', r => r.url().endsWith('/Auth/refresh') && state.refreshes.push(r.status()));
  const page = await ctx.newPage();
  await page.goto(WEB + '/login');
  await page.locator('input[type=email]').fill(CREDS.email);
  await page.locator('input[type=password]').fill(CREDS.password);
  await page.locator('button[type=submit]').click();
  await page.waitForURL('**/home');
  await page.waitForTimeout(2500);
  const stored = () => page.evaluate(() => ({
    refresh: localStorage.getItem('taskboard_refresh_token'),
    token: localStorage.getItem('taskboard_token')
  }));
  /** El access token actual deja de valer (como a los 15 minutos). */
  const expire = async () => {
    await sleep(1500);
    state.expired.add((await stored()).token);
  };
  return { ctx, page, state, stored, expire };
}

const go = async (page, name) => {
  await page.getByRole('link', { name }).first().click();
  await page.waitForTimeout(2500);
};
const inside = page => !new URL(page.url()).pathname.startsWith('/login');

try {
  console.log('1) Muchas peticiones a la vez');
  {
    const s = await session();
    check(!!(await s.stored()).refresh, 'con la casilla marcada, la sesión se guarda en localStorage');
    await s.expire();
    await go(s.page, 'Tareas');
    await go(s.page, 'Inicio');
    check(s.state.refreshes.join() === '200' && inside(s.page), `una sola renovación (${s.state.refreshes})`);
    await s.ctx.close();
  }

  console.log('2) Dos pestañas; una lleva rato abandonada');
  {
    const phone = await otherDevice();
    const s = await session();
    const second = await s.ctx.newPage();
    await second.goto(WEB + '/home');
    await second.waitForTimeout(2500);
    s.state.idle = second;
    await s.expire();
    await go(s.page, 'Tareas');
    await sleep(31_000);
    s.state.idle = null;
    await go(second, 'Hábitos');
    check(s.state.refreshes.join() === '200' && inside(second) && inside(s.page),
      `la segunda usa lo que renovó la primera (${s.state.refreshes})`);
    check(await phone(), 'el otro dispositivo sigue dentro');
    await s.ctx.close();
  }

  await sleep(61_000); // límite de 5 inicios de sesión por minuto

  console.log('3) La respuesta de la renovación se pierde y la app se abre más tarde');
  {
    const phone = await otherDevice();
    const s = await session();
    let lose = true;
    await s.ctx.route('**/api/Auth/refresh', async route => {
      if (!lose) return route.fallback();
      lose = false;
      await route.fetch();
      await route.abort();
    });
    await s.expire();
    await go(s.page, 'Tareas');
    await s.page.goto('about:blank');
    await sleep(35_000);
    await s.page.goto(WEB + '/home');
    await s.page.waitForTimeout(3000);
    check(inside(s.page) && s.state.refreshes.join() === '200', `sigue dentro (${s.state.refreshes})`);
    check(await phone(), 'el otro dispositivo sigue dentro');

    console.log('4) Ajustes → Conexiones → Sesiones');
    await s.page.goto(WEB + '/settings/connections');
    await s.page.getByText('Sesión recuperada').first().waitFor();
    check(true, 'la recuperación sale en el registro de seguridad');
    await s.page.getByRole('button', { name: 'Cerrar todas' }).click();
    await s.page.locator('mat-dialog-container').getByRole('button', { name: 'Cerrar sesión' }).click();
    await s.page.waitForURL('**/login**');
    check(!(await s.stored()).refresh && !(await phone()), 'cerrar todas saca a este y al otro');
    await s.ctx.close();
  }
} finally {
  await browser.close();
}
console.log(failures ? `${failures} fallos` : 'todo correcto');
process.exit(failures ? 1 : 0);
