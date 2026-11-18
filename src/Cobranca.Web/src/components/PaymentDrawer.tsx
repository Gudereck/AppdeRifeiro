import React, { useState, useEffect } from 'react';
import {
  CheckCircle2,
  Camera,
  AlertCircle,
  X,
  Receipt,
  Clock,
  ShieldCheck,
  Sparkles,
} from 'lucide-react';
import { Cliente, Loja, Parcela, Venda } from '../types/domain';
import {
  calcularEncargosAtraso,
  diasDeAtrasoParcela,
  formatarDataCurta,
  formatarMoeda,
  obterSaldoParcela,
  obterStatusParcela,
} from '../services/calculadoraParcelas';

interface PaymentDrawerProps {
  aberto: boolean;
  onFechar: () => void;
  parcela: Parcela | null;
  venda: Venda | null;
  cliente: Cliente | null;
  loja: Loja;
  hoje: string;
  modoOffline: boolean;
  onConfirmarPagamento: (parcelaId: string, valor: number, fotoNotinhaUrl?: string) => void;
}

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
  const [valorInput, setValorInput] = useState<string>('');
  const [anexarFoto, setAnexarFoto] = useState<boolean>(true);
  const [nomeFoto, setNomeFoto] = useState<string>('notinha-assinada.jpg');
  const [erroValidacao, setErroValidacao] = useState<string | null>(null);

  useEffect(() => {
    if (parcela) {
      const saldo = obterSaldoParcela(parcela);
      setValorInput(saldo.toFixed(2));
      setErroValidacao(null);
      setNomeFoto(`notinha-p${parcela.numero}-${Date.now().toString().slice(-4)}.jpg`);
    }
  }, [parcela]);

  if (!aberto || !parcela || !venda || !cliente) return null;

  const saldo = obterSaldoParcela(parcela);
  const status = obterStatusParcela(parcela);
  const diasAtraso = diasDeAtrasoParcela(parcela, hoje);
  const encargos = calcularEncargosAtraso(parcela, loja, hoje);
  const valorNumerico = Number(valorInput.replace(',', '.'));

  const validarEConfirmar = (e: React.FormEvent) => {
    e.preventDefault();
    if (isNaN(valorNumerico) || valorNumerico <= 0) {
      setErroValidacao('RN-25: O valor do pagamento deve ser maior que zero.');
      return;
    }
    const valorDuasCasas = Math.round(valorNumerico * 100) / 100;
    if (valorDuasCasas !== valorNumerico) {
      setErroValidacao('RN-21: O valor deve ter no máximo 2 casas decimais.');
      return;
    }
    if (valorDuasCasas > saldo) {
      setErroValidacao(
        `RN-26: O pagamento (${formatarMoeda(valorDuasCasas)}) não pode passar do saldo da parcela (${formatarMoeda(saldo)}).`
      );
      return;
    }
    onConfirmarPagamento(parcela.id, valorDuasCasas, anexarFoto ? nomeFoto : undefined);
    onFechar();
  };

  const preencherValorRapido = (v: number) => {
    const ajustado = Math.min(saldo, Math.max(0.01, Math.round(v * 100) / 100));
    setValorInput(ajustado.toFixed(2));
    setErroValidacao(null);
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-end sm:items-center justify-center bg-slate-950/45 backdrop-blur-[2px] p-0 sm:p-4"
      onClick={onFechar}
    >
      <div
        className="animate-vaul-sheet w-full max-w-lg rounded-t-3xl sm:rounded-2xl bg-white shadow-modal overflow-hidden"
        onClick={(e) => e.stopPropagation()}
      >
        {/* Puxador estilo Vaul para mobile */}
        <div className="flex justify-center pt-3 pb-1 sm:hidden">
          <div className="h-1.5 w-12 rounded-full bg-slate-200" />
        </div>

        {/* Cabeçalho */}
        <div className="flex items-start justify-between px-6 pt-4 pb-4 border-b border-slate-100">
          <div>
            <div className="flex items-center gap-2">
              <span className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-semibold text-emerald-700">
                <Receipt className="w-3.5 h-3.5" />
                Parcela {parcela.numero}/{venda.parcelas.length}
              </span>
              {diasAtraso > 0 && (
                <span className="inline-flex items-center gap-1 rounded-full bg-red-50 px-2.5 py-0.5 text-xs font-semibold text-red-700 tabular-nums">
                  <Clock className="w-3.5 h-3.5" />
                  {diasAtraso}d em atraso (RN-28)
                </span>
              )}
              {modoOffline && (
                <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2.5 py-0.5 text-xs font-semibold text-amber-800">
                  Fila Offline
                </span>
              )}
            </div>
            <h3 className="mt-1.5 text-lg font-bold text-slate-900">{cliente.nome}</h3>
            <p className="text-xs text-slate-500">{cliente.endereco}</p>
          </div>
          <button
            type="button"
            onClick={onFechar}
            className="btn-tactile rounded-full p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
            aria-label="Fechar"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        <form onSubmit={validarEConfirmar} className="p-6 space-y-5">
          {/* Resumo financeiro da parcela */}
          <div className="grid grid-cols-3 gap-3 rounded-xl bg-slate-50 p-3.5 ring-1 ring-slate-200/70">
            <div>
              <span className="block text-[11px] font-medium uppercase tracking-wider text-slate-400">
                Valor Original
              </span>
              <span className="mt-0.5 block text-sm font-semibold text-slate-700 tabular-nums font-mono">
                {formatarMoeda(parcela.valor)}
              </span>
            </div>
            <div>
              <span className="block text-[11px] font-medium uppercase tracking-wider text-slate-400">
                Já Pago (RN-26)
              </span>
              <span className="mt-0.5 block text-sm font-semibold text-emerald-700 tabular-nums font-mono">
                {formatarMoeda(parcela.valorPago)}
              </span>
            </div>
            <div>
              <span className="block text-[11px] font-medium uppercase tracking-wider text-slate-500">
                Saldo Atual
              </span>
              <span className="mt-0.5 block text-base font-extrabold text-slate-900 tabular-nums font-mono">
                {formatarMoeda(saldo)}
              </span>
            </div>
          </div>

          {/* Informativo de Multa e Juros se ativo na Loja (RN-29 a RN-31) */}
          {loja.multaEJurosAtivos && diasAtraso > 0 && (
            <div className="rounded-xl bg-amber-50/90 px-4 py-3 text-xs text-amber-900 ring-1 ring-amber-200/80 flex items-center justify-between">
              <div>
                <p className="font-semibold">Encargos de atraso ativos na loja (RN-29 a RN-31)</p>
                <p className="text-amber-700 mt-0.5 tabular-nums">
                  Multa ({loja.percentualMulta}%): {formatarMoeda(encargos.multa)} + Juros ({loja.percentualJurosMensal}% a.m.): {formatarMoeda(encargos.juros)}
                </p>
              </div>
              <span className="font-mono font-bold text-sm tabular-nums">
                {formatarMoeda(encargos.totalComEncargos)}
              </span>
            </div>
          )}

          {/* Campo de Valor a Receber */}
          <div>
            <div className="flex items-center justify-between mb-1.5">
              <label className="text-xs font-semibold uppercase tracking-wider text-slate-600">
                Valor Recebido Agora (R$)
              </label>
              <span className="text-xs text-slate-400 tabular-nums">
                Vencimento: {formatarDataCurta(parcela.vencimento)}
              </span>
            </div>
            <div className="relative">
              <span className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-4 text-lg font-bold text-slate-400 font-mono">
                R$
              </span>
              <input
                type="number"
                step="0.01"
                value={valorInput}
                onChange={(e) => {
                  setValorInput(e.target.value);
                  setErroValidacao(null);
                }}
                className="w-full rounded-xl bg-white pl-12 pr-4 py-3.5 text-2xl font-extrabold text-slate-900 tabular-nums font-mono ring-1 ring-slate-200 focus:outline-none focus:ring-2 focus:ring-emerald-600 transition-shadow"
                placeholder="0,00"
                autoFocus
              />
            </div>

            {/* Atalhos táteis de preenchimento rápido */}
            <div className="mt-2.5 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => preencherValorRapido(saldo)}
                className="btn-tactile inline-flex items-center gap-1 rounded-lg bg-emerald-50 px-3 py-1.5 text-xs font-semibold text-emerald-800 ring-1 ring-emerald-200 hover:bg-emerald-100 tabular-nums"
              >
                <Sparkles className="w-3.5 h-3.5" />
                Quitar Saldo ({formatarMoeda(saldo)})
              </button>
              {saldo >= 2 && (
                <button
                  type="button"
                  onClick={() => preencherValorRapido(saldo / 2)}
                  className="btn-tactile rounded-lg bg-slate-100 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-200 tabular-nums"
                >
                  Metade ({formatarMoeda(saldo / 2)})
                </button>
              )}
              {[20, 50].map((v) =>
                v < saldo ? (
                  <button
                    key={v}
                    type="button"
                    onClick={() => preencherValorRapido(v)}
                    className="btn-tactile rounded-lg bg-slate-100 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-200 tabular-nums"
                  >
                    R$ {v},00
                  </button>
                ) : null
              )}
            </div>
          </div>

          {/* Preview do novo status (RN-27 e RN-24) */}
          {!isNaN(valorNumerico) && valorNumerico > 0 && valorNumerico <= saldo && (
            <div className="flex items-center justify-between rounded-xl bg-slate-50 px-4 py-2.5 text-xs ring-1 ring-slate-200/60">
              <span className="text-slate-600">Resultado após confirmação (RN-27):</span>
              {Math.abs(valorNumerico - saldo) < 0.005 ? (
                <span className="inline-flex items-center gap-1 font-bold text-emerald-700">
                  <CheckCircle2 className="w-4 h-4" />
                  Parcela Paga (Saldo R$ 0,00)
                </span>
              ) : (
                <span className="inline-flex items-center gap-1 font-bold text-amber-700 tabular-nums">
                  Parcela Parcial • Restará {formatarMoeda(saldo - valorNumerico)}
                </span>
              )}
            </div>
          )}

          {/* Anexo da Foto da Notinha (RN-25 FotoNotinhaUrl) */}
          <div className="rounded-xl p-3.5 ring-1 ring-slate-200/80 bg-white flex items-center justify-between">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-slate-100 text-slate-700">
                <Camera className="w-5 h-5" />
              </div>
              <div>
                <p className="text-xs font-bold text-slate-800">Foto do Canhoto / Notinha</p>
                <p className="text-[11px] text-slate-500">
                  {anexarFoto ? `Arquivo: ${nomeFoto}` : 'Opcional — comprovante físico de rua'}
                </p>
              </div>
            </div>
            <button
              type="button"
              onClick={() => setAnexarFoto((prev) => !prev)}
              className={`btn-tactile rounded-lg px-3 py-1.5 text-xs font-semibold ${
                anexarFoto
                  ? 'bg-emerald-50 text-emerald-700 ring-1 ring-emerald-200'
                  : 'bg-slate-100 text-slate-600'
              }`}
            >
              {anexarFoto ? 'Foto Anexada ✓' : 'Capturar'}
            </button>
          </div>

          {/* Histórico de pagamentos anteriores na mesma parcela */}
          {parcela.pagamentos.length > 0 && (
            <div className="space-y-1.5">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Pagamentos já registrados nesta parcela ({status})
              </p>
              <div className="space-y-1 max-h-24 overflow-y-auto">
                {parcela.pagamentos.map((pag) => (
                  <div
                    key={pag.id}
                    className="flex items-center justify-between text-xs bg-slate-50 rounded-lg px-3 py-1.5 text-slate-600 tabular-nums"
                  >
                    <span>{formatarDataCurta(pag.recebidoEm)}</span>
                    <span className="font-mono font-semibold text-emerald-700">
                      + {formatarMoeda(pag.valor)}
                    </span>
                  </div>
                ))}
              </div>
            </div>
          )}

          {/* Erro de regra de negócio (RN-25 / RN-26) */}
          {erroValidacao && (
            <div className="animate-emil-enter flex items-start gap-2.5 rounded-xl bg-red-50 p-3.5 text-xs text-red-800 ring-1 ring-red-200">
              <AlertCircle className="w-4 h-4 text-red-600 shrink-0 mt-0.5" />
              <div>
                <p className="font-bold">Regra de Negócio Bloqueou a Baixa</p>
                <p className="mt-0.5">{erroValidacao}</p>
              </div>
            </div>
          )}

          {/* Botão de confirmação */}
          <div className="flex items-center gap-3 pt-1">
            <button
              type="button"
              onClick={onFechar}
              className="btn-tactile flex-1 rounded-xl bg-slate-100 py-3.5 text-sm font-semibold text-slate-700 hover:bg-slate-200"
            >
              Cancelar
            </button>
            <button
              type="submit"
              className="btn-tactile flex-[2] inline-flex items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3.5 text-sm font-bold text-white shadow-sm hover:bg-emerald-700"
            >
              <ShieldCheck className="w-4 h-4" />
              Confirmar Recebimento
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
