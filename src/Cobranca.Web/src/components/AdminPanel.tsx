import React, { useState } from 'react';
import { AlertTriangle, KeyRound, Building2, CheckCircle2, ChevronDown, Clock, FlaskConical, Loader2, Pencil, Plus, Search, Undo2, Wallet, XCircle } from 'lucide-react';
import { StatusAssinatura } from '../types/domain';
import { formatarDataCurta, formatarMoeda } from '../services/calculadoraParcelas';
import { diasEntre, plural } from '../services/datas';
import { admin, LojaAdmin, MensalidadeAdmin } from '../services/dados';
import { ErroApi } from '../services/api';
import { BotaoSair } from './OwnerDashboard';
import { SimboloVertize } from './Logo';
import { EditarLojaForm, formatarDocumento, NovaLojaForm, SenhaNovaDono } from './AdminLojaForms';

interface AdminPanelProps {
  lojas: LojaAdmin[];
  hoje: string;
  usuarioNome: string;
  onSair: () => void;
  executar: (acao: () => Promise<unknown>, sucesso?: string) => Promise<string | null>;
}

type Filtro = 'todas' | StatusAssinatura;

const SITUACAO: Record<StatusAssinatura, { rotulo: string; classe: string; icone: typeof CheckCircle2 }> = {
  Ativa: { rotulo: 'Em dia', classe: 'bg-emerald-50 text-emerald-800', icone: CheckCircle2 },
  Atrasada: { rotulo: 'Atrasada', classe: 'bg-red-50 text-red-700', icone: AlertTriangle },
  EmTeste: { rotulo: 'Em teste', classe: 'bg-sky-50 text-sky-800', icone: FlaskConical },
  Cancelada: { rotulo: 'Cancelada', classe: 'bg-slate-200 text-slate-700', icone: XCircle },
};

const mesPorExtenso = (competencia: string) => {
  const [a, m] = competencia.split('-').map(Number);
  return new Date(a, m - 1, 1).toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' });
};

/**
 * Administração do sistema: lojas e mensalidades. A cobrança é manual: você recebe (Pix, boleto)
 * e registra aqui. Só quem entra com uma conta de administrador vê esta tela.
 */
