import React, { useMemo, useState } from 'react';
import {
  AlertTriangle,
  ArrowRight,
  Ban,
  Bell,
  CalendarDays,
  CheckCircle2,
  Camera,
  ChevronRight,
  Clock,
  ImageOff,
  Layers,
  LayoutGrid,
  LogOut,
  MapPin,
  Package,
  Plus,
  Receipt,
  Search,
  Settings,
  ShieldAlert,
  ShoppingBag,
  UserRound,
  Users,
  Wallet,
  Wrench,
} from 'lucide-react';
import { Cliente, Loja, Parcela, Produto, StatusAssinatura, Usuario, Venda } from '../types/domain';
import {
  calcularTotalVenda,
  diasDeAtrasoParcela,
  formatarDataCurta,
  formatarMoeda,
  lojaPodeCriarVendas,
  obterSaldoParcela,
  parcelaEstaAtrasada,
} from '../services/calculadoraParcelas';
import { dataEmBrasilia, dataPorExtenso, diasEntre, plural, quandoRelativo, saudacao } from '../services/datas';
import { reduzirFoto } from '../services/imagem';
import type { AvisoEstoque, NovaVenda as PedidoVenda, VariacaoNova } from '../services/dados';
import { NovaVenda } from './NovaVenda';
import { EditorVariacoes } from './EditorVariacoes';
import { SimboloVertize } from './Logo';
import { InstalarApp } from './InstalarApp';
import { Campo, classeCampo, Folha } from './Folha';
import { acoes } from '../services/dados';
import { ErroApi } from '../services/api';

// Os códigos RN-xx ficam só nos comentários: a tela fala a língua do dono da loja.

interface OwnerDashboardProps {
  loja: Loja;
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  /** Lança erro se a API recusar; devolve os avisos de estoque. */
  onCriarVenda: (venda: PedidoVenda & { id: string }) => Promise<AvisoEstoque[]>;
  onAdicionarProduto: (nome: string, categoria: string, preco: number, estoque: number, fotoUrl?: string, variacoes?: VariacaoNova[]) => void;
  /** Ações nas variações (cor, tamanho, voltagem): faz na API, recarrega e devolve o erro, ou null. */
  onVariacao: (acao: () => Promise<unknown>, sucesso?: string) => Promise<string | null>;
  onAjustarEstoque: (produtoId: string, delta: number) => void;
  onRegistrarAvaria: (produtoId: string) => void;
  onAlternarAtivoProduto: (produtoId: string) => void;
  onAlterarPrecoProduto: (produtoId: string, novoPreco: number) => void;
  onAlternarAtivoUsuario: (usuarioId: string) => void;
  /** Devolve a mensagem de erro, ou null se definiu. */
  onDefinirSenhaVendedor: (vendedorId: string, novaSenha: string) => Promise<string | null>;
  /** Devolve a mensagem de erro, ou null se cadastrou. */
  onCriarVendedor: (nome: string, email: string, senha: string) => Promise<string | null>;
  onAtualizarLoja: (parcial: Partial<Loja>) => void;
  onAlterarFotoProduto: (produtoId: string, fotoUrl: string | undefined) => void;
  usuarioNome: string;
  onSair: () => void;
}

