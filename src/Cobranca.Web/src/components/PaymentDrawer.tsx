import React, { useEffect, useState } from 'react';
import { AlertCircle, Banknote, Camera, CheckCircle2, CreditCard, FileText, QrCode, X } from 'lucide-react';
import { Cliente, FormaPagamento, Loja, Parcela, Venda } from '../types/domain';
import {
  calcularEncargosAtraso,
  diasDeAtrasoParcela,
  formatarDataCurta,
  formatarMoeda,
  NOME_FORMA,
  obterSaldoParcela,
} from '../services/calculadoraParcelas';

const FORMAS: { id: FormaPagamento; icone: typeof Banknote }[] = [
  { id: 'Dinheiro', icone: Banknote },
  { id: 'Pix', icone: QrCode },
  { id: 'Credito', icone: CreditCard },
  { id: 'Debito', icone: CreditCard },
  { id: 'Cheque', icone: FileText },
];

interface PaymentDrawerProps {
  aberto: boolean;
  onFechar: () => void;
  parcela: Parcela | null;
  venda: Venda | null;
  cliente: Cliente | null;
  loja: Loja;
  hoje: string;
  modoOffline: boolean;
  /** Pagamento dividido (ex.: parte no PIX, parte em dinheiro) = confirmar uma vez para cada forma. */
  onConfirmarPagamento: (parcelaId: string, valor: number, forma: FormaPagamento, fotoNotinhaUrl?: string) => void;
}

const paraTexto = (n: number) => n.toFixed(2).replace('.', ',');
const paraNumero = (s: string) => Number(s.trim().replace(/\./g, '').replace(',', '.'));

