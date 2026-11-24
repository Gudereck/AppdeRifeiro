// Modo demonstração: as telas funcionam sem API nem banco, com os dados de exemplo (data/mockData.ts)
// guardados na memória do navegador. Nada é salvo: recarregar a página volta tudo ao início.
// Serve para mostrar o sistema; o caminho normal é a API (services/dados.ts).
// As funções imitam as respostas das rotas /telas da API, com as mesmas regras principais.

import type { UsuarioDaApi } from './api';
import type { DadosAdmin, DadosLoja } from './dados';
import type { AcertoItem, Cliente, FormaPagamento, Loja, Parcela, Produto, Usuario, Variacao, Venda } from '../types/domain';
import {
  CLIENTES_INICIAIS,
  DATA_HOJE_PADRAO,
  LOJAS_INICIAIS,
  PRODUTOS_INICIAIS,
  SENHA_DEMO,
  USUARIOS_INICIAIS,
  VENDAS_INICIAIS,
} from '../data/mockData';
import { calcularParcelas, calcularStatusVenda, obterSaldoParcela, valorVendidoNoAcerto } from './calculadoraParcelas';
import { somarMeses } from './datas';

const CHAVE = 'rotacred.demo';
const hoje = DATA_HOJE_PADRAO;
const copia = <T,>(o: T): T => JSON.parse(JSON.stringify(o)) as T;
const centavos = (n: number) => Math.round(n * 100) / 100;

class ErroDemo extends Error {}

// ------------------------------------------------------------------ Sessão

export function emDemo(): boolean {
  try {
    return !!sessionStorage.getItem(CHAVE);
  } catch {
    return false;
  }
}

/** Entra com uma conta de exemplo (senha de demonstração). Devolve a mensagem de erro, ou null. */
export function entrarDemo(email: string, senha: string): UsuarioDaApi | string {
  const u = estado().usuarios.find((x) => x.email.toLowerCase() === email.trim().toLowerCase());
  if (!u || senha !== SENHA_DEMO) return 'E-mail ou senha incorretos.';
  if (!u.ativo) return 'Seu acesso foi desativado. Fale com o dono da loja.';
  if (u.perfil !== 'Admin' && estado().lojas.find((l) => l.id === u.lojaId)?.statusAssinatura === 'Cancelada')
    return 'O plano desta loja foi cancelado. Fale com o suporte do RotaCred.';
  try {
    sessionStorage.setItem(CHAVE, u.id);
  } catch {
    /* sem sessionStorage: funciona até recarregar */
  }
  idSessao = u.id;
  return paraSessao(u);
}

export function sessaoDemo(): UsuarioDaApi | null {
  let id = idSessao;
  try {
    id = sessionStorage.getItem(CHAVE) ?? id;
  } catch {
    /* ignora */
  }
  const u = id ? estado().usuarios.find((x) => x.id === id) : undefined;
  return u ? paraSessao(u) : null;
}

export function sairDemo() {
  idSessao = null;
  try {
    sessionStorage.removeItem(CHAVE);
  } catch {
    /* ignora */
  }
}

let idSessao: string | null = null;
const paraSessao = (u: Usuario): UsuarioDaApi => ({
  id: u.id,
  nome: u.nome,
  email: u.email,
  perfil: u.perfil,
  lojaId: u.lojaId || null,
});

// ------------------------------------------------------------------ Dados em memória

interface Estado {
  lojas: Loja[];
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
}

let dados: Estado | null = null;

function estado(): Estado {
  if (!dados) {
    dados = {
      lojas: copia(LOJAS_INICIAIS),
      usuarios: copia(USUARIOS_INICIAIS),
      // Cada produto ganha a variação padrão, com o mesmo id (igual à migration do banco)
      produtos: copia(PRODUTOS_INICIAIS).map((p) => ({
        ...p,
        variacoes: [{ id: p.id, preco: p.preco, ativo: true, estoque: p.estoque, quantidadeAvariada: p.quantidadeAvariada }],
      })),
      clientes: copia(CLIENTES_INICIAIS),
      vendas: copia(VENDAS_INICIAIS).map((v) => ({ ...v, itens: v.itens.map((i) => ({ ...i, variacaoId: i.variacaoId ?? i.produtoId })) })),
    };
  }
  return dados;
}

