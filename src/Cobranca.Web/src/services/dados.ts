// Formatos da API e conversão para os tipos das telas (types/domain.ts).
// As telas continuam recebendo Loja, Usuario, Produto, Cliente e Venda como antes.

import { api, enderecoFoto, novoId } from './api';
import type { Cliente, FrequenciaParcelas, Loja, PerfilUsuario, Produto, StatusAssinatura, StatusVenda, Usuario, Venda } from '../types/domain';

// ---------------------------------------------------------------- Formatos da API

interface LojaApi {
  id: string;
  nomeFantasia: string;
  cidade: string;
  uf: string;
  situacao: StatusAssinatura;
  permiteVendas: boolean;
  multaEJurosAtivos: boolean;
  percentualMulta: number;
  percentualJurosMensal: number;
  minutosPorVisita: number;
}

interface UsuarioApi {
  id: string;
  lojaId: string;
  nome: string;
  email: string;
  perfil: PerfilUsuario;
  ativo: boolean;
  inicioExpediente: string; // "08:00:00"
  fimExpediente: string;
  partidaLatitude: number | null;
  partidaLongitude: number | null;
  partidaEndereco: string | null;
}

interface VariacaoApi {
  id: string;
  cor: string;
  tamanho: string;
  voltagem: string;
  descricao: string;
  preco: number;
  estoque: number;
  quantidadeAvariada: number;
  precisaReposicao: boolean;
  ativo: boolean;
}

export interface ProdutoApi {
  id: string;
  nome: string;
  categoriaId: string | null;
  categoria: string | null;
  preco: number;
  fotoUrl: string | null;
  estoque: number;
  quantidadeAvariada: number;
  precisaReposicao: boolean;
  ativo: boolean;
  variacoes: VariacaoApi[];
}

interface EnderecoApi {
  logradouro: string;
  numero: string;
  bairro: string;
  cidade: string;
  uf: string;
  complemento: string | null;
  cep: string | null;
  referencia: string | null;
}

interface ClienteApi {
  id: string;
  vendedorId: string;
  nome: string;
  telefone: string;
  endereco: EnderecoApi;
  latitude: number | null;
  longitude: number | null;
}

interface PagamentoApi {
  id: string;
  valor: number;
  recebidoEm: string;
  recebidoPorId: string;
  fotoReciboUrl: string | null;
}

interface ParcelaApi {
  id: string;
  numero: number;
  vencimento: string;
  valor: number;
  valorPago: number;
  pagamentos: PagamentoApi[];
}

interface VendaApi {
  id: string;
  clienteId: string;
  vendedorId: string;
  criadaEm: string;
  entrada: number;
  frequencia: FrequenciaParcelas;
  situacao: StatusVenda;
  itens: { id: string; produtoId: string; nomeProduto: string; quantidade: number; precoUnitario: number }[];
  parcelas: ParcelaApi[];
}

interface CategoriaApi {
  id: string;
  nome: string;
}

export interface AvisoEstoque {
  produtoId: string;
  nome: string;
  estoque: number;
}

// ---------------------------------------------------------------- Conversão

const semNulo = <T,>(v: T | null) => v ?? undefined;
const horaMinuto = (t: string) => t.slice(0, 5);

function paraLoja(l: LojaApi): Loja {
  return {
    id: l.id,
    nome: l.nomeFantasia,
    statusAssinatura: l.situacao,
    multaEJurosAtivos: l.multaEJurosAtivos,
    percentualMulta: l.percentualMulta,
    percentualJurosMensal: l.percentualJurosMensal,
    minutosPorVisita: l.minutosPorVisita,
    cidade: l.cidade,
    uf: l.uf,
    // Campos do painel do administrador (ainda sem API).
    clienteDesde: '',
    valorMensalidade: 0,
    vencimentoMensalidade: '',
  };
}

function paraUsuario(u: UsuarioApi): Usuario {
  return {
    id: u.id,
    lojaId: u.lojaId,
    nome: u.nome,
    email: u.email,
    perfil: u.perfil,
    ativo: u.ativo,
    inicioExpediente: horaMinuto(u.inicioExpediente),
    fimExpediente: horaMinuto(u.fimExpediente),
    partidaLatitude: semNulo(u.partidaLatitude),
    partidaLongitude: semNulo(u.partidaLongitude),
    partidaEndereco: semNulo(u.partidaEndereco),
  };
}

