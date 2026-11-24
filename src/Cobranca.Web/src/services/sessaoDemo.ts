// Sessão do modo demonstração (só em desenvolvimento).
// Este arquivo não traz nenhum dado de exemplo: os dados e as regras da demonstração ficam em demo.ts,
// que só é carregado quando a demonstração está disponível. Na versão de produção (npm run build),
// DEMO_DISPONIVEL é false, a demonstração nunca liga e demo.ts nem entra no pacote.

import type { UsuarioDaApi } from './api';

export const DEMO_DISPONIVEL = import.meta.env.DEV;

const CHAVE = 'rotacred.demo';

/** Usuário da demonstração guardado nesta aba, ou null. */
export function sessaoDemo(): UsuarioDaApi | null {
  if (!DEMO_DISPONIVEL) return null;
  try {
    const salvo = sessionStorage.getItem(CHAVE);
    return salvo ? (JSON.parse(salvo) as UsuarioDaApi) : null;
  } catch {
    return null;
  }
}

export function emDemo(): boolean {
  return sessaoDemo() !== null;
}

export function guardarSessaoDemo(u: UsuarioDaApi) {
  try {
    sessionStorage.setItem(CHAVE, JSON.stringify(u));
  } catch {
    /* sem sessionStorage: a demonstração não sobrevive ao recarregar */
  }
}

export function sairDemo() {
  try {
    sessionStorage.removeItem(CHAVE);
  } catch {
    /* ignora */
  }
}