export const PaymentDrawer: React.FC<PaymentDrawerProps> = ({
  aberto,
  onFechar,
  parcela,
  venda,
  cliente,
  loja,
  hoje,
  modoOffline,
  onConfirmarPagamento,
}) => {
  const [valorTexto, setValorTexto] = useState('');
  const [foto, setFoto] = useState<string | null>(null);
  const [forma, setForma] = useState<FormaPagamento>('Dinheiro');
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    if (parcela) {
      setValorTexto(paraTexto(obterSaldoParcela(parcela)));
      setFoto(null);
      setForma('Dinheiro');
      setErro(null);
    }
  }, [parcela]);

  useEffect(() => {
    if (!aberto) return;
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && onFechar();
    window.addEventListener('keydown', esc);
    return () => window.removeEventListener('keydown', esc);
  }, [aberto, onFechar]);

  if (!aberto || !parcela || !venda || !cliente) return null;

  const saldo = obterSaldoParcela(parcela);
  const diasAtraso = diasDeAtrasoParcela(parcela, hoje);
  const encargos = calcularEncargosAtraso(parcela, loja, hoje); // RN-29 a RN-31
  const valor = paraNumero(valorTexto);
  const valorValido = !isNaN(valor) && valor > 0 && valor <= saldo;
  // Avisa enquanto digita, sem esperar o clique em Confirmar (RN-26).
  const avisoAoDigitar = !isNaN(valor) && valor > saldo ? `Passa do que falta pagar (${formatarMoeda(saldo)}).` : null;
  const mensagemErro = erro ?? avisoAoDigitar;
  const quita = valorValido && Math.abs(valor - saldo) < 0.005;

  const confirmar = (e: React.FormEvent) => {
    e.preventDefault();
    if (isNaN(valor) || valor <= 0) return setErro('Digite quanto o cliente pagou.'); // RN-25
    if (Math.round(valor * 100) / 100 !== valor) return setErro('Use no máximo 2 casas depois da vírgula.'); // RN-21
    if (valor > saldo) return setErro(`O valor passa do que falta pagar (${formatarMoeda(saldo)}).`); // RN-26
    onConfirmarPagamento(parcela.id, valor, forma, foto ?? undefined);
    onFechar();
  };

  const preencher = (n: number) => {
    setValorTexto(paraTexto(Math.min(saldo, Math.round(n * 100) / 100)));
    setErro(null);
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-end justify-center bg-slate-950/50 sm:items-center sm:p-4"
      onClick={onFechar}
      role="dialog"
      aria-modal="true"
      aria-labelledby="titulo-recebimento"
    >
      <div
        className="animate-vaul-sheet max-h-[92vh] w-full max-w-md overflow-y-auto rounded-t-2xl bg-white shadow-modal sm:rounded-2xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex justify-center pt-2.5 sm:hidden">
          <div className="h-1.5 w-10 rounded-full bg-slate-300" />
        </div>

        <div className="flex items-start justify-between gap-4 px-5 pb-4 pt-4">
          <div className="min-w-0">
            <p className="text-sm font-medium text-slate-600">Receber pagamento</p>
            <h2 id="titulo-recebimento" className="text-lg font-bold text-slate-900">
              {cliente.nome}
            </h2>
            <p className="text-sm text-slate-600">
              Parcela {parcela.numero} de {venda.parcelas.length} · vence {formatarDataCurta(parcela.vencimento)}
            </p>
            {(diasAtraso > 0 || modoOffline) && (
              <div className="mt-2 flex flex-wrap gap-2">
                {diasAtraso > 0 && (
                  <span className="rounded-full bg-red-50 px-2.5 py-1 text-sm font-semibold text-red-700">
                    Atrasada há {diasAtraso} {diasAtraso === 1 ? 'dia' : 'dias'}
                  </span>
                )}
                {modoOffline && (
                  <span className="rounded-full bg-amber-50 px-2.5 py-1 text-sm font-semibold text-amber-800">
                    Sem internet: envia depois
                  </span>
                )}
              </div>
            )}
          </div>
          <button
            type="button"
            onClick={onFechar}
            className="btn-tactile -mr-2 rounded-full p-2 text-slate-500 hover:bg-slate-100 hover:text-slate-800"
            aria-label="Fechar"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <form onSubmit={confirmar} className="space-y-5 border-t border-slate-200 px-5 py-5">
          {/* Quanto falta */}
          <div className="rounded-xl bg-slate-50 p-4">
            <p className="text-sm text-slate-600">Falta pagar</p>
            <p className="text-3xl font-bold text-slate-900 tabular-nums">{formatarMoeda(saldo)}</p>
            {parcela.valorPago > 0 && (
              <p className="mt-1 text-sm text-slate-600 tabular-nums">
                Parcela de {formatarMoeda(parcela.valor)}, já pagou {formatarMoeda(parcela.valorPago)}
              </p>
            )}
            {loja.multaEJurosAtivos && encargos.totalComEncargos > saldo && (
              <p className="mt-2 border-t border-slate-200 pt-2 text-sm text-amber-800 tabular-nums">
                Com multa e juros: <strong>{formatarMoeda(encargos.totalComEncargos)}</strong>{' '}
                <span className="text-slate-600">
                  (multa {formatarMoeda(encargos.multa)} + juros {formatarMoeda(encargos.juros)})
                </span>
              </p>
            )}
          </div>

          {/* Valor recebido */}
          <div>
            <label htmlFor="valor-recebido" className="mb-1.5 block text-sm font-semibold text-slate-800">
              Quanto o cliente pagou agora?
            </label>
            <div className="relative">
              <span className="pointer-events-none absolute inset-y-0 left-4 flex items-center text-lg font-semibold text-slate-500">
                R$
              </span>
              <input
                id="valor-recebido"
                inputMode="decimal"
                value={valorTexto}
                onChange={(e) => {
                  setValorTexto(e.target.value);
                  setErro(null);
                }}
                onFocus={(e) => e.target.select()}
                className={`w-full rounded-xl border bg-white py-3 pl-12 pr-4 text-2xl font-bold text-slate-900 tabular-nums focus:outline-none focus:ring-2 ${
                  mensagemErro ? 'border-red-400 focus:ring-red-500/20' : 'border-slate-300 focus:border-emerald-600 focus:ring-emerald-600/20'
                }`}
                autoFocus
              />
            </div>
            <div className="mt-2 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => preencher(saldo)}
                className="btn-tactile rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Tudo
              </button>
              {saldo >= 2 && (
                <button
                  type="button"
                  onClick={() => preencher(saldo / 2)}
                  className="btn-tactile rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Metade
                </button>
              )}
              {[20, 50].filter((v) => v < saldo).map((v) => (
                <button
                  key={v}
                  type="button"
                  onClick={() => preencher(v)}
                  className="btn-tactile rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 tabular-nums"
                >
                  R$ {v}
                </button>
              ))}
            </div>

            {mensagemErro ? (
              <p className="mt-2 flex items-center gap-1.5 text-sm font-medium text-red-700">
                <AlertCircle className="h-4 w-4 shrink-0" /> {mensagemErro}
              </p>
            ) : (
              valorValido && (
                <p className={`mt-2 text-sm font-medium tabular-nums ${quita ? 'text-emerald-700' : 'text-amber-800'}`}>
                  {quita
                    ? 'A parcela fica paga.'
                    : `Pagamento parcial: ainda vão faltar ${formatarMoeda(saldo - valor)}.`}
                </p>
              )
            )}
          </div>

          {/* Forma de pagamento: dividido = confirmar uma parte, abrir de novo e confirmar o resto em outra forma */}
          <div>
            <p className="mb-1.5 text-sm font-semibold text-slate-800">Como pagou?</p>
            <div className="grid grid-cols-5 gap-1.5" role="radiogroup" aria-label="Forma de pagamento">
              {FORMAS.map((f) => {
                const Icone = f.icone;
                const ativa = forma === f.id;
                return (
                  <button
                    key={f.id}
                    type="button"
                    role="radio"
                    aria-checked={ativa}
                    onClick={() => setForma(f.id)}
                    className={`btn-tactile flex flex-col items-center gap-1 rounded-xl py-2 text-xs font-semibold ${
                      ativa ? 'bg-slate-900 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                    }`}
                  >
                    <Icone className="h-4 w-4" />
                    {NOME_FORMA[f.id]}
                  </button>
                );
              })}
            </div>
            {!quita && valorValido && (
              <p className="mt-1.5 text-xs text-slate-500">
                Pagou uma parte em outra forma? Confirme esta parte e depois registre o resto.
              </p>
            )}
          </div>

          {/* Foto do recibo (opcional) */}
          <button
            type="button"
            onClick={() => setFoto((f) => (f ? null : `recibo-parcela-${parcela.numero}.jpg`))}
            className={`flex w-full items-center gap-3 rounded-xl border p-3 text-left ${
              foto ? 'border-emerald-600 bg-emerald-50/60' : 'border-dashed border-slate-300 hover:bg-slate-50'
            }`}
          >
            <span
              className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${
                foto ? 'bg-emerald-600 text-white' : 'bg-slate-100 text-slate-600'
              }`}
            >
              {foto ? <CheckCircle2 className="h-5 w-5" /> : <Camera className="h-5 w-5" />}
            </span>
            <span>
              <span className="block text-sm font-semibold text-slate-900">
                {foto ? 'Foto do recibo adicionada' : 'Tirar foto do recibo'}
              </span>
              <span className="block text-sm text-slate-600">{foto ? 'Toque para remover' : 'Opcional'}</span>
            </span>
          </button>

          {parcela.pagamentos.length > 0 && (
            <div>
              <p className="mb-1.5 text-sm font-semibold text-slate-800">Pagamentos anteriores desta parcela</p>
              <ul className="divide-y divide-slate-100 rounded-lg border border-slate-200 text-sm">
                {parcela.pagamentos.map((p) => (
                  <li key={p.id} className="flex justify-between px-3 py-2 tabular-nums">
                    <span className="text-slate-600">
                      {formatarDataCurta(p.recebidoEm)} · {NOME_FORMA[p.forma ?? 'Dinheiro']}
                    </span>
                    <span className="font-semibold text-slate-900">{formatarMoeda(p.valor)}</span>
                  </li>
                ))}
              </ul>
            </div>
          )}

          <div className="flex gap-3 pt-1">
            <button
              type="button"
              onClick={onFechar}
              className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50"
            >
              Cancelar
            </button>
            <button
              type="submit"
              className="btn-tactile flex-[2] rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 tabular-nums"
            >
              {valorValido ? `Confirmar ${formatarMoeda(valor)}` : 'Confirmar'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