type Aba = 'inicio' | 'cobrancas' | 'produtos' | 'vendedores' | 'configuracoes';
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
  onCriarVenda,
  onAdicionarProduto,
  onVariacao,
  onAjustarEstoque,
  onRegistrarAvaria,
  onAlternarAtivoProduto,
  onAlterarPrecoProduto,
  onAlternarAtivoUsuario,
  onCriarVendedor,
  onDefinirSenhaVendedor,
  onAtualizarLoja,
  onAlterarFotoProduto,
  usuarioNome,
  onSair,
}) => {
  const [aba, setAba] = useState<Aba>('inicio');
  const [novaVenda, setNovaVenda] = useState(false);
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
  // RN-12: cada variação ativa (cor, tamanho, voltagem) que acabou, com o nome completo.
  const variacoesParaRepor = produtos
    .filter((p) => p.ativo)
    .flatMap((p) =>
      p.variacoes
        .filter((v) => v.ativo && v.estoque <= 0)
        .map((v) => ({ id: v.id, nome: v.descricao ? `${p.nome} (${v.descricao})` : p.nome, estoque: v.estoque })),
    );
  const produtosParaRepor = produtos.filter((p) => p.ativo && p.variacoes.some((v) => v.ativo && v.estoque <= 0));

  // ---- Números do mês (no fuso de Brasília) ----
  const mes = hoje.slice(0, 7);
  const doMes = (iso: string) => dataEmBrasilia(iso).slice(0, 7) === mes;
  const vendasMes = vendas.filter((v) => doMes(v.criadaEm));
  const vendidoMes = vendasMes.reduce((s, v) => s + calcularTotalVenda(v), 0);
  const recebidoNoMes = (vs: Venda[]) =>
    vs.filter((v) => doMes(v.criadaEm)).reduce((s, v) => s + v.entrada, 0) +
    vs.flatMap((v) => v.parcelas.flatMap((p) => p.pagamentos)).filter((p) => doMes(p.recebidoEm)).reduce((s, p) => s + p.valor, 0);
  const recebidoMes = recebidoNoMes(vendas);
  const clientesAtrasados = new Set(atrasadas.map((l) => l.cliente.id)).size;
  const equipe = usuarios
    .filter((u) => u.perfil === 'Vendedor' && u.ativo)
    .map((u) => {
      const dele = vendas.filter((v) => v.vendedorId === u.id);
      return {
        vendedor: u,
        recebido: recebidoNoMes(dele),
        vendido: dele.filter((v) => doMes(v.criadaEm)).reduce((s, v) => s + calcularTotalVenda(v), 0),
        atrasado: atrasadas.filter((l) => l.venda.vendedorId === u.id).reduce((s, l) => s + l.saldo, 0),
      };
    })
    .sort((a, b) => b.recebido - a.recebido);
  const maiorRecebido = Math.max(1, ...equipe.map((e) => e.recebido));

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

  const abas: { id: Aba; label: string; curto: string; icon: typeof Receipt; alerta?: number }[] = [
    { id: 'inicio', label: 'Visão geral', curto: 'Início', icon: LayoutGrid },
    { id: 'cobrancas', label: 'Cobranças', curto: 'Cobranças', icon: Receipt, alerta: atrasadas.length },
    { id: 'produtos', label: 'Produtos', curto: 'Produtos', icon: Package, alerta: variacoesParaRepor.length },
    { id: 'vendedores', label: 'Vendedores', curto: 'Equipe', icon: Users },
    { id: 'configuracoes', label: 'Configurações', curto: 'Ajustes', icon: Settings },
  ];

  const filtros: { id: Filtro; label: string; qtd?: number }[] = [
    { id: 'receber', label: 'A receber', qtd: aReceber.length },
    { id: 'atrasadas', label: 'Atrasadas', qtd: atrasadas.length },
    { id: 'hoje', label: 'Vencem hoje', qtd: vencemHoje.length },
    { id: 'pagas', label: 'Pagas' },
    { id: 'todas', label: 'Todas' },
  ];

  const abaAtual = abas.find((a) => a.id === aba)!;
  const irPara = (a: Aba, f?: Filtro) => {
    setAba(a);
    if (f) setFiltro(f);
    window.scrollTo({ top: 0 });
  };

  return (
    <div className="min-h-screen bg-slate-50 pb-20 md:flex md:pb-0">
      {/* Barra lateral (computador) */}
      <aside className="sticky top-0 hidden h-screen w-20 shrink-0 flex-col items-center border-r border-slate-200 bg-white py-5 md:flex">
        <span className="mb-6" title="Vertize">
          <SimboloVertize tamanho={40} />
        </span>
        <nav className="flex flex-col gap-1.5" aria-label="Seções do painel">
          {abas.map((a) => {
            const Icon = a.icon;
            const ativa = aba === a.id;
            return (
              <button
                key={a.id}
                type="button"
                onClick={() => irPara(a.id)}
                title={a.label}
                aria-label={a.label}
                aria-current={ativa ? 'page' : undefined}
                className={`btn-tactile relative flex h-11 w-11 items-center justify-center rounded-xl transition-colors ${
                  ativa ? 'bg-emerald-50 text-emerald-700' : 'text-slate-500 hover:bg-slate-100 hover:text-slate-900'
                }`}
              >
                <Icon className="h-5 w-5" />
                {!!a.alerta && (
                  <span className="absolute -right-1 -top-1 flex h-4 min-w-4 items-center justify-center rounded-full bg-red-600 px-1 text-[10px] font-bold text-white tabular-nums">
                    {a.alerta}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </aside>

      <div className="min-w-0 flex-1">
        <header className="border-b border-slate-200 bg-white">
          <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3.5 sm:px-6">
            <p className="flex min-w-0 items-center gap-2.5 truncate text-sm text-slate-600 md:gap-1">
              <SimboloVertize tamanho={30} className="shrink-0 md:hidden" />
              <span className="truncate font-semibold text-slate-900 md:font-normal md:text-slate-600">{loja.nome}</span>
              <span className="hidden sm:inline">
                / <span className="font-semibold text-slate-900">{abaAtual.label}</span>
              </span>
            </p>
            <div className="flex shrink-0 items-center gap-1.5 sm:gap-3">
              <p className="hidden items-center gap-2 text-sm text-slate-600 lg:inline-flex">
                <CalendarDays className="h-4 w-4 text-slate-500" />
                <span className="first-letter:uppercase">{dataPorExtenso(hoje)}</span>
              </p>
              <button
                type="button"
                onClick={() => irPara('cobrancas', 'atrasadas')}
                aria-label={atrasadas.length ? `${plural(atrasadas.length, 'parcela atrasada', 'parcelas atrasadas')}` : 'Nenhuma parcela atrasada'}
                title={atrasadas.length ? `${plural(atrasadas.length, 'parcela atrasada', 'parcelas atrasadas')}` : 'Nenhuma parcela atrasada'}
                className="btn-tactile relative rounded-lg border border-slate-200 p-2 text-slate-600 hover:bg-slate-50"
              >
                <Bell className="h-4 w-4" />
                {atrasadas.length > 0 && (
                  <span className="absolute -right-1.5 -top-1.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-red-600 px-1 text-[10px] font-bold text-white tabular-nums">
                    {atrasadas.length}
                  </span>
                )}
              </button>
              <BotaoSair nome={usuarioNome} onSair={onSair} />
            </div>
          </div>

        </header>

        {/* Abas (celular): barra fixa embaixo, como no app do vendedor */}
        <nav className="fixed inset-x-0 bottom-0 z-20 grid grid-cols-5 border-t border-slate-200 bg-white pb-[env(safe-area-inset-bottom)] md:hidden" aria-label="Seções do painel">
          {abas.map((a) => {
            const Icon = a.icon;
            const ativa = aba === a.id;
            return (
              <button
                key={a.id}
                type="button"
                onClick={() => irPara(a.id)}
                aria-current={ativa ? 'page' : undefined}
                className={`relative flex flex-col items-center gap-0.5 py-2.5 text-[11px] font-semibold ${ativa ? 'text-emerald-700' : 'text-slate-600'}`}
              >
                <span className="relative">
                  <Icon className="h-5 w-5" />
                  {!!a.alerta && (
                    <span className="absolute -right-2.5 -top-1.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-red-600 px-1 text-[10px] font-bold text-white tabular-nums">
                      {a.alerta}
                    </span>
                  )}
                </span>
                {a.curto}
              </button>
            );
          })}
        </nav>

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

        {/* ===================== VISÃO GERAL ===================== */}
        {aba === 'inicio' && (
          <section className="animate-emil-enter space-y-6">
            <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
              <div>
                <h1 className="text-2xl font-bold text-slate-900 sm:text-3xl">
                  {saudacao()}, {usuarioNome.split(' ')[0]}
                </h1>
                <p className="mt-1 text-slate-600">Aqui está o resumo da sua loja hoje.</p>
              </div>
              {lojaPodeCriarVendas(loja) && (
                <button
                  type="button"
                  onClick={() => setNovaVenda(true)}
                  className="btn-tactile inline-flex items-center justify-center gap-2 rounded-xl bg-emerald-600 px-5 py-3 text-sm font-semibold text-white shadow-sm hover:bg-emerald-700"
                >
                  <Plus className="h-4 w-4" /> Nova venda
                </button>
              )}
            </div>

            <div className="grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
              <Indicador
                titulo="Recebido este mês"
                valor={formatarMoeda(recebidoMes)}
                detalhe="Entradas e parcelas pagas"
                icon={Wallet}
                tom="verde"
                onClick={() => irPara('cobrancas', 'pagas')}
              />
              <Indicador
                titulo="A receber"
                valor={formatarMoeda(totalAReceber)}
                detalhe={`Em ${plural(aReceber.length, 'parcela aberta', 'parcelas abertas')}`}
                icon={Receipt}
                tom="neutro"
                onClick={() => irPara('cobrancas', 'receber')}
              />
              <Indicador
                titulo="Em atraso"
                valor={formatarMoeda(totalAtrasado)}
                detalhe={
                  clientesAtrasados
                    ? `${plural(clientesAtrasados, 'cliente precisa', 'clientes precisam')} de atenção`
                    : 'Ninguém atrasado'
                }
                icon={AlertTriangle}
                tom="vermelho"
                alerta={clientesAtrasados > 0}
                onClick={() => irPara('cobrancas', 'atrasadas')}
              />
              <Indicador
                titulo="Vendas do mês"
                valor={formatarMoeda(vendidoMes)}
                detalhe={plural(vendasMes.length, 'venda realizada', 'vendas realizadas')}
                icon={ShoppingBag}
                tom="ambar"
                onClick={() => irPara('cobrancas', 'todas')}
              />
            </div>

            {/* Cobranças para acompanhar */}
            <div className="rounded-2xl border border-slate-200 bg-white">
              <div className="flex items-start justify-between gap-3 p-5 pb-3">
                <div>
                  <h2 className="text-base font-bold text-slate-900">Cobranças para acompanhar</h2>
                  <p className="text-sm text-slate-600">Prioridade por vencimento e tempo de atraso</p>
                </div>
                <button
                  type="button"
                  onClick={() => irPara('cobrancas')}
                  className="inline-flex shrink-0 items-center gap-1 text-sm font-semibold text-emerald-700 hover:underline"
                >
                  Ver todas <ArrowRight className="h-4 w-4" />
                </button>
              </div>
              <div className="sem-barra flex gap-1.5 overflow-x-auto px-5 pb-3">
                {filtros
                  .filter((f) => f.id !== 'todas')
                  .map((f) => (
                    <button
                      key={f.id}
                      type="button"
                      onClick={() => setFiltro(f.id)}
                      className={`btn-tactile inline-flex shrink-0 items-center gap-1.5 rounded-lg px-3 py-1.5 text-sm font-semibold ${
                        filtro === f.id ? 'border border-slate-300 bg-white text-slate-900 shadow-sm' : 'text-slate-600 hover:bg-slate-100'
                      }`}
                    >
                      {f.id === 'receber' ? 'Em aberto' : f.label}
                      {!!f.qtd && (
                        <span
                          className={`rounded-md px-1.5 text-xs font-bold tabular-nums ${
                            f.id === 'atrasadas' ? 'bg-red-100 text-red-700' : 'bg-slate-100 text-slate-700'
                          }`}
                        >
                          {f.qtd}
                        </span>
                      )}
                    </button>
                  ))}
              </div>
              <div className="border-t border-slate-200 px-5 py-3">
                <div className="relative">
                  <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                  <input
                    type="search"
                    value={busca}
                    onChange={(e) => setBusca(e.target.value)}
                    placeholder="Buscar cliente ou bairro"
                    className="w-full rounded-lg border border-slate-300 bg-white py-2 pl-9 pr-3 text-sm placeholder:text-slate-500 focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>
              <div className="border-t border-slate-200">
                <TabelaCobrancas linhas={linhasVisiveis.slice(0, 6)} onAbrirPagamento={onAbrirPagamento} />
              </div>
              {linhasVisiveis.length > 6 && (
                <button
                  type="button"
                  onClick={() => irPara('cobrancas')}
                  className="w-full border-t border-slate-200 py-3 text-sm font-semibold text-emerald-700 hover:bg-slate-50"
                >
                  Ver as outras {linhasVisiveis.length - 6}
                </button>
              )}
            </div>

            <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
              {/* Estoque baixo (RN-12) */}
              {variacoesParaRepor.length > 0 ? (
                <div className="rounded-2xl border border-red-200 bg-red-50/60 p-5">
                  <div className="flex items-start justify-between gap-3">
                    <div className="flex items-center gap-2">
                      <AlertTriangle className="h-5 w-5 text-red-600" />
                      <h2 className="font-bold text-slate-900">Estoque para repor</h2>
                    </div>
                    <button type="button" onClick={() => irPara('produtos')} className="text-sm font-semibold text-emerald-700 hover:underline">
                      Ver produtos
                    </button>
                  </div>
                  <ul className="mt-3 divide-y divide-red-100">
                    {variacoesParaRepor.slice(0, 5).map((p) => (
                      <li key={p.id} className="flex items-center justify-between gap-3 py-2 text-sm">
                        <span className="truncate text-slate-800">{p.nome}</span>
                        <span className="shrink-0 font-semibold text-red-700 tabular-nums">
                          {p.estoque < 0 ? `faltam ${-p.estoque}` : 'acabou'}
                        </span>
                      </li>
                    ))}
                  </ul>
                </div>
              ) : (
                <div className="flex items-center gap-3 rounded-2xl border border-slate-200 bg-white p-5">
                  <span className="inline-flex h-9 w-9 items-center justify-center rounded-xl bg-emerald-50 text-emerald-600">
                    <Package className="h-[18px] w-[18px]" />
                  </span>
                  <div>
                    <h2 className="font-bold text-slate-900">Estoque em dia</h2>
                    <p className="text-sm text-slate-600">Nenhum produto ativo zerado.</p>
                  </div>
                </div>
              )}

              {/* Desempenho da equipe no mês */}
              <div className="rounded-2xl border border-slate-200 bg-white p-5">
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <h2 className="font-bold text-slate-900">Equipe este mês</h2>
                    <p className="text-sm text-slate-600">Quanto cada vendedor recebeu</p>
                  </div>
                  <button type="button" onClick={() => irPara('vendedores')} className="text-sm font-semibold text-emerald-700 hover:underline">
                    Ver equipe
                  </button>
                </div>
                {equipe.length === 0 ? (
                  <p className="mt-4 text-sm text-slate-600">Cadastre vendedores na aba Vendedores.</p>
                ) : (
                  <ul className="mt-4 space-y-3">
                    {equipe.slice(0, 5).map((e) => (
                      <li key={e.vendedor.id}>
                        <div className="flex items-baseline justify-between gap-3 text-sm">
                          <span className="flex min-w-0 items-center gap-2">
                            <Iniciais nome={e.vendedor.nome} />
                            <span className="truncate font-medium text-slate-900">{e.vendedor.nome}</span>
                          </span>
                          <span className="shrink-0 font-semibold text-slate-900 tabular-nums">{formatarMoeda(e.recebido)}</span>
                        </div>
                        <div className="ml-11 mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-100">
                          <div className="h-full rounded-full bg-emerald-500" style={{ width: `${(e.recebido / maiorRecebido) * 100}%` }} />
                        </div>
                        <p className="ml-11 mt-1 text-xs text-slate-600 tabular-nums">
                          Vendeu {formatarMoeda(e.vendido)}
                          {e.atrasado > 0 && <span className="text-red-700"> · {formatarMoeda(e.atrasado)} em atraso</span>}
                        </p>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>
          </section>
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

            <div className="rounded-xl border border-slate-200 bg-white">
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

              <TabelaCobrancas linhas={linhasVisiveis} onAbrirPagamento={onAbrirPagamento} />
            </div>
          </section>
        )}

        {/* ===================== PRODUTOS ===================== */}
        {aba === 'produtos' && (
          <AbaProdutos
            produtos={produtos}
            paraRepor={variacoesParaRepor}
            onAdicionarProduto={onAdicionarProduto}
            onVariacao={onVariacao}
            onAjustarEstoque={onAjustarEstoque}
            onRegistrarAvaria={onRegistrarAvaria}
            onAlternarAtivoProduto={onAlternarAtivoProduto}
            onAlterarPrecoProduto={onAlterarPrecoProduto}
            onAlterarFotoProduto={onAlterarFotoProduto}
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
                      className={`flex flex-col rounded-xl border border-slate-200 bg-white p-5 ${v.ativo ? '' : 'opacity-70'}`}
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
                      {v.ativo && (
                        <div className="mt-3">
                          <SenhaDoVendedor vendedor={v} onDefinir={onDefinirSenhaVendedor} />
                        </div>
                      )}
                    </div>
                  );
                })}
              <FormVendedor onCriar={onCriarVendedor} />
            </div>
          </section>
        )}

        {/* ===================== CONFIGURAÇÕES ===================== */}
        {aba === 'configuracoes' && (
          <section className="animate-emil-enter grid grid-cols-1 gap-6 lg:grid-cols-2">
            {/* RN-03 a RN-05 */}
            <div className="rounded-xl border border-slate-200 bg-white p-5">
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
              <div className="rounded-xl border border-slate-200 bg-white p-5">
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
              <div className="rounded-xl border border-slate-200 bg-white p-5">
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

      {novaVenda && (
        <NovaVenda loja={loja} clientes={clientes} produtos={produtos} hoje={hoje} onCriar={onCriarVenda} onFechar={() => setNovaVenda(false)} />
      )}
    </div>
  );
};

// ------------------------------------------------------------------
// Peças pequenas

/** RN-06: o dono cria o acesso do vendedor; o e-mail é o login. */
function FormVendedor({ onCriar }: { onCriar: OwnerDashboardProps['onCriarVendedor'] }) {
  const [nome, setNome] = useState('');
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (enviando) return;
    if (!nome.trim() || !email.includes('@')) return setErro('Preencha o nome e um e-mail válido.');
    if (senha.length < 8) return setErro('A senha precisa ter pelo menos 8 caracteres.');
    setEnviando(true);
    const falha = await onCriar(nome.trim(), email.trim(), senha);
    setEnviando(false);
    if (falha) return setErro(falha);
    setNome('');
    setEmail('');
    setSenha('');
    setErro(null);
  };

  const classe =
    'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20';
  return (
    <form onSubmit={salvar} className="flex flex-col gap-3 rounded-xl border border-dashed border-slate-300 bg-white p-5">
      <div>
        <h3 className="font-bold text-slate-900">Novo vendedor</h3>
        <p className="text-sm text-slate-600">Passe o e-mail e a senha para ele entrar no celular.</p>
      </div>
      <input value={nome} onChange={(e) => { setNome(e.target.value); setErro(null); }} placeholder="Nome" aria-label="Nome do vendedor" className={classe} />
      <input value={email} onChange={(e) => { setEmail(e.target.value); setErro(null); }} type="email" placeholder="E-mail" aria-label="E-mail do vendedor" autoComplete="off" className={classe} />
      <input value={senha} onChange={(e) => { setSenha(e.target.value); setErro(null); }} type="text" placeholder="Senha (mínimo 8 caracteres)" aria-label="Senha do vendedor" autoComplete="new-password" className={classe} />
      {erro && <p role="alert" className="text-sm font-medium text-red-700">{erro}</p>}
      <button type="submit" disabled={enviando} className="btn-tactile mt-auto inline-flex items-center justify-center gap-2 rounded-lg bg-emerald-600 py-2 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
        <Plus className="h-4 w-4" /> {enviando ? 'Cadastrando…' : 'Cadastrar vendedor'}
      </button>
    </form>
  );
}

/** Lista de parcelas: tabela no computador, cartões no celular. */
function TabelaCobrancas({ linhas, onAbrirPagamento }: { linhas: LinhaCobranca[]; onAbrirPagamento: OwnerDashboardProps['onAbrirPagamento'] }) {
  return linhas.length === 0 ? (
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
                      {linhas.map((l) => (
                        <tr key={l.parcela.id} className="align-middle hover:bg-slate-50">
                          <td className="px-4 py-3.5">
                            <div className="flex items-center gap-3">
                              <Iniciais nome={l.cliente.nome} />
                              <div className="min-w-0">
                                <p className="font-semibold text-slate-900">{l.cliente.nome}</p>
                                <p className="text-sm text-slate-600">
                                  {l.cliente.bairro ?? l.cliente.endereco} · {l.vendedor?.nome.split(' ')[0]}
                                </p>
                              </div>
                            </div>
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
                    {linhas.map((l) => (
                      <li key={l.parcela.id}>
                        <button
                          type="button"
                          disabled={l.saldo <= 0}
                          onClick={() => onAbrirPagamento(l.parcela, l.venda, l.cliente)}
                          className="flex w-full items-center gap-3 px-4 py-3.5 text-left enabled:active:bg-slate-50"
                        >
                          <Iniciais nome={l.cliente.nome} />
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
              );
}

/** Bolinha com as iniciais do cliente. */
function Iniciais({ nome }: { nome: string }) {
  const partes = nome.trim().split(/\s+/);
  const letras = (partes[0]?.[0] ?? '') + (partes.length > 1 ? partes[partes.length - 1][0] : '');
  return (
    <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-emerald-50 text-xs font-bold uppercase text-emerald-700" aria-hidden="true">
      {letras}
    </span>
  );
}

/** Cartão de número do mês, como no topo da visão geral. */
function Indicador(props: {
  titulo: string;
  valor: string;
  detalhe: string;
  icon: typeof Clock;
  tom: keyof typeof TONS;
  alerta?: boolean;
  onClick: () => void;
}) {
  const Icon = props.icon;
  return (
    <button
      type="button"
      onClick={props.onClick}
      className="btn-tactile flex min-w-0 flex-col rounded-2xl border border-slate-200 bg-white p-3.5 text-left transition-shadow hover:border-slate-300 hover:shadow-sm sm:p-5"
    >
      <div className="flex items-start justify-between gap-3">
        <span className="text-[13px] font-medium leading-tight text-slate-600 sm:text-sm">{props.titulo}</span>
        <span className={`inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-xl sm:h-9 sm:w-9 ${TONS[props.tom].icone}`}>
          <Icon className="h-4 w-4 sm:h-[18px] sm:w-[18px]" />
        </span>
      </div>
      <p className="mt-2 truncate text-lg font-bold text-slate-900 tabular-nums sm:mt-3 sm:text-[1.7rem]">{props.valor}</p>
      <p className={`mt-1 text-xs leading-snug sm:text-sm ${props.alerta ? 'font-medium text-red-700' : 'text-slate-600'}`}>{props.detalhe}</p>
    </button>
  );
}

/** Nome de quem está logado (abre "Minha conta", com a troca de senha) e o botão de sair. */
export function BotaoSair({ nome, onSair }: { nome: string; onSair: () => void }) {
  const [conta, setConta] = useState(false);
  return (
    <div className="flex items-center gap-1 sm:gap-2">
      <InstalarApp jeito="topo" />
      <button
        type="button"
        onClick={() => setConta(true)}
        title="Minha conta"
        className="btn-tactile inline-flex max-w-[12rem] items-center gap-1.5 rounded-lg px-2 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-100"
      >
        <UserRound className="h-4 w-4 shrink-0" />
        <span className="hidden truncate md:inline">{nome}</span>
        <span className="sr-only md:hidden">Minha conta</span>
      </button>
      <button
        type="button"
        onClick={onSair}
        aria-label="Sair"
        className="btn-tactile inline-flex items-center gap-1.5 rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 sm:px-3"
      >
        <LogOut className="h-4 w-4" /> <span className="hidden sm:inline">Sair</span>
      </button>
      {conta && <MinhaConta nome={nome} onFechar={() => setConta(false)} />}
    </div>
  );
}

/** RN-06: troca da própria senha. Pede a atual, para um celular esquecido aberto não bastar. */
function MinhaConta({ nome, onFechar }: { nome: string; onFechar: () => void }) {
  const [atual, setAtual] = useState('');
  const [nova, setNova] = useState('');
  const [confirmacao, setConfirmacao] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [pronto, setPronto] = useState(false);
  const [salvando, setSalvando] = useState(false);

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (salvando) return;
    if (!atual) return setErro('Digite a sua senha atual.');
    if (nova.length < 8) return setErro('A senha nova precisa ter pelo menos 8 caracteres.');
    if (nova !== confirmacao) return setErro('As duas senhas novas não são iguais.');
    setSalvando(true);
    try {
      await acoes.trocarSenha(atual, nova);
      setPronto(true);
    } catch (x) {
      setErro(x instanceof ErroApi ? x.message : 'Não foi possível trocar a senha. Tente de novo.');
    } finally {
      setSalvando(false);
    }
  };

  return (
    <Folha titulo="Minha conta" subtitulo={nome} onFechar={onFechar} largura="max-w-md">
      {pronto ? (
        <div className="space-y-4 p-5">
          <p className="flex items-center gap-2 font-semibold text-emerald-700">
            <CheckCircle2 className="h-5 w-5" /> Senha trocada. Use a nova no próximo login.
          </p>
          <button type="button" onClick={onFechar} className="btn-tactile w-full rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700">
            Fechar
          </button>
        </div>
      ) : (
        <form onSubmit={salvar} className="space-y-4 p-5">
          <h3 className="font-bold text-slate-900">Trocar senha</h3>
          <Campo rotulo="Senha atual">
            <input type="password" autoComplete="current-password" value={atual} onChange={(e) => { setAtual(e.target.value); setErro(null); }} className={classeCampo} />
          </Campo>
          <Campo rotulo="Senha nova" dica="Pelo menos 8 caracteres.">
            <input type="password" autoComplete="new-password" value={nova} onChange={(e) => { setNova(e.target.value); setErro(null); }} className={classeCampo} />
          </Campo>
          <Campo rotulo="Repita a senha nova">
            <input type="password" autoComplete="new-password" value={confirmacao} onChange={(e) => { setConfirmacao(e.target.value); setErro(null); }} className={classeCampo} />
          </Campo>
          {erro && <p role="alert" className="text-sm font-medium text-red-700">{erro}</p>}
          <button type="submit" disabled={salvando} className="btn-tactile w-full rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
            {salvando ? 'Salvando…' : 'Trocar senha'}
          </button>
        </form>
      )}
    </Folha>
  );
}

/** O vendedor esqueceu a senha: o dono define uma nova e passa para ele. */
function SenhaDoVendedor({ vendedor, onDefinir }: { vendedor: Usuario; onDefinir: OwnerDashboardProps['onDefinirSenhaVendedor'] }) {
  const [aberto, setAberto] = useState(false);
  const [senha, setSenha] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [feito, setFeito] = useState(false);

  if (!aberto)
    return (
      <button type="button" onClick={() => { setAberto(true); setFeito(false); }} className="text-sm font-semibold text-slate-600 hover:text-slate-900 hover:underline">
        {feito ? 'Senha definida ✓' : 'Definir senha nova'}
      </button>
    );

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (senha.length < 8) return setErro('Pelo menos 8 caracteres.');
    const falha = await onDefinir(vendedor.id, senha);
    if (falha) return setErro(falha);
    setSenha('');
    setFeito(true);
    setAberto(false);
  };

  return (
    <form onSubmit={salvar} className="flex w-full flex-col gap-2">
      <input
        value={senha}
        onChange={(e) => { setSenha(e.target.value); setErro(null); }}
        type="text"
        autoComplete="off"
        placeholder="Senha nova (mínimo 8)"
        aria-label={`Senha nova para ${vendedor.nome}`}
        className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
      />
      {erro && <p className="text-sm font-medium text-red-700">{erro}</p>}
      <div className="flex gap-2">
        <button type="submit" className="btn-tactile flex-1 rounded-lg bg-emerald-600 py-1.5 text-sm font-semibold text-white hover:bg-emerald-700">Salvar</button>
        <button type="button" onClick={() => setAberto(false)} className="btn-tactile flex-1 rounded-lg border border-slate-300 py-1.5 text-sm font-semibold text-slate-700">Cancelar</button>
      </div>
      <p className="text-xs text-slate-500">Passe a senha para o vendedor. Ele pode trocar depois em "Minha conta".</p>
    </form>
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
      className="btn-tactile rounded-xl border border-slate-200 bg-white p-4 text-left hover:border-slate-300 hover:shadow-sm"
    >
      <div className="flex items-center gap-2">
        <span className={`inline-flex h-7 w-7 items-center justify-center rounded-lg ${tom.icone}`}>
          <Icon className="h-4 w-4" />
        </span>
        <span className="text-sm font-semibold text-slate-700">{props.titulo}</span>
      </div>
      <p className={`mt-2 text-xl font-bold tabular-nums sm:text-2xl ${tom.valor}`}>{props.valor}</p>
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
      props.onFoto(await reduzirFoto(arquivo));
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
            {!props.pequeno && <span className="text-sm font-medium">{carregando ? 'Preparando…' : props.rotulo}</span>}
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

/** Tem cor, tamanho ou voltagem (mais de uma variação, ou a única já descrita). */
const variado = (p: Produto) => p.variacoes.length > 1 || !!p.variacoes[0]?.descricao;

function AbaProdutos(props: {
  produtos: Produto[];
  paraRepor: { id: string; nome: string; estoque: number }[];
  onAdicionarProduto: OwnerDashboardProps['onAdicionarProduto'];
  onVariacao: OwnerDashboardProps['onVariacao'];
  onAjustarEstoque: OwnerDashboardProps['onAjustarEstoque'];
  onRegistrarAvaria: OwnerDashboardProps['onRegistrarAvaria'];
  onAlternarAtivoProduto: OwnerDashboardProps['onAlternarAtivoProduto'];
  onAlterarPrecoProduto: OwnerDashboardProps['onAlterarPrecoProduto'];
  onAlterarFotoProduto: OwnerDashboardProps['onAlterarFotoProduto'];
}) {
  const [foto, setFoto] = useState<string | undefined>();
  const [nome, setNome] = useState('');
  const [categoria, setCategoria] = useState('Cama & Enxoval');
  const [preco, setPreco] = useState('');
  const [estoque, setEstoque] = useState('10');
  const [erro, setErro] = useState<string | null>(null);
  const [editandoId, setEditandoId] = useState<string | null>(null);
  const [precoTemp, setPrecoTemp] = useState('');
  const [editorId, setEditorId] = useState<string | null>(null);
  const noEditor = props.produtos.find((p) => p.id === editorId);
  // Produto novo com variações (cor, tamanho, voltagem): uma linha por combinação.
  const [comVariacoes, setComVariacoes] = useState(false);
  const linhaVazia = { cor: '', tamanho: '', voltagem: '', preco: '', estoque: '' };
  const [linhas, setLinhas] = useState([linhaVazia]);

  const salvar = (e: React.FormEvent) => {
    e.preventDefault();
    const p = Number(preco.replace(',', '.'));
    if (!nome.trim()) return setErro('Escreva o nome do produto.'); // RN-09
    if (comVariacoes) {
      const usadas = linhas.filter((l) => l.cor.trim() || l.tamanho.trim() || l.voltagem.trim() || l.preco.trim());
      if (usadas.length === 0) return setErro('Preencha ao menos uma variação.');
      const variacoes: VariacaoNova[] = [];
      for (const l of usadas) {
        const pv = Number(l.preco.replace(/\./g, '').replace(',', '.'));
        if (!l.cor.trim() && !l.tamanho.trim() && !l.voltagem.trim()) return setErro('Cada variação precisa de cor, tamanho ou voltagem.');
        if (isNaN(pv) || pv <= 0 || Math.round(pv * 100) / 100 !== pv) return setErro('Confira o preço de cada variação (ex.: 189,90).');
        variacoes.push({ cor: l.cor, tamanho: l.tamanho, voltagem: l.voltagem, preco: pv, estoqueInicial: parseInt(l.estoque, 10) || 0 });
      }
      props.onAdicionarProduto(nome.trim(), categoria, variacoes[0].preco, 0, foto, variacoes);
      setLinhas([linhaVazia]);
      setComVariacoes(false);
      setFoto(undefined);
      setNome('');
      setErro(null);
      return;
    }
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
                O estoque pode ficar negativo: a venda não é barrada quando falta produto, para o vendedor não perder o cliente.
              </p>
            </div>
          </div>
        )}

        <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200 bg-white">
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
                      {variado(prod) ? (
                        <span className="text-slate-600">
                          a partir de <span className="font-bold text-slate-900 tabular-nums">{formatarMoeda(prod.preco)}</span>
                          {' · '}
                          {plural(prod.variacoes.filter((v) => v.ativo).length, 'variação', 'variações')}
                        </span>
                      ) : editandoId === prod.id ? (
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

                {variado(prod) && (
                  <ul className="mt-3 flex flex-wrap gap-1.5">
                    {prod.variacoes
                      .filter((v) => v.ativo)
                      .map((v) => (
                        <li
                          key={v.id}
                          className={`rounded-full px-2.5 py-1 text-xs font-medium tabular-nums ${
                            v.estoque > 0 ? 'bg-slate-100 text-slate-700' : 'bg-red-50 text-red-700'
                          }`}
                        >
                          {v.descricao}: {v.estoque > 0 ? v.estoque : v.estoque < 0 ? `faltam ${-v.estoque}` : 'acabou'}
                        </li>
                      ))}
                  </ul>
                )}

                <div className="mt-3 flex flex-wrap gap-2">
                  {prod.ativo && (
                    <button
                      type="button"
                      onClick={() => setEditorId(prod.id)}
                      className="btn-tactile inline-flex items-center gap-1 rounded-lg border border-emerald-600 px-3 py-1.5 text-sm font-semibold text-emerald-700 hover:bg-emerald-50"
                    >
                      <Layers className="h-4 w-4" /> {variado(prod) ? 'Variações e estoque' : 'Cor, tamanho, voltagem'}
                    </button>
                  )}
                  {prod.ativo && !variado(prod) && (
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

      <form onSubmit={salvar} className="h-fit space-y-4 rounded-xl border border-slate-200 bg-white p-5">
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

        <label className="flex items-center gap-2 text-sm font-medium text-slate-700">
          <input type="checkbox" checked={comVariacoes} onChange={(e) => { setComVariacoes(e.target.checked); setErro(null); }} className="h-4 w-4 accent-emerald-600" />
          Tem cor, tamanho ou voltagem
        </label>

        {comVariacoes ? (
          <div className="space-y-2">
            <p className="text-xs text-slate-500">Uma linha por combinação, com o preço e a quantidade dela. Deixe em branco o que não se aplica.</p>
            {linhas.map((l, i) => {
              const muda = (k: keyof typeof l) => (e: React.ChangeEvent<HTMLInputElement>) => {
                setLinhas(linhas.map((x, j) => (j === i ? { ...x, [k]: e.target.value } : x)));
                setErro(null);
              };
              const c = 'w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm focus:border-emerald-600 focus:outline-none';
              return (
                <div key={i} className="grid grid-cols-6 gap-1.5 rounded-lg bg-slate-50 p-2">
                  <input aria-label={`Cor da variação ${i + 1}`} placeholder="Cor" value={l.cor} onChange={muda('cor')} className={`${c} col-span-2`} />
                  <input aria-label={`Tamanho da variação ${i + 1}`} placeholder="Tamanho" value={l.tamanho} onChange={muda('tamanho')} className={`${c} col-span-2`} />
                  <input aria-label={`Voltagem da variação ${i + 1}`} placeholder="Volt." value={l.voltagem} onChange={muda('voltagem')} className={`${c} col-span-2`} />
                  <input aria-label={`Preço da variação ${i + 1}`} placeholder="Preço" inputMode="decimal" value={l.preco} onChange={muda('preco')} className={`${c} col-span-3 tabular-nums`} />
                  <input aria-label={`Quantidade da variação ${i + 1}`} placeholder="Qtd." inputMode="numeric" value={l.estoque} onChange={muda('estoque')} className={`${c} col-span-2 tabular-nums`} />
                  <button
                    type="button"
                    aria-label={`Remover variação ${i + 1}`}
                    disabled={linhas.length === 1}
                    onClick={() => setLinhas(linhas.filter((_, j) => j !== i))}
                    className="rounded-lg text-slate-500 hover:bg-slate-200 disabled:opacity-30"
                  >
                    ×
                  </button>
                </div>
              );
            })}
            <button
              type="button"
              onClick={() => setLinhas([...linhas, { ...linhaVazia, cor: linhas[linhas.length - 1].cor, preco: linhas[linhas.length - 1].preco }])}
              className="inline-flex items-center gap-1 text-sm font-semibold text-emerald-700 hover:underline"
            >
              <Plus className="h-4 w-4" /> Outra variação
            </button>
          </div>
        ) : (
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
        )}

        {erro && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm font-medium text-red-700">{erro}</p>}

        <button
          type="submit"
          className="btn-tactile inline-flex w-full items-center justify-center gap-2 rounded-lg bg-emerald-600 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700"
        >
          <Plus className="h-4 w-4" /> Adicionar produto
        </button>
      </form>
      {noEditor && <EditorVariacoes produto={noEditor} executar={props.onVariacao} onFechar={() => setEditorId(null)} />}
    </section>
  );
}