export const AdminPanel: React.FC<AdminPanelProps> = ({ lojas, hoje, usuarioNome, onSair, executar }) => {
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const [busca, setBusca] = useState('');
  const [novaLoja, setNovaLoja] = useState(false);

  const por = (st: StatusAssinatura) => lojas.filter((l) => l.situacao === st);
  const pagantes = lojas.filter((l) => l.situacao === 'Ativa' || l.situacao === 'Atrasada');
  const receitaMensal = pagantes.reduce((s, l) => s + l.valorMensal, 0);
  const emAtraso = lojas.reduce((s, l) => s + l.valorEmAtraso, 0);

  // Atrasadas primeiro, depois quem vence antes.
  const ordem: Record<StatusAssinatura, number> = { Atrasada: 0, Ativa: 1, EmTeste: 2, Cancelada: 3 };
  const vencimento = (l: LojaAdmin) => l.proximaMensalidade?.vencimento ?? l.fimTeste;
  const visiveis = lojas
    .filter((l) => filtro === 'todas' || l.situacao === filtro)
    .filter((l) => {
      const t = busca.trim().toLowerCase();
      return !t || l.nomeFantasia.toLowerCase().includes(t) || l.cidade.toLowerCase().includes(t) || (l.donoEmail ?? '').includes(t);
    })
    .sort((a, b) => ordem[a.situacao] - ordem[b.situacao] || vencimento(a).localeCompare(vencimento(b)));

  const filtros: { id: Filtro; rotulo: string; qtd: number }[] = [
    { id: 'todas', rotulo: 'Todas', qtd: lojas.length },
    { id: 'Atrasada', rotulo: 'Atrasadas', qtd: por('Atrasada').length },
    { id: 'Ativa', rotulo: 'Em dia', qtd: por('Ativa').length },
    { id: 'EmTeste', rotulo: 'Em teste', qtd: por('EmTeste').length },
    { id: 'Cancelada', rotulo: 'Canceladas', qtd: por('Cancelada').length },
  ];

  return (
    <div className="min-h-screen bg-slate-50">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-3 px-4 py-3 sm:px-6 sm:py-4">
          <div className="flex min-w-0 items-center gap-2.5 sm:gap-3">
            <SimboloVertize tamanho={32} className="shrink-0" />
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wide text-emerald-700 sm:text-xs">Administração</p>
              <h1 className="truncate text-base font-bold text-slate-900 sm:text-xl">
                Lojas<span className="hidden sm:inline"> e mensalidades</span>
              </h1>
            </div>
          </div>
          <div className="flex shrink-0 items-center gap-1.5 sm:gap-3">
            <button
              type="button"
              onClick={() => setNovaLoja(true)}
              className="btn-tactile hidden items-center gap-2 rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700 sm:inline-flex"
            >
              <Plus className="h-4 w-4" /> Nova loja
            </button>
            <BotaoSair nome={usuarioNome} onSair={onSair} />
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-6xl space-y-6 px-4 py-6 pb-24 sm:px-6 sm:pb-6">
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <Cartao icone={Wallet} titulo="Receita por mês" valor={formatarMoeda(receitaMensal)} detalhe={plural(pagantes.length, 'loja pagante', 'lojas pagantes')} />
          <Cartao icone={CheckCircle2} titulo="Em dia" valor={String(por('Ativa').length)} detalhe="mensalidade paga" cor="text-emerald-700" onClick={() => setFiltro('Ativa')} />
          <Cartao icone={Clock} titulo="Atrasadas" valor={String(por('Atrasada').length)} detalhe={`${formatarMoeda(emAtraso)} a receber`} cor="text-red-700" onClick={() => setFiltro('Atrasada')} />
          <Cartao icone={FlaskConical} titulo="Em teste" valor={String(por('EmTeste').length)} detalhe="ainda não pagam" cor="text-sky-800" onClick={() => setFiltro('EmTeste')} />
        </div>

        <div className="rounded-xl border border-slate-200 bg-white">
          <div className="flex flex-col gap-3 border-b border-slate-200 p-4 md:flex-row md:items-center md:justify-between">
            <div className="sem-barra flex gap-2 overflow-x-auto">
              {filtros.map((f) => (
                <button
                  key={f.id}
                  type="button"
                  onClick={() => setFiltro(f.id)}
                  className={`btn-tactile shrink-0 rounded-full px-3.5 py-1.5 text-sm font-semibold ${
                    filtro === f.id ? 'bg-slate-900 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                  }`}
                >
                  {f.rotulo} <span className="ml-1 tabular-nums opacity-70">{f.qtd}</span>
                </button>
              ))}
            </div>
            <div className="relative md:w-64">
              <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
              <input
                type="search"
                value={busca}
                onChange={(e) => setBusca(e.target.value)}
                placeholder="Buscar loja, cidade ou e-mail"
                className="w-full rounded-lg border border-slate-300 py-2 pl-9 pr-3 text-sm placeholder:text-slate-500 focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
              />
            </div>
          </div>

          {visiveis.length === 0 ? (
            <p className="px-4 py-12 text-center text-sm text-slate-600">
              {lojas.length === 0 ? 'Nenhuma loja cadastrada ainda. Crie a primeira em "Nova loja".' : 'Nenhuma loja neste filtro.'}
            </p>
          ) : (
            <ul className="divide-y divide-slate-100">
              {visiveis.map((l) => (
                <LinhaLoja key={l.id} loja={l} hoje={hoje} executar={executar} />
              ))}
            </ul>
          )}
        </div>

        <p className="text-sm text-slate-600">
          A mensalidade de cada mês aparece sozinha no dia 1º. Loja <strong>atrasada</strong> continua cobrando os clientes, mas não
          registra vendas novas. Loja <strong>cancelada</strong> não consegue entrar no sistema; os dados ficam guardados.
        </p>
      </main>

      {/* Celular: o botão do topo não cabe, fica flutuando embaixo */}
      <button
        type="button"
        onClick={() => setNovaLoja(true)}
        className="btn-tactile fixed bottom-5 right-4 z-20 inline-flex items-center gap-2 rounded-full bg-emerald-600 px-5 py-3.5 text-sm font-semibold text-white shadow-modal hover:bg-emerald-700 sm:hidden"
      >
        <Plus className="h-5 w-5" /> Nova loja
      </button>

      {novaLoja && (
        <NovaLojaForm hoje={hoje} onCriada={(nome) => executar(async () => {}, `${nome} criada.`)} onFechar={() => setNovaLoja(false)} />
      )}
    </div>
  );
};