function eu(): Usuario {
  const s = sessaoDemo();
  const u = s && estado().usuarios.find((x) => x.id === s.id);
  if (!u) throw new ErroDemo('Sua sessão terminou. Entre de novo.');
  return u;
}

const exigir = (condicao: boolean, mensagem: string) => {
  if (!condicao) throw new ErroDemo(mensagem);
};

/** O estoque do produto é a soma das cores/tamanhos. */
function recalcular(p: Produto) {
  p.estoque = p.variacoes.reduce((s, v) => s + v.estoque, 0);
  p.quantidadeAvariada = p.variacoes.reduce((s, v) => s + v.quantidadeAvariada, 0);
}

function acharVariacao(id: string): { produto: Produto; variacao: Variacao } {
  for (const produto of estado().produtos) {
    const variacao = produto.variacoes.find((v) => v.id === id);
    if (variacao) return { produto, variacao };
  }
  throw new ErroDemo('Produto não encontrado.');
}

const descricao = (v: Variacao) => [v.cor, v.tamanho].filter(Boolean).join(' · ');

// ------------------------------------------------------------------ Loja (dono e vendedor)

export async function carregarDadosLoja(): Promise<DadosLoja> {
  const u = eu();
  const e = estado();
  const loja = e.lojas.find((l) => l.id === u.lojaId)!;
  const daLoja = <T extends { lojaId: string }>(xs: T[]) => xs.filter((x) => x.lojaId === loja.id);
  // RN-16: o vendedor só vê os próprios clientes
  const clientes = daLoja(e.clientes).filter((c) => u.perfil !== 'Vendedor' || c.vendedorId === u.id);
  const ids = new Set(clientes.map((c) => c.id));
  return copia({
    hoje,
    loja,
    usuarios: daLoja(e.usuarios),
    produtos: daLoja(e.produtos),
    clientes,
    vendas: daLoja(e.vendas).filter((v) => ids.has(v.clienteId)),
  });
}

export async function criarCliente(c: {
  nome: string; telefone: string; logradouro: string; numero: string; complemento?: string;
  bairro: string; referencia?: string; latitude?: number; longitude?: number;
}): Promise<Cliente> {
  const u = eu();
  const novo: Cliente = {
    id: crypto.randomUUID(),
    lojaId: u.lojaId,
    vendedorId: u.id, // RN-16: entra na carteira de quem cadastrou
    nome: c.nome,
    telefone: c.telefone,
    endereco: `${c.logradouro}, ${c.numero}${c.complemento ? ` — ${c.complemento}` : ''}`,
    bairro: c.bairro,
    referencia: c.referencia,
    latitude: c.latitude,
    longitude: c.longitude,
  };
  estado().clientes.push(novo);
  return copia(novo);
}

export async function criarVenda(p: {
  modalidade: 'Crediario' | 'Consignado'; clienteId: string; itens: { variacaoId: string; quantidade: number }[];
  entrada: number; frequencia: string; quantidadeParcelas: number; primeiroVencimento: string; previsaoAcerto?: string;
}): Promise<Venda> {
  const u = eu();
  const loja = estado().lojas.find((l) => l.id === u.lojaId)!;
  exigir(loja.statusAssinatura === 'Ativa' || loja.statusAssinatura === 'EmTeste', 'A assinatura da loja não permite criar vendas.');
  exigir(p.itens.length > 0, 'Uma venda tem pelo menos 1 item.');
  const consignado = p.modalidade === 'Consignado';
  const vendaId = crypto.randomUUID();
  const itens = p.itens.map((i) => {
    const { produto, variacao } = acharVariacao(i.variacaoId);
    exigir(produto.ativo && variacao.ativo, `O produto ${produto.nome} está fora do catálogo.`);
    return {
      id: crypto.randomUUID(),
      lojaId: u.lojaId,
      vendaId,
      produtoId: produto.id,
      variacaoId: variacao.id,
      nomeProduto: produto.nome,
      variacao: descricao(variacao) || undefined,
      quantidade: i.quantidade,
      precoUnitario: variacao.preco, // RN-17: preço congelado
    };
  });
  const total = centavos(itens.reduce((s, i) => s + i.quantidade * i.precoUnitario, 0));
  if (!consignado) exigir(p.entrada >= 0 && p.entrada < total, 'A entrada é maior ou igual a zero e menor que o total.');
  const venda: Venda = {
    id: vendaId,
    lojaId: u.lojaId,
    modalidade: p.modalidade,
    clienteId: p.clienteId,
    vendedorId: u.id,
    criadaEm: `${hoje}T${new Date().toISOString().slice(11)}`,
    entrada: consignado ? 0 : p.entrada,
    frequencia: consignado ? undefined : (p.frequencia as Venda['frequencia']),
    previsaoAcerto: consignado ? p.previsaoAcerto : undefined,
    status: consignado ? 'AguardandoAcerto' : 'Ativa',
    itens,
    parcelas: consignado
      ? []
      : calcularParcelas(centavos(total - p.entrada), p.quantidadeParcelas, p.frequencia as never, p.primeiroVencimento).map((x) => ({
          ...x, id: crypto.randomUUID(), lojaId: u.lojaId, vendaId, valorPago: 0, pagamentos: [],
        })),
  };
  estado().vendas.push(venda);
  // RN-11/12: a mercadoria sai do estoque (pode ficar negativo)
  for (const i of itens) {
    const { produto, variacao } = acharVariacao(i.variacaoId);
    variacao.estoque -= i.quantidade;
    recalcular(produto);
  }
  return copia(venda);
}

