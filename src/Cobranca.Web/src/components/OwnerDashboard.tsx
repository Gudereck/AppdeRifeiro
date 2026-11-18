import React, { useState } from 'react';
import {
  TrendingUp,
  AlertTriangle,
  Package,
  Users,
  Settings,
  CheckCircle2,
  Clock,
  Plus,
  Search,
  ShieldAlert,
  ArrowUpRight,
  Wrench,
  Ban,
  Receipt,
  MapPin,
} from 'lucide-react';
import {
  Cliente,
  Loja,
  Parcela,
  Produto,
  StatusAssinatura,
  Usuario,
  Venda,
} from '../types/domain';
import {
  calcularStatusVenda,
  calcularTotalVenda,
  diasDeAtrasoParcela,
  formatarDataCurta,
  formatarMoeda,
  lojaPodeCriarVendas,
  obterSaldoParcela,
  obterStatusParcela,
  parcelaEstaAtrasada,
} from '../services/calculadoraParcelas';

interface OwnerDashboardProps {
  loja: Loja;
  usuarios: Usuario[];
  produtos: Produto[];
  clientes: Cliente[];
  vendas: Venda[];
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  onAdicionarProduto: (nome: string, categoria: string, preco: number, estoque: number) => void;
  onAjustarEstoque: (produtoId: string, delta: number) => void;
  onRegistrarAvaria: (produtoId: string) => void;
  onAlternarAtivoProduto: (produtoId: string) => void;
  onAlterarPrecoProduto: (produtoId: string, novoPreco: number) => void;
  onAlternarAtivoUsuario: (usuarioId: string) => void;
  onAtualizarLoja: (parcial: Partial<Loja>) => void;
}