function paraProduto(p: ProdutoApi, lojaId: string): Produto {
  return {
    id: p.id,
    lojaId,
    nome: p.nome,
    categoria: p.categoria ?? 'Sem categoria',
    preco: p.preco,
    fotoUrl: enderecoFoto(p.fotoUrl),
    estoque: p.estoque,
    quantidadeAvariada: p.quantidadeAvariada,
    cadastradoPorId: '',
    ativo: p.ativo,
    variacoes: p.variacoes,
  };
}

function paraCliente(c: ClienteApi, lojaId: string): Cliente {
  const e = c.endereco;
  return {
    id: c.id,
    lojaId,
    vendedorId: c.vendedorId,
    nome: c.nome,
    telefone: c.telefone,
    endereco: `${e.logradouro}, ${e.numero}${e.complemento ? ` — ${e.complemento}` : ''}`,
    bairro: e.bairro || undefined,
    referencia: semNulo(e.referencia),
    latitude: semNulo(c.latitude),
    longitude: semNulo(c.longitude),
  };
}

function paraVenda(v: VendaApi, lojaId: string): Venda {
  return {
    id: v.id,
    lojaId,
    clienteId: v.clienteId,
    vendedorId: v.vendedorId,
    criadaEm: v.criadaEm,
    entrada: v.entrada,
    frequencia: v.frequencia,
    status: v.situacao,
    itens: v.itens.map((i) => ({ ...i, lojaId, vendaId: v.id })),
    parcelas: v.parcelas.map((p) => ({
      id: p.id,
      lojaId,
      vendaId: v.id,
      numero: p.numero,
      vencimento: p.vencimento,
      valor: p.valor,
      valorPago: p.valorPago,
      pagamentos: p.pagamentos.map((x) => ({
        id: x.id,
        lojaId,
        parcelaId: p.id,
        valor: x.valor,
        recebidoEm: x.recebidoEm,
        recebidoPorId: x.recebidoPorId,
        fotoNotinhaUrl: semNulo(x.fotoReciboUrl),
      })),
    })),
  };
}

// ---------------------------------------------------------------- Sessão e carga

/** Loja vem nula para o administrador do sistema (ele não pertence a nenhuma loja). */
export interface Sessao {
  usuario: Usuario;
  loja: Loja | null;
}

export interface Dados {
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
  /** Como vieram da API: guardam o caminho da foto e a categoria, que o PUT precisa. */
  produtosApi: ProdutoApi[];
  categorias: CategoriaApi[];
}

export async function entrar(email: string, senha: string): Promise<{ token: string; sessao: Sessao }> {
  const r = await api.post<{ token: string; usuario: UsuarioApi; loja: LojaApi | null }>('/auth/login', { email, senha });
  return { token: r.token, sessao: { usuario: paraUsuario(r.usuario), loja: r.loja && paraLoja(r.loja) } };
}

export async function lerSessao(): Promise<Sessao> {
  const r = await api.get<{ usuario: UsuarioApi; loja: LojaApi | null }>('/eu');
  return { usuario: paraUsuario(r.usuario), loja: r.loja && paraLoja(r.loja) };
}

/** Tudo o que as telas mostram. O vendedor só recebe os clientes e vendas dele (a API filtra). */
export async function carregar(sessao: Sessao & { loja: Loja }): Promise<Dados> {
  const { loja, usuario } = sessao;
  const dono = usuario.perfil === 'Dono';
  const [produtosApi, clientes, vendas, categorias, usuarios] = await Promise.all([
    api.get<ProdutoApi[]>(dono ? '/produtos?incluirInativos=true' : '/produtos'),
    api.get<ClienteApi[]>('/clientes'),
    api.get<VendaApi[]>('/vendas'),
    api.get<CategoriaApi[]>('/categorias'),
    dono ? api.get<UsuarioApi[]>('/usuarios') : Promise.resolve(null),
  ]);
  return {
    usuarios: usuarios ? usuarios.map(paraUsuario) : [usuario],
    produtos: produtosApi.map((p) => paraProduto(p, loja.id)),
    clientes: clientes.map((c) => paraCliente(c, loja.id)),
    vendas: vendas.map((v) => paraVenda(v, loja.id)),
    produtosApi,
    categorias,
  };
}