export async function acertar(vendaId: string, d: { itens: AcertoItem[]; desconto: number; quantidadeParcelas: number; frequencia: string }): Promise<Venda> {
  const u = eu();
  const i = estado().vendas.findIndex((v) => v.id === vendaId);
  const venda = estado().vendas[i];
  exigir(!!venda && venda.modalidade === 'Consignado', 'Só a venda consignada tem acerto.');
  exigir(!venda.acerto, 'Esta venda já foi acertada.');
  const acerto = { realizadoEm: new Date().toISOString(), realizadoPorId: u.id, desconto: d.desconto, itens: d.itens };
  const aPagar = centavos(valorVendidoNoAcerto({ itens: venda.itens, acerto }) - d.desconto);
  exigir(aPagar >= 0, 'O desconto vai de zero até o valor vendido.');
  const comAcerto: Venda = {
    ...venda,
    acerto,
    parcelas: aPagar > 0
      ? calcularParcelas(aPagar, Math.max(1, d.quantidadeParcelas), d.frequencia as never, hoje).map((x) => ({
          ...x, id: crypto.randomUUID(), lojaId: venda.lojaId, vendaId, valorPago: 0, pagamentos: [],
        }))
      : [],
  };
  const atualizada = { ...comAcerto, status: calcularStatusVenda(comAcerto) };
  estado().vendas[i] = atualizada;
  // O que não ficou nem foi brinde volta ao estoque
  for (const item of venda.itens) {
    const a = d.itens.find((x) => x.itemVendaId === item.id);
    const volta = item.quantidade - (a?.quantidadeVendida ?? 0) - (a?.quantidadeBrinde ?? 0);
    if (volta > 0) {
      const { produto, variacao } = acharVariacao(item.variacaoId ?? item.produtoId);
      variacao.estoque += volta;
      recalcular(produto);
    }
  }
  return copia(atualizada);
}

export async function receber(parcela: Parcela, valor: number, forma: FormaPagamento, fotoReciboUrl?: string): Promise<Venda> {
  const u = eu();
  const vi = estado().vendas.findIndex((v) => v.parcelas.some((p) => p.id === parcela.id));
  exigir(vi >= 0, 'Parcela não encontrada.');
  const venda = estado().vendas[vi];
  const atual = venda.parcelas.find((p) => p.id === parcela.id)!;
  exigir(valor > 0, 'O valor do pagamento deve ser maior que zero.');
  exigir(valor <= obterSaldoParcela(atual), 'O pagamento não pode passar do saldo da parcela.');
  const parcelas = venda.parcelas.map((p) =>
    p.id !== parcela.id
      ? p
      : {
          ...p,
          valorPago: centavos(p.valorPago + valor),
          pagamentos: [...p.pagamentos, {
            id: crypto.randomUUID(), lojaId: p.lojaId, parcelaId: p.id, valor, forma,
            recebidoEm: new Date().toISOString(), recebidoPorId: u.id, fotoReciboUrl,
          }],
        },
  );
  const atualizada = { ...venda, parcelas };
  estado().vendas[vi] = { ...atualizada, status: calcularStatusVenda(atualizada) };
  return copia(estado().vendas[vi]);
}