function LinhaLoja({ loja: l, hoje, executar }: { loja: LojaAdmin; hoje: string; executar: AdminPanelProps['executar'] }) {
  const [aberta, setAberta] = useState(false);
  const [historico, setHistorico] = useState<MensalidadeAdmin[] | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [editando, setEditando] = useState(false);
  const [senhaNova, setSenhaNova] = useState(false);
  const s = SITUACAO[l.situacao];
  const Icone = s.icone;
  const prox = l.proximaMensalidade;
  const dias = prox ? diasEntre(hoje, prox.vencimento) : diasEntre(hoje, l.fimTeste);

  const carregarHistorico = async () => {
    try {
      setHistorico(await admin.mensalidades(l.id));
    } catch (e) {
      setHistorico([]);
      if (!(e instanceof ErroApi)) throw e;
    }
  };

  const rodar = async (acao: () => Promise<unknown>, sucesso: string) => {
    setOcupado(true);
    const falha = await executar(acao, sucesso);
    setOcupado(false);
    if (!falha && aberta) await carregarHistorico();
  };

  const alternar = async () => {
    const abrir = !aberta;
    setAberta(abrir);
    if (abrir) await carregarHistorico();
  };

  const mudarValor = () => {
    const texto = window.prompt(`Novo valor da mensalidade de ${l.nomeFantasia} (vale a partir da próxima gerada):`, l.valorMensal.toFixed(2).replace('.', ','));
    if (texto === null) return;
    const valor = Number(texto.trim().replace(/\./g, '').replace(',', '.'));
    if (isNaN(valor) || valor < 0) return window.alert('Digite um valor válido, por exemplo 149,90.');
    rodar(() => admin.alterarValor(l.id, Math.round(valor * 100) / 100), 'Valor da mensalidade alterado.');
  };

  return (
    <li className="p-4">
      <div className="flex flex-col gap-4 lg:flex-row lg:items-center">
        <div className="flex min-w-0 flex-1 items-start gap-3">
          <span className="hidden h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-slate-100 text-slate-600 sm:flex">
            <Building2 className="h-5 w-5" />
          </span>
          <div className="min-w-0">
            <p className="font-semibold text-slate-900">{l.nomeFantasia}</p>
            <p className="text-sm text-slate-600">
              {[l.cidade && `${l.cidade}/${l.uf}`, plural(l.vendedores, 'vendedor', 'vendedores')].filter(Boolean).join(' · ')}
            </p>
            <p className="truncate text-sm text-slate-600">{l.donoEmail ?? 'sem dono cadastrado'}</p>
          </div>
        </div>

        <div className="grid grid-cols-2 gap-x-6 gap-y-2 text-sm sm:grid-cols-4 lg:w-[34rem] lg:shrink-0">
          <div>
            <p className="text-slate-600">Situação</p>
            <span className={`mt-0.5 inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 font-semibold ${s.classe}`}>
              <Icone className="h-3.5 w-3.5" /> {s.rotulo}
            </span>
          </div>
          <div>
            <p className="text-slate-600">Mensalidade</p>
            <button type="button" onClick={mudarValor} title="Mudar o valor" className="font-semibold text-slate-900 tabular-nums hover:underline">
              {l.valorMensal > 0 ? formatarMoeda(l.valorMensal) : 'Grátis'}
            </button>
          </div>
          <div>
            <p className="text-slate-600">{prox ? 'Vencimento' : l.situacao === 'EmTeste' ? 'Teste acaba' : 'Próxima'}</p>
            <p className={`font-semibold tabular-nums ${prox?.atrasada ? 'text-red-700' : 'text-slate-900'}`}>
              {prox ? formatarDataCurta(prox.vencimento) : l.situacao === 'EmTeste' ? formatarDataCurta(l.fimTeste) : '—'}
            </p>
            {prox?.atrasada ? (
              <p className="text-xs text-red-700">
                {l.mensalidadesEmAtraso > 1 ? `${l.mensalidadesEmAtraso} atrasadas · ${formatarMoeda(l.valorEmAtraso)}` : `há ${plural(-dias, 'dia', 'dias')}`}
              </p>
            ) : (
              (prox || l.situacao === 'EmTeste') && <p className="text-xs text-slate-600">{dias === 0 ? 'hoje' : dias > 0 ? `em ${plural(dias, 'dia', 'dias')}` : ''}</p>
            )}
          </div>
          <div>
            <p className="text-slate-600">Último pagamento</p>
            <p className="font-medium text-slate-900 tabular-nums">{l.ultimoPagamento ? formatarDataCurta(l.ultimoPagamento) : '—'}</p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 lg:w-52 lg:shrink-0 lg:justify-end">
          {prox && l.situacao !== 'Cancelada' && (
            <button
              type="button"
              disabled={ocupado}
              onClick={() => rodar(() => admin.pagar(prox.id), `Mensalidade de ${mesPorExtenso(prox.competencia)} registrada como paga.`)}
              className="btn-tactile inline-flex items-center gap-1.5 rounded-lg bg-emerald-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70"
            >
              {ocupado && <Loader2 className="h-4 w-4 animate-spin" />} Registrar pagamento
            </button>
          )}
          <button
            type="button"
            onClick={alternar}
            aria-expanded={aberta}
            className="btn-tactile inline-flex items-center gap-1 rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm font-semibold text-slate-700 hover:bg-slate-50"
          >
            Detalhes <ChevronDown className={`h-4 w-4 transition-transform ${aberta ? 'rotate-180' : ''}`} />
          </button>
        </div>
      </div>

      {aberta && (
        <div className="mt-4 rounded-lg bg-slate-50 p-4 lg:ml-[3.25rem]">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div className="text-sm text-slate-600">
              <p>
                Documento {l.documento ? formatarDocumento(l.documento) : 'não informado'} · cliente desde {formatarDataCurta(l.criadaEm)} · vence todo dia{' '}
                {l.diaVencimento}
              </p>
              <p>
                {l.donoNome ? `Dono: ${l.donoNome}` : 'Sem dono cadastrado'}
                {l.telefone ? ` · ${l.telefone}` : ''}
              </p>
              <button type="button" onClick={() => setEditando(true)} className="mt-1 inline-flex items-center gap-1 font-semibold text-emerald-700 hover:underline">
                <Pencil className="h-3.5 w-3.5" /> Editar dados
              </button>
              {l.donoId && (
                <button type="button" onClick={() => setSenhaNova(true)} className="ml-4 mt-1 inline-flex items-center gap-1 font-semibold text-emerald-700 hover:underline">
                  <KeyRound className="h-3.5 w-3.5" /> Senha nova do dono
                </button>
              )}
            </div>
            {l.situacao === 'Cancelada' ? (
              <button type="button" disabled={ocupado} onClick={() => rodar(() => admin.reativar(l.id), `${l.nomeFantasia} reativada.`)} className="btn-tactile rounded-lg border border-emerald-600 px-3 py-1.5 text-sm font-semibold text-emerald-700 hover:bg-emerald-50">
                Reativar loja
              </button>
            ) : (
              <button
                type="button"
                disabled={ocupado}
                onClick={() => window.confirm(`Cancelar ${l.nomeFantasia}? Ninguém da loja vai conseguir entrar (os dados ficam guardados).`) && rodar(() => admin.cancelar(l.id), `${l.nomeFantasia} cancelada.`)}
                className="btn-tactile rounded-lg border border-red-300 px-3 py-1.5 text-sm font-semibold text-red-700 hover:bg-red-50"
              >
                Cancelar loja
              </button>
            )}
          </div>

          <p className="mt-4 text-sm font-semibold text-slate-800">Mensalidades</p>
          {historico === null ? (
            <p className="mt-2 flex items-center gap-2 text-sm text-slate-600"><Loader2 className="h-4 w-4 animate-spin" /> Carregando…</p>
          ) : historico.length === 0 ? (
            <p className="mt-2 text-sm text-slate-600">Nenhuma mensalidade gerada ainda {l.situacao === 'EmTeste' ? '(a loja está no período de teste)' : ''}.</p>
          ) : (
            <ul className="mt-2 divide-y divide-slate-200 rounded-lg border border-slate-200 bg-white text-sm">
              {historico.map((m) => (
                <li key={m.id} className="flex flex-wrap items-center justify-between gap-3 px-3 py-2">
                  <span className="min-w-[9rem] font-medium text-slate-900 first-letter:uppercase">{mesPorExtenso(m.competencia)}</span>
                  <span className="tabular-nums text-slate-600">vence {formatarDataCurta(m.vencimento)}</span>
                  <span className="tabular-nums font-semibold text-slate-900">{m.valor > 0 ? formatarMoeda(m.valor) : 'Grátis'}</span>
                  {m.pagaEm ? (
                    <span className="inline-flex items-center gap-2">
                      <span className="text-emerald-700">paga em {formatarDataCurta(m.pagaEm)}</span>
                      <button type="button" disabled={ocupado} onClick={() => rodar(() => admin.desfazerPagamento(m.id), 'Pagamento desfeito.')} title="Desfazer pagamento" aria-label={`Desfazer pagamento de ${mesPorExtenso(m.competencia)}`} className="rounded p-1 text-slate-500 hover:bg-slate-100 hover:text-slate-800">
                        <Undo2 className="h-4 w-4" />
                      </button>
                    </span>
                  ) : (
                    <button type="button" disabled={ocupado} onClick={() => rodar(() => admin.pagar(m.id), `Mensalidade de ${mesPorExtenso(m.competencia)} registrada como paga.`)} className={`font-semibold hover:underline ${m.atrasada ? 'text-red-700' : 'text-emerald-700'}`}>
                      {m.atrasada ? 'Atrasada · registrar pagamento' : 'Registrar pagamento'}
                    </button>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
      {senhaNova && <SenhaNovaDono loja={l} onFechar={() => setSenhaNova(false)} />}
      {editando && <EditarLojaForm loja={l} onSalvo={() => executar(async () => {}, 'Dados da loja salvos.')} onFechar={() => setEditando(false)} />}
    </li>
  );
}

function Cartao(props: { icone: typeof Wallet; titulo: string; valor: string; detalhe: string; cor?: string; onClick?: () => void }) {
  const Icone = props.icone;
  const conteudo = (
    <>
      <p className="flex items-center gap-2 text-sm font-semibold text-slate-700">
        <Icone className="h-4 w-4 text-slate-500" /> {props.titulo}
      </p>
      <p className={`mt-2 text-2xl font-bold tabular-nums ${props.cor ?? 'text-slate-900'}`}>{props.valor}</p>
      <p className="text-sm text-slate-600">{props.detalhe}</p>
    </>
  );
  return props.onClick ? (
    <button type="button" onClick={props.onClick} className="btn-tactile rounded-xl border border-slate-200 bg-white p-4 text-left hover:border-slate-300 hover:shadow-sm">
      {conteudo}
    </button>
  ) : (
    <div className="rounded-xl border border-slate-200 bg-white p-4">{conteudo}</div>
  );
}