// ---------------------------------------------------------------- Ações

export interface VariacaoNova {
  cor?: string;
  tamanho?: string;
  voltagem?: string;
  preco: number;
  estoqueInicial?: number;
}

export interface NovaVenda {
  clienteId: string;
  itens: { produtoId: string; variacaoId: string; quantidade: number }[];
  entrada: number;
  frequencia: FrequenciaParcelas;
  quantidadeParcelas: number;
  primeiroVencimento: string;
}

export const acoes = {
  /** O id vai junto: se a internet cair no meio e o vendedor tentar de novo, a venda não duplica. */
  async criarVenda(venda: NovaVenda & { id: string }): Promise<AvisoEstoque[]> {
    const r = await api.post<{ avisos: AvisoEstoque[] }>('/vendas', venda);
    return r.avisos;
  },

  receber: (parcelaId: string, valor: number) =>
    api.post(`/parcelas/${parcelaId}/pagamentos`, { id: novoId(), valor }),

  criarCliente: (c: {
    id: string;
    nome: string;
    telefone: string;
    endereco: { logradouro: string; numero: string; bairro: string; cidade: string; uf: string; complemento?: string; referencia?: string };
    latitude?: number;
    longitude?: number;
  }) => api.post('/clientes', c),

  criarVendedor: (nome: string, email: string, senha: string) => api.post('/usuarios', { nome, email, senha }),

  alternarUsuario: (u: Usuario) => api.post(`/usuarios/${u.id}/${u.ativo ? 'desativar' : 'reativar'}`),

  async criarProduto(dados: Dados, nome: string, categoria: string, preco: number, estoque: number, foto?: string, variacoes?: VariacaoNova[]) {
    const categoriaId = await idDaCategoria(dados, categoria);
    const p = await api.post<ProdutoApi>('/produtos', {
      nome, preco: variacoes?.length ? variacoes[0].preco : preco, categoriaId, estoqueInicial: estoque, variacoes,
    });
    if (foto) await api.post(`/produtos/${p.id}/foto`, { dataUrl: foto });
  },

  /** Positivo: chegou mercadoria. Negativo: conta de novo e lança a diferença. */
  ajustarEstoque: (p: Produto, delta: number) =>
    delta > 0
      ? api.post(`/produtos/${p.id}/entradas`, { quantidade: delta })
      : api.post(`/produtos/${p.id}/contagem`, { contagem: Math.max(0, p.estoque + delta) }),

  // ---- Variações (cor, tamanho, voltagem): preço e estoque de cada uma
  adicionarVariacao: (produtoId: string, v: VariacaoNova) => api.post(`/produtos/${produtoId}/variacoes`, v),
  editarVariacao: (id: string, v: Omit<VariacaoNova, 'estoqueInicial'>) => api.put(`/variacoes/${id}`, v),
  alternarVariacao: (v: { id: string; ativo: boolean }) => api.post(`/variacoes/${v.id}/${v.ativo ? 'desativar' : 'reativar'}`),
  entradaVariacao: (id: string, quantidade: number) => api.post(`/variacoes/${id}/entradas`, { quantidade }),
  contagemVariacao: (id: string, contagem: number) => api.post(`/variacoes/${id}/contagem`, { contagem }),
  avariaVariacao: (id: string, quantidade = 1) => api.post(`/variacoes/${id}/avarias`, { quantidade }),

  registrarAvaria: (id: string) => api.post(`/produtos/${id}/avarias`, { quantidade: 1 }),

  alternarProduto: (p: Produto) => api.post(`/produtos/${p.id}/${p.ativo ? 'desativar' : 'reativar'}`),

  alterarPreco(dados: Dados, id: string, preco: number) {
    const p = dados.produtosApi.find((x) => x.id === id)!;
    return api.put(`/produtos/${id}`, { nome: p.nome, preco, categoriaId: p.categoriaId, fotoUrl: p.fotoUrl });
  },

  alterarFoto: (id: string, foto: string | undefined) =>
    foto ? api.post(`/produtos/${id}/foto`, { dataUrl: foto }) : api.delete(`/produtos/${id}/foto`),

  // ---- Conta
  trocarSenha: (senhaAtual: string, novaSenha: string) => api.post('/eu/senha', { senhaAtual, novaSenha }),
  esqueciSenha: (email: string) => api.post<{ mensagem: string }>('/auth/esqueci-senha', { email }),
  redefinirSenha: (codigo: string, novaSenha: string) => api.post<{ email: string }>('/auth/redefinir-senha', { codigo, novaSenha }),
  definirSenhaVendedor: (id: string, novaSenha: string) => api.post(`/usuarios/${id}/senha`, { novaSenha }),

  salvarConfiguracoes: (l: Loja) =>
    api.put('/loja/configuracoes', {
      multaEJurosAtivos: l.multaEJurosAtivos,
      percentualMulta: l.percentualMulta,
      percentualJurosMensal: l.percentualJurosMensal,
      minutosPorVisita: l.minutosPorVisita,
    }),
};