type AbaDono = 'cobrancas' | 'catalogo' | 'equipe' | 'regras';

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
}) => {
  const [abaAtiva, setAbaAtiva] = useState<AbaDono>('cobrancas');
  const [filtroParcelas, setFiltroParcelas] = useState<'todas' | 'atrasadas' | 'hoje' | 'parciais' | 'pagas'>('todas');
  const [busca, setBusca] = useState('');

  // Estado para novo produto
  const [novoNome, setNovoNome] = useState('');
  const [novaCategoria, setNovaCategoria] = useState('Cama & Enxoval');
  const [novoPreco, setNovoPreco] = useState('');
  const [novoEstoque, setNovoEstoque] = useState('10');
  const [erroProduto, setErroProduto] = useState<string | null>(null);

  // Edição rápida de preço (RN-17: congela nas vendas antigas)
  const [editandoPrecoId, setEditandoPrecoId] = useState<string | null>(null);
  const [precoTemp, setPrecoTemp] = useState<string>('');

  // Métricas Financeiras Consolidadas
  const todasParcelas = vendas.flatMap((v) =>
    v.parcelas.map((p) => ({
      parcela: p,
      venda: v,
      cliente: clientes.find((c) => c.id === v.clienteId)!,
      vendedor: usuarios.find((u) => u.id === v.vendedorId),
    }))
  );

  const totalVendido = vendas.reduce((acc, v) => acc + calcularTotalVenda(v), 0);
  const totalEntradas = vendas.reduce((acc, v) => acc + v.entrada, 0);
  const totalRecebidoParcelas = todasParcelas.reduce((acc, item) => acc + item.parcela.valorPago, 0);
  const totalRecebidoGeral = totalEntradas + totalRecebidoParcelas;
  const totalAReceber = todasParcelas.reduce((acc, item) => acc + obterSaldoParcela(item.parcela), 0);

  const parcelasAtrasadas = todasParcelas.filter((item) => parcelaEstaAtrasada(item.parcela, hoje));
  const totalEmAtraso = parcelasAtrasadas.reduce((acc, item) => acc + obterSaldoParcela(item.parcela), 0);

  const produtosRepor = produtos.filter((p) => p.ativo && p.estoque <= 0); // RN-12

  const parcelasFiltradas = todasParcelas.filter(({ parcela, cliente }) => {
    const status = obterStatusParcela(parcela);
    const atrasada = parcelaEstaAtrasada(parcela, hoje);
    if (filtroParcelas === 'atrasadas' && !atrasada) return false;
    if (filtroParcelas === 'hoje' && (parcela.vencimento !== hoje || status === 'Paga')) return false;
    if (filtroParcelas === 'parciais' && status !== 'Parcial') return false;
    if (filtroParcelas === 'pagas' && status !== 'Paga') return false;
    if (busca.trim()) {
      const termo = busca.toLowerCase();
      return (
        cliente?.nome.toLowerCase().includes(termo) ||
        cliente?.endereco.toLowerCase().includes(termo)
      );
    }
    return true;
  });

  const salvarNovoProduto = (e: React.FormEvent) => {
    e.preventDefault();
    const precoNum = Number(novoPreco.replace(',', '.'));
    const estoqueNum = parseInt(novoEstoque, 10);
    if (!novoNome.trim()) {
      setErroProduto('RN-09: O nome do produto é obrigatório.');
      return;
    }
    if (isNaN(precoNum) || precoNum <= 0) {
      setErroProduto('RN-09: O preço deve ser maior que zero.');
      return;
    }
    if (Math.round(precoNum * 100) / 100 !== precoNum) {
      setErroProduto('RN-21: O preço tem no máximo 2 casas decimais.');
      return;
    }
    onAdicionarProduto(novoNome.trim(), novaCategoria, precoNum, isNaN(estoqueNum) ? 0 : estoqueNum);
    setNovoNome('');
    setNovoPreco('');
    setNovoEstoque('10');
    setErroProduto(null);
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Banner de Status da Assinatura se Atrasada ou Cancelada (RN-04 e RN-05) */}
      {!lojaPodeCriarVendas(loja) && (
        <div className="animate-emil-enter rounded-2xl bg-red-950 text-white p-4 shadow-elevated flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
          <div className="flex items-start gap-3">
            <ShieldAlert className="w-6 h-6 text-red-400 shrink-0 mt-0.5" />
            <div>
              <p className="text-sm font-bold">
                Assinatura da Loja: {loja.statusAssinatura.toUpperCase()} — Novas Vendas Bloqueadas (RN-04)
              </p>
              <p className="text-xs text-red-200 mt-0.5">
                {loja.statusAssinatura === 'Cancelada'
                  ? 'RN-05: Assinatura cancelada bloqueia também o login de usuários.'
                  : 'RN-04: Vendedores podem cobrar parcelas existentes, mas o sistema bloqueia novas vendas até regularização.'}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => onAtualizarLoja({ statusAssinatura: 'Ativa' })}
            className="btn-tactile shrink-0 rounded-xl bg-white px-4 py-2 text-xs font-bold text-slate-900 hover:bg-red-50"
          >
            Reativar Assinatura Agora
          </button>
        </div>
      )}

      {/* KPIs Executivos com números tabulares */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <div className="surface-card rounded-2xl p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-400">
              Total Já Recebido
            </span>
            <span className="inline-flex h-8 w-8 items-center justify-center rounded-xl bg-emerald-50 text-emerald-600">
              <TrendingUp className="w-4 h-4" />
            </span>
          </div>
          <p className="mt-2 text-2xl font-extrabold text-slate-900 tabular-nums font-mono">
            {formatarMoeda(totalRecebidoGeral)}
          </p>
          <p className="mt-1 text-xs text-slate-500 tabular-nums">
            De {formatarMoeda(totalVendido)} em vendas totais (RN-18)
          </p>
        </div>

        <div className="surface-card rounded-2xl p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-400">
              Carteira a Receber
            </span>
            <span className="inline-flex h-8 w-8 items-center justify-center rounded-xl bg-blue-50 text-blue-600">
              <Receipt className="w-4 h-4" />
            </span>
          </div>
          <p className="mt-2 text-2xl font-extrabold text-slate-900 tabular-nums font-mono">
            {formatarMoeda(totalAReceber)}
          </p>
          <p className="mt-1 text-xs text-slate-500 tabular-nums">
            Distribuído em {todasParcelas.filter((p) => obterSaldoParcela(p.parcela) > 0).length} parcelas abertas/parciais
          </p>
        </div>

        <div className="surface-card rounded-2xl p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-red-600/80">
              Em Atraso (RN-28)
            </span>
            <span className="inline-flex h-8 w-8 items-center justify-center rounded-xl bg-red-50 text-red-600">
              <Clock className="w-4 h-4" />
            </span>
          </div>
          <p className="mt-2 text-2xl font-extrabold text-red-600 tabular-nums font-mono">
            {formatarMoeda(totalEmAtraso)}
          </p>
          <p className="mt-1 text-xs text-slate-500 tabular-nums">
            {parcelasAtrasadas.length} parcela(s) vencidas antes de {formatarDataCurta(hoje)}
          </p>
        </div>

        <div className="surface-card rounded-2xl p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-amber-700/80">
              Alerta de Estoque (RN-12)
            </span>
            <span className="inline-flex h-8 w-8 items-center justify-center rounded-xl bg-amber-50 text-amber-600">
              <Package className="w-4 h-4" />
            </span>
          </div>
          <p className="mt-2 text-2xl font-extrabold text-slate-900 tabular-nums font-mono">
            {produtosRepor.length} {produtosRepor.length === 1 ? 'item' : 'itens'}
          </p>
          <p className="mt-1 text-xs text-slate-500">
            {produtosRepor.length > 0
              ? 'Com estoque ≤ 0 (inclui vendas na rua offline)'
              : 'Todo o catálogo abastecido'}
          </p>
        </div>
      </div>

      {/* Sub-navegação do Painel do Dono */}
      <div className="flex flex-wrap items-center justify-between gap-4 border-b border-slate-200/80 pb-3">
        <div className="flex flex-wrap items-center gap-1.5">
          {[
            { id: 'cobrancas', label: 'Cobranças & Parcelas', icon: Receipt, badge: parcelasAtrasadas.length },
            { id: 'catalogo', label: 'Catálogo & Estoque (RN-12)', icon: Package, badge: produtosRepor.length },
            { id: 'equipe', label: 'Vendedores & Rotas (RN-35)', icon: Users },
            { id: 'regras', label: 'Assinatura & Regras da Loja', icon: Settings },
          ].map((tab) => {
            const Icon = tab.icon;
            const ativo = abaAtiva === tab.id;
            return (
              <button
                key={tab.id}
                type="button"
                onClick={() => setAbaAtiva(tab.id as AbaDono)}
                className={`btn-tactile inline-flex items-center gap-2 rounded-xl px-4 py-2.5 text-xs font-bold transition-all ${
                  ativo
                    ? 'bg-slate-900 text-white shadow-sm'
                    : 'bg-white text-slate-600 hover:bg-slate-100 ring-1 ring-slate-200/70'
                }`}
              >
                <Icon className="w-4 h-4" />
                {tab.label}
                {typeof tab.badge === 'number' && tab.badge > 0 && (
                  <span
                    className={`rounded-full px-1.5 py-0.5 text-[10px] font-extrabold tabular-nums ${
                      ativo ? 'bg-emerald-500 text-slate-950' : 'bg-red-100 text-red-700'
                    }`}
                  >
                    {tab.badge}
                  </span>
                )}
              </button>
            );
          })}
        </div>

        <div className="text-xs text-slate-500 tabular-nums">
          Loja ID (Filtro Global RN-02):{' '}
          <code className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] text-slate-700">
            {loja.id.slice(0, 8)}...
          </code>
        </div>
      </div>

      {/* ABA 1: COBRANÇAS & PARCELAS */}
      {abaAtiva === 'cobrancas' && (
        <div className="animate-emil-enter space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-1.5">
              {[
                { id: 'todas', label: 'Todas as Parcelas' },
                { id: 'atrasadas', label: `Atrasadas (${parcelasAtrasadas.length})` },
                { id: 'hoje', label: 'Vencem Hoje' },
                { id: 'parciais', label: 'Pagas Parcialmente (RN-27)' },
                { id: 'pagas', label: 'Quitadas' },
              ].map((f) => (
                <button
                  key={f.id}
                  type="button"
                  onClick={() => setFiltroParcelas(f.id as typeof filtroParcelas)}
                  className={`btn-tactile rounded-lg px-3 py-1.5 text-xs font-semibold ${
                    filtroParcelas === f.id
                      ? 'bg-emerald-600 text-white'
                      : 'bg-white text-slate-600 ring-1 ring-slate-200 hover:bg-slate-50'
                  }`}
                >
                  {f.label}
                </button>
              ))}
            </div>

            <div className="relative w-full sm:w-72">
              <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={busca}
                onChange={(e) => setBusca(e.target.value)}
                placeholder="Buscar cliente ou endereço..."
                className="w-full rounded-xl bg-white pl-9 pr-3.5 py-2 text-xs text-slate-800 ring-1 ring-slate-200 focus:outline-none focus:ring-2 focus:ring-emerald-600"
              />
            </div>
          </div>

          <div className="surface-card rounded-2xl overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse">
                <thead>
                  <tr className="border-b border-slate-100 bg-slate-50/70 text-[11px] font-bold uppercase tracking-wider text-slate-400">
                    <th className="py-3.5 px-4">Cliente & Endereço</th>
                    <th className="py-3.5 px-4">Vendedor (RN-16)</th>
                    <th className="py-3.5 px-4">Parcela & Frequência</th>
                    <th className="py-3.5 px-4">Vencimento</th>
                    <th className="py-3.5 px-4 text-right">Valor / Pago</th>
                    <th className="py-3.5 px-4 text-right">Saldo (RN-26)</th>
                    <th className="py-3.5 px-4">Status (RN-27/28)</th>
                    <th className="py-3.5 px-4 text-right">Ação</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 text-xs">
                  {parcelasFiltradas.map(({ parcela, venda, cliente, vendedor }) => {
                    const status = obterStatusParcela(parcela);
                    const saldo = obterSaldoParcela(parcela);
                    const diasAtraso = diasDeAtrasoParcela(parcela, hoje);
                    const statusVenda = calcularStatusVenda(venda);

                    return (
                      <tr key={parcela.id} className="hover:bg-slate-50/80 transition-colors">
                        <td className="py-3.5 px-4">
                          <p className="font-bold text-slate-900">{cliente?.nome}</p>
                          <p className="text-[11px] text-slate-500">{cliente?.endereco}</p>
                        </td>
                        <td className="py-3.5 px-4">
                          <span className="font-medium text-slate-700">{vendedor?.nome}</span>
                        </td>
                        <td className="py-3.5 px-4 tabular-nums">
                          <span className="font-bold text-slate-800">
                            #{parcela.numero}/{venda.parcelas.length}
                          </span>{' '}
                          <span className="text-slate-400">({venda.frequencia})</span>
                          {statusVenda === 'Quitada' && (
                            <span className="ml-1.5 inline-flex items-center rounded bg-emerald-50 px-1.5 py-0.5 text-[10px] font-bold text-emerald-700">
                              Venda Quitada
                            </span>
                          )}
                        </td>
                        <td className="py-3.5 px-4 tabular-nums font-mono text-slate-700">
                          {formatarDataCurta(parcela.vencimento)}
                          {parcela.vencimento === hoje && saldo > 0 && (
                            <span className="ml-1.5 rounded bg-blue-50 px-1.5 py-0.5 font-sans text-[10px] font-bold text-blue-700">
                              Hoje
                            </span>
                          )}
                        </td>
                        <td className="py-3.5 px-4 text-right tabular-nums font-mono">
                          <span className="font-semibold text-slate-800">{formatarMoeda(parcela.valor)}</span>
                          {parcela.valorPago > 0 && (
                            <span className="block text-[11px] text-emerald-600">
                              Pago: {formatarMoeda(parcela.valorPago)}
                            </span>
                          )}
                        </td>
                        <td className="py-3.5 px-4 text-right tabular-nums font-mono font-bold text-slate-900">
                          {formatarMoeda(saldo)}
                        </td>
                        <td className="py-3.5 px-4">
                          <div className="flex flex-wrap items-center gap-1.5">
                            {status === 'Paga' && (
                              <span className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2.5 py-0.5 text-[11px] font-bold text-emerald-700">
                                <span className="h-1.5 w-1.5 rounded-full bg-emerald-500" />
                                Paga
                              </span>
                            )}
                            {status === 'Parcial' && (
                              <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2.5 py-0.5 text-[11px] font-bold text-amber-800">
                                <span className="h-1.5 w-1.5 rounded-full bg-amber-500" />
                                Parcial
                              </span>
                            )}
                            {status === 'Aberta' && (
                              <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-0.5 text-[11px] font-semibold text-slate-700">
                                <span className="h-1.5 w-1.5 rounded-full bg-slate-400" />
                                Aberta
                              </span>
                            )}
                            {diasAtraso > 0 && (
                              <span className="inline-flex items-center gap-1 rounded-full bg-red-50 px-2 py-0.5 text-[11px] font-bold text-red-700 tabular-nums">
                                <span className="h-1.5 w-1.5 rounded-full bg-red-500 animate-pulse" />
                                +{diasAtraso}d atraso
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="py-3.5 px-4 text-right">
                          {saldo > 0 ? (
                            <button
                              type="button"
                              onClick={() => onAbrirPagamento(parcela, venda, cliente)}
                              className="btn-tactile inline-flex items-center gap-1 rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-emerald-700"
                            >
                              Receber
                              <ArrowUpRight className="w-3.5 h-3.5" />
                            </button>
                          ) : (
                            <span className="inline-flex items-center gap-1 text-emerald-600 font-semibold">
                              <CheckCircle2 className="w-4 h-4" />
                              Liquidada
                            </span>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {/* ABA 2: CATÁLOGO & ESTOQUE (RN-09 a RN-13, RN-48) */}
      {abaAtiva === 'catalogo' && (
        <div className="animate-emil-enter grid grid-cols-1 lg:grid-cols-3 gap-6">
          <div className="lg:col-span-2 space-y-4">
            {produtosRepor.length > 0 && (
              <div className="rounded-2xl bg-amber-50 p-4 ring-1 ring-amber-200/80 flex items-start gap-3">
                <AlertTriangle className="w-5 h-5 text-amber-600 shrink-0 mt-0.5" />
                <div className="text-xs text-amber-900">
                  <p className="font-bold">
                    RN-12: {produtosRepor.length} produto(s) precisam de reposição imediata (Estoque ≤ 0)
                  </p>
                  <p className="mt-0.5 text-amber-800">
                    Como os vendedores vendem offline de porta em porta, o estoque nunca trava a venda na rua e pode ficar negativo para alertar o dono a repor o depósito.
                  </p>
                </div>
              </div>
            )}

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              {produtos.map((prod) => {
                const precisaRepor = prod.estoque <= 0;
                return (
                  <div
                    key={prod.id}
                    className={`surface-card rounded-2xl p-5 flex flex-col justify-between ${
                      !prod.ativo ? 'opacity-60 bg-slate-50' : ''
                    }`}
                  >
                    <div>
                      <div className="flex items-start justify-between gap-2">
                        <span className="rounded-md bg-slate-100 px-2 py-0.5 text-[10px] font-bold uppercase tracking-wider text-slate-600">
                          {prod.categoria}
                        </span>
                        <div className="flex items-center gap-1.5">
                          {precisaRepor && prod.ativo && (
                            <span className="rounded-full bg-red-50 px-2.5 py-0.5 text-[11px] font-bold text-red-700 ring-1 ring-red-200">
                              Repor Estoque (RN-12)
                            </span>
                          )}
                          {!prod.ativo && (
                            <span className="rounded-full bg-slate-200 px-2.5 py-0.5 text-[11px] font-bold text-slate-700">
                              Desativado (RN-13)
                            </span>
                          )}
                        </div>
                      </div>

                      <h4 className="mt-2.5 text-sm font-bold text-slate-900">{prod.nome}</h4>

                      {/* Preço e edição com congelamento em vendas existentes (RN-17) */}
                      <div className="mt-2 flex items-baseline justify-between">
                        {editandoPrecoId === prod.id ? (
                          <div className="flex items-center gap-2">
                            <input
                              type="number"
                              step="0.01"
                              value={precoTemp}
                              onChange={(e) => setPrecoTemp(e.target.value)}
                              className="w-28 rounded-lg px-2.5 py-1 text-sm font-mono font-bold ring-2 ring-emerald-600 focus:outline-none"
                            />
                            <button
                              type="button"
                              onClick={() => {
                                const val = Number(precoTemp);
                                if (val > 0) onAlterarPrecoProduto(prod.id, Math.round(val * 100) / 100);
                                setEditandoPrecoId(null);
                              }}
                              className="rounded-lg bg-emerald-600 px-2.5 py-1 text-xs font-bold text-white"
                            >
                              Salvar
                            </button>
                          </div>
                        ) : (
                          <div className="flex items-center gap-2">
                            <span className="text-xl font-extrabold text-slate-900 font-mono tabular-nums">
                              {formatarMoeda(prod.preco)}
                            </span>
                            <button
                              type="button"
                              onClick={() => {
                                setEditandoPrecoId(prod.id);
                                setPrecoTemp(prod.preco.toFixed(2));
                              }}
                              className="text-[11px] font-semibold text-emerald-700 hover:underline"
                            >
                              Alterar preço
                            </button>
                          </div>
                        )}
                      </div>

                      {/* Indicadores de Estoque e Avarias (RN-11, RN-12, RN-48) */}
                      <div className="mt-4 grid grid-cols-2 gap-2 rounded-xl bg-slate-50 p-3 text-xs ring-1 ring-slate-200/60">
                        <div>
                          <span className="text-[11px] text-slate-400 block">Disponível</span>
                          <span
                            className={`font-mono text-sm font-extrabold tabular-nums ${
                              prod.estoque < 0
                                ? 'text-red-600'
                                : prod.estoque === 0
                                ? 'text-amber-600'
                                : 'text-slate-900'
                            }`}
                          >
                            {prod.estoque} un.
                          </span>
                        </div>
                        <div>
                          <span className="text-[11px] text-slate-400 block">Avariados (RN-48)</span>
                          <span className="font-mono text-sm font-bold text-slate-700 tabular-nums">
                            {prod.quantidadeAvariada} un.
                          </span>
                        </div>
                      </div>
                    </div>

                    <div className="mt-4 pt-3 border-t border-slate-100 flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-1.5">
                        <button
                          type="button"
                          onClick={() => onAjustarEstoque(prod.id, 5)}
                          className="btn-tactile rounded-lg bg-emerald-50 px-2.5 py-1.5 text-xs font-bold text-emerald-700 hover:bg-emerald-100 tabular-nums"
                        >
                          +5 Estoque
                        </button>
                        <button
                          type="button"
                          onClick={() => onRegistrarAvaria(prod.id)}
                          className="btn-tactile inline-flex items-center gap-1 rounded-lg bg-amber-50 px-2.5 py-1.5 text-xs font-semibold text-amber-800 hover:bg-amber-100"
                          title="RN-48: Marcar 1 unidade como avariada"
                        >
                          <Wrench className="w-3.5 h-3.5" />
                          +1 Avaria
                        </button>
                      </div>

                      <button
                        type="button"
                        onClick={() => onAlternarAtivoProduto(prod.id)}
                        className="btn-tactile inline-flex items-center gap-1 rounded-lg px-2.5 py-1.5 text-xs font-semibold text-slate-500 hover:bg-slate-100 hover:text-slate-800"
                        title="RN-13: Produto com vendas não é excluído, apenas desativado"
                      >
                        <Ban className="w-3.5 h-3.5" />
                        {prod.ativo ? 'Desativar' : 'Reativar'}
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>

          {/* Formulário Novo Produto (RN-09, RN-21) */}
          <div className="surface-card rounded-2xl p-6 h-fit space-y-4">
            <div>
              <h3 className="text-base font-bold text-slate-900">Cadastrar Produto no Catálogo</h3>
              <p className="text-xs text-slate-500 mt-0.5">
                O catálogo pertence à loja (RN-10). Preços alterados no futuro não afetam vendas já feitas (RN-17).
              </p>
            </div>

            <form onSubmit={salvarNovoProduto} className="space-y-3.5">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">
                  Nome do Produto (RN-09)
                </label>
                <input
                  type="text"
                  value={novoNome}
                  onChange={(e) => setNovoNome(e.target.value)}
                  placeholder="Ex: Jogo de Cama Queen 400 Fios"
                  className="w-full rounded-xl px-3.5 py-2.5 text-xs ring-1 ring-slate-200 focus:outline-none focus:ring-2 focus:ring-emerald-600"
                />
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Categoria</label>
                <select
                  value={novaCategoria}
                  onChange={(e) => setNovaCategoria(e.target.value)}
                  className="w-full rounded-xl px-3.5 py-2.5 text-xs ring-1 ring-slate-200 bg-white focus:outline-none focus:ring-2 focus:ring-emerald-600"
                >
                  <option value="Cama & Enxoval">Cama & Enxoval</option>
                  <option value="Cozinha">Cozinha</option>
                  <option value="Banho">Banho</option>
                  <option value="Mesa Posta">Mesa Posta</option>
                  <option value="Eletroportáteis">Eletroportáteis</option>
                </select>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Preço R$ (RN-21)
                  </label>
                  <input
                    type="number"
                    step="0.01"
                    value={novoPreco}
                    onChange={(e) => setNovoPreco(e.target.value)}
                    placeholder="189.90"
                    className="w-full rounded-xl px-3.5 py-2.5 text-xs font-mono tabular-nums ring-1 ring-slate-200 focus:outline-none focus:ring-2 focus:ring-emerald-600"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Estoque Inicial
                  </label>
                  <input
                    type="number"
                    value={novoEstoque}
                    onChange={(e) => setNovoEstoque(e.target.value)}
                    className="w-full rounded-xl px-3.5 py-2.5 text-xs font-mono tabular-nums ring-1 ring-slate-200 focus:outline-none focus:ring-2 focus:ring-emerald-600"
                  />
                </div>
              </div>

              {erroProduto && (
                <p className="text-xs font-semibold text-red-600 bg-red-50 p-2.5 rounded-xl ring-1 ring-red-200">
                  {erroProduto}
                </p>
              )}

              <button
                type="submit"
                className="btn-tactile w-full inline-flex items-center justify-center gap-2 rounded-xl bg-slate-900 py-3 text-xs font-bold text-white hover:bg-slate-800"
              >
                <Plus className="w-4 h-4" />
                Adicionar ao Catálogo
              </button>
            </form>
          </div>
        </div>
      )}

      {/* ABA 3: EQUIPE DE VENDEDORES & ROTAS (RN-07, RN-16, RN-35) */}
      {abaAtiva === 'equipe' && (
        <div className="animate-emil-enter grid grid-cols-1 md:grid-cols-3 gap-4">
          {usuarios
            .filter((u) => u.perfil === 'Vendedor')
            .map((vendedor) => {
              const clientesVendedor = clientes.filter((c) => c.vendedorId === vendedor.id);
              const vendasVendedor = vendas.filter((v) => v.vendedorId === vendedor.id);
              const recebidoVendedor = vendasVendedor
                .flatMap((v) => v.parcelas)
                .reduce((acc, p) => acc + p.valorPago, 0);

              return (
                <div
                  key={vendedor.id}
                  className={`surface-card rounded-2xl p-5 flex flex-col justify-between ${
                    !vendedor.ativo ? 'opacity-65 bg-slate-50' : ''
                  }`}
                >
                  <div>
                    <div className="flex items-center justify-between">
                      <span
                        className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-[11px] font-bold ${
                          vendedor.ativo
                            ? 'bg-emerald-50 text-emerald-700'
                            : 'bg-slate-200 text-slate-700'
                        }`}
                      >
                        <span
                          className={`h-1.5 w-1.5 rounded-full ${
                            vendedor.ativo ? 'bg-emerald-500' : 'bg-slate-500'
                          }`}
                        />
                        {vendedor.ativo ? 'Ativo em Campo' : 'Desativado (RN-07)'}
                      </span>
                      <span className="text-xs font-mono text-slate-400 tabular-nums">
                        {vendedor.inicioExpediente} – {vendedor.fimExpediente}
                      </span>
                    </div>

                    <h4 className="mt-3 text-base font-bold text-slate-900">{vendedor.nome}</h4>
                    <p className="text-xs text-slate-500">{vendedor.email}</p>

                    <div className="mt-3 flex items-start gap-2 rounded-xl bg-slate-50 p-3 text-xs text-slate-600 ring-1 ring-slate-200/60">
                      <MapPin className="w-4 h-4 text-emerald-600 shrink-0 mt-0.5" />
                      <div>
                        <span className="font-semibold text-slate-800 block">
                          Ponto de Partida (RN-35)
                        </span>
                        <span>{vendedor.partidaEndereco || 'Não configurado'}</span>
                      </div>
                    </div>

                    <div className="mt-4 grid grid-cols-2 gap-3 text-xs">
                      <div className="rounded-xl bg-slate-50 p-3 ring-1 ring-slate-200/60">
                        <span className="text-slate-400 block">Carteira (RN-16)</span>
                        <span className="text-base font-extrabold text-slate-900 tabular-nums font-mono">
                          {clientesVendedor.length} clientes
                        </span>
                      </div>
                      <div className="rounded-xl bg-slate-50 p-3 ring-1 ring-slate-200/60">
                        <span className="text-slate-400 block">Cobrado</span>
                        <span className="text-base font-extrabold text-emerald-700 tabular-nums font-mono">
                          {formatarMoeda(recebidoVendedor)}
                        </span>
                      </div>
                    </div>
                  </div>

                  <div className="mt-5 pt-3 border-t border-slate-100 flex items-center justify-between">
                    <span className="text-[11px] text-slate-400">
                      RN-07: Histórico sempre preservado
                    </span>
                    <button
                      type="button"
                      onClick={() => onAlternarAtivoUsuario(vendedor.id)}
                      className="btn-tactile rounded-lg bg-slate-100 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-200"
                    >
                      {vendedor.ativo ? 'Desativar Acesso' : 'Reativar Vendedor'}
                    </button>
                  </div>
                </div>
              );
            })}
        </div>
      )}

      {/* ABA 4: REGRAS DA LOJA & ASSINATURA (RN-03 a RN-05, RN-29 a RN-31, RN-36) */}
      {abaAtiva === 'regras' && (
        <div className="animate-emil-enter grid grid-cols-1 md:grid-cols-2 gap-6">
          <div className="surface-card rounded-2xl p-6 space-y-4">
            <h3 className="text-base font-bold text-slate-900">
              Status da Assinatura SaaS da Loja (RN-03 a RN-05)
            </h3>
            <p className="text-xs text-slate-500">
              Teste o comportamento das regras de bloqueio alterando o status da assinatura da loja em tempo real:
            </p>
            <div className="grid grid-cols-2 gap-2.5">
              {(['EmTeste', 'Ativa', 'Atrasada', 'Cancelada'] as StatusAssinatura[]).map((st) => (
                <button
                  key={st}
                  type="button"
                  onClick={() => onAtualizarLoja({ statusAssinatura: st })}
                  className={`btn-tactile rounded-xl p-3.5 text-left ring-1 transition-all ${
                    loja.statusAssinatura === st
                      ? 'bg-slate-900 text-white ring-slate-900 shadow-sm'
                      : 'bg-white text-slate-700 ring-slate-200 hover:bg-slate-50'
                  }`}
                >
                  <span className="block text-xs font-extrabold">{st}</span>
                  <span
                    className={`mt-1 block text-[11px] ${
                      loja.statusAssinatura === st ? 'text-slate-300' : 'text-slate-400'
                    }`}
                  >
                    {st === 'EmTeste' || st === 'Ativa'
                      ? 'Cria vendas e permite login'
                      : st === 'Atrasada'
                      ? 'RN-04: Bloqueia novas vendas'
                      : 'RN-05: Bloqueia login e vendas'}
                  </span>
                </button>
              ))}
            </div>
          </div>

          <div className="surface-card rounded-2xl p-6 space-y-5">
            <div className="flex items-center justify-between">
              <div>
                <h3 className="text-base font-bold text-slate-900">
                  Multa, Juros (RN-29 a RN-31) e Rota (RN-36)
                </h3>
                <p className="text-xs text-slate-500">
                  Por padrão vêm desligados na criação da loja.
                </p>
              </div>
              <button
                type="button"
                onClick={() =>
                  onAtualizarLoja({ multaEJurosAtivos: !loja.multaEJurosAtivos })
                }
                className={`btn-tactile rounded-full px-3.5 py-1.5 text-xs font-bold ${
                  loja.multaEJurosAtivos
                    ? 'bg-emerald-600 text-white'
                    : 'bg-slate-200 text-slate-700'
                }`}
              >
                {loja.multaEJurosAtivos ? 'Multa/Juros Ativos' : 'Multa/Juros Desligados'}
              </button>
            </div>

            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-[11px] font-semibold text-slate-600 mb-1">
                  Multa Fixa (%)
                </label>
                <input
                  type="number"
                  step="0.5"
                  value={loja.percentualMulta}
                  onChange={(e) =>
                    onAtualizarLoja({ percentualMulta: Number(e.target.value) || 0 })
                  }
                  className="w-full rounded-xl px-3 py-2 text-xs font-mono tabular-nums ring-1 ring-slate-200"
                />
              </div>
              <div>
                <label className="block text-[11px] font-semibold text-slate-600 mb-1">
                  Juros Mensal (%)
                </label>
                <input
                  type="number"
                  step="0.5"
                  value={loja.percentualJurosMensal}
                  onChange={(e) =>
                    onAtualizarLoja({ percentualJurosMensal: Number(e.target.value) || 0 })
                  }
                  className="w-full rounded-xl px-3 py-2 text-xs font-mono tabular-nums ring-1 ring-slate-200"
                />
              </div>
              <div>
                <label className="block text-[11px] font-semibold text-slate-600 mb-1">
                  Minutos / Visita (RN-36)
                </label>
                <input
                  type="number"
                  value={loja.minutosPorVisita}
                  onChange={(e) =>
                    onAtualizarLoja({
                      minutosPorVisita: Math.max(5, Number(e.target.value) || 10),
                    })
                  }
                  className="w-full rounded-xl px-3 py-2 text-xs font-mono tabular-nums ring-1 ring-slate-200"
                />
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
