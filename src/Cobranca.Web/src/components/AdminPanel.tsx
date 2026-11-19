import React, { useEffect, useState } from 'react';
import {
  AlertTriangle,
  Building2,
  CalendarClock,
  CheckCircle2,
  ChevronRight,
  Clock,
  FlaskConical,
  LayoutDashboard,
  Mail,
  Plus,
  Search,
  Store,
  TrendingUp,
  Users,
  Wallet,
  X,
  XCircle,
} from 'lucide-react';
import { Loja, StatusAssinatura, Usuario } from '../types/domain';
import { formatarDataCurta, formatarMoeda } from '../services/calculadoraParcelas';
import { diasEntre, plural, quandoRelativo, somarMeses } from '../services/datas';
import { BotaoSair } from './OwnerDashboard';
import { Marca } from './VendedorApp';

/** Dados para criar uma loja nova junto com o login do dono. */
export interface LojaNova {
  nome: string;
  cidade: string;
  valorMensalidade: number;
  diasDeTeste: number;
  donoNome: string;
  donoEmail: string;
}

interface AdminPanelProps {
  lojas: Loja[];
  usuarios: Usuario[];
  hoje: string;
  usuarioNome: string;
  onSair: () => void;
  onAtualizarLoja: (lojaId: string, parcial: Partial<Loja>) => void;
  /** Ainda não ligado no main.tsx: sem ele o botão "Nova loja" não aparece. */
  onCriarLoja?: (dados: LojaNova) => void;
}

type Aba = 'geral' | 'lojas';
type Filtro = 'todas' | StatusAssinatura;

const SITUACAO: Record<StatusAssinatura, { rotulo: string; classe: string; barra: string; icone: typeof CheckCircle2 }> = {
  Ativa: { rotulo: 'Em dia', classe: 'bg-emerald-50 text-emerald-800', barra: 'bg-emerald-500', icone: CheckCircle2 },
  Atrasada: { rotulo: 'Atrasada', classe: 'bg-red-50 text-red-700', barra: 'bg-red-500', icone: AlertTriangle },
  EmTeste: { rotulo: 'Em teste', classe: 'bg-sky-50 text-sky-800', barra: 'bg-sky-500', icone: FlaskConical },
  Cancelada: { rotulo: 'Cancelada', classe: 'bg-slate-200 text-slate-700', barra: 'bg-slate-400', icone: XCircle },
};
const ORDEM: StatusAssinatura[] = ['Ativa', 'Atrasada', 'EmTeste', 'Cancelada'];
const PRIORIDADE: Record<StatusAssinatura, number> = { Atrasada: 0, Ativa: 1, EmTeste: 2, Cancelada: 3 };

const paraNumero = (s: string) => Number(s.trim().replace(/\./g, '').replace(',', '.'));
const paraTexto = (n: number) => n.toFixed(2).replace('.', ',');

