import React, { useMemo, useState } from 'react';
import {
  AlertCircle,
  ArrowLeft,
  Check,
  CheckCircle2,
  ChevronRight,
  ImageOff,
  LocateFixed,
  MessageCircle,
  Minus,
  Plus,
  Search,
  ShoppingBag,
  UserPlus,
  X,
} from 'lucide-react';
import { Cliente, FrequenciaParcelas, Loja, ModalidadeVenda, Produto, Usuario, Variacao } from '../types/domain';
import { descreverVariacao, faixaDePreco, nomeComVariacao, nomeDoItem, temOpcoes, variacoesAtivas } from '../services/variacoes';
import {
  calcularParcelas,
  formatarDataCurta,
  formatarMoeda,
  lojaPodeCriarVendas,
  MAXIMO_PARCELAS,
  obterSaldoParcela,
} from '../services/calculadoraParcelas';
import { plural, somarMeses } from '../services/datas';
import type { Venda } from '../types/domain';

/** Endereço em partes, como no banco (1ª forma normal). A cidade é a da loja. */
export interface ClienteNovo {
  nome: string;
  telefone: string;
  logradouro: string;
  numero: string;
  complemento?: string;
  bairro: string;
  referencia?: string;
  latitude?: number;
  longitude?: number;
}

export interface PedidoVenda {
  modalidade: ModalidadeVenda;
  clienteId: string;
  /** Cada item é uma cor/tamanho (a variação) do produto. */
  itens: { produto: Produto; variacao: Variacao; quantidade: number }[];
  /** Crediário */
  entrada: number;
  frequencia: FrequenciaParcelas;
  quantidadeParcelas: number;
  primeiroVencimento: string;
  /** Consignado: quando voltar para o acerto */
  previsaoAcerto?: string;
}

interface NovaVendaProps {
  vendedor: Usuario;
  loja: Loja;
  clientes: Cliente[];
  vendas: Venda[];
  produtos: Produto[];
  hoje: string;
  /** Cliente já escolhido (ex.: vender de novo para quem está na rota). */
  clienteInicialId?: string;
  onCadastrarCliente: (c: ClienteNovo) => Promise<Cliente>;
  onConfirmar: (pedido: PedidoVenda) => Promise<Venda>;
  onFechar: () => void;
}

type Passo = 'cliente' | 'produtos' | 'pagamento' | 'pronto';

const PASSOS: { id: Exclude<Passo, 'pronto'>; rotulo: string }[] = [
  { id: 'cliente', rotulo: 'Cliente' },
  { id: 'produtos', rotulo: 'Produtos' },
  { id: 'pagamento', rotulo: 'Pagamento' },
];

const FREQUENCIAS: { id: FrequenciaParcelas; rotulo: string }[] = [
  { id: 'Semanal', rotulo: 'Semanal' },
  { id: 'Quinzenal', rotulo: 'Quinzenal' },
  { id: 'Mensal', rotulo: 'Mensal' },
];

const paraNumero = (s: string) => (s.trim() === '' ? 0 : Number(s.trim().replace(/\./g, '').replace(',', '.')));
const somarDias = (iso: string, dias: number) => {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(a, m - 1, d + dias)).toISOString().slice(0, 10);
};
/** RN-23: a 1ª parcela vence um período depois da venda. */
const vencimentoPadrao = (hoje: string, f: FrequenciaParcelas) =>
  f === 'Semanal' ? somarDias(hoje, 7) : f === 'Quinzenal' ? somarDias(hoje, 15) : somarMeses(hoje, 1);

