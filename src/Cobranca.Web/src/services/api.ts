// Conversa com a API. Em produção o Caddy repassa /api para ela; no desenvolvimento, o Vite faz o mesmo.
// Aqui ficam o login, o token, as chamadas genéricas e as fotos. As leituras e ações das telas estão em dados.ts.

const BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? '/api';
const CHAVE_TOKEN = 'rotacred.token';
const CHAVE_USUARIO = 'rotacred.usuario';
const SEM_LOJA = '00000000-0000-0000-0000-000000000000';

/** Erro devolvido pela API (ProblemDetails). `regra` vem preenchido quando uma regra RN-xx foi violada. */
export class ErroApi extends Error {
  constructor(
    message: string,
    public status: number,
    public regra?: string,
  ) {
    super(message);
  }
}

export interface UsuarioDaApi {
  id: string;
  nome: string;
  email: string;
  perfil: 'Admin' | 'Dono' | 'Vendedor';
  lojaId: string | null;
}

function lerGuardado(chave: string): string | null {
  try {
    return localStorage.getItem(chave);
  } catch {
    return null;
  }
}

function guardar(chave: string, valor: string | null) {
  try {
    if (valor) localStorage.setItem(chave, valor);
    else localStorage.removeItem(chave);
  } catch {
    /* navegação privada: só não lembra o login */
  }
}

export const token = {
  ler: () => lerGuardado(CHAVE_TOKEN),
  gravar: (valor: string | null) => guardar(CHAVE_TOKEN, valor),
};

/** Chamado quando a API responde 401 (token vencido ou inválido): o app volta para o login. */
let aoPerderSessao: () => void = () => {};
export const quandoPerderSessao = (f: () => void) => {
  aoPerderSessao = f;
};

/** Tira o "RN-26: " do começo da mensagem: a tela fala a língua de quem usa. */
const semCodigo = (texto: string) => texto.replace(/^RN-\d+:\s*/, '');