export const AdminPanel: React.FC<AdminPanelProps> = ({ lojas, usuarios, hoje, usuarioNome, onSair, onAtualizarLoja, onCriarLoja }) => {
  const [aba, setAba] = useState<Aba>('geral');
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const [busca, setBusca] = useState('');
  const [abertaId, setAbertaId] = useState<string | null>(null);
  const [criando, setCriando] = useState(false);

  const por = (st: StatusAssinatura) => lojas.filter((l) => l.statusAssinatura === st);
  const pagantes = lojas.filter((l) => l.statusAssinatura === 'Ativa' || l.statusAssinatura === 'Atrasada');
  const receitaMensal = pagantes.reduce((s, l) => s + l.valorMensalidade, 0);
  const emAtraso = por('Atrasada').reduce((s, l) => s + l.valorMensalidade, 0);
  const testesAcabando = por('EmTeste').filter((l) => diasEntre(hoje, l.vencimentoMensalidade) <= 7);
  const aberta = lojas.find((l) => l.id === abertaId) ?? null;

  const registrarPagamento = (l: Loja) =>
    onAtualizarLoja(l.id, {
      statusAssinatura: 'Ativa',
      ultimoPagamentoMensalidade: hoje,
      vencimentoMensalidade: somarMeses(l.vencimentoMensalidade, 1),
    });

  const irParaLojas = (f: Filtro) => {
    setFiltro(f);
    setAba('lojas');
  };

  return (
    <div className="min-h-screen pb-10">
      <header className="faixa-marca text-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 pt-4 sm:px-6">
          <Marca />
          <BotaoSair nome={usuarioNome} onSair={onSair} />
        </div>
        <div className="mx-auto flex max-w-6xl flex-wrap items-end justify-between gap-3 px-4 pb-4 pt-5 sm:px-6">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-emerald-200/90">Administração</p>
            <h1 className="text-2xl font-bold tracking-tight">Lojas e mensalidades</h1>
          </div>
          {onCriarLoja && (
            <button type="button" onClick={() => setCriando(true)} className="btn-primario">
              <Plus className="h-4 w-4" /> Nova loja
            </button>
          )}
        </div>
        <nav className="mx-auto flex max-w-6xl gap-1 px-2 sm:px-4" aria-label="Seções">
          <AbaTopo ativa={aba === 'geral'} onClick={() => setAba('geral')} icone={LayoutDashboard} rotulo="Visão geral" />
          <AbaTopo
            ativa={aba === 'lojas'}
            onClick={() => setAba('lojas')}
            icone={Store}
            rotulo="Lojas"
            alerta={por('Atrasada').length}
          />
        </nav>
      </header>

      <main className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6">
        {aba === 'geral' && (
          <section className="animate-emil-enter space-y-6">
            <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
              <Cartao
                icone={Wallet}
                tom="bg-emerald-50 text-emerald-600"
                titulo="Receita por mês"
                valor={formatarMoeda(receitaMensal)}
                detalhe={plural(pagantes.length, 'loja pagante', 'lojas pagantes')}
              />
              <Cartao
                icone={Clock}
                tom="bg-red-50 text-red-600"
                titulo="Em atraso"
                valor={formatarMoeda(emAtraso)}
                cor={emAtraso > 0 ? 'text-red-700' : undefined}
                detalhe={plural(por('Atrasada').length, 'loja atrasada', 'lojas atrasadas')}
                onClick={() => irParaLojas('Atrasada')}
              />
              <Cartao
                icone={FlaskConical}
                tom="bg-sky-50 text-sky-600"
                titulo="Em teste"
                valor={String(por('EmTeste').length)}
                detalhe={testesAcabando.length ? `${testesAcabando.length} acabam em até 7 dias` : 'nenhum acabando'}
                onClick={() => irParaLojas('EmTeste')}
              />
              <Cartao
                icone={TrendingUp}
                tom="bg-slate-100 text-slate-600"
                titulo="Ticket médio"
                valor={formatarMoeda(pagantes.length ? receitaMensal / pagantes.length : 0)}
                detalhe="por loja pagante"
              />
            </div>

            <div className="grid grid-cols-1 gap-4 lg:grid-cols-5">
              {/* Distribuição das lojas por situação */}
              <div className="card p-5 lg:col-span-2">
                <h2 className="font-bold text-slate-900">Lojas por situação</h2>
                <p className="text-sm text-slate-600">{plural(lojas.length, 'loja cadastrada', 'lojas cadastradas')}</p>
                <div className="mt-4 flex h-3 gap-0.5 overflow-hidden rounded-full" role="img" aria-label="Distribuição das lojas por situação">
                  {ORDEM.filter((st) => por(st).length > 0).map((st) => (
                    <div
                      key={st}
                      className={`${SITUACAO[st].barra} first:rounded-l-full last:rounded-r-full`}
                      style={{ width: `${(por(st).length / lojas.length) * 100}%` }}
                      title={`${SITUACAO[st].rotulo}: ${por(st).length}`}
                    />
                  ))}
                </div>
                <ul className="mt-4 space-y-1">
                  {ORDEM.map((st) => {
                    const Icone = SITUACAO[st].icone;
                    return (
                      <li key={st}>
                        <button
                          type="button"
                          onClick={() => irParaLojas(st)}
                          className="flex w-full items-center gap-2.5 rounded-lg px-2 py-1.5 text-left text-sm hover:bg-slate-50"
                        >
                          <span className={`h-2.5 w-2.5 rounded-full ${SITUACAO[st].barra}`} />
                          <Icone className="h-4 w-4 text-slate-500" />
                          <span className="flex-1 font-medium text-slate-800">{SITUACAO[st].rotulo}</span>
                          <span className="font-semibold tabular-nums text-slate-900">{por(st).length}</span>
                        </button>
                      </li>
                    );
                  })}
                </ul>
              </div>

              {/* O que precisa de atenção */}
              <div className="card p-5 lg:col-span-3">
                <h2 className="font-bold text-slate-900">Precisa de atenção</h2>
                <p className="text-sm text-slate-600">Mensalidades atrasadas e testes que estão acabando.</p>
                <ul className="mt-3 divide-y divide-slate-100">
                  {[...por('Atrasada'), ...testesAcabando]
                    .sort((a, b) => a.vencimentoMensalidade.localeCompare(b.vencimentoMensalidade))
                    .map((l) => {
                      const atrasada = l.statusAssinatura === 'Atrasada';
                      const dias = diasEntre(hoje, l.vencimentoMensalidade);
                      return (
                        <li key={l.id}>
                          <button type="button" onClick={() => setAbertaId(l.id)} className="flex w-full items-center gap-3 py-3 text-left">
                            <span
                              className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-xl ${
                                atrasada ? 'bg-red-50 text-red-600' : 'bg-sky-50 text-sky-600'
                              }`}
                            >
                              {atrasada ? <AlertTriangle className="h-4 w-4" /> : <FlaskConical className="h-4 w-4" />}
                            </span>
                            <span className="min-w-0 flex-1">
                              <span className="block truncate font-semibold text-slate-900">{l.nome}</span>
                              <span className={`block text-sm ${atrasada ? 'text-red-700' : 'text-slate-600'}`}>
                                {atrasada
                                  ? `Mensalidade atrasada há ${plural(-dias, 'dia', 'dias')}`
                                  : dias <= 0
                                    ? 'O teste acaba hoje'
                                    : `O teste acaba ${quandoRelativo(hoje, l.vencimentoMensalidade)}`}
                              </span>
                            </span>
                            {atrasada && (
                              <span className="shrink-0 font-semibold tabular-nums text-slate-900">{formatarMoeda(l.valorMensalidade)}</span>
                            )}
                            <ChevronRight className="h-4 w-4 shrink-0 text-slate-400" />
                          </button>
                        </li>
                      );
                    })}
                  {por('Atrasada').length + testesAcabando.length === 0 && (
                    <li className="flex items-center gap-2 py-6 text-sm font-medium text-emerald-700">
                      <CheckCircle2 className="h-4 w-4" /> Tudo em ordem.
                    </li>
                  )}
                </ul>
              </div>
            </div>

            {/* Próximos vencimentos */}
            <ProximosVencimentos lojas={pagantes} hoje={hoje} onAbrir={setAbertaId} />
          </section>
        )}

        {aba === 'lojas' && (
          <ListaLojas
            lojas={lojas}
            usuarios={usuarios}
            hoje={hoje}
            filtro={filtro}
            onFiltro={setFiltro}
            busca={busca}
            onBusca={setBusca}
            onAbrir={setAbertaId}
            onRegistrarPagamento={registrarPagamento}
          />
        )}
      </main>

      {aberta && (
        <DetalheLoja
          loja={aberta}
          usuarios={usuarios.filter((u) => u.lojaId === aberta.id)}
          hoje={hoje}
          onFechar={() => setAbertaId(null)}
          onAtualizar={(p) => onAtualizarLoja(aberta.id, p)}
          onRegistrarPagamento={() => registrarPagamento(aberta)}
        />
      )}
      {criando && onCriarLoja && (
        <FormLojaNova
          usuarios={usuarios}
          onFechar={() => setCriando(false)}
          onSalvar={(d) => {
            onCriarLoja(d);
            setCriando(false);
            setFiltro('EmTeste');
            setAba('lojas');
          }}
        />
      )}
    </div>
  );
};

// ------------------------------------------------------------------

function ProximosVencimentos({ lojas, hoje, onAbrir }: { lojas: Loja[]; hoje: string; onAbrir: (id: string) => void }) {
  const proximas = lojas
    .filter((l) => l.statusAssinatura === 'Ativa')
    .map((l) => ({ l, dias: diasEntre(hoje, l.vencimentoMensalidade) }))
    .filter((x) => x.dias >= 0 && x.dias <= 30)
    .sort((a, b) => a.dias - b.dias);
  const total = proximas.reduce((s, x) => s + x.l.valorMensalidade, 0);
  return (
    <div className="card p-5">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <div>
          <h2 className="font-bold text-slate-900">Vencem nos próximos 30 dias</h2>
          <p className="text-sm text-slate-600">Mensalidades das lojas em dia.</p>
        </div>
        <p className="text-lg font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</p>
      </div>
      {proximas.length === 0 ? (
        <p className="py-6 text-sm text-slate-600">Nenhuma mensalidade vence nos próximos 30 dias.</p>
      ) : (
        <ul className="mt-3 grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {proximas.map(({ l, dias }) => (
            <li key={l.id}>
              <button
                type="button"
                onClick={() => onAbrir(l.id)}
                className="btn-tactile flex w-full items-center gap-3 rounded-xl bg-slate-50 p-3 text-left hover:bg-slate-100"
              >
                <span className="flex h-11 w-11 shrink-0 flex-col items-center justify-center rounded-lg bg-white text-slate-900 shadow-sm">
                  <span className="text-sm font-bold leading-none tabular-nums">{l.vencimentoMensalidade.slice(8, 10)}</span>
                  <span className="text-[10px] font-semibold uppercase text-slate-500">
                    {new Date(`${l.vencimentoMensalidade}T12:00:00`).toLocaleDateString('pt-BR', { month: 'short' }).replace('.', '')}
                  </span>
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-semibold text-slate-900">{l.nome}</span>
                  <span className="block text-xs text-slate-600">{dias === 0 ? 'hoje' : quandoRelativo(hoje, l.vencimentoMensalidade)}</span>
                </span>
                <span className="shrink-0 text-sm font-semibold tabular-nums text-slate-900">{formatarMoeda(l.valorMensalidade)}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function ListaLojas(props: {
  lojas: Loja[];
  usuarios: Usuario[];
  hoje: string;
  filtro: Filtro;
  onFiltro: (f: Filtro) => void;
  busca: string;
  onBusca: (s: string) => void;
  onAbrir: (id: string) => void;
  onRegistrarPagamento: (l: Loja) => void;
}) {
  const { lojas, usuarios, hoje, filtro } = props;
  const termo = props.busca.trim().toLowerCase();
  const visiveis = lojas
    .filter((l) => filtro === 'todas' || l.statusAssinatura === filtro)
    .filter((l) => !termo || l.nome.toLowerCase().includes(termo) || l.cidade.toLowerCase().includes(termo))
    .sort(
      (a, b) =>
        PRIORIDADE[a.statusAssinatura] - PRIORIDADE[b.statusAssinatura] ||
        a.vencimentoMensalidade.localeCompare(b.vencimentoMensalidade),
    );
  const filtros: { id: Filtro; rotulo: string; qtd: number }[] = [
    { id: 'todas', rotulo: 'Todas', qtd: lojas.length },
    ...(['Atrasada', 'Ativa', 'EmTeste', 'Cancelada'] as StatusAssinatura[]).map((st) => ({
      id: st as Filtro,
      rotulo: SITUACAO[st].rotulo,
      qtd: lojas.filter((l) => l.statusAssinatura === st).length,
    })),
  ];

  return (
    <section className="animate-emil-enter space-y-4">
      <div className="flex flex-col gap-3 md:flex-row md:items-center md:justify-between">
        <div className="sem-barra -mx-4 flex gap-2 overflow-x-auto px-4 md:mx-0 md:px-0">
          {filtros.map((f) => (
            <button
              key={f.id}
              type="button"
              onClick={() => props.onFiltro(f.id)}
              className={`chip ${filtro === f.id ? 'chip-ativo' : 'chip-inativo'}`}
            >
              {f.rotulo} <span className="tabular-nums opacity-60">{f.qtd}</span>
            </button>
          ))}
        </div>
        <div className="relative md:w-72">
          <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="search"
            value={props.busca}
            onChange={(e) => props.onBusca(e.target.value)}
            placeholder="Buscar loja ou cidade"
            className="campo pl-10"
          />
        </div>
      </div>

      {visiveis.length === 0 ? (
        <p className="card px-4 py-12 text-center text-sm text-slate-600">Nenhuma loja neste filtro.</p>
      ) : (
        <ul className="grid grid-cols-1 gap-3 md:grid-cols-2">
          {visiveis.map((l) => {
            const s = SITUACAO[l.statusAssinatura];
            const Icone = s.icone;
            const dono = usuarios.find((u) => u.lojaId === l.id && u.perfil === 'Dono');
            const equipe = usuarios.filter((u) => u.lojaId === l.id && u.perfil === 'Vendedor' && u.ativo).length;
            const dias = diasEntre(hoje, l.vencimentoMensalidade);
            const pagante = l.statusAssinatura === 'Ativa' || l.statusAssinatura === 'Atrasada';
            return (
              <li key={l.id} className="card flex flex-col p-4">
                <button type="button" onClick={() => props.onAbrir(l.id)} className="flex items-start gap-3 text-left">
                  <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-slate-100 text-slate-600">
                    <Building2 className="h-5 w-5" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-semibold text-slate-900">{l.nome}</span>
                    <span className="block text-sm text-slate-600">
                      {l.cidade} · {plural(equipe, 'vendedor', 'vendedores')}
                    </span>
                    <span className="block truncate text-sm text-slate-500">{dono?.email ?? 'sem dono cadastrado'}</span>
                  </span>
                  <span className={`inline-flex shrink-0 items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold ${s.classe}`}>
                    <Icone className="h-3.5 w-3.5" /> {s.rotulo}
                  </span>
                </button>

                <dl className="mt-4 grid grid-cols-3 gap-2 rounded-xl bg-slate-50 p-3 text-sm">
                  <div>
                    <dt className="text-xs text-slate-500">Mensalidade</dt>
                    <dd className="font-semibold tabular-nums text-slate-900">
                      {l.valorMensalidade > 0 ? formatarMoeda(l.valorMensalidade) : 'Grátis'}
                    </dd>
                  </div>
                  <div>
                    <dt className="text-xs text-slate-500">{l.statusAssinatura === 'EmTeste' ? 'Teste acaba' : 'Vencimento'}</dt>
                    <dd className={`font-semibold tabular-nums ${l.statusAssinatura === 'Atrasada' ? 'text-red-700' : 'text-slate-900'}`}>
                      {formatarDataCurta(l.vencimentoMensalidade)}
                    </dd>
                    <dd className="text-xs text-slate-500">
                      {l.statusAssinatura === 'Atrasada' && dias < 0 ? `há ${plural(-dias, 'dia', 'dias')}` : quandoRelativo(hoje, l.vencimentoMensalidade)}
                    </dd>
                  </div>
                  <div>
                    <dt className="text-xs text-slate-500">Último pgto.</dt>
                    <dd className="font-medium tabular-nums text-slate-900">
                      {l.ultimoPagamentoMensalidade ? formatarDataCurta(l.ultimoPagamentoMensalidade) : '—'}
                    </dd>
                  </div>
                </dl>

                <div className="mt-3 flex gap-2">
                  {pagante && (
                    <button type="button" onClick={() => props.onRegistrarPagamento(l)} className="btn-primario flex-1 py-2">
                      Registrar pagamento
                    </button>
                  )}
                  <button type="button" onClick={() => props.onAbrir(l.id)} className="btn-secundario flex-1 py-2">
                    Ver detalhes
                  </button>
                </div>
              </li>
            );
          })}
        </ul>
      )}

      <p className="text-sm text-slate-600">
        Loja <strong>atrasada</strong> continua cobrando os clientes, mas não registra vendas novas. Loja <strong>cancelada</strong> não
        consegue entrar no sistema.
      </p>
    </section>
  );
}

function Gaveta(props: { titulo: string; subtitulo?: string; onFechar: () => void; children: React.ReactNode; rodape?: React.ReactNode }) {
  useEffect(() => {
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && props.onFechar();
    window.addEventListener('keydown', esc);
    return () => window.removeEventListener('keydown', esc);
  }, [props.onFechar]);
  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-950/50 sm:items-stretch sm:justify-end" onClick={props.onFechar}>
      <div
        role="dialog"
        aria-modal="true"
        aria-label={props.titulo}
        onClick={(e) => e.stopPropagation()}
        className="animate-vaul-sheet flex max-h-[92vh] w-full flex-col rounded-t-2xl bg-[#f3f5f4] shadow-modal sm:max-h-none sm:max-w-md sm:rounded-none"
      >
        <div className="flex items-start justify-between gap-3 border-b border-slate-200 bg-white px-5 py-4 sm:rounded-none">
          <div className="min-w-0">
            <h2 className="truncate text-lg font-bold text-slate-900">{props.titulo}</h2>
            {props.subtitulo && <p className="text-sm text-slate-600">{props.subtitulo}</p>}
          </div>
          <button
            type="button"
            onClick={props.onFechar}
            className="btn-tactile -mr-2 rounded-full p-2 text-slate-500 hover:bg-slate-100 hover:text-slate-800"
            aria-label="Fechar"
          >
            <X className="h-5 w-5" />
          </button>
        </div>
        <div className="flex-1 space-y-4 overflow-y-auto p-5">{props.children}</div>
        {props.rodape && <div className="border-t border-slate-200 bg-white px-5 py-3">{props.rodape}</div>}
      </div>
    </div>
  );
}

function DetalheLoja(props: {
  loja: Loja;
  usuarios: Usuario[];
  hoje: string;
  onFechar: () => void;
  onAtualizar: (p: Partial<Loja>) => void;
  onRegistrarPagamento: () => void;
}) {
  const { loja, hoje } = props;
  const [valorTexto, setValorTexto] = useState(paraTexto(loja.valorMensalidade));
  const [vencimento, setVencimento] = useState(loja.vencimentoMensalidade);
  const [salvo, setSalvo] = useState(false);
  useEffect(() => {
    setValorTexto(paraTexto(loja.valorMensalidade));
    setVencimento(loja.vencimentoMensalidade);
  }, [loja.valorMensalidade, loja.vencimentoMensalidade]);

  const s = SITUACAO[loja.statusAssinatura];
  const Icone = s.icone;
  const dono = props.usuarios.find((u) => u.perfil === 'Dono');
  const vendedores = props.usuarios.filter((u) => u.perfil === 'Vendedor').sort((a, b) => Number(b.ativo) - Number(a.ativo));
  const valor = paraNumero(valorTexto);
  const valorValido = !isNaN(valor) && valor >= 0 && Math.round(valor * 100) / 100 === valor;
  const mudou = valorValido && (valor !== loja.valorMensalidade || vencimento !== loja.vencimentoMensalidade);
  const mesesDeCasa = Math.max(0, Math.floor(diasEntre(loja.clienteDesde, hoje) / 30));
  const pagante = loja.statusAssinatura === 'Ativa' || loja.statusAssinatura === 'Atrasada';

  const salvar = () => {
    if (!mudou || !vencimento) return;
    props.onAtualizar({ valorMensalidade: valor, vencimentoMensalidade: vencimento });
    setSalvo(true);
    setTimeout(() => setSalvo(false), 2000);
  };

  return (
    <Gaveta
      titulo={loja.nome}
      subtitulo={`${loja.cidade} · cliente desde ${formatarDataCurta(loja.clienteDesde)}`}
      onFechar={props.onFechar}
      rodape={
        pagante ? (
          <button type="button" onClick={props.onRegistrarPagamento} className="btn-primario w-full py-3">
            <Wallet className="h-4 w-4" /> Registrar pagamento de {formatarMoeda(loja.valorMensalidade)}
          </button>
        ) : undefined
      }
    >
      {/* Situação */}
      <div className="card p-4">
        <div className="flex items-center justify-between gap-3">
          <span className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-sm font-semibold ${s.classe}`}>
            <Icone className="h-4 w-4" /> {s.rotulo}
          </span>
          <span className="text-sm text-slate-600">{plural(mesesDeCasa, 'mês', 'meses')} de casa</span>
        </div>
        <label className="mt-4 block">
          <span className="rotulo">Mudar situação</span>
          <select
            value={loja.statusAssinatura}
            onChange={(e) => props.onAtualizar({ statusAssinatura: e.target.value as StatusAssinatura })}
            className="campo"
          >
            {ORDEM.map((st) => (
              <option key={st} value={st}>
                {SITUACAO[st].rotulo}
              </option>
            ))}
          </select>
        </label>
        <p className="mt-2 text-xs text-slate-500">
          Atrasada: a equipe cobra, mas não vende. Cancelada: ninguém da loja consegue entrar.
        </p>
      </div>

      {/* Mensalidade */}
      <div className="card space-y-4 p-4">
        <h3 className="flex items-center gap-2 font-bold text-slate-900">
          <CalendarClock className="h-4 w-4 text-slate-500" /> Mensalidade
        </h3>
        <div className="grid grid-cols-2 gap-3">
          <label className="block">
            <span className="rotulo">Valor</span>
            <span className="relative block">
              <span className="pointer-events-none absolute inset-y-0 left-3.5 flex items-center text-sm font-semibold text-slate-500">R$</span>
              <input
                inputMode="decimal"
                value={valorTexto}
                onChange={(e) => setValorTexto(e.target.value)}
                className={`campo pl-10 tabular-nums ${valorValido ? '' : 'border-red-400'}`}
              />
            </span>
          </label>
          <label className="block">
            <span className="rotulo">{loja.statusAssinatura === 'EmTeste' ? 'Teste acaba em' : 'Próximo vencimento'}</span>
            <input type="date" value={vencimento} onChange={(e) => setVencimento(e.target.value)} className="campo tabular-nums" />
          </label>
        </div>
        {!valorValido && <p className="text-sm font-medium text-red-700">Valor inválido.</p>}
        <div className="flex items-center justify-between gap-3">
          <p className="text-sm text-slate-600">
            Último pagamento:{' '}
            <strong className="tabular-nums text-slate-900">
              {loja.ultimoPagamentoMensalidade ? formatarDataCurta(loja.ultimoPagamentoMensalidade) : 'nenhum'}
            </strong>
          </p>
          <button type="button" onClick={salvar} disabled={!mudou} className="btn-secundario py-2 disabled:opacity-50">
            {salvo ? (
              <>
                <CheckCircle2 className="h-4 w-4 text-emerald-600" /> Salvo
              </>
            ) : (
              'Salvar'
            )}
          </button>
        </div>
      </div>

      {/* Equipe */}
      <div className="card p-4">
        <h3 className="flex items-center gap-2 font-bold text-slate-900">
          <Users className="h-4 w-4 text-slate-500" /> Equipe
        </h3>
        <ul className="mt-3 space-y-2">
          {dono ? (
            <Pessoa nome={dono.nome} email={dono.email} papel="Dono" ativo={dono.ativo} />
          ) : (
            <li className="text-sm text-slate-600">Sem dono cadastrado.</li>
          )}
          {vendedores.map((v) => (
            <Pessoa key={v.id} nome={v.nome} email={v.email} papel="Vendedor" ativo={v.ativo} />
          ))}
          {vendedores.length === 0 && <li className="text-sm text-slate-600">Nenhum vendedor cadastrado.</li>}
        </ul>
      </div>
    </Gaveta>
  );
}

function Pessoa({ nome, email, papel, ativo }: { nome: string; email: string; papel: string; ativo: boolean }) {
  return (
    <li className={`flex items-center gap-3 rounded-xl bg-slate-50 p-2.5 ${ativo ? '' : 'opacity-60'}`}>
      <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-xs font-bold text-emerald-800">
        {nome
          .replace(/\(.*\)/, '')
          .trim()
          .split(/\s+/)
          .filter((_, i, a) => i === 0 || i === a.length - 1)
          .map((p) => p[0])
          .join('')
          .toUpperCase()}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-sm font-semibold text-slate-900">{nome}</span>
        <a href={`mailto:${email}`} className="flex items-center gap-1 truncate text-xs text-slate-600 hover:text-emerald-700">
          <Mail className="h-3 w-3 shrink-0" /> {email}
        </a>
      </span>
      <span className="shrink-0 text-xs font-semibold text-slate-500">{ativo ? papel : 'Desativado'}</span>
    </li>
  );
}

function FormLojaNova(props: { usuarios: Usuario[]; onFechar: () => void; onSalvar: (d: LojaNova) => void }) {
  const [d, setD] = useState({ nome: '', cidade: '', valor: '149,90', dias: '14', donoNome: '', donoEmail: '' });
  const [erro, setErro] = useState<string | null>(null);
  const mudar = (k: keyof typeof d) => (e: React.ChangeEvent<HTMLInputElement>) => {
    setD((x) => ({ ...x, [k]: e.target.value }));
    setErro(null);
  };

  const salvar = (e: React.FormEvent) => {
    e.preventDefault();
    const valor = paraNumero(d.valor);
    const dias = Number(d.dias);
    const email = d.donoEmail.trim().toLowerCase();
    if (!d.nome.trim() || !d.cidade.trim() || !d.donoNome.trim() || !email) return setErro('Preencha todos os campos.');
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)) return setErro('E-mail do dono inválido.');
    if (props.usuarios.some((u) => u.email.toLowerCase() === email)) return setErro('Já existe alguém com este e-mail.');
    if (isNaN(valor) || valor < 0 || Math.round(valor * 100) / 100 !== valor) return setErro('Valor da mensalidade inválido.');
    if (!Number.isInteger(dias) || dias < 0 || dias > 90) return setErro('O teste vai de 0 a 90 dias.');
    props.onSalvar({
      nome: d.nome.trim(),
      cidade: d.cidade.trim(),
      valorMensalidade: valor,
      diasDeTeste: dias,
      donoNome: d.donoNome.trim(),
      donoEmail: email,
    });
  };

  return (
    <Gaveta titulo="Nova loja" subtitulo="A loja começa em teste e o dono já pode entrar." onFechar={props.onFechar}>
      <form id="form-loja-nova" onSubmit={salvar} className="space-y-4" noValidate>
        <div className="card space-y-4 p-4">
          <h3 className="font-bold text-slate-900">Loja</h3>
          <label className="block">
            <span className="rotulo">Nome da loja</span>
            <input value={d.nome} onChange={mudar('nome')} className="campo" autoFocus />
          </label>
          <label className="block">
            <span className="rotulo">Cidade</span>
            <input value={d.cidade} onChange={mudar('cidade')} placeholder="Ex.: Campinas — SP" className="campo" />
          </label>
          <div className="grid grid-cols-2 gap-3">
            <label className="block">
              <span className="rotulo">Mensalidade</span>
              <span className="relative block">
                <span className="pointer-events-none absolute inset-y-0 left-3.5 flex items-center text-sm font-semibold text-slate-500">R$</span>
                <input inputMode="decimal" value={d.valor} onChange={mudar('valor')} className="campo pl-10 tabular-nums" />
              </span>
            </label>
            <label className="block">
              <span className="rotulo">Dias de teste</span>
              <input inputMode="numeric" value={d.dias} onChange={mudar('dias')} className="campo tabular-nums" />
            </label>
          </div>
        </div>
        <div className="card space-y-4 p-4">
          <h3 className="font-bold text-slate-900">Dono</h3>
          <label className="block">
            <span className="rotulo">Nome</span>
            <input value={d.donoNome} onChange={mudar('donoNome')} className="campo" />
          </label>
          <label className="block">
            <span className="rotulo">E-mail (é o login)</span>
            <input type="email" value={d.donoEmail} onChange={mudar('donoEmail')} className="campo" />
          </label>
        </div>
        {erro && (
          <p role="alert" className="flex items-center gap-2 rounded-xl bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
            <AlertTriangle className="h-4 w-4 shrink-0" /> {erro}
          </p>
        )}
        <button type="submit" className="btn-primario w-full py-3">
          <Plus className="h-4 w-4" /> Criar loja
        </button>
      </form>
    </Gaveta>
  );
}

function AbaTopo(props: { ativa: boolean; onClick: () => void; icone: typeof Store; rotulo: string; alerta?: number }) {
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
      {!!props.alerta && <span className="rounded-full bg-red-500 px-1.5 text-xs font-bold tabular-nums text-white">{props.alerta}</span>}
    </button>
  );
}

function Cartao(props: {
  icone: typeof Wallet;
  tom: string;
  titulo: string;
  valor: string;
  detalhe: string;
  cor?: string;
  onClick?: () => void;
}) {
  const Icone = props.icone;
  const conteudo = (
    <>
      <p className="flex items-center gap-2 text-sm font-semibold text-slate-700">
        <span className={`inline-flex h-8 w-8 items-center justify-center rounded-xl ${props.tom}`}>
          <Icone className="h-4 w-4" />
        </span>
        {props.titulo}
      </p>
      <p className={`mt-3 text-xl font-bold tracking-tight tabular-nums sm:text-2xl ${props.cor ?? 'text-slate-900'}`}>{props.valor}</p>
      <p className="text-sm text-slate-600">{props.detalhe}</p>
    </>
  );
  return props.onClick ? (
    <button type="button" onClick={props.onClick} className="btn-tactile card p-4 text-left hover:-translate-y-0.5">
      {conteudo}
    </button>
  ) : (
    <div className="card p-4">{conteudo}</div>
  );
}
