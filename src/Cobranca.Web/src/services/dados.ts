// Dados das telas vindos da API (rotas /telas em src/Cobranca.Api/Telas).
// O login e as fotos ficam em api.ts; aqui só as leituras e as ações das telas.
// No modo demonstração (services/demo.ts), as mesmas funções respondem com os dados de exemplo, sem servidor.

import type { AcertoItem, Cliente, FormaPagamento, Loja, Parcela, Produto, Usuario, Venda } from '../types/domain';
import { cabecalhoLogin, sairDaApi } from './api';
import * as demo from './demo';

export interface DadosLoja {
  hoje: string;
  loja: Loja;
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
}

export interface DadosAdmin {
  hoje: string;
  lojas: Loja[];
  usuarios: Usuario[];
}

/** Erro que a tela mostra para a pessoa (já vem em português da API). */
export class ErroApi extends Error {
  constructor(mensagem: string, readonly status: number) {
    super(mensagem);
  }
}

/** O token venceu ou foi recusado: precisa entrar de novo. */
export class ErroSessao extends ErroApi {}

async function chamar<T>(metodo: 'GET' | 'POST' | 'PUT', caminho: string, corpo?: unknown): Promise<T> {
  let r: Response;
  try {
    r = await fetch(`/api${caminho}`, {
      method: metodo,
      headers: { ...cabecalhoLogin(), ...(corpo !== undefined ? { 'Content-Type': 'application/json' } : {}) },
      body: corpo !== undefined ? JSON.stringify(corpo) : undefined,
    });
  } catch {
    throw new ErroApi('Sem conexão com o servidor. Confira a internet e tente de novo.', 0);
  }
  if (r.status === 401) {
    sairDaApi();
    throw new ErroSessao('Sua sessão terminou. Entre de novo.', 401);
  }
  if (r.status === 204) return undefined as T;
  const dados = await r.json().catch(() => null);
  if (!r.ok) {
    const msg = dados?.detail ?? (r.status >= 500 ? 'O servidor teve um problema. Tente de novo em instantes.' : 'Não foi possível concluir.');
    throw new ErroApi(msg, r.status);
  }
  return dados as T;
}

// A API manda null nos campos vazios; as telas esperam o campo ausente.
const semNulos = <T,>(o: T): T =>
  JSON.parse(JSON.stringify(o), (_k, v) => (v === null ? undefined : v)) as T;

/** Escolhe entre a API e o modo demonstração a cada chamada. */
function ou<A extends unknown[], R>(daApi: (...a: A) => Promise<R>, daDemo: (...a: A) => Promise<R>) {
  return (...a: A): Promise<R> => (demo.emDemo() ? daDemo(...a) : daApi(...a));
}

// ------------------------------------------------------------------ Loja (dono e vendedor)

export const carregarDadosLoja = ou(async () => semNulos(await chamar<DadosLoja>('GET', '/telas/dados')), demo.carregarDadosLoja);

export interface ClienteNovoApi {
  nome: string;
  telefone: string;
  logradouro: string;
  numero: string;
  complemento?: string;
  bairro: string;
  referencia?: string;
  latitude?: number;
  longitude?: number;
}
export const criarCliente = ou(
  async (c: ClienteNovoApi) => semNulos(await chamar<Cliente>('POST', '/telas/clientes', { ...c, id: crypto.randomUUID() })),
  demo.criarCliente,
);

export interface VendaNovaApi {
  modalidade: 'Crediario' | 'Consignado';
  clienteId: string;
  /** Cada item é uma cor/tamanho do produto. */
  itens: { variacaoId: string; quantidade: number }[];
  entrada: number;
  frequencia: string;
  quantidadeParcelas: number;
  primeiroVencimento: string;
  previsaoAcerto?: string;
}
/** O id nasce aqui: se a conexão cair e a pessoa tentar de novo, a API não duplica a venda (RN-42). */
export const criarVenda = ou(
  async (v: VendaNovaApi) => semNulos(await chamar<Venda>('POST', '/telas/vendas', { ...v, id: crypto.randomUUID() })),
  demo.criarVenda,
);

export const acertar = ou(
  async (vendaId: string, d: { itens: AcertoItem[]; desconto: number; quantidadeParcelas: number; frequencia: string }) =>
    semNulos(await chamar<Venda>('POST', `/telas/vendas/${vendaId}/acerto`, { ...d, id: crypto.randomUUID() })),
  demo.acertar,
);

