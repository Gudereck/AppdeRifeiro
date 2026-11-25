import React, { useMemo, useState } from 'react';
import { Avatar } from './NovaVenda';
import { Marca } from './VendedorApp';
import {
  AlertTriangle,
  Ban,
  CalendarDays,
  CheckCircle2,
  Camera,
  ChevronRight,
  Clock,
  ImageOff,
  LogOut,
  MapPin,
  Package,
  Plus,
  Receipt,
  Route,
  Search,
  Settings,
  ShieldAlert,
  Users,
  Wallet,
  Wrench,
} from 'lucide-react';
import { InstalarApp } from './InstalarApp';
import { Cliente, Loja, Parcela, Produto, StatusAssinatura, Usuario, Venda } from '../types/domain';
import {
  aguardandoAcerto,
  calcularTotalVenda,
  diasDeAtrasoAcerto,
  valorDosItens,
  diasDeAtrasoParcela,
  formatarDataCurta,
  formatarMoeda,
  lojaPodeCriarVendas,
  obterSaldoParcela,
  parcelaEstaAtrasada,
} from '../services/calculadoraParcelas';
import { descreverVariacao, nomeComVariacao, nomeDoItem, temOpcoes } from '../services/variacoes';
import { VariacoesProduto, type AcoesVariacao } from './VariacoesProduto';
import { dataPorExtenso, diasEntre, plural, quandoRelativo } from '../services/datas';
import { prepararFoto } from '../services/imagem';

// Os códigos RN-xx ficam só nos comentários: a tela fala a língua do dono da loja.

interface OwnerDashboardProps {
  loja: Loja;
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  onAdicionarProduto: (nome: string, categoria: string, preco: number, estoque: number, fotoUrl?: string) => void;
  onAjustarEstoque: (produtoId: string, delta: number) => void;
  onRegistrarAvaria: (produtoId: string) => void;
  onAlternarAtivoProduto: (produtoId: string) => void;
  onAlterarPrecoProduto: (produtoId: string, novoPreco: number) => void;
  onAlternarAtivoUsuario: (usuarioId: string) => void;
  onAtualizarLoja: (parcial: Partial<Loja>) => void;
  onAlterarFotoProduto: (produtoId: string, fotoUrl: string | undefined) => void;
  /** Cores e tamanhos dos produtos. */
  acoesVariacao: AcoesVariacao;
  usuarioNome: string;
  onSair: () => void;
  /** O dono também vende: abre a tela do vendedor com os clientes dele e a rota do dia. */
  onIrParaRua?: () => void;
}

type Aba = 'cobrancas' | 'produtos' | 'vendedores' | 'configuracoes';
type Filtro = 'receber' | 'atrasadas' | 'hoje' | 'pagas' | 'todas';

interface LinhaCobranca {
  parcela: Parcela;
  venda: Venda;
  cliente: Cliente;
  vendedor?: Usuario;
  saldo: number;
  atrasada: boolean;
  diasAtraso: number;
  diasParaVencer: number;
}

const NOMES_PLANO: Record<StatusAssinatura, { titulo: string; explicacao: string }> = {
  EmTeste: { titulo: 'Em teste', explicacao: 'Tudo liberado durante o período de teste.' },
  Ativa: { titulo: 'Em dia', explicacao: 'Tudo liberado.' },
  Atrasada: {
    titulo: 'Mensalidade atrasada',
    explicacao: 'A equipe continua cobrando, mas não consegue registrar vendas novas.',
  },
  Cancelada: { titulo: 'Cancelado', explicacao: 'Ninguém da loja consegue entrar no sistema.' },
};


/** Situação da parcela em uma frase curta, com a cor certa. */
function SituacaoParcela({ l }: { l: LinhaCobranca }) {
  if (l.saldo <= 0) {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-1 text-sm font-semibold text-emerald-800">
        <CheckCircle2 className="h-4 w-4" /> Paga
      </span>
    );
  }
  const parcial = l.parcela.valorPago > 0;
  let principal: React.ReactNode;
  if (l.atrasada) {
    principal = (
      <span className="inline-flex items-center gap-1.5 rounded-full bg-red-50 px-2.5 py-1 text-sm font-semibold text-red-700">
        <span className="h-2 w-2 rounded-full bg-red-500" />
        Atrasada há {plural(l.diasAtraso, 'dia', 'dias')}
      </span>
    );
  } else if (l.diasParaVencer === 0) {
    principal = (
      <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-50 px-2.5 py-1 text-sm font-semibold text-amber-800">
        <span className="h-2 w-2 rounded-full bg-amber-500" />
        Vence hoje
      </span>
    );
  } else {
    principal = (
      <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-1 text-sm font-medium text-slate-700">
        <span className="h-2 w-2 rounded-full bg-slate-400" />
        Vence em {plural(l.diasParaVencer, 'dia', 'dias')}
      </span>
    );
  }
  return (
    <span className="flex flex-col items-start gap-1">
      {principal}
      {parcial && (
        <span className="text-xs text-slate-600">Já pagou {formatarMoeda(l.parcela.valorPago)}</span>
      )}
    </span>
  );
}