export const NovaVenda: React.FC<NovaVendaProps> = ({
  vendedor,
  loja,
  clientes,
  vendas,
  produtos,
  hoje,
  clienteInicialId,
  onCadastrarCliente,
  onConfirmar,
  onFechar,
}) => {
  const [passo, setPasso] = useState<Passo>(clienteInicialId ? 'produtos' : 'cliente');
  const [clienteId, setClienteId] = useState<string | null>(clienteInicialId ?? null);
  const [carrinho, setCarrinho] = useState<Record<string, number>>({});
  const [entradaTexto, setEntradaTexto] = useState('');
  const [frequencia, setFrequencia] = useState<FrequenciaParcelas>('Mensal');
  const [qtdParcelas, setQtdParcelas] = useState(3);
  const [vencimento, setVencimento] = useState(() => vencimentoPadrao(hoje, 'Mensal'));
  const [vencimentoEditado, setVencimentoEditado] = useState(false);
  const [modalidade, setModalidade] = useState<ModalidadeVenda>('Crediario');
  const [previsaoAcerto, setPrevisaoAcerto] = useState(() => somarDias(hoje, 15));
  const [vendaFeita, setVendaFeita] = useState<Venda | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [erroEnvio, setErroEnvio] = useState<string | null>(null);
  const consignado = modalidade === 'Consignado';

  const cliente = clientes.find((c) => c.id === clienteId) ?? null;
  const itens = produtos.flatMap((produto) =>
    produto.variacoes
      .filter((v) => (carrinho[v.id] ?? 0) > 0)
      .map((variacao) => ({ produto, variacao, quantidade: carrinho[variacao.id] })),
  );
  const total = Math.round(itens.reduce((s, i) => s + i.variacao.preco * i.quantidade, 0) * 100) / 100;
  const qtdItens = itens.reduce((s, i) => s + i.quantidade, 0);
  const entrada = paraNumero(entradaTexto);
  const parcelado = Math.round((total - (isNaN(entrada) ? 0 : entrada)) * 100) / 100;

  // RN-19, RN-21: a entrada vai de zero até menos que o total
  const erroEntrada = isNaN(entrada)
    ? 'Valor inválido.'
    : entrada < 0
      ? 'A entrada não pode ser negativa.'
      : Math.round(entrada * 100) / 100 !== entrada
        ? 'Use no máximo 2 casas depois da vírgula.'
        : total > 0 && entrada >= total
          ? `A entrada precisa ser menor que o total (${formatarMoeda(total)}).`
          : null;
  const erroVencimento = vencimento < hoje ? 'O primeiro vencimento não pode ser no passado.' : null;

  const simulacao = useMemo(() => {
    if (erroEntrada || erroVencimento || parcelado <= 0) return [];
    try {
      return calcularParcelas(parcelado, qtdParcelas, frequencia, vencimento);
    } catch {
      return [];
    }
  }, [erroEntrada, erroVencimento, parcelado, qtdParcelas, frequencia, vencimento]);

  const podeVender = lojaPodeCriarVendas(loja); // RN-04
  const erroAcerto = previsaoAcerto < hoje ? 'A data do acerto não pode ser no passado.' : null;
  const podeConfirmar = podeVender && (consignado ? !erroAcerto && qtdItens > 0 : simulacao.length > 0);

  const trocarFrequencia = (f: FrequenciaParcelas) => {
    setFrequencia(f);
    if (!vencimentoEditado) setVencimento(vencimentoPadrao(hoje, f));
  };

  const mudarQtd = (id: string, delta: number) =>
    setCarrinho((c) => {
      const n = Math.max(0, (c[id] ?? 0) + delta);
      const { [id]: _, ...resto } = c;
      return n === 0 ? resto : { ...resto, [id]: n };
    });

  const confirmar = async () => {
    if (!cliente || !podeConfirmar || enviando) return;
    setEnviando(true);
    setErroEnvio(null);
    try {
      const venda = await onConfirmar({
        modalidade,
        clienteId: cliente.id,
        itens,
        entrada: consignado || isNaN(entrada) ? 0 : entrada,
        frequencia,
        quantidadeParcelas: qtdParcelas,
        primeiroVencimento: vencimento,
        previsaoAcerto: consignado ? previsaoAcerto : undefined,
      });
      setVendaFeita(venda);
      setPasso('pronto');
    } catch (e) {
      setErroEnvio((e as Error).message);
    } finally {
      setEnviando(false);
    }
  };

  const voltar = () => {
    if (passo === 'produtos') setPasso('cliente');
    else if (passo === 'pagamento') setPasso('produtos');
    else onFechar();
  };

  const indice = PASSOS.findIndex((p) => p.id === passo);

  return (
    <div className="fixed inset-0 z-40 flex flex-col bg-[#f3f5f4]" role="dialog" aria-modal="true" aria-label="Nova venda">
      {/* Cabeçalho com os passos */}
      <header className="faixa-marca text-white">
        <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 pb-3 pt-3 sm:px-6">
          {passo !== 'pronto' && (
            <button
              type="button"
              onClick={voltar}
              className="btn-tactile -ml-2 rounded-full p-2 text-white/80 hover:bg-white/10 hover:text-white"
              aria-label={passo === 'cliente' ? 'Fechar' : 'Voltar'}
            >
              {passo === 'cliente' ? <X className="h-5 w-5" /> : <ArrowLeft className="h-5 w-5" />}
            </button>
          )}
          <div className="min-w-0 flex-1">
            <p className="text-xs font-semibold uppercase tracking-wider text-emerald-200/90">Nova venda</p>
            <p className="truncate text-base font-bold">
              {passo === 'pronto' ? 'Venda registrada' : cliente ? cliente.nome : 'Para quem é a venda?'}
            </p>
          </div>
          {passo !== 'pronto' && qtdItens > 0 && (
            <span className="inline-flex items-center gap-1.5 rounded-full bg-white/10 px-3 py-1 text-sm font-semibold tabular-nums">
              <ShoppingBag className="h-4 w-4" /> {formatarMoeda(total)}
            </span>
          )}
        </div>
        {passo !== 'pronto' && (
          <ol className="mx-auto flex max-w-3xl gap-2 px-4 pb-4 sm:px-6">
            {PASSOS.map((p, i) => (
              <li key={p.id} className="flex-1">
                <div className={`h-1 rounded-full ${i <= indice ? 'bg-emerald-300' : 'bg-white/15'}`} />
                <p className={`mt-1.5 text-xs font-semibold ${i <= indice ? 'text-white' : 'text-white/50'}`}>
                  {i + 1}. {p.rotulo}
                </p>
              </li>
            ))}
          </ol>
        )}
      </header>

      <div className="flex-1 overflow-y-auto">
        <div className="mx-auto max-w-3xl px-4 py-5 sm:px-6">
          {!podeVender && passo !== 'pronto' && (
            <p className="mb-4 flex items-start gap-2 rounded-xl bg-red-50 p-3 text-sm font-medium text-red-800">
              <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" />
              A mensalidade da loja está pendente, então novas vendas estão bloqueadas. Você ainda pode cobrar normalmente.
            </p>
          )}

          {passo === 'cliente' && (
            <PassoCliente
              clientes={clientes}
              vendas={vendas}
              selecionado={clienteId}
              onEscolher={(id) => {
                setClienteId(id);
                setPasso('produtos');
              }}
              onCadastrar={async (dados) => {
                const novo = await onCadastrarCliente(dados);
                setClienteId(novo.id);
                setPasso('produtos');
              }}
            />
          )}

          {passo === 'produtos' && <PassoProdutos produtos={produtos} carrinho={carrinho} onMudar={mudarQtd} />}

          {passo === 'pagamento' && (
            <div className="animate-tela space-y-4">
              {/* Itens */}
              <section className="card p-4">
                <div className="flex items-center justify-between">
                  <h2 className="font-bold text-slate-900">Itens</h2>
                  <button type="button" onClick={() => setPasso('produtos')} className="text-sm font-semibold text-emerald-700 hover:underline">
                    Alterar
                  </button>
                </div>
                <ul className="mt-2 divide-y divide-slate-100">
                  {itens.map(({ produto, variacao, quantidade }) => (
                    <li key={variacao.id} className="flex items-baseline justify-between gap-3 py-2 text-sm">
                      <span className="min-w-0 text-slate-700">
                        <span className="font-semibold tabular-nums text-slate-900">{quantidade}×</span>{" "}
                        {nomeComVariacao(produto.nome, descreverVariacao(variacao))}
                      </span>
                      <span className="shrink-0 font-semibold tabular-nums text-slate-900">
                        {formatarMoeda(variacao.preco * quantidade)}
                      </span>
                    </li>
                  ))}
                </ul>
                <div className="mt-2 flex items-baseline justify-between border-t border-slate-200 pt-3">
                  <span className="font-semibold text-slate-700">Total</span>
                  <span className="text-xl font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</span>
                </div>
              </section>

              {erroEnvio && (
                <p role="alert" className="flex items-start gap-2 rounded-xl bg-red-50 p-3 text-sm font-medium text-red-800">
                  <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {erroEnvio}
                </p>
              )}

              {/* Jeito de vender */}
              <section className="card p-4">
                <span className="rotulo">Como vai ser a venda?</span>
                <div className="grid grid-cols-2 gap-2" role="radiogroup" aria-label="Modalidade da venda">
                  {(
                    [
                      { id: 'Crediario', titulo: 'Crediário', texto: 'Vende agora, recebe em parcelas' },
                      { id: 'Consignado', titulo: 'Consignado', texto: 'Deixa a mercadoria e acerta depois' },
                    ] as const
                  ).map((m) => (
                    <button
                      key={m.id}
                      type="button"
                      role="radio"
                      aria-checked={modalidade === m.id}
                      onClick={() => setModalidade(m.id)}
                      className={`btn-tactile rounded-xl p-3 text-left ring-1 ring-inset ${
                        modalidade === m.id ? 'bg-emerald-50 ring-2 ring-emerald-600' : 'bg-white ring-slate-200 hover:bg-slate-50'
                      }`}
                    >
                      <span className="block font-bold text-slate-900">{m.titulo}</span>
                      <span className="block text-sm text-slate-600">{m.texto}</span>
                    </button>
                  ))}
                </div>
              </section>

              {consignado && (
                <section className="card space-y-4 p-4">
                  <div>
                    <label htmlFor="acerto" className="rotulo">
                      Quando você volta para o acerto?
                    </label>
                    <input
                      id="acerto"
                      type="date"
                      min={hoje}
                      value={previsaoAcerto}
                      onChange={(e) => setPrevisaoAcerto(e.target.value)}
                      className={`campo tabular-nums sm:max-w-xs ${erroAcerto ? 'border-red-400' : ''}`}
                    />
                    <div className="mt-2 flex flex-wrap gap-2">
                      {[7, 15, 30].map((d) => (
                        <button key={d} type="button" onClick={() => setPrevisaoAcerto(somarDias(hoje, d))} className="chip chip-inativo">
                          Em {d} dias
                        </button>
                      ))}
                    </div>
                    {erroAcerto && <p className="mt-2 text-sm font-medium text-red-700">{erroAcerto}</p>}
                  </div>
                  <p className="rounded-xl bg-slate-50 p-3 text-sm text-slate-700">
                    O cliente não paga nada agora. No dia do acerto você marca o que ele ficou, o que devolveu e recebe o valor.
                  </p>
                </section>
              )}

              {/* Condições do crediário */}
              {!consignado && (
              <section className="card space-y-5 p-4">
                <div>
                  <label htmlFor="entrada" className="rotulo">
                    Entrada <span className="font-normal text-slate-500">(o que o cliente paga agora)</span>
                  </label>
                  <div className="relative">
                    <span className="pointer-events-none absolute inset-y-0 left-3.5 flex items-center font-semibold text-slate-500">R$</span>
                    <input
                      id="entrada"
                      inputMode="decimal"
                      value={entradaTexto}
                      onChange={(e) => setEntradaTexto(e.target.value)}
                      onFocus={(e) => e.target.select()}
                      placeholder="0,00"
                      className={`campo pl-11 text-lg font-bold tabular-nums ${erroEntrada ? 'border-red-400 focus:ring-red-500/15' : ''}`}
                    />
                  </div>
                  <div className="mt-2 flex flex-wrap gap-2">
                    {[0, 0.1, 0.2, 0.3].map((pct) => {
                      const v = Math.floor(total * pct);
                      return (
                        <button
                          key={pct}
                          type="button"
                          onClick={() => setEntradaTexto(v === 0 ? '' : v.toFixed(2).replace('.', ','))}
                          className="chip chip-inativo tabular-nums"
                        >
                          {pct === 0 ? 'Sem entrada' : `${pct * 100}% · ${formatarMoeda(v)}`}
                        </button>
                      );
                    })}
                  </div>
                  {erroEntrada && (
                    <p className="mt-2 flex items-center gap-1.5 text-sm font-medium text-red-700">
                      <AlertCircle className="h-4 w-4 shrink-0" /> {erroEntrada}
                    </p>
                  )}
                </div>

                <div>
                  <span className="rotulo">De quanto em quanto tempo paga</span>
                  <div className="grid grid-cols-3 gap-2">
                    {FREQUENCIAS.map((f) => (
                      <button
                        key={f.id}
                        type="button"
                        onClick={() => trocarFrequencia(f.id)}
                        aria-pressed={frequencia === f.id}
                        className={`btn-tactile rounded-xl py-2.5 text-sm font-semibold ${
                          frequencia === f.id ? 'bg-slate-900 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                        }`}
                      >
                        {f.rotulo}
                      </button>
                    ))}
                  </div>
                </div>

                <div>
                  <span className="rotulo">Em quantas vezes</span>
                  <div className="sem-barra -mx-1 flex gap-1.5 overflow-x-auto px-1 pb-1">
                    {Array.from({ length: MAXIMO_PARCELAS }, (_, i) => i + 1).map((n) => (
                      <button
                        key={n}
                        type="button"
                        onClick={() => setQtdParcelas(n)}
                        aria-pressed={qtdParcelas === n}
                        className={`btn-tactile h-11 w-11 shrink-0 rounded-xl text-sm font-bold tabular-nums ${
                          qtdParcelas === n ? 'bg-emerald-600 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                        }`}
                      >
                        {n}x
                      </button>
                    ))}
                  </div>
                </div>

                <div>
                  <label htmlFor="vencimento" className="rotulo">
                    1ª parcela vence em
                  </label>
                  <input
                    id="vencimento"
                    type="date"
                    min={hoje}
                    value={vencimento}
                    onChange={(e) => {
                      setVencimento(e.target.value);
                      setVencimentoEditado(true);
                    }}
                    className={`campo tabular-nums sm:max-w-xs ${erroVencimento ? 'border-red-400' : ''}`}
                  />
                  {erroVencimento && <p className="mt-2 text-sm font-medium text-red-700">{erroVencimento}</p>}
                </div>
              </section>
              )}

              {/* Simulação (igual à CalculadoraParcelas do servidor, RN-22) */}
              {!consignado && simulacao.length > 0 && (
                <section className="card overflow-hidden">
                  <div className="flex items-baseline justify-between gap-3 bg-emerald-50 px-4 py-3">
                    <p className="font-semibold text-emerald-900">
                      {qtdParcelas}x de <span className="tabular-nums">{formatarMoeda(simulacao[0].valor)}</span>
                    </p>
                    <p className="text-sm text-emerald-800 tabular-nums">
                      {entrada > 0 ? `${formatarMoeda(entrada)} de entrada + ` : ''}
                      {formatarMoeda(parcelado)}
                    </p>
                  </div>
                  <ul className="divide-y divide-slate-100 text-sm">
                    {simulacao.map((p) => (
                      <li key={p.numero} className="flex justify-between px-4 py-2 tabular-nums">
                        <span className="text-slate-600">
                          {p.numero}ª · {formatarDataCurta(p.vencimento)}
                        </span>
                        <span className="font-semibold text-slate-900">{formatarMoeda(p.valor)}</span>
                      </li>
                    ))}
                  </ul>
                </section>
              )}
            </div>
          )}

          {passo === 'pronto' && vendaFeita && cliente && (
            <VendaPronta venda={vendaFeita} cliente={cliente} vendedor={vendedor} loja={loja} onFechar={onFechar} />
          )}
        </div>
      </div>

      {/* Barra de ação fixa embaixo */}
      {passo === 'produtos' && (
        <footer className="border-t border-slate-200 bg-white/95 backdrop-blur">
          <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 py-3 sm:px-6">
            <div className="min-w-0 flex-1">
              <p className="text-xs font-medium text-slate-500">{qtdItens ? plural(qtdItens, 'item', 'itens') : 'Nenhum item'}</p>
              <p className="text-lg font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</p>
            </div>
            <button type="button" disabled={qtdItens === 0} onClick={() => setPasso('pagamento')} className="btn-primario px-6 py-3">
              Continuar <ChevronRight className="h-4 w-4" />
            </button>
          </div>
        </footer>
      )}
      {passo === 'pagamento' && (
        <footer className="border-t border-slate-200 bg-white/95 backdrop-blur">
          <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 py-3 sm:px-6">
            <div className="min-w-0 flex-1">
              <p className="text-xs font-medium text-slate-500">{consignado ? 'Valor deixado' : 'Total da venda'}</p>
              <p className="text-lg font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</p>
            </div>
            <button type="button" disabled={!podeConfirmar || enviando} onClick={confirmar} className="btn-primario px-6 py-3">
              <Check className="h-4 w-4" /> {enviando ? 'Enviando…' : consignado ? 'Deixar mercadoria' : 'Confirmar venda'}
            </button>
          </div>
        </footer>
      )}
    </div>
  );
};

