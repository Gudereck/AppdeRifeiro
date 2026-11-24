import React, { useCallback, useMemo, useState } from 'react';
import { CheckCircle2, Clock, ExternalLink, ImageOff, MapPinOff, Navigation, Package, Phone, Plus, Route, Search, ShoppingBag, UserPlus, Users } from 'lucide-react';
import { Cliente, Loja, Parcela, Produto, Usuario, Venda } from '../types/domain';
import { formatarDataCurta, formatarMoeda, obterSaldoParcela, parcelaEstaAtrasada } from '../services/calculadoraParcelas';
import { cobrancasDoDia, CobrancaDoCliente, linkGoogleMaps, montarRota } from '../services/rota';
import { dataPorExtenso, plural, quandoRelativo } from '../services/datas';
import { MapaRota } from './MapaRota';
import { SimboloVertize } from './Logo';
import { BotaoSair } from './OwnerDashboard';
import { NovaVenda } from './NovaVenda';
import { ClienteNovo, NovoCliente } from './NovoCliente';
import type { AvisoEstoque, NovaVenda as PedidoVenda } from '../services/dados';

interface VendedorAppProps {
  vendedor: Usuario;
  loja: Loja;
  clientes: Cliente[]; // só os dele (RN-16)
  vendas: Venda[];     // só as dos clientes dele
  produtos: Produto[]; // catálogo e estoque da loja (o mesmo para todos)
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  /** Lança erro se a API recusar; devolve os avisos de estoque. */
  onCriarVenda: (venda: PedidoVenda & { id: string }) => Promise<AvisoEstoque[]>;
  /** Devolve a mensagem de erro, ou null se cadastrou. */
  onCriarCliente: (cliente: ClienteNovo) => Promise<string | null>;
  onSair: () => void;
}

type Aba = 'rota' | 'clientes' | 'estoque';