// ------------------------------------------------------------------ Só o dono

const produto = (id: string) => {
  const p = estado().produtos.find((x) => x.id === id);
  if (!p) throw new ErroDemo('Produto não encontrado.');
  return p;
};

export async function criarProduto(p: { nome: string; categoria: string; preco: number; estoque: number; fotoUrl?: string }) {
  const u = eu();
  exigir(!!p.nome.trim(), 'O nome do produto é obrigatório.');
  exigir(p.preco > 0, 'O preço deve ser maior que zero.');
  const id = crypto.randomUUID();
  estado().produtos.push({
    id, lojaId: u.lojaId, nome: p.nome.trim(), categoria: p.categoria, preco: p.preco, fotoUrl: p.fotoUrl,
    estoque: p.estoque, quantidadeAvariada: 0, cadastradoPorId: u.id, ativo: true,
    variacoes: [{ id, preco: p.preco, ativo: true, estoque: p.estoque, quantidadeAvariada: 0 }],
  });
  return { id };
}

export async function mudarPreco(id: string, preco: number) {
  exigir(preco > 0, 'O preço deve ser maior que zero.');
  const p = produto(id);
  p.preco = preco;
  p.variacoes.forEach((v) => { if (v.precoProprio === undefined) v.preco = preco; });
}
export async function mudarFoto(id: string, fotoUrl: string | undefined) { produto(id).fotoUrl = fotoUrl; }
export async function mudarAtivoProduto(id: string, ativo: boolean) { produto(id).ativo = ativo; }
export async function ajustarEstoque(id: string, diferenca: number) {
  const p = produto(id);
  const alvo = p.variacoes.find((v) => !v.cor && !v.tamanho) ?? p.variacoes[0];
  alvo.estoque += diferenca;
  recalcular(p);
}
export async function registrarAvaria(id: string) {
  const p = produto(id);
  const alvo = p.variacoes.find((v) => !v.cor && !v.tamanho) ?? p.variacoes[0];
  alvo.estoque -= 1;
  alvo.quantidadeAvariada += 1;
  recalcular(p);
}

export async function adicionarVariacao(produtoId: string, v: { cor?: string; tamanho?: string; codigo?: string; preco?: number; fotoUrl?: string; estoque?: number }) {
  const p = produto(produtoId);
  exigir(!!(v.cor?.trim() || v.tamanho?.trim()), 'Informe a cor ou o tamanho.');
  const chave = (c?: string, t?: string) => `${c?.trim().toLowerCase() ?? ''}|${t?.trim().toLowerCase() ?? ''}`;
  exigir(!p.variacoes.some((x) => chave(x.cor, x.tamanho) === chave(v.cor, v.tamanho)), 'Já existe esta variação neste produto.');
  const dados: Variacao = {
    id: crypto.randomUUID(), cor: v.cor?.trim() || undefined, tamanho: v.tamanho?.trim() || undefined, codigo: v.codigo,
    precoProprio: v.preco, preco: v.preco ?? p.preco, fotoUrl: v.fotoUrl, ativo: true, estoque: v.estoque ?? 0, quantidadeAvariada: 0,
  };
  // Se só havia a padrão, ela vira esta (o estoque que existia continua contando)
  const unicaPadrao = p.variacoes.length === 1 && !p.variacoes[0].cor && !p.variacoes[0].tamanho;
  if (unicaPadrao) {
    const padrao = p.variacoes[0];
    Object.assign(padrao, { ...dados, id: padrao.id, estoque: padrao.estoque + (v.estoque ?? 0), quantidadeAvariada: padrao.quantidadeAvariada });
  } else {
    p.variacoes.push(dados);
  }
  recalcular(p);
  return { id: unicaPadrao ? p.variacoes[0].id : dados.id };
}
export async function alterarVariacao(id: string, v: { cor?: string; tamanho?: string; codigo?: string; preco?: number; fotoUrl?: string }) {
  const { produto: p, variacao } = acharVariacao(id);
  Object.assign(variacao, {
    cor: v.cor?.trim() || undefined, tamanho: v.tamanho?.trim() || undefined, codigo: v.codigo,
    precoProprio: v.preco, preco: v.preco ?? p.preco, fotoUrl: v.fotoUrl,
  });
}
export async function mudarAtivoVariacao(id: string, ativo: boolean) { acharVariacao(id).variacao.ativo = ativo; }
export async function ajustarEstoqueVariacao(id: string, diferenca: number) {
  const { produto: p, variacao } = acharVariacao(id);
  variacao.estoque += diferenca;
  recalcular(p);
}
export async function registrarAvariaVariacao(id: string) {
  const { produto: p, variacao } = acharVariacao(id);
  variacao.estoque -= 1;
  variacao.quantidadeAvariada += 1;
  recalcular(p);
}