/** O formulário do dono usa o nome da categoria; a API usa o id. Cria a categoria se ainda não existe. */
async function idDaCategoria(dados: Dados, nome: string): Promise<string | null> {
  const limpo = nome.trim();
  if (!limpo || limpo === 'Sem categoria') return null;
  const existente = dados.categorias.find((c) => c.nome.toLowerCase() === limpo.toLowerCase());
  if (existente) return existente.id;
  const nova = await api.post<CategoriaApi>('/categorias', { nome: limpo });
  dados.categorias.push(nova);
  return nova.id;
}

// ---------------------------------------------------------------- Administrador do sistema

export interface MensalidadeAdmin {
  id: string;
  competencia: string; // YYYY-MM-01
  vencimento: string;
  valor: number;
  pagaEm: string | null;
  atrasada: boolean;
}

export interface LojaAdmin {
  id: string;
  nomeFantasia: string;
  cidade: string;
  uf: string;
  documento: string;
  telefone: string | null;
  criadaEm: string;
  situacao: StatusAssinatura;
  valorMensal: number;
  diaVencimento: number;
  fimTeste: string;
  canceladaEm: string | null;
  proximaMensalidade: MensalidadeAdmin | null;
  mensalidadesEmAtraso: number;
  valorEmAtraso: number;
  ultimoPagamento: string | null;
  donoId: string | null;
  donoNome: string | null;
  donoEmail: string | null;
  vendedores: number;
}

export interface NovaLojaPedido {
  nomeFantasia: string;
  documento: string;
  cidade: string;
  uf: string;
  telefone?: string;
  donoNome: string;
  donoEmail: string;
  /** Vazio: o sistema gera uma senha fácil de ditar. */
  donoSenha?: string;
  valorMensal: number;
  diasTeste: number;
  diaVencimento: number;
}

export interface DadosLoja {
  nomeFantasia: string;
  documento: string;
  cidade: string;
  uf: string;
  telefone?: string;
}

export const admin = {
  criarLoja: (l: NovaLojaPedido) => api.post<{ loja: LojaAdmin; donoEmail: string; senhaGerada: string | null }>('/admin/lojas', l),
  editarLoja: (id: string, d: DadosLoja) => api.put<LojaAdmin>(`/admin/lojas/${id}`, d),
  senhaNovaDono: (id: string) => api.post<{ email: string; senha: string }>(`/admin/lojas/${id}/dono/senha`),
  editarDono: (id: string, nome: string, email: string) => api.put<LojaAdmin>(`/admin/lojas/${id}/dono`, { nome, email }),
  lojas: () => api.get<LojaAdmin[]>('/admin/lojas'),
  mensalidades: (lojaId: string) => api.get<MensalidadeAdmin[]>(`/admin/lojas/${lojaId}/mensalidades`),
  pagar: (mensalidadeId: string, pagaEm?: string) => api.post(`/admin/mensalidades/${mensalidadeId}/pagamento`, { pagaEm }),
  desfazerPagamento: (mensalidadeId: string) => api.delete(`/admin/mensalidades/${mensalidadeId}/pagamento`),
  cancelar: (lojaId: string) => api.post(`/admin/lojas/${lojaId}/cancelar`),
  reativar: (lojaId: string) => api.post(`/admin/lojas/${lojaId}/reativar`),
  alterarValor: (lojaId: string, valorMensal: number) => api.put(`/admin/lojas/${lojaId}/plano`, { valorMensal }),
};
