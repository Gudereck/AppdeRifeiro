import React, { useCallback, useMemo, useState } from 'react';
import {
  CheckCircle2,
  ChevronRight,
  Clock,
  ImageOff,
  LayoutDashboard,
  LogOut,
  MapPinOff,
  Navigation,
  Package,
  Phone,
  Plus,
  Receipt,
  Route,
  Search,
  ShoppingBag,
  Users,
} from 'lucide-react';
import { SimboloVertize } from './Logo';
import { Cliente, Loja, Parcela, Produto, Usuario, Venda } from '../types/domain';
import {
  aguardandoAcerto,
  calcularTotalVenda,
  diasDeAtrasoAcerto,
  ehConsignado,
  formatarDataCurta,
  formatarMoeda,
  obterSaldoParcela,
  parcelaEstaAtrasada,
  valorDosItens,
} from '../services/calculadoraParcelas';
import { descreverVariacao, nomeDoItem, temOpcoes, variacoesAtivas } from '../services/variacoes';
import { cobrancasDoDia, CobrancaDoCliente, linkGoogleMaps, montarRota } from '../services/rota';
import { dataPorExtenso, plural, quandoRelativo } from '../services/datas';
import { MapaRota } from './MapaRota';
import { InstalarApp } from './InstalarApp';
import { Avatar, ClienteNovo, NovaVenda, PedidoVenda } from './NovaVenda';
import { DadosAcerto, TelaAcerto } from './TelaAcerto';

interface VendedorAppProps {
  vendedor: Usuario;
  loja: Loja;
  clientes: Cliente[]; // só os dele (RN-16)
  vendas: Venda[];     // só as dos clientes dele
  produtos: Produto[]; // catálogo e estoque da loja (o mesmo para todos)
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  onCadastrarCliente: (c: ClienteNovo) => Promise<Cliente>;
  onCriarVenda: (pedido: PedidoVenda) => Promise<Venda>;
  onRealizarAcerto: (vendaId: string, dados: DadosAcerto) => Promise<Venda>;
  onSair: () => void;
  /** Só quando quem está na rua é o dono: volta para o painel da loja. */
  onVoltarGestao?: () => void;
}

type Aba = 'rota' | 'clientes' | 'estoque' | 'vendas';