async function chamar<T>(metodo: string, caminho: string, corpo?: unknown): Promise<T> {
  const t = token.ler();
  let resposta: Response;
  try {
    resposta = await fetch(BASE + caminho, {
      method: metodo,
      headers: {
        ...(corpo !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...(t ? { Authorization: `Bearer ${t}` } : {}),
      },
      body: corpo !== undefined ? JSON.stringify(corpo) : undefined,
    });
  } catch {
    throw new ErroApi('Sem conexão com o servidor. Confira a internet e tente de novo.', 0);
  }

  if (resposta.status === 401 && caminho !== '/auth/login') {
    sairDaApi();
    aoPerderSessao();
    throw new ErroApi('Sua sessão expirou. Entre de novo.', 401);
  }

  const texto = await resposta.text();
  let dados: { title?: string; detail?: string; regra?: string } | null = null;
  try {
    dados = texto ? JSON.parse(texto) : null;
  } catch {
    dados = null;
  }
  if (!resposta.ok) {
    if (resposta.status === 429) throw new ErroApi('Muitas tentativas. Espere alguns minutos e tente de novo.', 429);
    const mensagem =
      dados?.detail ?? dados?.title ?? (resposta.status >= 500 ? 'O servidor teve um problema. Tente de novo em instantes.' : 'Não foi possível concluir. Tente de novo.');
    throw new ErroApi(semCodigo(mensagem), resposta.status, dados?.regra);
  }
  return dados as T;
}

export const api = {
  get: <T>(caminho: string) => chamar<T>('GET', caminho),
  post: <T>(caminho: string, corpo: unknown = {}) => chamar<T>('POST', caminho, corpo),
  put: <T>(caminho: string, corpo: unknown) => chamar<T>('PUT', caminho, corpo),
  delete: <T>(caminho: string) => chamar<T>('DELETE', caminho),
};

// ------------------------------------------------------------------
// Login

interface RespostaLogin {
  token: string;
  expiraEm: string;
  usuario: { id: string; lojaId: string; nome: string; email: string; perfil: UsuarioDaApi['perfil'] };
}

export type ResultadoLogin = { ok: true; usuario: UsuarioDaApi } | { ok: false; erro: string };

export async function loginNaApi(email: string, senha: string): Promise<ResultadoLogin> {
  try {
    const r = await api.post<RespostaLogin>('/auth/login', { email, senha });
    const usuario: UsuarioDaApi = {
      id: r.usuario.id,
      nome: r.usuario.nome,
      email: r.usuario.email,
      perfil: r.usuario.perfil,
      lojaId: r.usuario.lojaId && r.usuario.lojaId !== SEM_LOJA ? r.usuario.lojaId : null,
    };
    token.gravar(r.token);
    guardar(CHAVE_USUARIO, JSON.stringify(usuario));
    return { ok: true, usuario };
  } catch (e) {
    if (e instanceof ErroApi) {
      if (e.status === 0 || e.status === 404 || e.status >= 500)
        return { ok: false, erro: 'Não foi possível falar com o servidor. Ele está ligado?' };
      return { ok: false, erro: e.status === 401 ? 'E-mail ou senha incorretos.' : e.message };
    }
    return { ok: false, erro: 'Não foi possível entrar. Tente de novo.' };
  }
}

/** Usuário do login guardado, se o token ainda não venceu. Não fala com o servidor. */
export function usuarioDoToken(): UsuarioDaApi | null {
  const t = token.ler();
  if (!t) return null;
  try {
    const p = JSON.parse(atob(t.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
    if (typeof p.exp !== 'number' || p.exp * 1000 <= Date.now()) {
      sairDaApi();
      return null;
    }
    const guardado = JSON.parse(lerGuardado(CHAVE_USUARIO) ?? 'null') as UsuarioDaApi | null;
    const lojaId = p.loja && p.loja !== SEM_LOJA ? (p.loja as string) : null;
    return { id: p.sub, nome: p.nome ?? guardado?.nome ?? '', email: guardado?.email ?? '', perfil: p.perfil, lojaId };
  } catch {
    sairDaApi();
    return null;
  }
}

export function sairDaApi() {
  token.gravar(null);
  guardar(CHAVE_USUARIO, null);
}

export function cabecalhoLogin(): Record<string, string> {
  const t = token.ler();
  return t ? { Authorization: `Bearer ${t}` } : {};
}

// ------------------------------------------------------------------
// Fotos

export type TipoFoto = 'produtos' | 'recibos' | 'ocorrencias' | 'despesas' | 'assinaturas';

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
    r = await fetch(`${BASE}/fotos/${tipo}`, { method: 'POST', headers: cabecalhoLogin(), body: corpo });
  } catch {
    return null;
  }
  if (r.status >= 500) return null;
  const dados = await r.json().catch(() => null);
  if (!r.ok) throw new ErroFoto(dados?.detail ?? 'Não foi possível enviar a foto.');
  return `${BASE}${dados.url}`;
}

/** Fotos que não são públicas (recibo, assinatura…) precisam do login para abrir. */
export function fotoPrecisaLogin(url: string): boolean {
  return url.startsWith(`${BASE}/fotos/`) && !url.includes('/produtos/');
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

/** A API guarda o caminho da foto ("arquivos/abc.jpg"); a tela precisa do endereço completo. */
export function enderecoFoto(caminho?: string | null): string | undefined {
  if (!caminho) return undefined;
  if (/^(https?:|data:|blob:|\/)/.test(caminho)) return caminho;
  return `${BASE}/${caminho}`;
}

/**
 * Id gerado no aparelho (RN-40): reenviar a mesma venda não duplica.
 * crypto.randomUUID só existe em HTTPS; getRandomValues funciona também pelo IP, sem HTTPS.
 */
export function novoId(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  const h = Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}

/** Data de hoje no fuso das lojas (Brasília), como a API calcula vencimentos e atrasos. */
export function hojeEmBrasilia(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date());
}
