import React, { useMemo, useState } from 'react';
import { AlertCircle, ArrowLeft, Check, CheckCircle2, Gift, Minus, Plus, Undo2 } from 'lucide-react';
import { AcertoItem, Cliente, FrequenciaParcelas, Parcela, Venda } from '../types/domain';
import { nomeDoItem } from '../services/variacoes';
import { calcularParcelas, formatarDataCurta, formatarMoeda, MAXIMO_PARCELAS } from '../services/calculadoraParcelas';
import { plural } from '../services/datas';

/** O que o vendedor decide no acerto (espelho de Venda.Acertar no C#). */
export interface DadosAcerto {
  itens: AcertoItem[];
  desconto: number;
  quantidadeParcelas: number;
  frequencia: FrequenciaParcelas;
}

interface TelaAcertoProps {
  venda: Venda;
  cliente: Cliente;
  hoje: string;
  onConfirmar: (dados: DadosAcerto) => Promise<Venda>;
  /** Abre a gaveta de recebimento na parcela que vence hoje. */
  onReceber: (parcela: Parcela, venda: Venda) => void;
  onFechar: () => void;
}

const paraNumero = (s: string) => (s.trim() === '' ? 0 : Number(s.trim().replace(/\./g, '').replace(',', '.')));
const centavos = (n: number) => Math.round(n * 100) / 100;