export const VendedorApp: React.FC<VendedorAppProps> = ({
  vendedor, loja, clientes, vendas, produtos, hoje, onAbrirPagamento, onCriarVenda, onCriarCliente, onSair,
}) => {
  const [aba, setAba] = useState<Aba>('rota');
  // Janela aberta: nova venda (para um cliente já escolhido ou não) ou novo cliente.
  const [janela, setJanela] = useState<{ tipo: 'venda'; clienteId?: string } | { tipo: 'cliente' } | null>(null);
  const fechar = useCallback(() => setJanela(null), []);
  const [destaque, setDestaque] = useState<string | null>(null);

  // A rota é montada uma vez por dia e fica fixa (RN-38); o que muda é quem já pagou.
  const [rota] = useState(() => montarRota(vendedor, loja, clientes, vendas, hoje));

  const devidoAgora = useMemo(() => {
    const m = new Map<string, CobrancaDoCliente>();
    cobrancasDoDia(clientes, vendas, hoje).forEach((c) => m.set(c.cliente.id, c));
    return m;
  }, [clientes, vendas, hoje]);

  const concluidos = useMemo(
    () => new Set(rota.paradas.filter((p) => !devidoAgora.has(p.cliente.id)).map((p) => p.cliente.id)),
    [rota, devidoAgora],
  );
  const faltam = rota.paradas.filter((p) => !concluidos.has(p.cliente.id));
  const aCobrar = faltam.reduce((s, p) => s + (devidoAgora.get(p.cliente.id)?.totalDevido ?? 0), 0);
  const linkMapa = linkGoogleMaps(rota);

  const receber = (c: CobrancaDoCliente | undefined) => {
    const primeira = c?.parcelas[0];
    if (c && primeira) onAbrirPagamento(primeira.parcela, primeira.venda, c.cliente);
  };

  const selecionar = useCallback((id: string) => {
    setDestaque(id);
    document.getElementById(`parada-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }, []);

  return (
    <div className="min-h-screen bg-slate-50 pb-20 md:pb-0">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3 sm:px-6">
          <div className="flex min-w-0 items-center gap-2.5">
            <SimboloVertize tamanho={30} className="shrink-0" />
            <div className="min-w-0">
            <p className="truncate text-sm text-slate-600 first-letter:uppercase">{dataPorExtenso(hoje)}</p>
            <h1 className="truncate text-lg font-bold text-slate-900">Olá, {vendedor.nome.split(' ')[0]}</h1>
            </div>
          </div>
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setJanela({ tipo: 'venda' })}
              className="btn-tactile hidden items-center gap-2 rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700 md:inline-flex"
            >
              <ShoppingBag className="h-4 w-4" /> Nova venda
            </button>
            <BotaoSair nome={loja.nome} onSair={onSair} />
          </div>
        </div>
        <nav className="mx-auto hidden max-w-6xl gap-1 px-4 md:flex">
          <AbaBotao ativa={aba === 'rota'} onClick={() => setAba('rota')} icone={Route} rotulo="Rota de hoje" />
          <AbaBotao ativa={aba === 'clientes'} onClick={() => setAba('clientes')} icone={Users} rotulo="Meus clientes" />
          <AbaBotao ativa={aba === 'estoque'} onClick={() => setAba('estoque')} icone={Package} rotulo="Estoque" />
        </nav>
      </header>

      <main className="mx-auto max-w-6xl px-4 py-5 sm:px-6">
        {aba === 'rota' && (
          <section className="animate-emil-enter space-y-4">
            {/* Resumo do dia */}
            <div className="rounded-xl border border-slate-200 bg-white p-4">
              {rota.paradas.length === 0 ? (
                <p className="flex items-center gap-2 font-semibold text-slate-900">
                  <CheckCircle2 className="h-5 w-5 text-emerald-600" /> Nenhuma cobrança para hoje.
                </p>
              ) : (
                <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <p className="text-lg font-bold text-slate-900">
                      {faltam.length === 0
                        ? 'Rota concluída!'
                        : `${plural(faltam.length, 'visita', 'visitas')} · ${formatarMoeda(aCobrar)} para cobrar`}
                    </p>
                    <p className="text-sm text-slate-600 tabular-nums">
                      {rota.kmTotal.toFixed(1).replace('.', ',')} km · sai às {vendedor.inicioExpediente} · termina por volta das{' '}
                      {rota.terminaAs}
                      {concluidos.size > 0 && ` · ${concluidos.size} de ${rota.paradas.length} feitas`}
                    </p>
                  </div>
                  {linkMapa && (
                    <a
                      href={linkMapa}
                      target="_blank"
                      rel="noreferrer"
                      className="btn-tactile inline-flex items-center justify-center gap-2 rounded-lg bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700"
                    >
                      <Navigation className="h-4 w-4" /> Abrir no GPS
                    </a>
                  )}
                </div>
              )}
            </div>

            <div className="grid grid-cols-1 gap-4 lg:grid-cols-5">
              <div className="overflow-hidden rounded-xl border border-slate-200 bg-white lg:col-span-3 lg:min-h-[28rem]">
                <MapaRota rota={rota} concluidos={concluidos} onSelecionar={selecionar} />
              </div>

              <ol className="space-y-2 lg:col-span-2 lg:max-h-[36rem] lg:overflow-y-auto">
                {rota.paradas.map((p) => {
                  const feito = concluidos.has(p.cliente.id);
                  const atual = devidoAgora.get(p.cliente.id);
                  return (
                    <li
                      key={p.cliente.id}
                      id={`parada-${p.cliente.id}`}
                      className={`rounded-xl border bg-white p-3.5 transition-shadow ${
                        destaque === p.cliente.id ? 'border-emerald-600 ring-2 ring-emerald-600/20' : 'border-slate-200'
                      } ${feito ? 'opacity-60' : ''}`}
                    >
                      <div className="flex items-start gap-3">
                        <span
                          className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-sm font-bold text-white ${
                            feito ? 'bg-slate-400' : p.diasAtraso > 0 ? 'bg-red-600' : 'bg-amber-600'
                          }`}
                        >
                          {feito ? '✓' : p.ordem}
                        </span>
                        <div className="min-w-0 flex-1">
                          <div className="flex items-baseline justify-between gap-2">
                            <p className="truncate font-semibold text-slate-900">{p.cliente.nome}</p>
                            <p className="shrink-0 text-sm font-medium text-slate-600 tabular-nums">~{p.chegada}</p>
                          </div>
                          <p className="text-sm text-slate-600">
                            {p.cliente.endereco}
                            {p.cliente.bairro ? ` · ${p.cliente.bairro}` : ''}
                          </p>
                          {p.cliente.referencia && <p className="text-sm text-slate-500">Ref.: {p.cliente.referencia}</p>}

                          {feito ? (
                            <p className="mt-2 flex items-center gap-1.5 text-sm font-semibold text-emerald-700">
                              <CheckCircle2 className="h-4 w-4" /> Recebido
                            </p>
                          ) : (
                            <>
                              <div className="mt-2 flex flex-wrap items-center gap-2">
                                <span className="text-base font-bold text-slate-900 tabular-nums">
                                  {formatarMoeda(atual?.totalDevido ?? p.totalDevido)}
                                </span>
                                {p.diasAtraso > 0 ? (
                                  <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs font-semibold text-red-700">
                                    atrasado há {plural(p.diasAtraso, 'dia', 'dias')}
                                  </span>
                                ) : (
                                  <span className="rounded-full bg-amber-50 px-2 py-0.5 text-xs font-semibold text-amber-800">
                                    vence hoje
                                  </span>
                                )}
                                {(atual?.parcelas.length ?? 0) > 1 && (
                                  <span className="text-xs text-slate-600">{atual!.parcelas.length} parcelas</span>
                                )}
                              </div>
                              <div className="mt-3 flex gap-2">
                                <button
                                  type="button"
                                  onClick={() => receber(atual)}
                                  className="btn-tactile flex-1 rounded-lg bg-emerald-600 py-2 text-sm font-semibold text-white hover:bg-emerald-700"
                                >
                                  Receber
                                </button>
                                <a
                                  href={`tel:${p.cliente.telefone.replace(/\D/g, '')}`}
                                  aria-label={`Ligar para ${p.cliente.nome}`}
                                  className="btn-tactile inline-flex items-center justify-center rounded-lg border border-slate-300 px-3 text-slate-700 hover:bg-slate-50"
                                >
                                  <Phone className="h-4 w-4" />
                                </a>
                                <a
                                  href={`https://www.google.com/maps/dir/?api=1&destination=${p.cliente.latitude},${p.cliente.longitude}`}
                                  target="_blank"
                                  rel="noreferrer"
                                  aria-label={`Ir até ${p.cliente.nome}`}
                                  className="btn-tactile inline-flex items-center justify-center rounded-lg border border-slate-300 px-3 text-slate-700 hover:bg-slate-50"
                                >
                                  <Navigation className="h-4 w-4" />
                                </a>
                              </div>
                            </>
                          )}
                        </div>
                      </div>
                    </li>
                  );
                })}
              </ol>
            </div>

            {rota.ficamParaAmanha.length > 0 && (
              <ListaFora
                titulo="Não couberam no seu horário"
                explicacao={`Seu expediente acaba às ${vendedor.fimExpediente}. Estes ficam para a próxima rota (os mais atrasados têm prioridade).`}
                icone={Clock}
                itens={rota.ficamParaAmanha}
                onReceber={receber}
                devidoAgora={devidoAgora}
              />
            )}
            {rota.semLocalizacao.length > 0 && (
              <ListaFora
                titulo="Sem localização no mapa"
                explicacao="Estes clientes devem hoje, mas não têm o ponto marcado. Peça para a loja corrigir o endereço."
                icone={MapPinOff}
                itens={rota.semLocalizacao}
                onReceber={receber}
                devidoAgora={devidoAgora}
              />
            )}
          </section>
        )}

        {aba === 'clientes' && (
          <section className="animate-emil-enter space-y-3">
            <div className="flex flex-wrap items-end justify-between gap-3">
              <div>
                <h2 className="text-base font-bold text-slate-900">Meus clientes</h2>
                <p className="text-sm text-slate-600">Todos os seus clientes, com o que falta pagar.</p>
              </div>
              <button
                type="button"
                onClick={() => setJanela({ tipo: 'cliente' })}
                className="btn-tactile inline-flex items-center gap-2 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
              >
                <UserPlus className="h-4 w-4" /> Novo cliente
              </button>
            </div>
            {clientes.length === 0 && (
              <p className="rounded-xl border border-dashed border-slate-300 bg-white p-6 text-center text-sm text-slate-600">
                Você ainda não tem clientes. Cadastre o primeiro para poder vender.
              </p>
            )}
            <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200 bg-white">
              {clientes.map((c) => {
                const abertas = vendas
                  .filter((v) => v.clienteId === c.id)
                  .flatMap((venda) => venda.parcelas.map((parcela) => ({ parcela, venda })))
                  .filter((x) => obterSaldoParcela(x.parcela) > 0)
                  .sort((a, b) => a.parcela.vencimento.localeCompare(b.parcela.vencimento));
                const total = abertas.reduce((s, x) => s + obterSaldoParcela(x.parcela), 0);
                const proxima = abertas[0];
                const atrasado = proxima && parcelaEstaAtrasada(proxima.parcela, hoje);
                return (
                  <li key={c.id} className="flex items-center gap-3 p-4">
                    <div className="min-w-0 flex-1">
                      <p className="truncate font-semibold text-slate-900">{c.nome}</p>
                      <p className="text-sm text-slate-600">{c.bairro ?? c.endereco}</p>
                      {proxima ? (
                        <p className={`text-sm ${atrasado ? 'font-semibold text-red-700' : 'text-slate-600'}`}>
                          Próxima: {formatarDataCurta(proxima.parcela.vencimento)} ({quandoRelativo(hoje, proxima.parcela.vencimento)})
                        </p>
                      ) : (
                        <p className="text-sm font-semibold text-emerald-700">Tudo pago</p>
                      )}
                    </div>
                    <div className="text-right">
                      <p className="font-bold text-slate-900 tabular-nums">{formatarMoeda(total)}</p>
                      <div className="mt-1 flex justify-end gap-3">
                        <button
                          type="button"
                          onClick={() => setJanela({ tipo: 'venda', clienteId: c.id })}
                          className="text-sm font-semibold text-slate-700 hover:underline"
                        >
                          Vender
                        </button>
                        {proxima && (
                          <button
                            type="button"
                            onClick={() => onAbrirPagamento(proxima.parcela, proxima.venda, c)}
                            className="text-sm font-semibold text-emerald-700 hover:underline"
                          >
                            Receber
                          </button>
                        )}
                      </div>
                    </div>
                  </li>
                );
              })}
            </ul>
          </section>
        )}
        {aba === 'estoque' && <AbaEstoque produtos={produtos} />}
      </main>

      {/* Botão de venda sempre à mão no celular */}
      <button
        type="button"
        onClick={() => setJanela({ tipo: 'venda' })}
        className="btn-tactile fixed bottom-20 right-4 z-10 inline-flex items-center gap-2 rounded-full bg-emerald-600 px-5 py-3 text-sm font-semibold text-white shadow-modal hover:bg-emerald-700 md:hidden"
      >
        <Plus className="h-5 w-5" /> Nova venda
      </button>

      {janela?.tipo === 'venda' && (
        <NovaVenda
          loja={loja}
          clientes={clientes}
          produtos={produtos}
          hoje={hoje}
          clienteInicial={janela.clienteId}
          onCriar={onCriarVenda}
          onFechar={fechar}
        />
      )}
      {janela?.tipo === 'cliente' && <NovoCliente loja={loja} onCriar={onCriarCliente} onFechar={fechar} />}

      {/* Barra de baixo no celular */}
      <nav className="fixed inset-x-0 bottom-0 z-10 grid grid-cols-3 border-t border-slate-200 bg-white md:hidden">
        <AbaBotao ativa={aba === 'rota'} onClick={() => setAba('rota')} icone={Route} rotulo="Rota" baixo />
        <AbaBotao ativa={aba === 'clientes'} onClick={() => setAba('clientes')} icone={Users} rotulo="Clientes" baixo />
        <AbaBotao ativa={aba === 'estoque'} onClick={() => setAba('estoque')} icone={Package} rotulo="Estoque" baixo />
      </nav>
    </div>
  );
};

