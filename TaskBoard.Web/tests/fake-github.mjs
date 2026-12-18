// GitHub simulado, con notas inventadas, para probar el cerebro en local sin tocar el repositorio real.
// Uso: node tests/fake-github.mjs   y arrancar la API con
//   Brain__ApiUrl=http://localhost:5099/ Brain__GitHubToken=fake Brain__OwnerEmail=<tu cuenta de pruebas>
import http from 'node:http';
import { createHash } from 'node:crypto';

const files = new Map(Object.entries({
  '01-Estado/Ahora.md': '# Ahora\n\nSemana de prueba. Foco: **ciberseguridad** y el blog. Ver [[Hitos]].\n\n| Área | Horas |\n|---|---|\n| Ciberseguridad | 8 |\n\n![no debe cargarse](https://example.com/pixel.png)\n<script>window.hackeado = true</script>\n<a href="javascript:window.hackeado=true">enlace raro</a>',
  '01-Estado/Para-Carlos.md': '# Para Carlos\n\n- [ ] ¿Qué examen quieres primero, el de redes o el de análisis con un nombre larguísimo para probar el ajuste?\n- [ ] ¿Confirmas el horario de tarde?\n- [x] Ya contestada',
  '01-Estado/Bitacora.md': '# Bitácora\n\n## 2026-12-16\n\nRepaso de HTTP.\n\n## 2026-12-17\n\nPrimer día del plan inventado.',
  '10-Plan-2027/Hitos.md': '# Hitos\n\n| Hito | Fecha |\n|---|---|\n| Examen de redes inventado | 2027-02-28 |\n| Publicar el blog | 2027-01-15 |',
  '00-Bandeja/Capturas/README.md': '# Capturas\n\nAquí caen las capturas sin procesar. Esta nota no es una captura.',
  '10-Plan-2027/Semanas-de-descarga.md': '---\ntipo: calendario\ndescargas:\n  - { inicio: 2026-12-21, fin: 2026-12-25 }\n  - { inicio: 2027-03-01, fin: 2027-03-05 }\n---\n# Semanas de descarga\n',
  '20-Notas/Criptografia.md': '# Criptografía simétrica\n\nAES usa bloques de 128 bits. https://example.com/una/url/larguisima/que/no/debe/desbordar/la/pantalla/del/movil/nunca'
}));

const sha = text => createHash('sha1').update(text).digest('hex');
const send = (res, status, body) => {
  res.writeHead(status, { 'Content-Type': 'application/json' });
  res.end(JSON.stringify(body));
};

http.createServer((req, res) => {
  const { pathname } = new URL(req.url, 'http://localhost');
  if (pathname.includes('/git/trees/')) {
    return send(res, 200, {
      truncated: false,
      tree: [...files].map(([path, text]) => ({ path, type: 'blob', sha: sha(text), size: Buffer.byteLength(text) }))
    });
  }
  if (pathname.includes('/git/blobs/')) {
    const text = [...files.values()].find(t => sha(t) === pathname.split('/').pop());
    return text === undefined
      ? send(res, 404, {})
      : send(res, 200, { encoding: 'base64', content: Buffer.from(text).toString('base64') });
  }
  if (req.method === 'PUT' && pathname.includes('/contents/')) {
    let body = '';
    req.on('data', chunk => (body += chunk));
    req.on('end', () => {
      const path = decodeURIComponent(pathname.split('/contents/')[1]);
      if (files.has(path)) return send(res, 422, {});
      files.set(path, Buffer.from(JSON.parse(body).content, 'base64').toString('utf8'));
      send(res, 201, {});
    });
    return;
  }
  send(res, 404, {});
}).listen(5099, () => console.log('GitHub simulado en http://localhost:5099'));
