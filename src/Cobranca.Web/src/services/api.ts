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