export async function mudarAtivoUsuario(id: string, ativo: boolean) {
  exigir(!(id === eu().id && !ativo), 'Você não pode desativar o seu próprio acesso.');
  const u = estado().usuarios.find((x) => x.id === id);
  if (u) u.ativo = ativo;
}
export async function configurarLoja(c: { multaEJurosAtivos?: boolean; percentualMulta?: number; percentualJurosMensal?: number; minutosPorVisita?: number }) {
  const loja = estado().lojas.find((l) => l.id === eu().lojaId)!;
  if (c.percentualMulta !== undefined) exigir(c.percentualMulta >= 0 && c.percentualMulta <= 2, 'A multa vai de 0 a 2%.');
  Object.assign(loja, Object.fromEntries(Object.entries(c).filter(([, v]) => v !== undefined)));
}

// ------------------------------------------------------------------ Administrador

export async function carregarDadosAdmin(): Promise<DadosAdmin> {
  const e = estado();
  return copia({ hoje, lojas: e.lojas, usuarios: e.usuarios.filter((u) => u.perfil !== 'Admin') });
}
export async function criarLoja(l: { nome: string; cidade: string; valorMensalidade: number; diasDeTeste: number; donoNome: string; donoEmail: string }) {
  const email = l.donoEmail.trim().toLowerCase();
  exigir(!estado().usuarios.some((u) => u.email.toLowerCase() === email), 'Já existe uma conta com este e-mail.');
  const id = crypto.randomUUID();
  const [y, m, d] = hoje.split('-').map(Number);
  const fimTeste = new Date(Date.UTC(y, m - 1, d + Math.max(0, l.diasDeTeste))).toISOString().slice(0, 10);
  estado().lojas.push({
    id, nome: l.nome, cidade: l.cidade, statusAssinatura: 'EmTeste', multaEJurosAtivos: false, percentualMulta: 2,
    percentualJurosMensal: 1, minutosPorVisita: 10, clienteDesde: hoje, valorMensalidade: l.valorMensalidade, vencimentoMensalidade: fimTeste,
  });
  estado().usuarios.push({
    id: crypto.randomUUID(), lojaId: id, nome: l.donoNome, email, perfil: 'Dono', ativo: true, inicioExpediente: '08:00', fimExpediente: '18:00',
  });
  return { lojaId: id, donoEmail: email, senhaTemporaria: SENHA_DEMO };
}
export async function registrarPagamentoLoja(lojaId: string) {
  const loja = estado().lojas.find((x) => x.id === lojaId)!;
  exigir(loja.statusAssinatura !== 'Cancelada', 'Esta loja não tem assinatura ativa.');
  Object.assign(loja, { statusAssinatura: 'Ativa', ultimoPagamentoMensalidade: hoje, vencimentoMensalidade: somarMeses(loja.vencimentoMensalidade, 1) });
}
export async function mudarSituacaoLoja(lojaId: string, situacao: string) {
  const loja = estado().lojas.find((x) => x.id === lojaId)!;
  if (situacao === 'Cancelada') loja.statusAssinatura = 'Cancelada';
  else if (situacao === 'Ativa' && loja.statusAssinatura === 'Cancelada') loja.statusAssinatura = 'Ativa';
  else throw new ErroDemo('Esta situação é calculada pelas mensalidades. Para deixar em dia, registre o pagamento.');
}