/** Estoque da loja, só para consulta: o vendedor vê o que pode oferecer antes de vender. */
function AbaEstoque({ produtos }: { produtos: Produto[] }) {
  const [busca, setBusca] = useState('');
  const termo = busca.trim().toLowerCase();
  const lista = produtos
    .filter((p) => p.ativo)
    .filter(
      (p) =>
        !termo ||
        p.nome.toLowerCase().includes(termo) ||
        p.categoria.toLowerCase().includes(termo) ||
        p.variacoes.some((v) => v.descricao.toLowerCase().includes(termo)),
    )
    .sort((a, b) => Number(b.estoque > 0) - Number(a.estoque > 0) || a.nome.localeCompare(b.nome));
  const disponiveis = lista.filter((p) => p.estoque > 0).length;

  return (
    <section className="animate-emil-enter space-y-3">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h2 className="text-base font-bold text-slate-900">Estoque da loja</h2>
          <p className="text-sm text-slate-600">
            {plural(disponiveis, 'produto disponível', 'produtos disponíveis')}. Só a loja altera preço e estoque.
          </p>
        </div>
        <div className="relative sm:w-64">
          <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="search"
            value={busca}
            onChange={(e) => setBusca(e.target.value)}
            placeholder="Buscar produto"
            className="w-full rounded-lg border border-slate-300 bg-white py-2 pl-9 pr-3 text-sm placeholder:text-slate-500 focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
          />
        </div>
      </div>

      <ul className="grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
        {lista.map((p) => (
          <li key={p.id} className="flex gap-3 rounded-xl border border-slate-200 bg-white p-3">
            <div className="flex h-16 w-16 shrink-0 items-center justify-center overflow-hidden rounded-lg bg-slate-100 text-slate-400">
              {p.fotoUrl ? <img src={p.fotoUrl} alt="" className="h-full w-full object-cover" /> : <ImageOff className="h-5 w-5" />}
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-medium text-slate-500">{p.categoria}</p>
              <p className="line-clamp-2 text-sm font-semibold text-slate-900">{p.nome}</p>
              {p.variacoes.filter((v) => v.ativo).length > 1 ? (
                <>
                  <p className="mt-1 text-sm text-slate-600 tabular-nums">a partir de <span className="font-bold text-slate-900">{formatarMoeda(p.preco)}</span></p>
                  <ul className="mt-2 space-y-1 border-t border-slate-100 pt-2 text-sm">
                    {p.variacoes
                      .filter((v) => v.ativo)
                      .map((v) => (
                        <li key={v.id} className="flex items-baseline justify-between gap-2">
                          <span className="min-w-0 truncate text-slate-700">{v.descricao}</span>
                          <span className="shrink-0 tabular-nums">
                            <span className="text-slate-600">{formatarMoeda(v.preco)}</span>
                            {' · '}
                            <span className={v.estoque > 0 ? 'font-medium text-emerald-700' : 'font-semibold text-red-700'}>
                              {v.estoque > 0 ? v.estoque : 'sem'}
                            </span>
                          </span>
                        </li>
                      ))}
                  </ul>
                </>
              ) : (
                <div className="mt-1 flex items-center justify-between gap-2">
                  <span className="font-bold text-slate-900 tabular-nums">{formatarMoeda(p.preco)}</span>
                  {p.estoque > 0 ? (
                    <span className="text-sm font-medium text-emerald-700 tabular-nums">{plural(p.estoque, 'disponível', 'disponíveis')}</span>
                  ) : (
                    <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs font-semibold text-red-700">Sem estoque</span>
                  )}
                </div>
              )}
            </div>
          </li>
        ))}
      </ul>
      {lista.length === 0 && <p className="py-8 text-center text-sm text-slate-600">Nenhum produto encontrado.</p>}
    </section>
  );
}