export const OwnerDashboard: React.FC<OwnerDashboardProps> = ({
  loja,
  usuarios,
  produtos,
  clientes,
  vendas,
  hoje,
  onAbrirPagamento,
  onAdicionarProduto,
  onAjustarEstoque,
  onRegistrarAvaria,
  onAlternarAtivoProduto,
  onAlterarPrecoProduto,
  onAlternarAtivoUsuario,
  onAtualizarLoja,
  onAlterarFotoProduto,
  acoesVariacao,
  usuarioNome,
  onSair,
  onIrParaRua,
}) => {
  const [aba, setAba] = useState<Aba>('cobrancas');
  const [filtro, setFiltro] = useState<Filtro>('receber');
  const [busca, setBusca] = useState('');

  // ---- Dados de cobrança ----
  const linhas: LinhaCobranca[] = useMemo(
    () =>
      vendas.flatMap((venda) => {
        const cliente = clientes.find((c) => c.id === venda.clienteId)!;
        const vendedor = usuarios.find((u) => u.id === venda.vendedorId);
        return venda.parcelas.map((parcela) => ({
          parcela,
          venda,
          cliente,
          vendedor,
          saldo: obterSaldoParcela(parcela),
          atrasada: parcelaEstaAtrasada(parcela, hoje), // RN-28
          diasAtraso: diasDeAtrasoParcela(parcela, hoje),
          diasParaVencer: diasEntre(hoje, parcela.vencimento),
        }));
      }),
    [vendas, clientes, usuarios, hoje],
  );

  const aReceber = linhas.filter((l) => l.saldo > 0);
  const atrasadas = aReceber.filter((l) => l.atrasada);
  const vencemHoje = aReceber.filter((l) => l.diasParaVencer === 0);
  const totalVendido = vendas.reduce((s, v) => s + calcularTotalVenda(v), 0);
  const totalRecebido =
    vendas.reduce((s, v) => s + v.entrada, 0) + linhas.reduce((s, l) => s + l.parcela.valorPago, 0);
  const totalAReceber = aReceber.reduce((s, l) => s + l.saldo, 0);
  const totalAtrasado = atrasadas.reduce((s, l) => s + l.saldo, 0);
  const totalHoje = vencemHoje.reduce((s, l) => s + l.saldo, 0);
  // RN-12: o que acabou, por cor/tamanho (uma cor pode acabar mesmo com o produto ainda tendo outras)
  const produtosParaRepor = produtos.flatMap((p) =>
    p.ativo
      ? p.variacoes
          .filter((v) => v.ativo && v.estoque <= 0)
          .map((v) => ({ ...p, nome: nomeComVariacao(p.nome, descreverVariacao(v)) }))
      : [],
  );

  // Mais urgente primeiro: mais dias de atraso, depois hoje, depois os próximos vencimentos.
  const urgencia = (l: LinhaCobranca) => (l.saldo <= 0 ? 1e6 : l.atrasada ? -l.diasAtraso : l.diasParaVencer);
  const linhasVisiveis = linhas
    .filter((l) => {
      if (filtro === 'receber' && l.saldo <= 0) return false;
      if (filtro === 'atrasadas' && !l.atrasada) return false;
      if (filtro === 'hoje' && !(l.saldo > 0 && l.diasParaVencer === 0)) return false;
      if (filtro === 'pagas' && l.saldo > 0) return false;
      const termo = busca.trim().toLowerCase();
      if (!termo) return true;
      return [l.cliente.nome, l.cliente.endereco, l.cliente.bairro ?? '', l.vendedor?.nome ?? '']
        .some((t) => t.toLowerCase().includes(termo));
    })
    .sort((a, b) => urgencia(a) - urgencia(b));

  const abas: { id: Aba; label: string; icon: typeof Receipt; alerta?: number }[] = [
    { id: 'cobrancas', label: 'Cobranças', icon: Receipt, alerta: atrasadas.length },
    { id: 'produtos', label: 'Produtos', icon: Package, alerta: produtosParaRepor.length },
    { id: 'vendedores', label: 'Vendedores', icon: Users },
    { id: 'configuracoes', label: 'Configurações', icon: Settings },
  ];

  const filtros: { id: Filtro; label: string; qtd?: number }[] = [
    { id: 'receber', label: 'A receber', qtd: aReceber.length },
    { id: 'atrasadas', label: 'Atrasadas', qtd: atrasadas.length },
    { id: 'hoje', label: 'Vencem hoje', qtd: vencemHoje.length },
    { id: 'pagas', label: 'Pagas' },
    { id: 'todas', label: 'Todas' },
  ];

  return (
    <div className="min-h-screen">
      {/* Cabeçalho: onde estou e que dia é hoje */}
      <header className="faixa-marca text-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 pt-4 sm:px-6">
          <Marca />
          <div className="flex items-center gap-4">
            <p className="hidden items-center gap-2 text-sm text-emerald-100/80 sm:inline-flex">
              <CalendarDays className="h-4 w-4" />
              <span className="first-letter:uppercase">{dataPorExtenso(hoje)}</span>
            </p>
            {onIrParaRua && (
              <button type="button" onClick={onIrParaRua} className="btn-primario px-3 py-2" title="Vender e cobrar os seus clientes">
                <Route className="h-4 w-4" /> <span className="hidden sm:inline">Vender e rota do dia</span>
                <span className="sm:hidden">Rua</span>
              </button>
            )}
            <InstalarApp jeito="topo" />
            <BotaoSair nome={usuarioNome} onSair={onSair} />
          </div>
        </div>

        <div className="mx-auto max-w-6xl px-4 pb-4 pt-5 sm:px-6">
          <p className="text-xs font-semibold uppercase tracking-wider text-emerald-200/90">Painel do dono</p>
          <h1 className="truncate text-2xl font-bold tracking-tight">{loja.nome}</h1>
        </div>
        <nav className="mx-auto max-w-6xl px-2 sm:px-4" aria-label="Seções do painel">
          <div className="sem-barra flex gap-1 overflow-x-auto">
            {abas.map((a) => {
              const Icon = a.icon;
              const ativa = aba === a.id;
              return (
                <button
                  key={a.id}
                  type="button"
                  onClick={() => setAba(a.id)}
                  aria-current={ativa ? 'page' : undefined}
                  className={`btn-tactile relative inline-flex shrink-0 items-center gap-2 rounded-t-xl px-3 py-2.5 text-sm font-semibold sm:px-4 ${
                    ativa ? 'bg-[#f3f5f4] text-emerald-800' : 'text-white/75 hover:bg-white/10 hover:text-white'
                  }`}
                >
                  <Icon className="h-4 w-4" />
                  {a.label}
                  {!!a.alerta && (
                    <span className="rounded-full bg-red-500 px-1.5 text-xs font-bold text-white tabular-nums">
                      {a.alerta}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        </nav>
      </header>

      <main className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6">
        {/* Aviso de plano bloqueado (RN-04 / RN-05) */}
        {!lojaPodeCriarVendas(loja) && (
          <div className="flex flex-col gap-3 rounded-xl border border-red-200 bg-red-50 p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-start gap-3">
              <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-red-600" />
              <div>
                <p className="font-semibold text-red-900">
                  Plano da loja: {NOMES_PLANO[loja.statusAssinatura].titulo.toLowerCase()}
                </p>
                <p className="text-sm text-red-800">{NOMES_PLANO[loja.statusAssinatura].explicacao}</p>
              </div>
            </div>
            <button
              type="button"
              onClick={() => setAba('configuracoes')}
              className="btn-tactile shrink-0 rounded-lg bg-red-600 px-4 py-2 text-sm font-semibold text-white hover:bg-red-700"
            >
              Ver plano
            </button>
          </div>
        )}

        {/* ===================== COBRANÇAS ===================== */}
        {aba === 'cobrancas' && (
          <section className="animate-emil-enter space-y-6">
            {/* Resumo em linguagem simples */}
            <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
              <Resumo
                titulo="Atrasado"
                valor={formatarMoeda(totalAtrasado)}
                detalhe={atrasadas.length ? plural(atrasadas.length, 'parcela vencida', 'parcelas vencidas') : 'Nenhum atraso'}
                tom="vermelho"
                icon={Clock}
                onClick={() => setFiltro('atrasadas')}
              />
              <Resumo
                titulo="Vence hoje"
                valor={formatarMoeda(totalHoje)}
                detalhe={vencemHoje.length ? plural(vencemHoje.length, 'parcela', 'parcelas') : 'Nada vence hoje'}
                tom="ambar"
                icon={CalendarDays}
                onClick={() => setFiltro('hoje')}
              />
              <Resumo
                titulo="Falta receber"
                valor={formatarMoeda(totalAReceber)}
                detalhe={`Em ${plural(aReceber.length, 'parcela', 'parcelas')}`}
                tom="neutro"
                icon={Wallet}
                onClick={() => setFiltro('receber')}
              />
              <Resumo
                titulo="Já recebido"
                valor={formatarMoeda(totalRecebido)}
                detalhe={`De ${formatarMoeda(totalVendido)} vendidos`}
                tom="verde"
                icon={CheckCircle2}
                onClick={() => setFiltro('pagas')}
              />
            </div>

            <ConsignadosPendentes vendas={vendas} clientes={clientes} usuarios={usuarios} hoje={hoje} />

            <div className="card">
              <div className="flex flex-col gap-3 border-b border-slate-200 p-4 md:flex-row md:items-center md:justify-between">
                <div>
                  <h2 className="text-base font-bold text-slate-900">Quem precisa pagar</h2>
                  <p className="text-sm text-slate-600">Os mais atrasados aparecem primeiro.</p>
                </div>
                <div className="relative md:w-72">
                  <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                  <input
                    type="search"
                    value={busca}
                    onChange={(e) => setBusca(e.target.value)}
                    placeholder="Buscar cliente, bairro ou vendedor"
                    className="w-full rounded-lg border border-slate-300 bg-white py-2 pl-9 pr-3 text-sm text-slate-900 placeholder:text-slate-500 focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div className="sem-barra flex gap-2 overflow-x-auto border-b border-slate-200 px-4 py-3">
                {filtros.map((f) => (
                  <button
                    key={f.id}
                    type="button"
                    onClick={() => setFiltro(f.id)}
                    className={`btn-tactile shrink-0 rounded-full px-3.5 py-1.5 text-sm font-semibold ${
                      filtro === f.id
                        ? 'bg-slate-900 text-white'
                        : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                    }`}
                  >
                    {f.label}
                    {f.qtd !== undefined && <span className="ml-1.5 tabular-nums opacity-70">{f.qtd}</span>}
                  </button>
                ))}
              </div>

              {linhasVisiveis.length === 0 ? (
                <div className="px-4 py-12 text-center">
                  <CheckCircle2 className="mx-auto h-8 w-8 text-emerald-500" />
                  <p className="mt-2 font-semibold text-slate-900">Nada por aqui</p>
                  <p className="text-sm text-slate-600">Nenhuma parcela neste filtro.</p>
                </div>
              ) : (
                <>
                  {/* Computador: tabela */}
                  <table className="hidden w-full text-left md:table">
                    <thead>
                      <tr className="border-b border-slate-200 text-xs font-semibold text-slate-600">
                        <th className="px-4 py-3">Cliente</th>
                        <th className="px-4 py-3">Parcela</th>
                        <th className="px-4 py-3">Situação</th>
                        <th className="px-4 py-3 text-right">Falta pagar</th>
                        <th className="px-4 py-3" />
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {linhasVisiveis.map((l) => (
                        <tr key={l.parcela.id} className="align-middle hover:bg-slate-50">
                          <td className="px-4 py-3.5">
                            <p className="font-semibold text-slate-900">{l.cliente.nome}</p>
                            <p className="text-sm text-slate-600">
                              {l.cliente.bairro ?? l.cliente.endereco} · vendedor {l.vendedor?.nome.split(' ')[0]}
                            </p>
                          </td>
                          <td className="px-4 py-3.5 text-sm text-slate-700">
                            <p className="font-medium tabular-nums">
                              {l.parcela.numero} de {l.venda.parcelas.length}
                            </p>
                            <p className="text-slate-600 tabular-nums">vence {formatarDataCurta(l.parcela.vencimento)}</p>
                          </td>
                          <td className="px-4 py-3.5">
                            <SituacaoParcela l={l} />
                          </td>
                          <td className="px-4 py-3.5 text-right">
                            <span className="text-base font-bold text-slate-900 tabular-nums">
                              {formatarMoeda(l.saldo)}
                            </span>
                            {l.saldo > 0 && l.saldo !== l.parcela.valor && (
                              <p className="text-xs text-slate-500 tabular-nums">de {formatarMoeda(l.parcela.valor)}</p>
                            )}
                          </td>
                          <td className="px-4 py-3.5 text-right">
                            {l.saldo > 0 && (
                              <button
                                type="button"
                                onClick={() => onAbrirPagamento(l.parcela, l.venda, l.cliente)}
                                className="btn-tactile rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700"
                              >
                                Receber
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>

                  {/* Celular: cartões */}
                  <ul className="divide-y divide-slate-100 md:hidden">
                    {linhasVisiveis.map((l) => (
                      <li key={l.parcela.id}>
                        <button
                          type="button"
                          disabled={l.saldo <= 0}
                          onClick={() => onAbrirPagamento(l.parcela, l.venda, l.cliente)}
                          className="flex w-full items-center gap-3 px-4 py-3.5 text-left enabled:active:bg-slate-50"
                        >
                          <div className="min-w-0 flex-1 space-y-1.5">
                            <div className="flex items-baseline justify-between gap-3">
                              <p className="truncate font-semibold text-slate-900">{l.cliente.nome}</p>
                              <p className="shrink-0 font-bold text-slate-900 tabular-nums">{formatarMoeda(l.saldo)}</p>
                            </div>
                            <p className="text-sm text-slate-600">
                              Parcela {l.parcela.numero} de {l.venda.parcelas.length} · {l.cliente.bairro ?? l.cliente.endereco}
                            </p>
                            <SituacaoParcela l={l} />
                          </div>
                          {l.saldo > 0 && <ChevronRight className="h-5 w-5 shrink-0 text-slate-400" />}
                        </button>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>
          </section>
        )}

        {/* ===================== PRODUTOS ===================== */}
        {aba === 'produtos' && (
          <AbaProdutos
            produtos={produtos}
            paraRepor={produtosParaRepor}
            onAdicionarProduto={onAdicionarProduto}
            onAjustarEstoque={onAjustarEstoque}
            onRegistrarAvaria={onRegistrarAvaria}
            onAlternarAtivoProduto={onAlternarAtivoProduto}
            onAlterarPrecoProduto={onAlterarPrecoProduto}
            onAlterarFotoProduto={onAlterarFotoProduto}
            acoesVariacao={acoesVariacao}
          />
        )}

        {/* ===================== VENDEDORES ===================== */}
        {aba === 'vendedores' && (
          <section className="animate-emil-enter space-y-4">
            <div>
              <h2 className="text-base font-bold text-slate-900">Vendedores</h2>
              <p className="text-sm text-slate-600">
                Cada vendedor só vê os próprios clientes. Quem for desativado perde o acesso, mas o histórico fica.
              </p>
            </div>
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
              {usuarios
                .filter((u) => u.perfil === 'Vendedor')
                .map((v) => {
                  const carteira = clientes.filter((c) => c.vendedorId === v.id).length;
                  const parcelasDele = linhas.filter((l) => l.venda.vendedorId === v.id);
                  const recebido = parcelasDele.reduce((s, l) => s + l.parcela.valorPago, 0);
                  const atrasadoDele = parcelasDele.filter((l) => l.atrasada).reduce((s, l) => s + l.saldo, 0);
                  return (
                    <div
                      key={v.id}
                      className={`flex flex-col card p-5 ${v.ativo ? '' : 'opacity-70'}`}
                    >
                      <div className="flex items-start justify-between gap-3">
                        <div className="min-w-0">
                          <h3 className="font-bold text-slate-900">{v.nome}</h3>
                          <p className="truncate text-sm text-slate-600">{v.email}</p>
                        </div>
                        <span
                          className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-semibold ${
                            v.ativo ? 'bg-emerald-50 text-emerald-800' : 'bg-slate-200 text-slate-700'
                          }`}
                        >
                          {v.ativo ? 'Ativo' : 'Desativado'}
                        </span>
                      </div>

                      <dl className="mt-4 grid grid-cols-3 gap-2 text-center">
                        <Numero rotulo="Clientes" valor={String(carteira)} />
                        <Numero rotulo="Recebeu" valor={formatarMoeda(recebido)} cor="text-emerald-700" />
                        <Numero rotulo="Atrasado" valor={formatarMoeda(atrasadoDele)} cor={atrasadoDele ? 'text-red-700' : undefined} />
                      </dl>

                      <div className="mt-4 space-y-1.5 text-sm text-slate-700">
                        <p className="flex items-center gap-2">
                          <Clock className="h-4 w-4 text-slate-500" />
                          Trabalha das {v.inicioExpediente} às {v.fimExpediente}
                        </p>
                        <p className="flex items-start gap-2">
                          <MapPin className="mt-0.5 h-4 w-4 shrink-0 text-slate-500" />
                          <span>Sai de: {v.partidaEndereco || 'endereço não informado'}</span>
                        </p>
                      </div>

                      <button
                        type="button"
                        onClick={() => onAlternarAtivoUsuario(v.id)}
                        className="btn-tactile mt-5 self-start rounded-lg border border-slate-300 px-3.5 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
                      >
                        {v.ativo ? 'Desativar acesso' : 'Reativar acesso'}
                      </button>
                    </div>
                  );
                })}
            </div>
          </section>
        )}

        {/* ===================== CONFIGURAÇÕES ===================== */}
        {aba === 'configuracoes' && (
          <section className="animate-emil-enter grid grid-cols-1 gap-6 lg:grid-cols-2">
            {/* RN-03 a RN-05 */}
            <div className="card p-5">
              <h2 className="text-base font-bold text-slate-900">Plano da loja</h2>
              <p className="text-sm text-slate-600">A mensalidade que a loja paga para usar o sistema.</p>
              <div
                className={`mt-4 rounded-lg border p-4 ${
                  lojaPodeCriarVendas(loja) ? 'border-emerald-200 bg-emerald-50/60' : 'border-red-200 bg-red-50'
                }`}
              >
                <p className="font-semibold text-slate-900">{NOMES_PLANO[loja.statusAssinatura].titulo}</p>
                <p className="text-sm text-slate-700">{NOMES_PLANO[loja.statusAssinatura].explicacao}</p>
              </div>
              <dl className="mt-4 grid grid-cols-2 gap-3 text-sm">
                <div>
                  <dt className="text-slate-600">Mensalidade</dt>
                  <dd className="font-semibold text-slate-900 tabular-nums">
                    {loja.valorMensalidade > 0 ? formatarMoeda(loja.valorMensalidade) : 'Grátis no teste'}
                  </dd>
                </div>
                <div>
                  <dt className="text-slate-600">Próximo vencimento</dt>
                  <dd className="font-semibold text-slate-900 tabular-nums">
                    {formatarDataCurta(loja.vencimentoMensalidade)}{' '}
                    <span className="font-normal text-slate-600">({quandoRelativo(hoje, loja.vencimentoMensalidade)})</span>
                  </dd>
                </div>
              </dl>
            </div>

            <div className="space-y-6">
              {/* RN-29 a RN-31 */}
              <div className="card p-5">
                <div className="flex items-start justify-between gap-4">
                  <div>
                    <h2 className="text-base font-bold text-slate-900">Multa e juros por atraso</h2>
                    <p className="text-sm text-slate-600">
                      Quando ligado, o valor com acréscimo aparece na hora de receber.
                    </p>
                  </div>
                  <Interruptor
                    ligado={loja.multaEJurosAtivos}
                    onChange={() => onAtualizarLoja({ multaEJurosAtivos: !loja.multaEJurosAtivos })}
                    rotulo="Cobrar multa e juros"
                  />
                </div>
                <div className={`mt-4 grid grid-cols-2 gap-3 ${loja.multaEJurosAtivos ? '' : 'pointer-events-none opacity-50'}`}>
                  <CampoNumero
                    rotulo="Multa (uma vez)"
                    sufixo="%"
                    ajuda="Máximo 2% (CDC)"
                    valor={loja.percentualMulta}
                    passo={0.5}
                    onChange={(n) => onAtualizarLoja({ percentualMulta: Math.min(2, Math.max(0, n)) })}
                  />
                  <CampoNumero
                    rotulo="Juros por mês"
                    sufixo="%"
                    ajuda="Cobrado por dia de atraso"
                    valor={loja.percentualJurosMensal}
                    passo={0.5}
                    onChange={(n) => onAtualizarLoja({ percentualJurosMensal: Math.max(0, n) })}
                  />
                </div>
              </div>

              {/* RN-36 */}
              <div className="card p-5">
                <h2 className="text-base font-bold text-slate-900">Rota de cobrança</h2>
                <p className="text-sm text-slate-600">Tempo médio em cada casa, usado para montar a rota do dia.</p>
                <div className="mt-4 max-w-[12rem]">
                  <CampoNumero
                    rotulo="Tempo por visita"
                    sufixo="min"
                    valor={loja.minutosPorVisita}
                    passo={5}
                    onChange={(n) => onAtualizarLoja({ minutosPorVisita: Math.max(5, n || 10) })}
                  />
                </div>
              </div>
            </div>
          </section>
        )}
      </main>
    </div>
  );
};

// ------------------------------------------------------------------
// Peças pequenas

export function BotaoSair({ nome, onSair }: { nome: string; onSair: () => void }) {
  return (
    <div className="flex items-center gap-2">
      <Avatar nome={nome} claro />
      <span className="hidden max-w-[12rem] truncate text-sm font-medium text-white/90 md:block">{nome}</span>
      <button
        type="button"
        onClick={onSair}
        className="btn-tactile inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-sm font-medium text-white/85 ring-1 ring-inset ring-white/20 hover:bg-white/10"
      >
        <LogOut className="h-4 w-4" /> Sair
      </button>
    </div>
  );
}

const TONS = {
  vermelho: { valor: 'text-red-700', icone: 'bg-red-50 text-red-600' },
  ambar: { valor: 'text-amber-800', icone: 'bg-amber-50 text-amber-600' },
  neutro: { valor: 'text-slate-900', icone: 'bg-slate-100 text-slate-600' },
  verde: { valor: 'text-emerald-700', icone: 'bg-emerald-50 text-emerald-600' },
};

function Resumo(props: {
  titulo: string;
  valor: string;
  detalhe: string;
  tom: keyof typeof TONS;
  icon: typeof Clock;
  onClick: () => void;
}) {
  const Icon = props.icon;
  const tom = TONS[props.tom];
  return (
    <button
      type="button"
      onClick={props.onClick}
      className="btn-tactile card p-4 text-left hover:-translate-y-0.5"
    >
      <div className="flex items-center gap-2">
        <span className={`inline-flex h-8 w-8 items-center justify-center rounded-xl ${tom.icone}`}>
          <Icon className="h-4 w-4" />
        </span>
        <span className="text-sm font-semibold text-slate-700">{props.titulo}</span>
      </div>
      <p className={`mt-3 text-xl font-bold tracking-tight tabular-nums sm:text-2xl ${tom.valor}`}>{props.valor}</p>
      <p className="text-sm text-slate-600">{props.detalhe}</p>
    </button>
  );
}

function Numero({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  return (
    <div className="rounded-lg bg-slate-50 px-2 py-2.5">
      <dt className="text-xs text-slate-600">{rotulo}</dt>
      <dd className={`text-sm font-bold tabular-nums ${cor ?? 'text-slate-900'}`}>{valor}</dd>
    </div>
  );
}

function Interruptor({ ligado, onChange, rotulo }: { ligado: boolean; onChange: () => void; rotulo: string }) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={ligado}
      aria-label={rotulo}
      onClick={onChange}
      className={`relative h-7 w-12 shrink-0 rounded-full transition-colors ${ligado ? 'bg-emerald-600' : 'bg-slate-300'}`}
    >
      <span
        className={`absolute top-0.5 h-6 w-6 rounded-full bg-white shadow transition-transform ${
          ligado ? 'translate-x-[1.375rem]' : 'translate-x-0.5'
        }`}
      />
    </button>
  );
}

function CampoNumero(props: {
  rotulo: string;
  sufixo: string;
  ajuda?: string;
  valor: number;
  passo: number;
  onChange: (n: number) => void;
}) {
  return (
    <label className="block">
      <span className="mb-1 block text-sm font-medium text-slate-700">{props.rotulo}</span>
      <span className="relative block">
        <input
          type="number"
          step={props.passo}
          value={props.valor}
          onChange={(e) => props.onChange(Number(e.target.value) || 0)}
          className="w-full rounded-lg border border-slate-300 py-2 pl-3 pr-10 text-sm tabular-nums focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
        />
        <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-sm text-slate-500">
          {props.sufixo}
        </span>
      </span>
      {props.ajuda && <span className="mt-1 block text-xs text-slate-500">{props.ajuda}</span>}
    </label>
  );
}

// ------------------------------------------------------------------
// Foto do produto: no celular abre a câmera traseira; no computador, escolhe arquivo.

function SeletorFoto(props: { foto?: string; rotulo: string; onFoto: (url: string | undefined) => void; pequeno?: boolean }) {
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);

  const escolher = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const arquivo = e.target.files?.[0];
    e.target.value = ''; // permite escolher a mesma foto de novo
    if (!arquivo) return;
    setCarregando(true);
    setErro(null);
    try {
      props.onFoto((await prepararFoto(arquivo, 'produtos')).url);
    } catch (err) {
      setErro((err as Error).message);
    } finally {
      setCarregando(false);
    }
  };

  const tamanho = props.pequeno ? 'h-16 w-16' : 'h-40 w-full';
  return (
    <div className={props.pequeno ? 'shrink-0' : ''}>
      <label
        className={`relative flex ${tamanho} cursor-pointer items-center justify-center overflow-hidden rounded-lg border ${
          props.foto ? 'border-slate-200' : 'border-dashed border-slate-300 bg-slate-50 hover:bg-slate-100'
        } focus-within:ring-2 focus-within:ring-emerald-600/40`}
        title={props.rotulo}
      >
        <input type="file" accept="image/*" capture="environment" onChange={escolher} className="sr-only" aria-label={props.rotulo} />
        {props.foto ? (
          <img src={props.foto} alt="" className="h-full w-full object-cover" />
        ) : (
          <span className="flex flex-col items-center gap-1 text-slate-500">
            {props.pequeno ? <ImageOff className="h-5 w-5" /> : <Camera className="h-6 w-6" />}
            {!props.pequeno && <span className="text-sm font-medium">{carregando ? 'Enviando foto…' : props.rotulo}</span>}
          </span>
        )}
        {props.foto && props.pequeno && (
          <span className="absolute inset-x-0 bottom-0 bg-slate-900/60 py-0.5 text-center text-[10px] font-semibold text-white">
            trocar
          </span>
        )}
      </label>
      {props.foto && !props.pequeno && (
        <button type="button" onClick={() => props.onFoto(undefined)} className="mt-1 text-sm font-medium text-slate-600 hover:underline">
          Remover foto
        </button>
      )}
      {erro && <p className="mt-1 text-xs font-medium text-red-700">{erro}</p>}
    </div>
  );
}

// ------------------------------------------------------------------
// Aba de produtos

function AbaProdutos(props: {
  produtos: Produto[];
  paraRepor: Produto[];
  onAdicionarProduto: OwnerDashboardProps['onAdicionarProduto'];
  onAjustarEstoque: OwnerDashboardProps['onAjustarEstoque'];
  onRegistrarAvaria: OwnerDashboardProps['onRegistrarAvaria'];
  onAlternarAtivoProduto: OwnerDashboardProps['onAlternarAtivoProduto'];
  onAlterarPrecoProduto: OwnerDashboardProps['onAlterarPrecoProduto'];
  onAlterarFotoProduto: OwnerDashboardProps['onAlterarFotoProduto'];
  acoesVariacao: AcoesVariacao;
}) {
  const [foto, setFoto] = useState<string | undefined>();
  const [nome, setNome] = useState('');
  const [categoria, setCategoria] = useState('Cama & Enxoval');
  const [preco, setPreco] = useState('');
  const [estoque, setEstoque] = useState('10');
  const [erro, setErro] = useState<string | null>(null);
  const [editandoId, setEditandoId] = useState<string | null>(null);
  const [precoTemp, setPrecoTemp] = useState('');

  const salvar = (e: React.FormEvent) => {
    e.preventDefault();
    const p = Number(preco.replace(',', '.'));
    if (!nome.trim()) return setErro('Escreva o nome do produto.'); // RN-09
    if (isNaN(p) || p <= 0) return setErro('O preço precisa ser maior que zero.'); // RN-09
    if (Math.round(p * 100) / 100 !== p) return setErro('Use no máximo 2 casas depois da vírgula.'); // RN-21
    props.onAdicionarProduto(nome.trim(), categoria, p, parseInt(estoque, 10) || 0, foto);
    setFoto(undefined);
    setNome('');
    setPreco('');
    setEstoque('10');
    setErro(null);
  };

  const ordenados = [...props.produtos].sort(
    (a, b) => Number(b.ativo) - Number(a.ativo) || a.estoque - b.estoque,
  );

  return (
    <section className="animate-emil-enter grid grid-cols-1 gap-6 lg:grid-cols-3">
      <div className="space-y-4 lg:col-span-2">
        <div>
          <h2 className="text-base font-bold text-slate-900">Produtos</h2>
          <p className="text-sm text-slate-600">O catálogo é o mesmo para todos os vendedores.</p>
        </div>

        {/* RN-12 */}
        {props.paraRepor.length > 0 && (
          <div className="flex items-start gap-3 rounded-xl border border-amber-200 bg-amber-50 p-4">
            <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-amber-600" />
            <div className="text-sm">
              <p className="font-semibold text-amber-900">
                {plural(props.paraRepor.length, 'item acabou', 'itens acabaram')}:{' '}
                {props.paraRepor.map((p) => p.nome).join(', ')}
              </p>
              <p className="text-amber-800">
                O estoque pode ficar negativo porque os vendedores vendem sem internet e só avisam o sistema depois.
              </p>
            </div>
          </div>
        )}

        <ul className="divide-y divide-slate-100 card">
          {ordenados.map((prod) => {
            const acabou = prod.ativo && prod.estoque <= 0;
            return (
              <li key={prod.id} className={`p-4 ${prod.ativo ? '' : 'bg-slate-50'}`}>
                <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
                  <div className="flex min-w-0 gap-3">
                  <SeletorFoto
                    foto={prod.fotoUrl}
                    rotulo={prod.fotoUrl ? `Trocar foto de ${prod.nome}` : `Tirar foto de ${prod.nome}`}
                    onFoto={(url) => props.onAlterarFotoProduto(prod.id, url)}
                    pequeno
                  />
                  <div className="min-w-0">
                    <p className="text-xs font-medium text-slate-500">{prod.categoria}</p>
                    <p className={`font-semibold ${prod.ativo ? 'text-slate-900' : 'text-slate-500 line-through'}`}>
                      {prod.nome}
                    </p>
                    <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
                      {editandoId === prod.id ? (
                        <form
                          className="flex items-center gap-2"
                          onSubmit={(e) => {
                            e.preventDefault();
                            const v = Number(precoTemp.replace(',', '.'));
                            if (v > 0) props.onAlterarPrecoProduto(prod.id, Math.round(v * 100) / 100);
                            setEditandoId(null);
                          }}
                        >
                          <input
                            autoFocus
                            value={precoTemp}
                            onChange={(e) => setPrecoTemp(e.target.value)}
                            inputMode="decimal"
                            className="w-24 rounded-md border border-emerald-600 px-2 py-1 text-sm tabular-nums focus:outline-none"
                          />
                          <button type="submit" className="font-semibold text-emerald-700">
                            Salvar
                          </button>
                          <button type="button" onClick={() => setEditandoId(null)} className="text-slate-600">
                            Cancelar
                          </button>
                        </form>
                      ) : (
                        <>
                          <span className="font-bold text-slate-900 tabular-nums">{formatarMoeda(prod.preco)}</span>
                          {prod.ativo && (
                            <button
                              type="button"
                              onClick={() => {
                                setEditandoId(prod.id);
                                setPrecoTemp(prod.preco.toFixed(2).replace('.', ','));
                              }}
                              className="font-medium text-emerald-700 hover:underline"
                            >
                              mudar preço
                            </button>
                          )}
                        </>
                      )}
                    </div>
                  </div>
                  </div>

                  <div className="flex shrink-0 items-center gap-3 sm:flex-col sm:items-end sm:gap-1">
                    {!prod.ativo ? (
                      <span className="rounded-full bg-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-700">
                        Fora do catálogo
                      </span>
                    ) : acabou ? (
                      <span className="rounded-full bg-red-50 px-2.5 py-1 text-sm font-semibold text-red-700 tabular-nums">
                        {prod.estoque < 0 ? `Faltam ${-prod.estoque} un.` : 'Acabou'}
                      </span>
                    ) : (
                      <span className="text-sm font-semibold text-slate-900 tabular-nums">{prod.estoque} em estoque</span>
                    )}
                    {prod.quantidadeAvariada > 0 && (
                      <span className="text-xs text-slate-600 tabular-nums">{prod.quantidadeAvariada} com defeito</span>
                    )}
                  </div>
                </div>

                {/* Cores/tamanhos: o estoque é de cada uma */}
                <VariacoesProduto produto={prod} acoes={props.acoesVariacao} />

                <div className="mt-3 flex flex-wrap gap-2">
                  {prod.ativo && !temOpcoes(prod) && (
                    <>
                      <button
                        type="button"
                        onClick={() => props.onAjustarEstoque(prod.id, 5)}
                        className="btn-tactile inline-flex items-center gap-1 rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                      >
                        <Plus className="h-4 w-4" /> 5 no estoque
                      </button>
                      <button
                        type="button"
                        onClick={() => props.onRegistrarAvaria(prod.id)}
                        className="btn-tactile inline-flex items-center gap-1 rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                      >
                        <Wrench className="h-4 w-4" /> 1 com defeito
                      </button>
                    </>
                  )}
                  {/* RN-13: produto com vendas não é excluído, só sai do catálogo */}
                  <button
                    type="button"
                    onClick={() => props.onAlternarAtivoProduto(prod.id)}
                    className="btn-tactile inline-flex items-center gap-1 rounded-lg px-3 py-1.5 text-sm font-medium text-slate-600 hover:bg-slate-100"
                  >
                    <Ban className="h-4 w-4" /> {prod.ativo ? 'Tirar do catálogo' : 'Voltar ao catálogo'}
                  </button>
                </div>
              </li>
            );
          })}
        </ul>
      </div>

      <form onSubmit={salvar} className="h-fit space-y-4 card p-5">
        <div>
          <h2 className="text-base font-bold text-slate-900">Novo produto</h2>
          <p className="text-sm text-slate-600">Mudar o preço depois não altera vendas já feitas.</p>
        </div>

        <div>
          <span className="mb-1 block text-sm font-medium text-slate-700">Foto do produto</span>
          <SeletorFoto foto={foto} rotulo="Tirar ou escolher foto" onFoto={setFoto} />
        </div>

        <label className="block">
          <span className="mb-1 block text-sm font-medium text-slate-700">Nome</span>
          <input
            value={nome}
            onChange={(e) => setNome(e.target.value)}
            placeholder="Ex.: Jogo de cama queen"
            className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
          />
        </label>

        <label className="block">
          <span className="mb-1 block text-sm font-medium text-slate-700">Categoria</span>
          <select
            value={categoria}
            onChange={(e) => setCategoria(e.target.value)}
            className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-emerald-600 focus:outline-none"
          >
            {['Cama & Enxoval', 'Cozinha', 'Banho', 'Mesa Posta', 'Eletroportáteis'].map((c) => (
              <option key={c}>{c}</option>
            ))}
          </select>
        </label>

        <div className="grid grid-cols-2 gap-3">
          <label className="block">
            <span className="mb-1 block text-sm font-medium text-slate-700">Preço (R$)</span>
            <input
              value={preco}
              onChange={(e) => setPreco(e.target.value)}
              inputMode="decimal"
              placeholder="189,90"
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm tabular-nums focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
            />
          </label>
          <label className="block">
            <span className="mb-1 block text-sm font-medium text-slate-700">Quantidade</span>
            <input
              type="number"
              value={estoque}
              onChange={(e) => setEstoque(e.target.value)}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm tabular-nums focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
            />
          </label>
        </div>

        {erro && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm font-medium text-red-700">{erro}</p>}

        <button
          type="submit"
          className="btn-tactile inline-flex w-full items-center justify-center gap-2 rounded-lg bg-emerald-600 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700"
        >
          <Plus className="h-4 w-4" /> Adicionar produto
        </button>
      </form>
    </section>
  );
}

// ------------------------------------------------------------------
// Consignado: mercadoria deixada com o cliente, esperando o acerto

function ConsignadosPendentes(props: { vendas: Venda[]; clientes: Cliente[]; usuarios: Usuario[]; hoje: string }) {
  const pendentes = props.vendas
    .filter(aguardandoAcerto)
    .sort((a, b) => (a.previsaoAcerto ?? '').localeCompare(b.previsaoAcerto ?? ''));
  if (pendentes.length === 0) return null;
  const totalDeixado = pendentes.reduce((s, v) => s + valorDosItens(v), 0);
  const atrasados = pendentes.filter((v) => diasDeAtrasoAcerto(v, props.hoje) > 0).length;

  return (
    <div className="card overflow-hidden">
      <div className="flex flex-col gap-1 border-b border-slate-200 bg-sky-50 p-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h2 className="text-base font-bold text-sky-950">Consignado esperando acerto</h2>
          <p className="text-sm text-sky-900">
            Mercadoria que está com os clientes. Só vira venda no acerto, quando o cliente diz o que ficou.
          </p>
        </div>
        <p className="text-sm font-semibold text-sky-950 tabular-nums">
          {formatarMoeda(totalDeixado)} na rua{atrasados > 0 ? ` · ${plural(atrasados, 'acerto atrasado', 'acertos atrasados')}` : ''}
        </p>
      </div>
      <ul className="divide-y divide-slate-100">
        {pendentes.map((v) => {
          const cliente = props.clientes.find((c) => c.id === v.clienteId);
          const vendedor = props.usuarios.find((u) => u.id === v.vendedorId);
          const atraso = diasDeAtrasoAcerto(v, props.hoje);
          const hoje = v.previsaoAcerto === props.hoje;
          return (
            <li key={v.id} className="flex flex-col gap-2 p-4 sm:flex-row sm:items-center">
              <div className="min-w-0 flex-1">
                <p className="font-semibold text-slate-900">{cliente?.nome ?? 'Cliente'}</p>
                <p className="truncate text-sm text-slate-600">
                  {v.itens.map((i) => `${i.quantidade}× ${nomeDoItem(i)}`).join(', ')}
                </p>
                <p className="text-xs text-slate-500">
                  Deixado em {formatarDataCurta(v.criadaEm)} · vendedor {vendedor?.nome.split(' ')[0] ?? '—'}
                </p>
              </div>
              <div className="flex items-center gap-3 sm:flex-col sm:items-end sm:gap-1">
                <span className="font-bold tabular-nums text-slate-900">{formatarMoeda(valorDosItens(v))}</span>
                <span
                  className={`rounded-full px-2.5 py-1 text-xs font-semibold ${
                    atraso > 0 ? 'bg-red-50 text-red-700' : hoje ? 'bg-amber-50 text-amber-800' : 'bg-slate-100 text-slate-700'
                  }`}
                >
                  {atraso > 0
                    ? `Acerto atrasado há ${plural(atraso, 'dia', 'dias')}`
                    : hoje
                      ? 'Acerto hoje'
                      : `Acerto em ${formatarDataCurta(v.previsaoAcerto!)}`}
                </span>
              </div>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
