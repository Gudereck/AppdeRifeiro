// Service worker da Vertize: permite instalar o site como app e abre a tela mesmo com a internet ruim.
// A API (/api) nunca é guardada: os dados vêm sempre do servidor.
const CACHE = 'vertize-v1';

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', (evento) => {
  evento.waitUntil(
    caches.keys()
      .then((nomes) => Promise.all(nomes.filter((n) => n !== CACHE).map((n) => caches.delete(n))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (evento) => {
  const pedido = evento.request;
  if (pedido.method !== 'GET') return;
  const url = new URL(pedido.url);
  if (url.origin !== self.location.origin || url.pathname.startsWith('/api/')) return;

  // Páginas: tenta a versão nova no servidor; sem internet, abre a última guardada.
  if (pedido.mode === 'navigate') {
    evento.respondWith(
      fetch(pedido)
        .then((resposta) => {
          const copia = resposta.clone();
          caches.open(CACHE).then((c) => c.put('/', copia));
          return resposta;
        })
        .catch(() => caches.match('/')),
    );
    return;
  }

  // Arquivos do build (/assets/nome-hash.js) nunca mudam: o guardado serve.
  if (url.pathname.startsWith('/assets/')) {
    evento.respondWith(
      caches.match(pedido).then(
        (guardado) =>
          guardado ||
          fetch(pedido).then((resposta) => {
            if (resposta.ok) {
              const copia = resposta.clone();
              caches.open(CACHE).then((c) => c.put(pedido, copia));
            }
            return resposta;
          }),
      ),
    );
  }
});