function AbaBotao(props: { ativa: boolean; onClick: () => void; icone: typeof Route; rotulo: string; baixo?: boolean }) {
  const Icone = props.icone;
  return (
    <button
      type="button"
      onClick={props.onClick}
      aria-current={props.ativa ? 'page' : undefined}
      className={
        props.baixo
          ? `flex flex-col items-center gap-0.5 py-2.5 text-xs font-semibold ${props.ativa ? 'text-emerald-700' : 'text-slate-600'}`
          : `relative inline-flex items-center gap-2 px-4 py-3 text-sm font-semibold ${props.ativa ? 'text-emerald-700' : 'text-slate-600 hover:text-slate-900'}`
      }
    >
      <Icone className="h-5 w-5" />
      {props.rotulo}
      {props.ativa && !props.baixo && <span className="absolute inset-x-2 -bottom-px h-0.5 rounded-full bg-emerald-600" />}
    </button>
  );
}

function ListaFora(props: {
  titulo: string;
  explicacao: string;
  icone: typeof Clock;
  itens: CobrancaDoCliente[];
  devidoAgora: Map<string, CobrancaDoCliente>;
  onReceber: (c: CobrancaDoCliente | undefined) => void;
}) {
  const Icone = props.icone;
  const pendentes = props.itens.filter((i) => props.devidoAgora.has(i.cliente.id));
  if (pendentes.length === 0) return null;
  return (
    <div className="rounded-xl border border-amber-200 bg-amber-50/60 p-4">
      <p className="flex items-center gap-2 font-semibold text-slate-900">
        <Icone className="h-4 w-4 text-amber-700" /> {props.titulo}
      </p>
      <p className="text-sm text-slate-700">{props.explicacao}</p>
      <ul className="mt-3 space-y-2">
        {pendentes.map((i) => {
          const atual = props.devidoAgora.get(i.cliente.id)!;
          return (
            <li key={i.cliente.id} className="flex items-center justify-between gap-3 rounded-lg bg-white p-3">
              <div className="min-w-0">
                <p className="truncate font-medium text-slate-900">{i.cliente.nome}</p>
                <p className="truncate text-sm text-slate-600">{i.cliente.endereco}</p>
              </div>
              <div className="flex shrink-0 items-center gap-3">
                <span className="font-semibold tabular-nums">{formatarMoeda(atual.totalDevido)}</span>
                <button
                  type="button"
                  onClick={() => props.onReceber(atual)}
                  className="inline-flex items-center gap-1 text-sm font-semibold text-emerald-700 hover:underline"
                >
                  Receber <ExternalLink className="h-3.5 w-3.5" />
                </button>
              </div>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
