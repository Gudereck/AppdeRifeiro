// Conversa com a API .NET. Em desenvolvimento o Vite repassa /api para a API (ver vite.config.ts).

export interface UsuarioDaApi {
  id: string;
  nome: string;
  email: string;
  perfil: 'Admin' | 'Dono' | 'Vendedor';
  lojaId: string | null;
}

interface RespostaLogin {
  token: string;
  expiraEm: string;
  usuario: UsuarioDaApi;
}

const CHAVE_TOKEN = 'rotacred.token';

export type ResultadoLogin = { ok: true; usuario: UsuarioDaApi } | { ok: false; erro: string };

export async function loginNaApi(email: string, senha: string): Promise<ResultadoLogin> {
  let r: Response;
  try {
    r = await fetch('/api/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, senha }),
    });
  } catch {
    return { ok: false, erro: 'Não foi possível falar com o servidor. Ele está ligado?' };
  }
  if (r.status === 429) return { ok: false, erro: 'Muitas tentativas. Espere um minuto e tente de novo.' };
  if (r.status >= 500 || r.status === 404)
    return { ok: false, erro: 'Não foi possível falar com o servidor. Ele está ligado?' };
  const corpo = await r.json().catch(() => null);
  if (!r.ok) return { ok: false, erro: corpo?.detail ?? 'E-mail ou senha incorretos.' };
  const dados = corpo as RespostaLogin;
  guardar(dados.token);
  return { ok: true, usuario: dados.usuario };
}

/** Usuário do token guardado, se ainda não venceu. Não fala com o servidor. */
export function usuarioDoToken(): UsuarioDaApi | null {
  const token = ler();
  if (!token) return null;
  try {
    const p = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
    if (typeof p.exp !== 'number' || p.exp * 1000 <= Date.now()) {
      sairDaApi();
      return null;
    }
    return { id: p.sub, nome: p.name, email: p.email, perfil: p.perfil, lojaId: p.loja ?? null };
  } catch {
    sairDaApi();
    return null;
  }
}

export function sairDaApi() {
  guardar(null);
}

function ler() {
  try {
    return sessionStorage.getItem(CHAVE_TOKEN);
  } catch {
    return null;
  }
}

function guardar(token: string | null) {
  try {
    if (token) sessionStorage.setItem(CHAVE_TOKEN, token);
    else sessionStorage.removeItem(CHAVE_TOKEN);
  } catch {
    /* navegação privada: o login só não sobrevive ao recarregar */
  }
}

// ------------------------------------------------------------------
// Fotos

export type TipoFoto = 'produtos' | 'recibos' | 'ocorrencias' | 'despesas' | 'assinaturas';

export function cabecalhoLogin(): Record<string, string> {
  const token = ler();
  return token ? { Authorization: `Bearer ${token}` } : {};
}

/** Só quem entrou pela API e é de uma loja consegue guardar foto no servidor. */
export function podeEnviarFotos(): boolean {
  return !!usuarioDoToken()?.lojaId;
}

export class ErroFoto extends Error {}

/**
 * Envia a foto e devolve o endereço para guardar (ex.: "/api/fotos/<loja>/recibos/<arquivo>.jpg").
 * Devolve null se não der para falar com o servidor (sem login pela API ou sem internet):
 * quem chamou decide guardar a foto só no aparelho.
 */
export async function enviarFoto(tipo: TipoFoto, foto: Blob): Promise<string | null> {
  if (!podeEnviarFotos()) return null;
  const corpo = new FormData();
  corpo.append('arquivo', foto, 'foto.jpg');
  let r: Response;
  try {
    r = await fetch(`/api/fotos/${tipo}`, { method: 'POST', headers: cabecalhoLogin(), body: corpo });
  } catch {
    return null;
  }
  if (r.status >= 500 || r.status === 502 || r.status === 504) return null;
  const dados = await r.json().catch(() => null);
  if (!r.ok) throw new ErroFoto(dados?.detail ?? 'Não foi possível enviar a foto.');
  return `/api${dados.url}`;
}

/** Fotos que não são públicas (recibo, assinatura…) precisam do login para abrir. */
export function fotoPrecisaLogin(url: string): boolean {
  return url.startsWith('/api/fotos/') && !url.includes('/produtos/');
}

/** Baixa uma foto protegida e devolve um endereço local para usar no <img>. */
export async function abrirFotoProtegida(url: string): Promise<string | null> {
  try {
    const r = await fetch(url, { headers: cabecalhoLogin() });
    if (!r.ok) return null;
    return URL.createObjectURL(await r.blob());
  } catch {
    return null;
  }
}