// ------------------------------------------------------------------

function PassoCliente(props: {
  clientes: Cliente[];
  vendas: Venda[];
  selecionado: string | null;
  onEscolher: (id: string) => void;
  onCadastrar: (c: ClienteNovo) => Promise<void>;
}) {
  const [busca, setBusca] = useState('');
  const [cadastrando, setCadastrando] = useState(false);
  const termo = busca.trim().toLowerCase();
  const lista = props.clientes
    .filter((c) => !termo || [c.nome, c.endereco, c.bairro ?? '', c.telefone].some((t) => t.toLowerCase().includes(termo)))
    .sort((a, b) => a.nome.localeCompare(b.nome));

  if (cadastrando) return <FormClienteNovo nomeInicial={busca} onCancelar={() => setCadastrando(false)} onSalvar={props.onCadastrar} />;

  return (
    <div className="animate-tela space-y-4">
      <button
        type="button"
        onClick={() => setCadastrando(true)}
        className="btn-tactile card flex w-full items-center gap-3 p-4 text-left hover:bg-emerald-50/40"
      >
        <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-emerald-600 text-white">
          <UserPlus className="h-5 w-5" />
        </span>
        <span className="flex-1">
          <span className="block font-bold text-slate-900">Cliente novo</span>
          <span className="block text-sm text-slate-600">Cadastrar na hora, na porta da casa</span>
        </span>
        <ChevronRight className="h-5 w-5 text-slate-400" />
      </button>

      <div>
        <div className="relative">
          <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="search"
            value={busca}
            onChange={(e) => setBusca(e.target.value)}
            placeholder="Buscar nos meus clientes"
            className="campo pl-10"
          />
        </div>
      </div>

      <ul className="card divide-y divide-slate-100 overflow-hidden">
        {lista.map((c) => {
          const devendo = props.vendas
            .filter((v) => v.clienteId === c.id)
            .flatMap((v) => v.parcelas)
            .reduce((s, p) => s + obterSaldoParcela(p), 0);
          return (
            <li key={c.id}>
              <button
                type="button"
                onClick={() => props.onEscolher(c.id)}
                className="flex w-full items-center gap-3 px-4 py-3 text-left hover:bg-slate-50"
              >
                <Avatar nome={c.nome} />
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-semibold text-slate-900">{c.nome}</span>
                  <span className="block truncate text-sm text-slate-600">{c.bairro ?? c.endereco}</span>
                </span>
                {devendo > 0 ? (
                  <span className="shrink-0 text-right text-xs text-slate-500">
                    deve
                    <span className="block text-sm font-semibold tabular-nums text-slate-800">{formatarMoeda(devendo)}</span>
                  </span>
                ) : (
                  <span className="shrink-0 rounded-full bg-emerald-50 px-2 py-0.5 text-xs font-semibold text-emerald-700">em dia</span>
                )}
                <ChevronRight className="h-4 w-4 shrink-0 text-slate-400" />
              </button>
            </li>
          );
        })}
        {lista.length === 0 && (
          <li className="px-4 py-8 text-center text-sm text-slate-600">
            Ninguém encontrado.{' '}
            <button type="button" onClick={() => setCadastrando(true)} className="font-semibold text-emerald-700 hover:underline">
              Cadastrar “{busca.trim()}”
            </button>
          </li>
        )}
      </ul>
    </div>
  );
}

