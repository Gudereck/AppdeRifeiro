import React, { useState } from 'react';
import { AlertTriangle, Building2, CheckCircle2, Clock, FlaskConical, Search, Wallet, XCircle } from 'lucide-react';
import { Loja, StatusAssinatura, Usuario } from '../types/domain';
import { formatarDataCurta, formatarMoeda } from '../services/calculadoraParcelas';
import { diasEntre, plural, quandoRelativo, somarMeses } from '../services/datas';
import { BotaoSair } from './OwnerDashboard';

interface AdminPanelProps {
  lojas: Loja[];
  usuarios: Usuario[];
  hoje: string;
  usuarioNome: string;
  onSair: () => void;
  onAtualizarLoja: (lojaId: string, parcial: Partial<Loja>) => void;
}

type Filtro = 'todas' | StatusAssinatura;

const SITUACAO: Record<StatusAssinatura, { rotulo: string; classe: string; icone: typeof CheckCircle2 }> = {
  Ativa: { rotulo: 'Em dia', classe: 'bg-emerald-50 text-emerald-800', icone: CheckCircle2 },
  Atrasada: { rotulo: 'Atrasada', classe: 'bg-red-50 text-red-700', icone: AlertTriangle },
  EmTeste: { rotulo: 'Em teste', classe: 'bg-sky-50 text-sky-800', icone: FlaskConical },
  Cancelada: { rotulo: 'Cancelada', classe: 'bg-slate-200 text-slate-700', icone: XCircle },
};

