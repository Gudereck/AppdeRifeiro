// Dados das telas vindos da API (rotas /telas em src/Cobranca.Api/Telas).
// O login e as fotos ficam em api.ts; aqui só as leituras e as ações das telas.
// No modo demonstração (services/demo.ts), as mesmas funções respondem com os dados de exemplo, sem servidor.

import type { AcertoItem, Cliente, FormaPagamento, Loja, Parcela, Produto, Usuario, Venda } from '../types/domain';
import { cabecalhoLogin, sairDaApi } from './api';
import { DEMO_DISPONIVEL, emDemo } from './sessaoDemo';

// A demonstração (demo.ts e os dados de exemplo) é carregada só quando usada, e só em desenvolvimento:
// na versão de produção, DEMO_DISPONIVEL é false e esse código nem entra no pacote.
type Demo = typeof import('./demo');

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
function ou<A extends unknown[], R>(daApi: (...a: A) => Promise<R>, naDemo: (d: Demo) => (...a: A) => Promise<R>) {
  return (...a: A): Promise<R> =>
    DEMO_DISPONIVEL && emDemo() ? import('./demo').then((d) => naDemo(d)(...a)) : daApi(...a);
}

// ------------------------------------------------------------------ Loja (dono e vendedor)

export const carregarDadosLoja = ou(async () => semNulos(await chamar<DadosLoja>('GET', '/telas/dados')), (d) => d.carregarDadosLoja);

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
  (d) => d.criarCliente,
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
  (d) => d.criarVenda,
);

export const acertar = ou(
  async (vendaId: string, d: { itens: AcertoItem[]; desconto: number; quantidadeParcelas: number; frequencia: string }) =>
    semNulos(await chamar<Venda>('POST', `/telas/vendas/${vendaId}/acerto`, { ...d, id: crypto.randomUUID() })),
  (d) => d.acertar,
);

export const receber = ou(
  async (parcela: Parcela, valor: number, forma: FormaPagamento, fotoReciboUrl?: string) =>
    semNulos(await chamar<Venda>('POST', `/telas/parcelas/${parcela.id}/pagamentos`, { id: crypto.randomUUID(), valor, forma, fotoReciboUrl })),
  (d) => d.receber,
);

// Só o dono
export const criarProduto = ou(
  (p: { nome: string; categoria: string; preco: number; estoque: number; fotoUrl?: string }) =>
    chamar<{ id: string }>('POST', '/telas/produtos', p),
  (d) => d.criarProduto,
);
export const mudarPreco = ou((id: string, preco: number) => chamar<void>('PUT', `/telas/produtos/${id}/preco`, { preco }), (d) => d.mudarPreco);
export const mudarFoto = ou(
  (id: string, fotoUrl: string | undefined) => chamar<void>('PUT', `/telas/produtos/${id}/foto`, { fotoUrl: fotoUrl ?? null }),
  (d) => d.mudarFoto,
);
export const mudarAtivoProduto = ou((id: string, ativo: boolean) => chamar<void>('PUT', `/telas/produtos/${id}/ativo`, { ativo }), (d) => d.mudarAtivoProduto);
export const ajustarEstoque = ou(
  (id: string, diferenca: number) => chamar<void>('POST', `/telas/produtos/${id}/estoque`, { diferenca }),
  (d) => d.ajustarEstoque,
);
export const registrarAvaria = ou((id: string) => chamar<void>('POST', `/telas/produtos/${id}/avaria`), (d) => d.registrarAvaria);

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
  (d) => d.adicionarVariacao,
);
export const alterarVariacao = ou((id: string, v: VariacaoApi) => chamar<void>('PUT', `/telas/variacoes/${id}`, v), (d) => d.alterarVariacao);
export const mudarAtivoVariacao = ou(
  (id: string, ativo: boolean) => chamar<void>('PUT', `/telas/variacoes/${id}/ativo`, { ativo }),
  (d) => d.mudarAtivoVariacao,
);
export const ajustarEstoqueVariacao = ou(
  (id: string, diferenca: number) => chamar<void>('POST', `/telas/variacoes/${id}/estoque`, { diferenca }),
  (d) => d.ajustarEstoqueVariacao,
);
export const registrarAvariaVariacao = ou((id: string) => chamar<void>('POST', `/telas/variacoes/${id}/avaria`), (d) => d.registrarAvariaVariacao);
export const mudarAtivoUsuario = ou(
  (id: string, ativo: boolean) => chamar<void>('PUT', `/telas/usuarios/${id}/ativo`, { ativo }),
  (d) => d.mudarAtivoUsuario,
);
export const configurarLoja = ou(
  (c: { multaEJurosAtivos?: boolean; percentualMulta?: number; percentualJurosMensal?: number; minutosPorVisita?: number }) =>
    chamar<void>('PUT', '/telas/loja', c),
  (d) => d.configurarLoja,
);

// ------------------------------------------------------------------ Administrador

export const carregarDadosAdmin = ou(async () => semNulos(await chamar<DadosAdmin>('GET', '/telas/admin/dados')), (d) => d.carregarDadosAdmin);
export const criarLoja = ou(
  (l: { nome: string; cidade: string; valorMensalidade: number; diasDeTeste: number; donoNome: string; donoEmail: string }) =>
    chamar<{ lojaId: string; donoEmail: string; senhaTemporaria: string }>('POST', '/telas/admin/lojas', l),
  (d) => d.criarLoja,
);
export const registrarPagamentoLoja = ou((lojaId: string) => chamar<void>('POST', `/telas/admin/lojas/${lojaId}/pagamento`), (d) => d.registrarPagamentoLoja);
export const mudarSituacaoLoja = ou(
  (lojaId: string, situacao: string) => chamar<void>('PUT', `/telas/admin/lojas/${lojaId}/situacao`, { situacao }),
  (d) => d.mudarSituacaoLoja,
);