export const VendedorApp: React.FC<VendedorAppProps> = ({
  vendedor,
  loja,
  clientes,
  vendas,
  produtos,
  hoje,
  onAbrirPagamento,
  onCadastrarCliente,
  onCriarVenda,
  onRealizarAcerto,
  onSair,
  onVoltarGestao,
}) => {
  const [aba, setAba] = useState<Aba>('rota');
  const [destaque, setDestaque] = useState<string | null>(null);
  // undefined = fechado; '' = aberto sem cliente; id = aberto já com o cliente
  const [vendendoPara, setVendendoPara] = useState<string | undefined>(undefined);
  // Venda consignada em acerto (id), ou null
  const [acertando, setAcertando] = useState<string | null>(null);
  const vendaEmAcerto = acertando ? vendas.find((v) => v.id === acertando) : undefined;
  const acertar = (vendaId: string) => setAcertando(vendaId);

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

  const minhasVendas = useMemo(
    () => vendas.filter((v) => v.vendedorId === vendedor.id).sort((a, b) => b.criadaEm.localeCompare(a.criadaEm)),
    [vendas, vendedor.id],
  );
  const vendidoHoje = minhasVendas.filter((v) => v.criadaEm.slice(0, 10) === hoje).reduce((s, v) => s + calcularTotalVenda(v), 0);

  const receber = (c: CobrancaDoCliente | undefined) => {
    const primeira = c?.parcelas[0];
    if (c && primeira) onAbrirPagamento(primeira.parcela, primeira.venda, c.cliente);
  };

  const selecionar = useCallback((id: string) => {
    setDestaque(id);
    document.getElementById(`parada-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }, []);

  const vender = (clienteId = '') => setVendendoPara(clienteId);
  const primeiroNome = vendedor.nome.split(' ')[0];

  return (
    <div className="min-h-screen pb-24 md:pb-10">
      {/* Cabeçalho da marca com o resumo do dia */}
      <header className="faixa-marca text-white">
        <div className="mx-auto max-w-6xl px-4 pt-4 sm:px-6">
          <div className="flex items-center justify-between gap-3">
            <Marca nomeLoja={loja.nome} />
            <div className="flex items-center gap-2">
              <InstalarApp jeito="topo" />
              {onVoltarGestao && (
                <button
                  type="button"
                  onClick={onVoltarGestao}
                  className="btn-tactile inline-flex items-center gap-1.5 rounded-xl bg-white/10 px-3 py-2 text-sm font-semibold text-white ring-1 ring-inset ring-white/15 hover:bg-white/15"
                >
                  <LayoutDashboard className="h-4 w-4" /> <span className="hidden sm:inline">Painel da loja</span>
                  <span className="sm:hidden">Painel</span>
                </button>
              )}
              <button type="button" onClick={() => vender()} className="btn-primario hidden md:inline-flex">
                <Plus className="h-4 w-4" /> Nova venda
              </button>
              <button
                type="button"
                onClick={onSair}
                className="btn-tactile inline-flex items-center gap-2 rounded-full py-1 pl-1 pr-3 text-sm font-medium text-white/85 hover:bg-white/10"
                aria-label="Sair"
              >
                <Avatar nome={vendedor.nome} claro />
                <LogOut className="h-4 w-4" />
              </button>
            </div>
          </div>

          <div className="mt-5">
            <p className="text-sm text-emerald-100/80 first-letter:uppercase">{dataPorExtenso(hoje)}</p>
            <h1 className="text-2xl font-bold tracking-tight">Olá, {primeiroNome}</h1>
          </div>

          <dl className="mt-4 grid grid-cols-3 gap-2 pb-5 sm:max-w-xl">
            <Indicador rotulo="A cobrar" valor={formatarMoeda(aCobrar)} />
            <Indicador rotulo="Visitas" valor={faltam.length === 0 && rota.paradas.length ? 'Feito ✓' : `${faltam.length} de ${rota.paradas.length}`} />
            <Indicador rotulo="Vendido hoje" valor={formatarMoeda(vendidoHoje)} />
          </dl>

          <nav className="-mx-1 hidden gap-1 md:flex" aria-label="Seções">
            <AbaTopo ativa={aba === 'rota'} onClick={() => setAba('rota')} icone={Route} rotulo="Rota de hoje" />
            <AbaTopo ativa={aba === 'clientes'} onClick={() => setAba('clientes')} icone={Users} rotulo="Meus clientes" />
            <AbaTopo ativa={aba === 'vendas'} onClick={() => setAba('vendas')} icone={Receipt} rotulo="Minhas vendas" />
            <AbaTopo ativa={aba === 'estoque'} onClick={() => setAba('estoque')} icone={Package} rotulo="Estoque" />
          </nav>
        </div>
      </header>

      <main className="mx-auto max-w-6xl px-4 py-5 sm:px-6">
        {aba === 'rota' && (
          <section className="animate-emil-enter space-y-4">
            {rota.paradas.length === 0 ? (
              <Vazio icone={CheckCircle2} titulo="Nenhuma cobrança para hoje" texto="Aproveite o dia para vender." acao={() => vender()} rotuloAcao="Fazer uma venda" />
            ) : (
              <div className="card flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between">
                <div>
                  <p className="font-bold text-slate-900">{faltam.length === 0 ? 'Rota concluída!' : 'Sua rota de cobrança'}</p>
                  <p className="text-sm text-slate-600 tabular-nums">
                    {rota.kmTotal.toFixed(1).replace('.', ',')} km · sai às {vendedor.inicioExpediente} · termina por volta das {rota.terminaAs}
                  </p>
                </div>
                {linkMapa && (
                  <a href={linkMapa} target="_blank" rel="noreferrer" className="btn-primario">
                    <Navigation className="h-4 w-4" /> Abrir no GPS
                  </a>
                )}
              </div>
            )}

            {rota.paradas.length > 0 && (
              <div className="grid grid-cols-1 gap-4 lg:grid-cols-5">
                <div className="card overflow-hidden lg:col-span-3 lg:min-h-[28rem]">
                  <MapaRota rota={rota} concluidos={concluidos} onSelecionar={selecionar} />
                </div>

                <ol className="space-y-2.5 lg:col-span-2 lg:max-h-[36rem] lg:overflow-y-auto lg:p-0.5">
                  {rota.paradas.map((p) => {
                    const feito = concluidos.has(p.cliente.id);
                    const atual = devidoAgora.get(p.cliente.id);
                    return (
                      <li
                        key={p.cliente.id}
                        id={`parada-${p.cliente.id}`}
                        className={`card p-3.5 transition-shadow ${destaque === p.cliente.id ? 'ring-2 ring-emerald-600' : ''} ${feito ? 'opacity-70' : ''}`}
                      >
                        <div className="flex items-start gap-3">
                          <span
                            className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-sm font-bold text-white ${
                              feito ? 'bg-slate-400' : p.diasAtraso > 0 ? 'bg-red-600' : 'bg-amber-500'
                            }`}
                          >
                            {feito ? '✓' : p.ordem}
                          </span>
                          <div className="min-w-0 flex-1">
                            <div className="flex items-baseline justify-between gap-2">
                              <p className="truncate font-semibold text-slate-900">{p.cliente.nome}</p>
                              <p className="shrink-0 text-xs font-semibold text-slate-500 tabular-nums">~{p.chegada}</p>
                            </div>
                            <p className="text-sm text-slate-600">
                              {p.cliente.endereco}
                              {p.cliente.bairro ? ` · ${p.cliente.bairro}` : ''}
                            </p>
                            {p.cliente.referencia && <p className="text-sm text-slate-500">Ref.: {p.cliente.referencia}</p>}

                            {feito ? (
                              <div className="mt-2 flex items-center justify-between">
                                <p className="flex items-center gap-1.5 text-sm font-semibold text-emerald-700">
                                  <CheckCircle2 className="h-4 w-4" /> {p.acertos.length > 0 && p.parcelas.length === 0 ? 'Acertado' : 'Recebido'}
                                </p>
                                <button type="button" onClick={() => vender(p.cliente.id)} className="text-sm font-semibold text-emerald-700 hover:underline">
                                  Vender de novo
                                </button>
                              </div>
                            ) : (
                              <>
                                <div className="mt-2 flex flex-wrap items-center gap-2">
                                  {(atual?.parcelas.length ?? 0) > 0 && (
                                    <span className="text-lg font-bold text-slate-900 tabular-nums">
                                      {formatarMoeda(atual?.totalDevido ?? p.totalDevido)}
                                    </span>
                                  )}
                                  {p.diasAtraso > 0 ? (
                                    <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs font-semibold text-red-700">
                                      atrasado há {plural(p.diasAtraso, 'dia', 'dias')}
                                    </span>
                                  ) : (
                                    <span className="rounded-full bg-amber-50 px-2 py-0.5 text-xs font-semibold text-amber-800">
                                      {(atual?.parcelas.length ?? 0) > 0 ? 'vence hoje' : 'acerto hoje'}
                                    </span>
                                  )}
                                  {(atual?.parcelas.length ?? 0) > 1 && (
                                    <span className="text-xs text-slate-600">{atual!.parcelas.length} parcelas</span>
                                  )}
                                </div>
                                {(atual?.acertos ?? []).map((v) => (
                                  <div key={v.id} className="mt-2 flex items-center justify-between gap-2 rounded-xl bg-sky-50 px-3 py-2 text-sm ring-1 ring-inset ring-sky-200">
                                    <span className="min-w-0 text-sky-900">
                                      <span className="font-semibold">Acerto do consignado</span> · deixou {formatarMoeda(valorDosItens(v))}
                                    </span>
                                    <span className="shrink-0 text-xs text-sky-800">{plural(v.itens.reduce((s, i) => s + i.quantidade, 0), 'item', 'itens')}</span>
                                  </div>
                                ))}
                                <div className="mt-3 flex gap-2">
                                  {(atual?.acertos.length ?? 0) > 0 && (
                                    <button type="button" onClick={() => acertar(atual!.acertos[0].id)} className="btn-primario flex-1 py-2">
                                      Fazer acerto
                                    </button>
                                  )}
                                  {(atual?.parcelas.length ?? 0) > 0 && (
                                    <button
                                      type="button"
                                      onClick={() => receber(atual)}
                                      className={`${(atual?.acertos.length ?? 0) > 0 ? 'btn-secundario' : 'btn-primario'} flex-1 py-2`}
                                    >
                                      Receber
                                    </button>
                                  )}
                                  <button
                                    type="button"
                                    onClick={() => vender(p.cliente.id)}
                                    className="btn-secundario px-3 py-2"
                                    aria-label={`Vender para ${p.cliente.nome}`}
                                    title="Vender"
                                  >
                                    <ShoppingBag className="h-4 w-4" />
                                  </button>
                                  <a
                                    href={`tel:${p.cliente.telefone.replace(/\D/g, '')}`}
                                    aria-label={`Ligar para ${p.cliente.nome}`}
                                    className="btn-secundario px-3 py-2"
                                  >
                                    <Phone className="h-4 w-4" />
                                  </a>
                                  <a
                                    href={`https://www.google.com/maps/dir/?api=1&destination=${p.cliente.latitude},${p.cliente.longitude}`}
                                    target="_blank"
                                    rel="noreferrer"
                                    aria-label={`Ir até ${p.cliente.nome}`}
                                    className="btn-secundario px-3 py-2"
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
            )}

            {rota.ficamParaAmanha.length > 0 && (
              <ListaFora
                titulo="Não couberam no seu horário"
                explicacao={`Seu expediente acaba às ${vendedor.fimExpediente}. Estes ficam para a próxima rota (os mais atrasados têm prioridade).`}
                icone={Clock}
                itens={rota.ficamParaAmanha}
                onReceber={receber}
                onAcertar={acertar}
                devidoAgora={devidoAgora}
              />
            )}
            {rota.semLocalizacao.length > 0 && (
              <ListaFora
                titulo="Sem localização no mapa"
                explicacao="Estes clientes têm cobrança ou acerto hoje, mas não têm o ponto marcado. Peça para a loja corrigir o endereço."
                icone={MapPinOff}
                itens={rota.semLocalizacao}
                onReceber={receber}
                onAcertar={acertar}
                devidoAgora={devidoAgora}
              />
            )}
          </section>
        )}

        {aba === 'clientes' && (
          <AbaClientes clientes={clientes} vendas={vendas} hoje={hoje} onAbrirPagamento={onAbrirPagamento} onVender={vender} onAcertar={acertar} />
        )}
        {aba === 'vendas' && (
          <AbaVendas vendas={minhasVendas} clientes={clientes} hoje={hoje} onVender={() => vender()} onAcertar={acertar} />
        )}
        {aba === 'estoque' && <AbaEstoque produtos={produtos} />}
      </main>

      {/* Barra de baixo no celular, com o botão de vender no meio */}
      <nav
        className="fixed inset-x-0 bottom-0 z-10 grid grid-cols-5 items-end border-t border-slate-200 bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur md:hidden"
        aria-label="Seções"
      >
        <AbaBaixo ativa={aba === 'rota'} onClick={() => setAba('rota')} icone={Route} rotulo="Rota" />
        <AbaBaixo ativa={aba === 'clientes'} onClick={() => setAba('clientes')} icone={Users} rotulo="Clientes" />
        <div className="flex justify-center">
          <button
            type="button"
            onClick={() => vender()}
            className="btn-tactile -mt-6 mb-1.5 flex flex-col items-center gap-0.5 text-xs font-semibold text-emerald-700"
          >
            <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-emerald-600 text-white shadow-lg shadow-emerald-600/40 ring-4 ring-white">
              <Plus className="h-7 w-7" />
            </span>
            Vender
          </button>
        </div>
        <AbaBaixo ativa={aba === 'vendas'} onClick={() => setAba('vendas')} icone={Receipt} rotulo="Vendas" />
        <AbaBaixo ativa={aba === 'estoque'} onClick={() => setAba('estoque')} icone={Package} rotulo="Estoque" />
      </nav>

      {vendendoPara !== undefined && (
        <NovaVenda
          vendedor={vendedor}
          loja={loja}
          clientes={clientes}
          vendas={vendas}
          produtos={produtos}
          hoje={hoje}
          clienteInicialId={vendendoPara || undefined}
          onCadastrarCliente={onCadastrarCliente}
          onConfirmar={onCriarVenda}
          onFechar={() => setVendendoPara(undefined)}
        />
      )}

      {vendaEmAcerto && (
        <TelaAcerto
          venda={vendaEmAcerto}
          cliente={clientes.find((c) => c.id === vendaEmAcerto.clienteId)!}
          hoje={hoje}
          onConfirmar={(dados) => onRealizarAcerto(vendaEmAcerto.id, dados)}
          onReceber={(parcela, venda) => {
            const cliente = clientes.find((c) => c.id === venda.clienteId)!;
            setAcertando(null);
            onAbrirPagamento(parcela, venda, cliente);
          }}
          onFechar={() => setAcertando(null)}
        />
      )}
    </div>
  );
};

