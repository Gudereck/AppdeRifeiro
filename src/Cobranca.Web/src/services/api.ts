// Conversa com a API. Em produção o Caddy repassa /api para ela; no desenvolvimento, o Vite faz o mesmo.

const BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? '/api';
const CHAVE_TOKEN = 'rotacred.token';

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

export const token = {
  ler(): string | null {
    try {
      return localStorage.getItem(CHAVE_TOKEN);
    } catch {
      return null;
    }
  },
  gravar(valor: string | null) {
    try {
      if (valor) localStorage.setItem(CHAVE_TOKEN, valor);
      else localStorage.removeItem(CHAVE_TOKEN);
    } catch {
      /* navegação privada: só não lembra o login */
    }
  },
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
    token.gravar(null);
    aoPerderSessao();
    throw new ErroApi('Sua sessão expirou. Entre de novo.', 401);
  }

  const texto = await resposta.text();
  const dados = texto ? JSON.parse(texto) : null;
  if (!resposta.ok) {
    const titulo: string = dados?.title ?? 'Não foi possível concluir. Tente de novo.';
    throw new ErroApi(semCodigo(titulo), resposta.status, dados?.regra);
  }
  return dados as T;
}

export const api = {
  get: <T>(caminho: string) => chamar<T>('GET', caminho),
  post: <T>(caminho: string, corpo: unknown = {}) => chamar<T>('POST', caminho, corpo),
  put: <T>(caminho: string, corpo: unknown) => chamar<T>('PUT', caminho, corpo),
  delete: <T>(caminho: string) => chamar<T>('DELETE', caminho),
};

/** A API guarda o caminho da foto ("arquivos/abc.jpg"); a tela precisa do endereço completo. */
export function enderecoFoto(caminho?: string | null): string | undefined {
  if (!caminho) return undefined;
  if (/^(https?:|data:|\/)/.test(caminho)) return caminho;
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