export const TelaAcerto: React.FC<TelaAcertoProps> = ({ venda, cliente, hoje, onConfirmar, onReceber, onFechar }) => {
  // Começa supondo que o cliente ficou com tudo; o vendedor tira o que voltou.
  const [vendida, setVendida] = useState<Record<string, number>>(() => Object.fromEntries(venda.itens.map((i) => [i.id, i.quantidade])));
  const [brinde, setBrinde] = useState<Record<string, number>>({});
  const [descontoTexto, setDescontoTexto] = useState('');
  const [parcelar, setParcelar] = useState(false);
  const [qtdParcelas, setQtdParcelas] = useState(2);
  const [frequencia, setFrequencia] = useState<FrequenciaParcelas>('Mensal');
  const [feito, setFeito] = useState<Venda | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [erroEnvio, setErroEnvio] = useState<string | null>(null);

  const linhas = venda.itens.map((item) => {
    const v = vendida[item.id] ?? 0;
    const b = brinde[item.id] ?? 0;
    return { item, vendida: v, brinde: b, volta: item.quantidade - v - b };
  });
  const valorDeixado = centavos(venda.itens.reduce((s, i) => s + i.quantidade * i.precoUnitario, 0));
  const valorVendido = centavos(linhas.reduce((s, l) => s + l.vendida * l.item.precoUnitario, 0));
  const desconto = paraNumero(descontoTexto);
  const erroDesconto = isNaN(desconto)
    ? 'Valor inválido.'
    : desconto < 0
      ? 'O desconto não pode ser negativo.'
      : centavos(desconto) !== desconto
        ? 'Use no máximo 2 casas depois da vírgula.'
        : desconto > valorVendido
          ? `O desconto vai até o valor que o cliente ficou (${formatarMoeda(valorVendido)}).`
          : null;
  const aPagar = erroDesconto ? valorVendido : centavos(valorVendido - desconto);
  const nParcelas = parcelar ? qtdParcelas : 1;

  // A 1ª parcela vence hoje: o vendedor recebe na hora o que der.
  const simulacao = useMemo(() => {
    if (aPagar <= 0) return [];
    try {
      return calcularParcelas(aPagar, nParcelas, frequencia, hoje);
    } catch {
      return [];
    }
  }, [aPagar, nParcelas, frequencia, hoje]);

  const mudar = (tipo: 'vendida' | 'brinde', id: string, delta: number) => {
    const linha = linhas.find((l) => l.item.id === id)!;
    const atual = tipo === 'vendida' ? linha.vendida : linha.brinde;
    const outro = tipo === 'vendida' ? linha.brinde : linha.vendida;
    const novo = Math.min(linha.item.quantidade - outro, Math.max(0, atual + delta)); // vendido + brinde ≤ deixado
    (tipo === 'vendida' ? setVendida : setBrinde)((m) => ({ ...m, [id]: novo }));
  };

  const ficouComTudo = () => {
    setVendida(Object.fromEntries(venda.itens.map((i) => [i.id, i.quantidade])));
    setBrinde({});
  };
  const devolveuTudo = () => {
    setVendida(Object.fromEntries(venda.itens.map((i) => [i.id, 0])));
    setBrinde({});
    setDescontoTexto('');
  };

  const confirmar = async () => {
    if (erroDesconto || enviando) return;
    setEnviando(true);
    setErroEnvio(null);
    try {
      const atualizada = await onConfirmar({
        itens: linhas.map((l) => ({ itemVendaId: l.item.id, quantidadeVendida: l.vendida, quantidadeBrinde: l.brinde })),
        desconto: aPagar > 0 ? desconto : Math.min(desconto, valorVendido),
        quantidadeParcelas: nParcelas,
        frequencia,
      });
      setFeito(atualizada);
    } catch (e) {
      setErroEnvio((e as Error).message);
    } finally {
      setEnviando(false);
    }
  };

  const qtdVolta = linhas.reduce((s, l) => s + l.volta, 0);
  const qtdBrinde = linhas.reduce((s, l) => s + l.brinde, 0);

  return (
    <div className="fixed inset-0 z-40 flex flex-col bg-[#f3f5f4]" role="dialog" aria-modal="true" aria-label="Acerto">
      <header className="faixa-marca text-white">
        <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 py-3 sm:px-6">
          {!feito && (
            <button type="button" onClick={onFechar} className="btn-tactile -ml-2 rounded-full p-2 text-white/80 hover:bg-white/10 hover:text-white" aria-label="Voltar">
              <ArrowLeft className="h-5 w-5" />
            </button>
          )}
          <div className="min-w-0 flex-1">
            <p className="text-xs font-semibold uppercase tracking-wider text-emerald-200/90">Acerto do consignado</p>
            <p className="truncate text-base font-bold">{cliente.nome}</p>
          </div>
          <span className="shrink-0 rounded-full bg-white/10 px-3 py-1 text-sm font-semibold tabular-nums">
            Deixado em {formatarDataCurta(venda.criadaEm)}
          </span>
        </div>
      </header>

      <div className="flex-1 overflow-y-auto">
        <div className="mx-auto max-w-3xl space-y-4 px-4 py-5 sm:px-6">
          {feito ? (
            <AcertoFeito venda={feito} aPagar={aPagar} onReceber={onReceber} onFechar={onFechar} />
          ) : (
            <>
              {erroEnvio && (
                <p role="alert" className="flex items-start gap-2 rounded-xl bg-red-50 p-3 text-sm font-medium text-red-800">
                  <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {erroEnvio}
                </p>
              )}
              <section className="card p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <h2 className="font-bold text-slate-900">O que o cliente ficou?</h2>
                    <p className="text-sm text-slate-600">O que não ficou nem foi brinde volta para o seu estoque.</p>
                  </div>
                  <div className="flex gap-2">
                    <button type="button" onClick={ficouComTudo} className="chip chip-inativo">
                      Ficou com tudo
                    </button>
                    <button type="button" onClick={devolveuTudo} className="chip chip-inativo">
                      Devolveu tudo
                    </button>
                  </div>
                </div>

                <ul className="mt-3 divide-y divide-slate-100">
                  {linhas.map(({ item, vendida: v, brinde: b, volta }) => (
                    <li key={item.id} className="py-3">
                      <div className="flex items-baseline justify-between gap-3">
                        <p className="min-w-0 font-semibold text-slate-900">{nomeDoItem(item)}</p>
                        <p className="shrink-0 text-sm text-slate-600 tabular-nums">
                          deixou {item.quantidade} × {formatarMoeda(item.precoUnitario)}
                        </p>
                      </div>
                      <div className="mt-2 grid grid-cols-3 gap-2">
                        <Contador rotulo="Ficou" valor={v} onMenos={() => mudar('vendida', item.id, -1)} onMais={() => mudar('vendida', item.id, 1)} destaque />
                        <Contador rotulo="Brinde" valor={b} onMenos={() => mudar('brinde', item.id, -1)} onMais={() => mudar('brinde', item.id, 1)} />
                        <div className="rounded-xl bg-slate-50 px-3 py-2 text-center">
                          <p className="text-xs font-medium text-slate-500">Volta</p>
                          <p className={`text-lg font-bold tabular-nums ${volta > 0 ? 'text-amber-700' : 'text-slate-400'}`}>{volta}</p>
                        </div>
                      </div>
                    </li>
                  ))}
                </ul>
              </section>

              <section className="card space-y-4 p-4">
                <div>
                  <label htmlFor="desconto" className="rotulo">
                    Desconto <span className="font-normal text-slate-500">(opcional)</span>
                  </label>
                  <div className="relative sm:max-w-xs">
                    <span className="pointer-events-none absolute inset-y-0 left-3.5 flex items-center font-semibold text-slate-500">R$</span>
                    <input
                      id="desconto"
                      inputMode="decimal"
                      value={descontoTexto}
                      onChange={(e) => setDescontoTexto(e.target.value)}
                      onFocus={(e) => e.target.select()}
                      placeholder="0,00"
                      disabled={valorVendido === 0}
                      className={`campo pl-11 tabular-nums ${erroDesconto ? 'border-red-400' : ''}`}
                    />
                  </div>
                  {erroDesconto && (
                    <p className="mt-2 flex items-center gap-1.5 text-sm font-medium text-red-700">
                      <AlertCircle className="h-4 w-4 shrink-0" /> {erroDesconto}
                    </p>
                  )}
                </div>

                {aPagar > 0 && (
                  <div>
                    <span className="rotulo">Como o cliente vai pagar?</span>
                    <div className="grid grid-cols-2 gap-2">
                      <button type="button" aria-pressed={!parcelar} onClick={() => setParcelar(false)}
                        className={`btn-tactile rounded-xl p-3 text-left ring-1 ring-inset ${!parcelar ? 'bg-emerald-50 ring-2 ring-emerald-600' : 'bg-white ring-slate-200'}`}>
                        <span className="block font-bold text-slate-900">Hoje</span>
                        <span className="block text-sm text-slate-600">O que ficar sem pagar vira dívida</span>
                      </button>
                      <button type="button" aria-pressed={parcelar} onClick={() => setParcelar(true)}
                        className={`btn-tactile rounded-xl p-3 text-left ring-1 ring-inset ${parcelar ? 'bg-emerald-50 ring-2 ring-emerald-600' : 'bg-white ring-slate-200'}`}>
                        <span className="block font-bold text-slate-900">Parcelado</span>
                        <span className="block text-sm text-slate-600">A 1ª vence hoje</span>
                      </button>
                    </div>
                    {parcelar && (
                      <div className="mt-3 space-y-3">
                        <div className="sem-barra -mx-1 flex gap-1.5 overflow-x-auto px-1 pb-1">
                          {Array.from({ length: MAXIMO_PARCELAS - 1 }, (_, i) => i + 2).map((n) => (
                            <button key={n} type="button" aria-pressed={qtdParcelas === n} onClick={() => setQtdParcelas(n)}
                              className={`btn-tactile h-11 w-11 shrink-0 rounded-xl text-sm font-bold tabular-nums ${qtdParcelas === n ? 'bg-emerald-600 text-white' : 'bg-slate-100 text-slate-700'}`}>
                              {n}x
                            </button>
                          ))}
                        </div>
                        <div className="grid grid-cols-3 gap-2">
                          {(['Semanal', 'Quinzenal', 'Mensal'] as const).map((f) => (
                            <button key={f} type="button" aria-pressed={frequencia === f} onClick={() => setFrequencia(f)}
                              className={`btn-tactile rounded-xl py-2.5 text-sm font-semibold ${frequencia === f ? 'bg-slate-900 text-white' : 'bg-slate-100 text-slate-700'}`}>
                              {f}
                            </button>
                          ))}
                        </div>
                      </div>
                    )}
                  </div>
                )}
              </section>

              {/* Resumo */}
              <section className="card overflow-hidden">
                <dl className="divide-y divide-slate-100 text-sm tabular-nums">
                  <Linha rotulo="Valor deixado" valor={formatarMoeda(valorDeixado)} />
                  <Linha rotulo="Cliente ficou" valor={formatarMoeda(valorVendido)} />
                  {qtdBrinde > 0 && <Linha rotulo={<><Gift className="mr-1 inline h-4 w-4" />Brinde</>} valor={plural(qtdBrinde, 'unidade', 'unidades')} />}
                  {qtdVolta > 0 && <Linha rotulo={<><Undo2 className="mr-1 inline h-4 w-4" />Volta para o estoque</>} valor={plural(qtdVolta, 'unidade', 'unidades')} />}
                  {!erroDesconto && desconto > 0 && <Linha rotulo="Desconto" valor={`− ${formatarMoeda(desconto)}`} />}
                </dl>
                <div className="flex items-baseline justify-between bg-emerald-50 px-4 py-3">
                  <span className="font-semibold text-emerald-900">A pagar</span>
                  <span className="text-xl font-bold tabular-nums text-emerald-900">{formatarMoeda(aPagar)}</span>
                </div>
                {simulacao.length > 1 && (
                  <ul className="divide-y divide-slate-100 text-sm">
                    {simulacao.map((p) => (
                      <li key={p.numero} className="flex justify-between px-4 py-2 tabular-nums">
                        <span className="text-slate-600">
                          {p.numero}ª · {p.vencimento === hoje ? 'hoje' : formatarDataCurta(p.vencimento)}
                        </span>
                        <span className="font-semibold text-slate-900">{formatarMoeda(p.valor)}</span>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            </>
          )}
        </div>
      </div>

      {!feito && (
        <footer className="border-t border-slate-200 bg-white/95 backdrop-blur">
          <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 py-3 sm:px-6">
            <div className="min-w-0 flex-1">
              <p className="text-xs font-medium text-slate-500">A pagar</p>
              <p className="text-lg font-bold tabular-nums text-slate-900">{formatarMoeda(aPagar)}</p>
            </div>
            <button type="button" disabled={!!erroDesconto || enviando} onClick={confirmar} className="btn-primario px-6 py-3">
              <Check className="h-4 w-4" /> {enviando ? 'Enviando…' : 'Confirmar acerto'}
            </button>
          </div>
        </footer>
      )}
    </div>
  );
};

function Contador(props: { rotulo: string; valor: number; onMenos: () => void; onMais: () => void; destaque?: boolean }) {
  return (
    <div className={`rounded-xl px-2 py-2 text-center ${props.destaque ? 'bg-emerald-50' : 'bg-slate-50'}`}>
      <p className="text-xs font-medium text-slate-500">{props.rotulo}</p>
      <div className="mt-0.5 flex items-center justify-between">
        <button type="button" onClick={props.onMenos} className="btn-tactile flex h-8 w-8 items-center justify-center rounded-lg bg-white text-slate-700 shadow-sm" aria-label={`Menos em ${props.rotulo}`}>
          <Minus className="h-4 w-4" />
        </button>
        <span className="text-lg font-bold tabular-nums text-slate-900" aria-live="polite">{props.valor}</span>
        <button type="button" onClick={props.onMais} className="btn-tactile flex h-8 w-8 items-center justify-center rounded-lg bg-white text-slate-700 shadow-sm" aria-label={`Mais em ${props.rotulo}`}>
          <Plus className="h-4 w-4" />
        </button>
      </div>
    </div>
  );
}

function Linha({ rotulo, valor }: { rotulo: React.ReactNode; valor: string }) {
  return (
    <div className="flex justify-between px-4 py-2.5">
      <dt className="text-slate-600">{rotulo}</dt>
      <dd className="font-semibold text-slate-900">{valor}</dd>
    </div>
  );
}

function AcertoFeito(props: { venda: Venda; aPagar: number; onReceber: (p: Parcela, v: Venda) => void; onFechar: () => void }) {
  const primeira = props.venda.parcelas[0];
  return (
    <div className="animate-tela card flex flex-col items-center px-4 py-8 text-center">
      <span className="flex h-14 w-14 items-center justify-center rounded-full bg-emerald-100 text-emerald-700">
        <CheckCircle2 className="h-8 w-8" />
      </span>
      <h2 className="mt-3 text-xl font-bold text-slate-900">Acerto registrado!</h2>
      {props.aPagar > 0 ? (
        <>
          <p className="mt-1 text-sm text-slate-600">
            O cliente deve <span className="font-semibold tabular-nums text-slate-900">{formatarMoeda(props.aPagar)}</span>
            {props.venda.parcelas.length > 1 ? ` em ${props.venda.parcelas.length} parcelas` : ''}.
          </p>
          <div className="mt-5 flex w-full max-w-sm flex-col gap-2">
            {primeira && (
              <button type="button" onClick={() => props.onReceber(primeira, props.venda)} className="btn-primario py-3">
                Receber agora · {formatarMoeda(primeira.valor)}
              </button>
            )}
            <button type="button" onClick={props.onFechar} className="btn-secundario py-3">
              Não pagou agora
            </button>
          </div>
          <p className="mt-3 text-xs text-slate-500">O que ficar sem pagar entra na sua rota de cobrança.</p>
        </>
      ) : (
        <>
          <p className="mt-1 text-sm text-slate-600">O cliente devolveu tudo. A mercadoria voltou para o seu estoque.</p>
          <button type="button" onClick={props.onFechar} className="btn-primario mt-5 px-8 py-3">
            Concluir
          </button>
        </>
      )}
    </div>
  );
}
