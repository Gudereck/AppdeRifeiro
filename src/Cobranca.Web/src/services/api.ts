// Cliente da API. Em produção o Caddy repassa /api para a API; no `npm run dev`
// o Vite faz o mesmo (vite.config.ts).

import type { PerfilUsuario } from '../types/domain';

const BASE = '/api';
const CHAVE_SESSAO = 'rotacred.sessao';

/** Quem está logado, como a API devolve. */
export interface UsuarioLogado {
  id: string;
  nome: string;
  email: string;
  perfil: PerfilUsuario;
  lojaId: string | null;
  lojaNome: string | null;
}

interface Sessao {
  token: string;
  expiraEm: string; // ISO
  usuario: UsuarioLogado;
}

/** Erro com a mensagem que a API mandou (ProblemDetails.title), pronta para mostrar. */
export class ErroApi extends Error {
  constructor(
    public readonly status: number,
    mensagem: string,
  ) {
    super(mensagem);
  }
}

// ---------------------------------------------------------------- sessão

let sessao: Sessao | null = lerSessao();

function lerSessao(): Sessao | null {
  try {
    const texto = sessionStorage.getItem(CHAVE_SESSAO);
    if (!texto) return null;
    const s = JSON.parse(texto) as Sessao;
    return new Date(s.expiraEm) > new Date() ? s : null;
  } catch {
    return null;
  }
}

function gravarSessao(s: Sessao | null) {
  sessao = s;
  try {
    if (s) sessionStorage.setItem(CHAVE_SESSAO, JSON.stringify(s));
    else sessionStorage.removeItem(CHAVE_SESSAO);
  } catch {
    /* navegação privada: só não lembra a sessão ao recarregar */
  }
}

/** Chamado quando a API recusa o token (expirou, usuário desativado...). */
let aoPerderSessao: () => void = () => {};
export const quandoPerderSessao = (f: () => void) => {
  aoPerderSessao = f;
};

// ---------------------------------------------------------------- requisições

async function requisitar<T>(metodo: string, caminho: string, corpo?: unknown): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (corpo !== undefined) headers['Content-Type'] = 'application/json';
  if (sessao) headers.Authorization = `Bearer ${sessao.token}`;

  let resposta: Response;
  try {
    resposta = await fetch(BASE + caminho, {
      method: metodo,
      headers,
      body: corpo === undefined ? undefined : JSON.stringify(corpo),
    });
  } catch {
    throw new ErroApi(0, 'Sem conexão com o servidor. Confira a internet e tente de novo.');
  }

  if (resposta.status === 401 && sessao) {
    gravarSessao(null);
    aoPerderSessao();
  }
  if (!resposta.ok) throw new ErroApi(resposta.status, await mensagemDeErro(resposta));
  if (resposta.status === 204) return undefined as T;
  return (await resposta.json()) as T;
}

async function mensagemDeErro(r: Response): Promise<string> {
  if (r.status === 429) return 'Muitas tentativas. Espere um minuto e tente de novo.';
  try {
    const p = (await r.json()) as { title?: string; detail?: string };
    if (p.detail || p.title) return p.detail ?? p.title!;
  } catch {
    /* resposta sem corpo JSON */
  }
  return r.status >= 500 ? 'O servidor teve um problema. Tente de novo em instantes.' : `Erro ${r.status}.`;
}

// ---------------------------------------------------------------- autenticação

export const auth = {
  usuarioDaSessao: (): UsuarioLogado | null => sessao?.usuario ?? null,

  async entrar(email: string, senha: string): Promise<UsuarioLogado> {
    const s = await requisitar<Sessao>('POST', '/auth/login', { email, senha });
    gravarSessao(s);
    return s.usuario;
  },

  /** Confere com a API se a sessão guardada ainda vale. */
  async conferir(): Promise<UsuarioLogado | null> {
    if (!sessao) return null;
    try {
      const u = await requisitar<UsuarioLogado>('GET', '/auth/eu');
      gravarSessao({ ...sessao, usuario: u });
      return u;
    } catch (e) {
      if (e instanceof ErroApi && e.status === 401) return null;
      return sessao.usuario; // sem internet: segue com a sessão guardada
    }
  },

  sair: () => gravarSessao(null),
};
