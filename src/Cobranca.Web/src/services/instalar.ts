// Instalar o site como app no celular (atalho na tela inicial, abre sem a barra do navegador).
import { useEffect, useState } from 'react';

interface PedidoDeInstalacao extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

export type Plataforma = 'ios' | 'android' | 'computador';

// O Chrome avisa uma vez só, logo ao abrir: guardamos o aviso antes de qualquer tela existir.
let pedidoGuardado: PedidoDeInstalacao | null = null;
const ouvintes = new Set<() => void>();
const avisar = () => ouvintes.forEach((f) => f());

if (typeof window !== 'undefined') {
  window.addEventListener('beforeinstallprompt', (e) => {
    e.preventDefault(); // o botão da tela decide quando mostrar
    pedidoGuardado = e as PedidoDeInstalacao;
    avisar();
  });
  window.addEventListener('appinstalled', () => {
    pedidoGuardado = null;
    avisar();
  });
}

/** Registra o service worker (só no site publicado e com HTTPS, onde o navegador permite). */
export function registrarServiceWorker() {
  if (!import.meta.env.PROD || !('serviceWorker' in navigator) || !window.isSecureContext) return;
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch(() => {
      /* sem service worker o sistema funciona igual, só não instala com um toque */
    });
  });
}

export const jaInstalado = () =>
  window.matchMedia?.('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true;

export function plataforma(): Plataforma {
  const ua = navigator.userAgent;
  // iPad novo se apresenta como Mac, mas tem tela de toque.
  if (/iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1)) return 'ios';
  if (/Android/.test(ua)) return 'android';
  return 'computador';
}

export function useInstalacao() {
  const [, setVersao] = useState(0);
  useEffect(() => {
    const f = () => setVersao((v) => v + 1);
    ouvintes.add(f);
    return () => {
      ouvintes.delete(f);
    };
  }, []);
  return {
    instalado: jaInstalado(),
    /** O navegador abre a própria janela "Instalar Vertize" (Chrome, Edge, Samsung Internet com HTTPS). */
    podeInstalarDireto: pedidoGuardado !== null,
    plataforma: plataforma(),
    async instalarDireto(): Promise<boolean> {
      const p = pedidoGuardado;
      if (!p) return false;
      await p.prompt();
      const { outcome } = await p.userChoice;
      pedidoGuardado = null;
      avisar();
      return outcome === 'accepted';
    },
  };
}