export const receber = ou(
  async (parcela: Parcela, valor: number, forma: FormaPagamento, fotoReciboUrl?: string) =>
    semNulos(await chamar<Venda>('POST', `/telas/parcelas/${parcela.id}/pagamentos`, { id: crypto.randomUUID(), valor, forma, fotoReciboUrl })),
  demo.receber,
);

// Só o dono
export const criarProduto = ou(
  (p: { nome: string; categoria: string; preco: number; estoque: number; fotoUrl?: string }) =>
    chamar<{ id: string }>('POST', '/telas/produtos', p),
  demo.criarProduto,
);
export const mudarPreco = ou((id: string, preco: number) => chamar<void>('PUT', `/telas/produtos/${id}/preco`, { preco }), demo.mudarPreco);
export const mudarFoto = ou(
  (id: string, fotoUrl: string | undefined) => chamar<void>('PUT', `/telas/produtos/${id}/foto`, { fotoUrl: fotoUrl ?? null }),
  demo.mudarFoto,
);
export const mudarAtivoProduto = ou((id: string, ativo: boolean) => chamar<void>('PUT', `/telas/produtos/${id}/ativo`, { ativo }), demo.mudarAtivoProduto);
export const ajustarEstoque = ou(
  (id: string, diferenca: number) => chamar<void>('POST', `/telas/produtos/${id}/estoque`, { diferenca }),
  demo.ajustarEstoque,
);
export const registrarAvaria = ou((id: string) => chamar<void>('POST', `/telas/produtos/${id}/avaria`), demo.registrarAvaria);

// Cores e tamanhos (variações)
export interface VariacaoApi {
  cor?: string;
  tamanho?: string;
  codigo?: string;
  /** Vazio = preço do produto. */
  preco?: number;
  fotoUrl?: string;
  /** Só ao criar: quanto entra no depósito. */
  estoque?: number;
}
export const adicionarVariacao = ou(
  (produtoId: string, v: VariacaoApi) => chamar<{ id: string }>('POST', `/telas/produtos/${produtoId}/variacoes`, v),
  demo.adicionarVariacao,
);
export const alterarVariacao = ou((id: string, v: VariacaoApi) => chamar<void>('PUT', `/telas/variacoes/${id}`, v), demo.alterarVariacao);
export const mudarAtivoVariacao = ou(
  (id: string, ativo: boolean) => chamar<void>('PUT', `/telas/variacoes/${id}/ativo`, { ativo }),
  demo.mudarAtivoVariacao,
);
export const ajustarEstoqueVariacao = ou(
  (id: string, diferenca: number) => chamar<void>('POST', `/telas/variacoes/${id}/estoque`, { diferenca }),
  demo.ajustarEstoqueVariacao,
);
export const registrarAvariaVariacao = ou((id: string) => chamar<void>('POST', `/telas/variacoes/${id}/avaria`), demo.registrarAvariaVariacao);
export const mudarAtivoUsuario = ou(
  (id: string, ativo: boolean) => chamar<void>('PUT', `/telas/usuarios/${id}/ativo`, { ativo }),
  demo.mudarAtivoUsuario,
);
export const configurarLoja = ou(
  (c: { multaEJurosAtivos?: boolean; percentualMulta?: number; percentualJurosMensal?: number; minutosPorVisita?: number }) =>
    chamar<void>('PUT', '/telas/loja', c),
  demo.configurarLoja,
);

// ------------------------------------------------------------------ Administrador

export const carregarDadosAdmin = ou(async () => semNulos(await chamar<DadosAdmin>('GET', '/telas/admin/dados')), demo.carregarDadosAdmin);
export const criarLoja = ou(
  (l: { nome: string; cidade: string; valorMensalidade: number; diasDeTeste: number; donoNome: string; donoEmail: string }) =>
    chamar<{ lojaId: string; donoEmail: string; senhaTemporaria: string }>('POST', '/telas/admin/lojas', l),
  demo.criarLoja,
);
export const registrarPagamentoLoja = ou((lojaId: string) => chamar<void>('POST', `/telas/admin/lojas/${lojaId}/pagamento`), demo.registrarPagamentoLoja);
export const mudarSituacaoLoja = ou(
  (lojaId: string, situacao: string) => chamar<void>('PUT', `/telas/admin/lojas/${lojaId}/situacao`, { situacao }),
  demo.mudarSituacaoLoja,
);