export const AdminPanel: React.FC<AdminPanelProps> = ({ lojas, usuarios, hoje, usuarioNome, onSair, onAtualizarLoja }) => {
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const [busca, setBusca] = useState('');

  const por = (st: StatusAssinatura) => lojas.filter((l) => l.statusAssinatura === st);
  const pagantes = lojas.filter((l) => l.statusAssinatura === 'Ativa' || l.statusAssinatura === 'Atrasada');
  const receitaMensal = pagantes.reduce((s, l) => s + l.valorMensalidade, 0);
  const emAtraso = por('Atrasada').reduce((s, l) => s + l.valorMensalidade, 0);

  // Atrasadas primeiro, depois quem vence antes.
  const ordem: Record<StatusAssinatura, number> = { Atrasada: 0, Ativa: 1, EmTeste: 2, Cancelada: 3 };
  const visiveis = lojas
    .filter((l) => filtro === 'todas' || l.statusAssinatura === filtro)
    .filter((l) => {
      const t = busca.trim().toLowerCase();
      return !t || l.nome.toLowerCase().includes(t) || l.cidade.toLowerCase().includes(t);
    })
    .sort(
      (a, b) =>
        ordem[a.statusAssinatura] - ordem[b.statusAssinatura] ||
        a.vencimentoMensalidade.localeCompare(b.vencimentoMensalidade),
    );

  const registrarPagamento = (l: Loja) =>
    onAtualizarLoja(l.id, {
      statusAssinatura: 'Ativa',
      ultimoPagamentoMensalidade: hoje,
      vencimentoMensalidade: somarMeses(l.vencimentoMensalidade, 1),
    });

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
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wide text-emerald-700">Administração</p>
            <h1 className="text-lg font-bold text-slate-900 sm:text-xl">Lojas e mensalidades</h1>
          </div>
          <BotaoSair nome={usuarioNome} onSair={onSair} />
        </div>
      </header>

      <main className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6">
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <Cartao icone={Wallet} titulo="Receita por mês" valor={formatarMoeda(receitaMensal)} detalhe={`${plural(pagantes.length, 'loja pagante', 'lojas pagantes')}`} />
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
                placeholder="Buscar loja ou cidade"
                className="w-full rounded-lg border border-slate-300 py-2 pl-9 pr-3 text-sm placeholder:text-slate-500 focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20"
              />
            </div>
          </div>

          {visiveis.length === 0 ? (
            <p className="px-4 py-12 text-center text-sm text-slate-600">Nenhuma loja neste filtro.</p>
          ) : (
            <ul className="divide-y divide-slate-100">
              {visiveis.map((l) => {
                const s = SITUACAO[l.statusAssinatura];
                const Icone = s.icone;
                const dono = usuarios.find((u) => u.lojaId === l.id && u.perfil === 'Dono');
                const equipe = usuarios.filter((u) => u.lojaId === l.id && u.perfil === 'Vendedor' && u.ativo).length;
                const diasAtraso = -diasEntre(hoje, l.vencimentoMensalidade);
                return (
                  <li key={l.id} className="flex flex-col gap-4 p-4 lg:flex-row lg:items-center">
                    <div className="flex min-w-0 flex-1 items-start gap-3">
                      <span className="hidden h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-slate-100 text-slate-600 sm:flex">
                        <Building2 className="h-5 w-5" />
                      </span>
                      <div className="min-w-0">
                        <p className="font-semibold text-slate-900">{l.nome}</p>
                        <p className="text-sm text-slate-600">
                          {l.cidade} · {plural(equipe, 'vendedor', 'vendedores')}
                        </p>
                        <p className="truncate text-sm text-slate-600">{dono?.email ?? 'sem dono cadastrado'}</p>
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
                        <p className="font-semibold text-slate-900 tabular-nums">
                          {l.valorMensalidade > 0 ? formatarMoeda(l.valorMensalidade) : 'Grátis'}
                        </p>
                      </div>
                      <div>
                        <p className="text-slate-600">{l.statusAssinatura === 'EmTeste' ? 'Teste acaba' : 'Vencimento'}</p>
                        <p className={`font-semibold tabular-nums ${l.statusAssinatura === 'Atrasada' ? 'text-red-700' : 'text-slate-900'}`}>
                          {formatarDataCurta(l.vencimentoMensalidade)}
                        </p>
                        <p className="text-xs text-slate-600">
                          {l.statusAssinatura === 'Atrasada' && diasAtraso > 0
                            ? `atrasada há ${plural(diasAtraso, 'dia', 'dias')}`
                            : quandoRelativo(hoje, l.vencimentoMensalidade)}
                        </p>
                      </div>
                      <div>
                        <p className="text-slate-600">Último pagamento</p>
                        <p className="font-medium text-slate-900 tabular-nums">
                          {l.ultimoPagamentoMensalidade ? formatarDataCurta(l.ultimoPagamentoMensalidade) : '—'}
                        </p>
                      </div>
                    </div>

                    <div className="flex flex-wrap gap-2 lg:w-44 lg:shrink-0 lg:justify-end">
                      {(l.statusAssinatura === 'Ativa' || l.statusAssinatura === 'Atrasada') && (
                        <button
                          type="button"
                          onClick={() => registrarPagamento(l)}
                          className="btn-tactile rounded-lg bg-emerald-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-emerald-700"
                        >
                          Registrar pagamento
                        </button>
                      )}
                      <select
                        aria-label={`Mudar situação de ${l.nome}`}
                        value={l.statusAssinatura}
                        onChange={(e) => onAtualizarLoja(l.id, { statusAssinatura: e.target.value as StatusAssinatura })}
                        className="rounded-lg border border-slate-300 bg-white px-2 py-1.5 text-sm text-slate-700 focus:border-emerald-600 focus:outline-none"
                      >
                        {(Object.keys(SITUACAO) as StatusAssinatura[]).map((st) => (
                          <option key={st} value={st}>
                            {SITUACAO[st].rotulo}
                          </option>
                        ))}
                      </select>
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
        </div>

        <p className="text-sm text-slate-600">
          Loja <strong>atrasada</strong> continua cobrando os clientes, mas não registra vendas novas. Loja{' '}
          <strong>cancelada</strong> não consegue entrar no sistema.
        </p>
      </main>
    </div>
  );
};

function Cartao(props: {
  icone: typeof Wallet;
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