/** Selo que diferencia consignado de crediário nas listas. */
function SeloModalidade({ venda, hoje }: { venda: Venda; hoje: string }) {
  if (!ehConsignado(venda)) return null;
  if (aguardandoAcerto(venda)) {
    const atraso = diasDeAtrasoAcerto(venda, hoje);
    return (
      <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${atraso > 0 ? 'bg-red-50 text-red-700' : 'bg-sky-50 text-sky-800'}`}>
        {atraso > 0 ? `acerto atrasado ${plural(atraso, 'dia', 'dias')}` : `consignado · acerto ${formatarDataCurta(venda.previsaoAcerto!)}`}
      </span>
    );
  }
  return <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs font-semibold text-slate-700">consignado · acertado</span>;
}

// ------------------------------------------------------------------

export function Marca({ nomeLoja }: { nomeLoja?: string }) {
  return (
    <div className="flex min-w-0 items-center gap-2.5">
      <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[#0E2A22] ring-1 ring-inset ring-white/15">
        <SimboloVertize versao="clara" tamanho={26} furo="#0E2A22" />
      </span>
      <div className="min-w-0 leading-tight">
        <p className="text-sm font-bold">Vertize</p>
        {nomeLoja && <p className="truncate text-xs text-emerald-100/70">{nomeLoja}</p>}
      </div>
    </div>
  );
}

function Indicador({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div className="rounded-xl bg-white/[0.07] px-3 py-2.5 ring-1 ring-inset ring-white/10">
      <dt className="text-xs font-medium text-emerald-100/75">{rotulo}</dt>
      <dd className="truncate text-base font-bold tabular-nums sm:text-lg">{valor}</dd>
    </div>
  );
}

function Vazio(props: { icone: typeof Route; titulo: string; texto: string; acao?: () => void; rotuloAcao?: string }) {
  const Icone = props.icone;
  return (
    <div className="card flex flex-col items-center px-4 py-10 text-center">
      <span className="flex h-12 w-12 items-center justify-center rounded-full bg-emerald-50 text-emerald-600">
        <Icone className="h-6 w-6" />
      </span>
      <p className="mt-3 font-bold text-slate-900">{props.titulo}</p>
      <p className="text-sm text-slate-600">{props.texto}</p>
      {props.acao && (
        <button type="button" onClick={props.acao} className="btn-primario mt-4">
          <Plus className="h-4 w-4" /> {props.rotuloAcao}
        </button>
      )}
    </div>
  );
}

function TituloSecao({ titulo, texto, children }: { titulo: string; texto: string; children?: React.ReactNode }) {
  return (
    <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div>
        <h2 className="text-lg font-bold tracking-tight text-slate-900">{titulo}</h2>
        <p className="text-sm text-slate-600">{texto}</p>
      </div>
      {children}
    </div>
  );
}

function CampoBusca({ valor, onChange, placeholder }: { valor: string; onChange: (s: string) => void; placeholder: string }) {
  return (
    <div className="relative sm:w-72">
      <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
      <input type="search" value={valor} onChange={(e) => onChange(e.target.value)} placeholder={placeholder} className="campo pl-10" />
    </div>
  );
}

function AbaClientes(props: {
  clientes: Cliente[];
  vendas: Venda[];
  hoje: string;
  onAbrirPagamento: (parcela: Parcela, venda: Venda, cliente: Cliente) => void;
  onVender: (clienteId: string) => void;
  onAcertar: (vendaId: string) => void;
}) {
  const [busca, setBusca] = useState('');
  const termo = busca.trim().toLowerCase();
  const lista = props.clientes
    .filter((c) => !termo || [c.nome, c.endereco, c.bairro ?? ''].some((t) => t.toLowerCase().includes(termo)))
    .sort((a, b) => a.nome.localeCompare(b.nome));

  return (
    <section className="animate-emil-enter space-y-3">
      <TituloSecao titulo="Meus clientes" texto={`${plural(props.clientes.length, 'cliente', 'clientes')} na sua carteira.`}>
        <CampoBusca valor={busca} onChange={setBusca} placeholder="Buscar cliente ou bairro" />
      </TituloSecao>
      <ul className="card divide-y divide-slate-100 overflow-hidden">
        {lista.map((c) => {
          const abertas = props.vendas
            .filter((v) => v.clienteId === c.id)
            .flatMap((venda) => venda.parcelas.map((parcela) => ({ parcela, venda })))
            .filter((x) => obterSaldoParcela(x.parcela) > 0)
            .sort((a, b) => a.parcela.vencimento.localeCompare(b.parcela.vencimento));
          const total = abertas.reduce((s, x) => s + obterSaldoParcela(x.parcela), 0);
          const proxima = abertas[0];
          const atrasado = proxima && parcelaEstaAtrasada(proxima.parcela, props.hoje);
          const consignadoPendente = props.vendas
            .filter((v) => v.clienteId === c.id && aguardandoAcerto(v))
            .sort((a, b) => (a.previsaoAcerto ?? '').localeCompare(b.previsaoAcerto ?? ''))[0];
          return (
            <li key={c.id} className="flex items-center gap-3 p-4">
              <Avatar nome={c.nome} />
              <div className="min-w-0 flex-1">
                <p className="truncate font-semibold text-slate-900">{c.nome}</p>
                <p className="truncate text-sm text-slate-600">{c.bairro ?? c.endereco}</p>
                {proxima ? (
                  <p className={`text-sm ${atrasado ? 'font-semibold text-red-700' : 'text-slate-600'}`}>
                    Próxima: {formatarDataCurta(proxima.parcela.vencimento)} ({quandoRelativo(props.hoje, proxima.parcela.vencimento)})
                  </p>
                ) : (
                  !consignadoPendente && <p className="text-sm font-semibold text-emerald-700">Tudo pago</p>
                )}
                {consignadoPendente && (
                  <div className="mt-1">
                    <SeloModalidade venda={consignadoPendente} hoje={props.hoje} />
                  </div>
                )}
              </div>
              <div className="flex shrink-0 flex-col items-end gap-1.5">
                <p className="font-bold text-slate-900 tabular-nums">{formatarMoeda(total)}</p>
                <div className="flex gap-1.5">
                  {consignadoPendente ? (
                    <button
                      type="button"
                      onClick={() => props.onAcertar(consignadoPendente.id)}
                      className="chip bg-sky-600 px-3 py-1 text-xs text-white hover:bg-sky-700"
                    >
                      Acerto
                    </button>
                  ) : (
                    <button type="button" onClick={() => props.onVender(c.id)} className="chip chip-inativo px-3 py-1 text-xs">
                      Vender
                    </button>
                  )}
                  {proxima && (
                    <button
                      type="button"
                      onClick={() => props.onAbrirPagamento(proxima.parcela, proxima.venda, c)}
                      className="chip bg-emerald-600 px-3 py-1 text-xs text-white hover:bg-emerald-700"
                    >
                      Receber
                    </button>
                  )}
                </div>
              </div>
            </li>
          );
        })}
        {lista.length === 0 && <li className="p-8 text-center text-sm text-slate-600">Nenhum cliente encontrado.</li>}
      </ul>
    </section>
  );
}

function AbaVendas(props: { vendas: Venda[]; clientes: Cliente[]; hoje: string; onVender: () => void; onAcertar: (vendaId: string) => void }) {
  const pendentes = props.vendas
    .filter(aguardandoAcerto)
    .sort((a, b) => (a.previsaoAcerto ?? '').localeCompare(b.previsaoAcerto ?? ''));
  const totalHoje = props.vendas.filter((v) => v.criadaEm.slice(0, 10) === props.hoje).reduce((s, v) => s + calcularTotalVenda(v), 0);
  const mes = props.hoje.slice(0, 7);
  const doMes = props.vendas.filter((v) => v.criadaEm.slice(0, 7) === mes);
  const totalMes = doMes.reduce((s, v) => s + calcularTotalVenda(v), 0);

  if (props.vendas.length === 0)
    return <Vazio icone={Receipt} titulo="Nenhuma venda ainda" texto="As vendas que você fizer aparecem aqui." acao={props.onVender} rotuloAcao="Fazer a primeira venda" />;

  return (
    <section className="animate-emil-enter space-y-3">
      <TituloSecao titulo="Minhas vendas" texto="Tudo o que você vendeu, da mais nova para a mais antiga." />
      <div className="grid grid-cols-2 gap-2.5">
        <div className="card p-4">
          <p className="text-sm font-medium text-slate-600">Hoje</p>
          <p className="text-xl font-bold tabular-nums text-slate-900">{formatarMoeda(totalHoje)}</p>
        </div>
        <div className="card p-4">
          <p className="text-sm font-medium text-slate-600">Este mês</p>
          <p className="text-xl font-bold tabular-nums text-slate-900">{formatarMoeda(totalMes)}</p>
          <p className="text-xs text-slate-500">{plural(doMes.length, 'venda', 'vendas')}</p>
        </div>
      </div>

      {pendentes.length > 0 && (
        <div className="card overflow-hidden">
          <div className="bg-sky-50 px-4 py-3">
            <p className="font-bold text-sky-950">Consignados esperando acerto</p>
            <p className="text-sm text-sky-900">
              {plural(pendentes.length, 'cliente está', 'clientes estão')} com mercadoria sua · {formatarMoeda(pendentes.reduce((s, v) => s + valorDosItens(v), 0))} deixados
            </p>
          </div>
          <ul className="divide-y divide-slate-100">
            {pendentes.map((v) => {
              const cliente = props.clientes.find((c) => c.id === v.clienteId);
              return (
                <li key={v.id} className="flex items-center gap-3 px-4 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-semibold text-slate-900">{cliente?.nome ?? 'Cliente'}</p>
                    <SeloModalidade venda={v} hoje={props.hoje} />
                  </div>
                  <span className="shrink-0 text-sm font-semibold tabular-nums text-slate-700">{formatarMoeda(valorDosItens(v))}</span>
                  <button type="button" onClick={() => props.onAcertar(v.id)} className="btn-primario shrink-0 px-3 py-1.5">
                    Acertar
                  </button>
                </li>
              );
            })}
          </ul>
        </div>
      )}

      <ul className="card divide-y divide-slate-100 overflow-hidden">
        {props.vendas.map((v) => {
          const cliente = props.clientes.find((c) => c.id === v.clienteId);
          const pendente = aguardandoAcerto(v);
          // Consignado esperando acerto: mostra o valor deixado (ainda não é venda)
          const total = pendente ? valorDosItens(v) : calcularTotalVenda(v);
          const pagas = v.parcelas.filter((p) => obterSaldoParcela(p) === 0).length;
          const ehHoje = v.criadaEm.slice(0, 10) === props.hoje;
          const condicao = pendente
            ? 'mercadoria deixada'
            : v.parcelas.length === 0
              ? 'sem parcelas'
              : `${v.parcelas.length}x${v.frequencia ? ` ${v.frequencia.toLowerCase()}` : ''} · ${pagas}/${v.parcelas.length} pagas`;
          return (
            <li key={v.id} className="flex items-center gap-3 p-4">
              <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-slate-100 text-slate-600">
                <ShoppingBag className="h-5 w-5" />
              </span>
              <div className="min-w-0 flex-1">
                <p className="truncate font-semibold text-slate-900">{cliente?.nome ?? 'Cliente'}</p>
                <p className="truncate text-sm text-slate-600">
                  {v.itens.map((i) => `${i.quantidade}× ${nomeDoItem(i)}`).join(', ')}
                </p>
                <p className="text-xs text-slate-500 tabular-nums">
                  {ehHoje ? 'Hoje' : formatarDataCurta(v.criadaEm)} · {condicao}
                </p>
                <div className="mt-1">
                  <SeloModalidade venda={v} hoje={props.hoje} />
                </div>
              </div>
              <div className="shrink-0 text-right">
                <p className="font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</p>
                {v.status === 'Devolvida' ? (
                  <span className="text-xs font-semibold text-slate-600">Devolvida</span>
                ) : v.status === 'Quitada' ? (
                  <span className="text-xs font-semibold text-emerald-700">Quitada</span>
                ) : ehHoje ? (
                  <span className="text-xs font-semibold text-emerald-700">Nova</span>
                ) : null}
              </div>
              <ChevronRight className="hidden h-4 w-4 text-slate-300 sm:block" />
            </li>
          );
        })}
      </ul>
    </section>
  );
}

/** Estoque da loja, só para consulta: o vendedor vê o que pode oferecer antes de vender. */
function AbaEstoque({ produtos }: { produtos: Produto[] }) {
  const [busca, setBusca] = useState('');
  const termo = busca.trim().toLowerCase();
  const lista = produtos
    .filter((p) => p.ativo)
    .filter((p) => !termo || p.nome.toLowerCase().includes(termo) || p.categoria.toLowerCase().includes(termo))
    .sort((a, b) => Number(b.estoque > 0) - Number(a.estoque > 0) || a.nome.localeCompare(b.nome));
  const disponiveis = lista.filter((p) => p.estoque > 0).length;

  return (
    <section className="animate-emil-enter space-y-3">
      <TituloSecao
        titulo="Estoque da loja"
        texto={`${plural(disponiveis, 'produto', 'produtos')} com você. Para levar mais, peça ao depósito da loja.`}
      >
        <CampoBusca valor={busca} onChange={setBusca} placeholder="Buscar produto" />
      </TituloSecao>

      <ul className="grid grid-cols-1 gap-2.5 sm:grid-cols-2 lg:grid-cols-3">
        {lista.map((p) => (
          <li key={p.id} className="card flex gap-3 p-3">
            <div className="flex h-16 w-16 shrink-0 items-center justify-center overflow-hidden rounded-xl bg-slate-100 text-slate-400">
              {p.fotoUrl ? <img src={p.fotoUrl} alt="" className="h-full w-full object-cover" /> : <ImageOff className="h-5 w-5" />}
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-medium text-slate-500">{p.categoria}</p>
              <p className="line-clamp-2 text-sm font-semibold text-slate-900">{p.nome}</p>
              <div className="mt-1 flex items-center justify-between gap-2">
                <span className="font-bold text-slate-900 tabular-nums">{formatarMoeda(p.preco)}</span>
                {p.estoque > 0 ? (
                  <span className="text-sm font-medium text-emerald-700 tabular-nums">{p.estoque} com você</span>
                ) : (
                  <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs font-semibold text-red-700">Nada com você</span>
                )}
              </div>
              {p.estoqueDeposito !== undefined && (
                <p className="mt-0.5 text-xs text-slate-500 tabular-nums">
                  {p.estoqueDeposito > 0 ? `${p.estoqueDeposito} no depósito da loja` : 'Sem estoque no depósito'}
                </p>
              )}
              {/* Cor/tamanho: quanto de cada um está com o vendedor */}
              {temOpcoes(p) && (
                <ul className="mt-2 flex flex-wrap gap-1.5">
                  {variacoesAtivas(p).map((v) => (
                    <li
                      key={v.id}
                      className={`rounded-full px-2 py-0.5 text-xs font-medium tabular-nums ${
                        v.estoque > 0 ? 'bg-emerald-50 text-emerald-800' : 'bg-slate-100 text-slate-500'
                      }`}
                      title={v.estoqueDeposito !== undefined ? `${v.estoqueDeposito} no depósito` : undefined}
                    >
                      {descreverVariacao(v)}: {v.estoque}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </li>
        ))}
      </ul>
      {lista.length === 0 && <p className="py-8 text-center text-sm text-slate-600">Nenhum produto encontrado.</p>}
    </section>
  );
}

function AbaTopo(props: { ativa: boolean; onClick: () => void; icone: typeof Route; rotulo: string }) {
  const Icone = props.icone;
  return (
    <button
      type="button"
      onClick={props.onClick}
      aria-current={props.ativa ? 'page' : undefined}
      className={`btn-tactile inline-flex items-center gap-2 rounded-t-xl px-4 py-2.5 text-sm font-semibold ${
        props.ativa ? 'bg-[#f3f5f4] text-emerald-800' : 'text-white/75 hover:bg-white/10 hover:text-white'
      }`}
    >
      <Icone className="h-4 w-4" />
      {props.rotulo}
    </button>
  );
}

function AbaBaixo(props: { ativa: boolean; onClick: () => void; icone: typeof Route; rotulo: string }) {
  const Icone = props.icone;
  return (
    <button
      type="button"
      onClick={props.onClick}
      aria-current={props.ativa ? 'page' : undefined}
      className={`flex flex-col items-center gap-0.5 pb-2 pt-2.5 text-xs font-semibold ${props.ativa ? 'text-emerald-700' : 'text-slate-500'}`}
    >
      <Icone className="h-5 w-5" />
      {props.rotulo}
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
  onAcertar: (vendaId: string) => void;
}) {
  const Icone = props.icone;
  const pendentes = props.itens.filter((i) => props.devidoAgora.has(i.cliente.id));
  if (pendentes.length === 0) return null;
  return (
    <div className="rounded-2xl bg-amber-50 p-4 ring-1 ring-inset ring-amber-200">
      <p className="flex items-center gap-2 font-semibold text-slate-900">
        <Icone className="h-4 w-4 text-amber-700" /> {props.titulo}
      </p>
      <p className="text-sm text-slate-700">{props.explicacao}</p>
      <ul className="mt-3 space-y-2">
        {pendentes.map((i) => {
          const atual = props.devidoAgora.get(i.cliente.id)!;
          return (
            <li key={i.cliente.id} className="flex items-center justify-between gap-3 rounded-xl bg-white p-3">
              <div className="min-w-0">
                <p className="truncate font-medium text-slate-900">{i.cliente.nome}</p>
                <p className="truncate text-sm text-slate-600">{i.cliente.endereco}</p>
              </div>
              <div className="flex shrink-0 items-center gap-2">
                {atual.parcelas.length > 0 && <span className="font-semibold tabular-nums">{formatarMoeda(atual.totalDevido)}</span>}
                {atual.acertos.length > 0 && (
                  <button type="button" onClick={() => props.onAcertar(atual.acertos[0].id)} className="btn-primario px-3 py-1.5">
                    Acerto
                  </button>
                )}
                {atual.parcelas.length > 0 && (
                  <button type="button" onClick={() => props.onReceber(atual)} className="btn-primario px-3 py-1.5">
                    Receber
                  </button>
                )}
              </div>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