function FormClienteNovo(props: { nomeInicial: string; onCancelar: () => void; onSalvar: (c: ClienteNovo) => Promise<void> }) {
  const [dados, setDados] = useState<ClienteNovo>({ nome: props.nomeInicial.trim(), telefone: '', logradouro: '', numero: '', bairro: '' });
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [gps, setGps] = useState<'nada' | 'buscando' | 'ok' | 'falhou'>('nada');
  const mudar = (campo: keyof ClienteNovo) => (e: React.ChangeEvent<HTMLInputElement>) => {
    setDados((d) => ({ ...d, [campo]: e.target.value }));
    setErro(null);
  };

  const pegarLocalizacao = () => {
    if (!navigator.geolocation) return setGps('falhou');
    setGps('buscando');
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setDados((d) => ({ ...d, latitude: pos.coords.latitude, longitude: pos.coords.longitude }));
        setGps('ok');
      },
      () => setGps('falhou'),
      { enableHighAccuracy: true, timeout: 10_000 },
    );
  };

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (salvando) return;
    // RN-14: nome, telefone e endereço (rua, número e bairro) são obrigatórios
    if (!dados.nome.trim() || !dados.telefone.trim()) return setErro('Preencha o nome e o telefone.');
    if (!dados.logradouro.trim() || !dados.numero.trim() || !dados.bairro.trim())
      return setErro('Preencha a rua, o número e o bairro.');
    if (dados.telefone.replace(/\D/g, '').length < 10) return setErro('Telefone com DDD, por favor.');
    setSalvando(true);
    try {
      await props.onSalvar({
        ...dados,
        nome: dados.nome.trim(),
        telefone: dados.telefone.trim(),
        logradouro: dados.logradouro.trim(),
        numero: dados.numero.trim(),
        complemento: dados.complemento?.trim() || undefined,
        bairro: dados.bairro.trim(),
        referencia: dados.referencia?.trim() || undefined,
      });
    } catch (err) {
      setErro((err as Error).message);
    } finally {
      setSalvando(false);
    }
  };

  return (
    <form onSubmit={salvar} className="animate-tela card space-y-4 p-4 sm:p-5" noValidate>
      <div>
        <h2 className="text-lg font-bold text-slate-900">Cliente novo</h2>
        <p className="text-sm text-slate-600">Ele entra na sua carteira de clientes.</p>
      </div>
      <label className="block">
        <span className="rotulo">Nome completo</span>
        <input value={dados.nome} onChange={mudar('nome')} autoComplete="off" className="campo" autoFocus />
      </label>
      <label className="block">
        <span className="rotulo">Telefone / WhatsApp</span>
        <input value={dados.telefone} onChange={mudar('telefone')} inputMode="tel" placeholder="(11) 90000-0000" className="campo tabular-nums" />
      </label>
      <div className="grid grid-cols-[1fr_6.5rem] gap-3">
        <label className="block">
          <span className="rotulo">Rua</span>
          <input value={dados.logradouro} onChange={mudar('logradouro')} placeholder="Rua das Flores" autoComplete="address-line1" className="campo" />
        </label>
        <label className="block">
          <span className="rotulo">Número</span>
          <input value={dados.numero} onChange={mudar('numero')} placeholder="142" inputMode="numeric" className="campo tabular-nums" />
        </label>
      </div>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <label className="block">
          <span className="rotulo">
            Complemento <span className="font-normal text-slate-500">(opcional)</span>
          </span>
          <input value={dados.complemento ?? ''} onChange={mudar('complemento')} placeholder="Casa 2, apto 12B…" className="campo" />
        </label>
        <label className="block">
          <span className="rotulo">Bairro</span>
          <input value={dados.bairro} onChange={mudar('bairro')} className="campo" />
        </label>
      </div>
      <div>
        <label className="block">
          <span className="rotulo">
            Ponto de referência <span className="font-normal text-slate-500">(opcional)</span>
          </span>
          <input value={dados.referencia ?? ''} onChange={mudar('referencia')} className="campo" />
        </label>
      </div>

      {/* RN-15: sem localização o cliente fica fora da rota */}
      <button
        type="button"
        onClick={pegarLocalizacao}
        disabled={gps === 'buscando'}
        className={`btn-tactile flex w-full items-center gap-3 rounded-xl border p-3 text-left ${
          gps === 'ok' ? 'border-emerald-600 bg-emerald-50/60' : 'border-dashed border-slate-300 hover:bg-slate-50'
        }`}
      >
        <span
          className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${
            gps === 'ok' ? 'bg-emerald-600 text-white' : 'bg-slate-100 text-slate-600'
          }`}
        >
          {gps === 'ok' ? <CheckCircle2 className="h-5 w-5" /> : <LocateFixed className="h-5 w-5" />}
        </span>
        <span>
          <span className="block text-sm font-semibold text-slate-900">
            {gps === 'ok' ? 'Localização marcada' : gps === 'buscando' ? 'Buscando localização…' : 'Marcar a localização desta casa'}
          </span>
          <span className="block text-sm text-slate-600">
            {gps === 'falhou'
              ? 'Não deu para pegar o GPS. Sem isso o cliente fica fora da rota.'
              : gps === 'ok'
                ? 'O cliente vai aparecer na sua rota de cobrança.'
                : 'Use quando estiver na frente da casa.'}
          </span>
        </span>
      </button>

      {erro && (
        <p role="alert" className="flex items-center gap-2 rounded-xl bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
          <AlertCircle className="h-4 w-4 shrink-0" /> {erro}
        </p>
      )}

      <div className="flex gap-3 pt-1">
        <button type="button" onClick={props.onCancelar} className="btn-secundario flex-1 py-3">
          Voltar
        </button>
        <button type="submit" disabled={salvando} className="btn-primario flex-[2] py-3">
          {salvando ? 'Salvando…' : 'Salvar e escolher produtos'}
        </button>
      </div>
    </form>
  );
}

/** Botões de menos/quantidade/mais. Com quantidade zero, vira o botão "Adicionar". */
function Quantidade(props: { qtd: number; rotulo: string; onMudar: (delta: number) => void; pequeno?: boolean }) {
  if (props.qtd === 0) {
    return (
      <button
        type="button"
        onClick={() => props.onMudar(1)}
        className={`btn-tactile inline-flex shrink-0 items-center gap-1 rounded-xl bg-emerald-600 font-semibold text-white hover:bg-emerald-700 ${
          props.pequeno ? 'h-8 px-2.5 text-xs' : 'h-9 px-3 text-sm'
        }`}
        aria-label={`Adicionar ${props.rotulo}`}
      >
        <Plus className="h-4 w-4" /> Adicionar
      </button>
    );
  }
  return (
    <div className="flex shrink-0 items-center gap-1 rounded-xl bg-slate-100 p-1">
      <button
        type="button"
        onClick={() => props.onMudar(-1)}
        className="btn-tactile flex h-8 w-8 items-center justify-center rounded-lg bg-white text-slate-700 shadow-sm"
        aria-label={`Tirar um ${props.rotulo}`}
      >
        <Minus className="h-4 w-4" />
      </button>
      <span className="w-7 text-center font-bold tabular-nums" aria-live="polite">
        {props.qtd}
      </span>
      <button
        type="button"
        onClick={() => props.onMudar(1)}
        className="btn-tactile flex h-8 w-8 items-center justify-center rounded-lg bg-emerald-600 text-white"
        aria-label={`Mais um ${props.rotulo}`}
      >
        <Plus className="h-4 w-4" />
      </button>
    </div>
  );
}

const textoEstoque = (estoque: number, qtd: number) =>
  estoque <= 0 ? 'Sem estoque' : qtd > estoque ? `Só ${estoque} no estoque` : `${estoque} no estoque`;

/** O carrinho é por variação (cor/tamanho): a chave é o id da variação. */
function PassoProdutos(props: { produtos: Produto[]; carrinho: Record<string, number>; onMudar: (variacaoId: string, delta: number) => void }) {
  const [busca, setBusca] = useState('');
  const [categoria, setCategoria] = useState<string | null>(null);
  const [aberto, setAberto] = useState<string | null>(null);
  const ativos = props.produtos.filter((p) => variacoesAtivas(p).length > 0); // RN-13
  const categorias = [...new Set(ativos.map((p) => p.categoria))].sort();
  const termo = busca.trim().toLowerCase();
  const casa = (p: Produto) =>
    !termo ||
    p.nome.toLowerCase().includes(termo) ||
    p.categoria.toLowerCase().includes(termo) ||
    p.variacoes.some((v) => descreverVariacao(v).toLowerCase().includes(termo) || v.codigo?.toLowerCase() === termo);
  const lista = ativos
    .filter((p) => !categoria || p.categoria === categoria)
    .filter(casa)
    .sort((a, b) => Number(b.estoque > 0) - Number(a.estoque > 0) || a.nome.localeCompare(b.nome));

  return (
    <div className="animate-tela space-y-3">
      <div className="relative">
        <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
        <input type="search" value={busca} onChange={(e) => setBusca(e.target.value)} placeholder="Buscar produto, cor ou código" className="campo pl-10" />
      </div>
      <div className="sem-barra -mx-4 flex gap-2 overflow-x-auto px-4 pb-1 sm:mx-0 sm:px-0">
        <button type="button" onClick={() => setCategoria(null)} className={`chip ${categoria === null ? 'chip-ativo' : 'chip-inativo'}`}>
          Todos
        </button>
        {categorias.map((c) => (
          <button key={c} type="button" onClick={() => setCategoria(c)} className={`chip ${categoria === c ? 'chip-ativo' : 'chip-inativo'}`}>
            {c}
          </button>
        ))}
      </div>

      <ul className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
        {lista.map((p) => {
          const opcoes = variacoesAtivas(p);
          const comOpcoes = temOpcoes(p);
          const unica = opcoes[0];
          const noCarrinho = opcoes.reduce((s, v) => s + (props.carrinho[v.id] ?? 0), 0);
          const [menor, maior] = faixaDePreco(p);
          const expandido = comOpcoes && (aberto === p.id || noCarrinho > 0);
          const comEstoque = opcoes.filter((v) => v.estoque > 0).length;
          return (
            <li key={p.id} className={`card p-3 ${noCarrinho > 0 ? 'ring-2 ring-emerald-600' : ''} ${expandido ? 'sm:col-span-2' : ''}`}>
              <div className="flex gap-3">
                <div className="flex h-20 w-20 shrink-0 items-center justify-center overflow-hidden rounded-xl bg-slate-100 text-slate-400">
                  {p.fotoUrl ? <img src={p.fotoUrl} alt="" className="h-full w-full object-cover" /> : <ImageOff className="h-5 w-5" />}
                </div>
                <div className="flex min-w-0 flex-1 flex-col">
                  <p className="text-xs font-medium text-slate-500">{p.categoria}</p>
                  <p className="line-clamp-2 text-sm font-semibold leading-snug text-slate-900">{p.nome}</p>
                  <div className="mt-auto flex items-end justify-between gap-2 pt-2">
                    <div>
                      <p className="font-bold tabular-nums text-slate-900">
                        {menor === maior ? formatarMoeda(menor) : `${formatarMoeda(menor)} a ${formatarMoeda(maior)}`}
                      </p>
                      {comOpcoes ? (
                        <p className={`text-xs font-medium ${comEstoque === 0 ? 'text-red-700' : 'text-slate-500'}`}>
                          {plural(opcoes.length, 'opção', 'opções')}
                          {comEstoque === 0 ? ' · sem estoque' : comEstoque < opcoes.length ? ` · ${comEstoque} com estoque` : ''}
                        </p>
                      ) : (
                        <p className={`text-xs font-medium tabular-nums ${unica.estoque <= 0 || noCarrinho > unica.estoque ? 'text-red-700' : 'text-slate-500'}`}>
                          {textoEstoque(unica.estoque, noCarrinho)}
                        </p>
                      )}
                    </div>
                    {comOpcoes ? (
                      noCarrinho > 0 ? (
                        <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-semibold tabular-nums text-emerald-800">
                          {noCarrinho} no carrinho
                        </span>
                      ) : (
                        <button
                          type="button"
                          onClick={() => setAberto(expandido ? null : p.id)}
                          aria-expanded={expandido}
                          className="btn-tactile inline-flex h-9 shrink-0 items-center gap-1 rounded-xl bg-slate-900 px-3 text-sm font-semibold text-white hover:bg-slate-800"
                        >
                          {expandido ? 'Fechar' : 'Escolher'}
                        </button>
                      )
                    ) : (
                      <Quantidade qtd={noCarrinho} rotulo={p.nome} onMudar={(d) => props.onMudar(unica.id, d)} />
                    )}
                  </div>
                </div>
              </div>

              {expandido && (
                <ul className="mt-3 divide-y divide-slate-100 rounded-xl bg-slate-50 px-3">
                  {opcoes.map((v) => {
                    const qtd = props.carrinho[v.id] ?? 0;
                    const nome = descreverVariacao(v);
                    const alerta = v.estoque <= 0 || qtd > v.estoque;
                    return (
                      <li key={v.id} className="flex items-center gap-3 py-2">
                        <div className="min-w-0 flex-1">
                          <p className="truncate text-sm font-semibold text-slate-900">{nome}</p>
                          <p className="text-xs tabular-nums text-slate-500">
                            {v.preco !== menor || menor !== maior ? `${formatarMoeda(v.preco)} · ` : ''}
                            <span className={alerta ? 'font-medium text-red-700' : ''}>{textoEstoque(v.estoque, qtd)}</span>
                          </p>
                        </div>
                        <Quantidade qtd={qtd} rotulo={`${p.nome} ${nome}`} pequeno onMudar={(d) => props.onMudar(v.id, d)} />
                      </li>
                    );
                  })}
                </ul>
              )}
            </li>
          );
        })}
      </ul>
      {lista.length === 0 && <p className="py-8 text-center text-sm text-slate-600">Nenhum produto encontrado.</p>}
    </div>
  );
}

function VendaPronta(props: { venda: Venda; cliente: Cliente; vendedor: Usuario; loja: Loja; onFechar: () => void }) {
  const { venda, cliente } = props;
  const total = venda.itens.reduce((s, i) => s + i.precoUnitario * i.quantidade, 0);
  const consignado = venda.modalidade === 'Consignado';
  const saudacao = `Olá, ${cliente.nome.split(' ')[0]}! Aqui é ${props.vendedor.nome.split(' ')[0]}, da ${props.loja.nome}.`;
  const itensTexto = venda.itens.map((i) => `• ${i.quantidade}x ${nomeDoItem(i)} — ${formatarMoeda(i.precoUnitario * i.quantidade)}`);
  const texto = (
    consignado
      ? [
          saudacao,
          `Mercadoria deixada com você:`,
          ...itensTexto,
          `Valor total: ${formatarMoeda(total)}`,
          `Volto no dia ${formatarDataCurta(venda.previsaoAcerto!)} para o acerto: você paga só o que ficar.`,
          `Obrigado pela confiança!`,
        ]
      : [
          saudacao,
          `Resumo da sua compra:`,
          ...itensTexto,
          `Total: ${formatarMoeda(total)}${venda.entrada > 0 ? ` (entrada de ${formatarMoeda(venda.entrada)})` : ''}`,
          `Parcelas:`,
          ...venda.parcelas.map((p) => `${p.numero}ª ${formatarDataCurta(p.vencimento)} — ${formatarMoeda(p.valor)}`),
          `Obrigado pela preferência!`,
        ]
  ).join('\n');
  const telefone = cliente.telefone.replace(/\D/g, '');
  const linkWhats = `https://wa.me/55${telefone}?text=${encodeURIComponent(texto)}`;

  return (
    <div className="animate-tela space-y-4">
      <div className="card flex flex-col items-center px-4 py-8 text-center">
        <span className="flex h-14 w-14 items-center justify-center rounded-full bg-emerald-100 text-emerald-700">
          <CheckCircle2 className="h-8 w-8" />
        </span>
        <h2 className="mt-3 text-xl font-bold text-slate-900">{consignado ? 'Mercadoria deixada!' : 'Venda registrada!'}</h2>
        <p className="mt-1 text-sm text-slate-600">
          {cliente.nome} · {formatarMoeda(total)}
        </p>
        <p className="mt-3 rounded-full bg-slate-100 px-3 py-1 text-sm font-semibold tabular-nums text-slate-800">
          {consignado
            ? `Acerto em ${formatarDataCurta(venda.previsaoAcerto!)}`
            : `${venda.parcelas.length}x de ${formatarMoeda(venda.parcelas[0]?.valor ?? 0)} · ${venda.frequencia?.toLowerCase() ?? ''}`}
        </p>
      </div>

      {consignado && (
        <ul className="card divide-y divide-slate-100 overflow-hidden text-sm">
          {venda.itens.map((i) => (
            <li key={i.id} className="flex justify-between gap-3 px-4 py-2.5 tabular-nums">
              <span className="text-slate-700">
                <span className="font-semibold text-slate-900">{i.quantidade}×</span> {nomeDoItem(i)}
              </span>
              <span className="shrink-0 font-semibold text-slate-900">{formatarMoeda(i.precoUnitario * i.quantidade)}</span>
            </li>
          ))}
        </ul>
      )}

      {!consignado && (
      <ul className="card divide-y divide-slate-100 overflow-hidden text-sm">
        {venda.entrada > 0 && (
          <li className="flex justify-between px-4 py-2.5 tabular-nums">
            <span className="text-slate-600">Entrada (recebida hoje)</span>
            <span className="font-semibold text-emerald-700">{formatarMoeda(venda.entrada)}</span>
          </li>
        )}
        {venda.parcelas.map((p) => (
          <li key={p.id} className="flex justify-between px-4 py-2.5 tabular-nums">
            <span className="text-slate-600">
              {p.numero}ª parcela · {formatarDataCurta(p.vencimento)}
            </span>
            <span className="font-semibold text-slate-900">{formatarMoeda(p.valor)}</span>
          </li>
        ))}
      </ul>
      )}

      <div className="flex flex-col gap-3 sm:flex-row">
        <a href={linkWhats} target="_blank" rel="noreferrer" className="btn-secundario flex-1 py-3">
          <MessageCircle className="h-4 w-4 text-emerald-600" /> Enviar resumo no WhatsApp
        </a>
        <button type="button" onClick={props.onFechar} className="btn-primario flex-1 py-3">
          Concluir
        </button>
      </div>
    </div>
  );
}

export function Avatar({ nome, claro }: { nome: string; claro?: boolean }) {
  const partes = nome.replace(/\(.*\)/, '').trim().split(/\s+/);
  const iniciais = ((partes[0]?.[0] ?? '') + (partes.length > 1 ? partes[partes.length - 1][0] : '')).toUpperCase();
  return (
    <span
      aria-hidden
      className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-full text-sm font-bold ${
        claro ? 'bg-white/15 text-white' : 'bg-emerald-100 text-emerald-800'
      }`}
    >
      {iniciais}
    </span>
  );
}
