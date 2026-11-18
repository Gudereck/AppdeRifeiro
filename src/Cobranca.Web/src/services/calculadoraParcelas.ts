import { FrequenciaParcelas, Loja, Parcela, StatusParcela, StatusVenda, Venda } from '../types/domain';

export interface ParcelaCalculada {
  numero: number;
  vencimento: string; // YYYY-MM-DD
  valor: number;
}

export const MAXIMO_PARCELAS = 12;

/**
 * Espelho exato de Cobranca.Domain.Servicos.CalculadoraParcelas:
 * - RN-19: valorParcelado > 0
 * - RN-20: 1 a 12 parcelas
 * - RN-21: no máximo 2 casas decimais
 * - RN-22: valorBase truncado em 2 casas; a última parcela recebe a diferença (centavos residuais)
 * - RN-23: vencimentos Semanal (+7d), Quinzenal (+15d) ou Mensal (+1 mês a partir da 1ª parcela)
 */
export function calcularParcelas(
  valorParcelado: number,
  quantidade: number,
  frequencia: FrequenciaParcelas,
  primeiroVencimento: string
): ParcelaCalculada[] {
  const valorArredondado = Math.round(valorParcelado * 100) / 100;
  if (valorArredondado <= 0) {
    throw new Error('RN-19: O valor parcelado deve ser maior que zero.');
  }
  if (quantidade < 1 || quantidade > MAXIMO_PARCELAS) {
    throw new Error(`RN-20: A quantidade de parcelas vai de 1 a ${MAXIMO_PARCELAS}.`);
  }

  // RN-22: Math.trunc(valorParcelado / quantidade * 100) / 100
  const centavosPorParcela = Math.trunc((valorArredondado * 100) / quantidade);
  const valorBase = centavosPorParcela / 100;
  const valorUltima = Math.round((valorArredondado - valorBase * (quantidade - 1)) * 100) / 100;

  const parcelas: ParcelaCalculada[] = [];
  for (let i = 0; i < quantidade; i++) {
    const valor = i === quantidade - 1 ? valorUltima : valorBase;
    parcelas.push({
      numero: i + 1,
      vencimento: calcularDataVencimento(primeiroVencimento, frequencia, i),
      valor,
    });
  }

  return parcelas;
}

function calcularDataVencimento(primeiro: string, frequencia: FrequenciaParcelas, indice: number): string {
  const [ano, mes, dia] = primeiro.split('-').map(Number);
  if (frequencia === 'Semanal') {
    const d = new Date(Date.UTC(ano, mes - 1, dia + 7 * indice));
    return d.toISOString().slice(0, 10);
  }
  if (frequencia === 'Quinzenal') {
    const d = new Date(Date.UTC(ano, mes - 1, dia + 15 * indice));
    return d.toISOString().slice(0, 10);
  }
  // Mensal: sempre a partir da 1ª parcela para um dia 31 não encolher mês a mês
  const mesAlvo = mes - 1 + indice;
  const anoAlvo = ano + Math.floor(mesAlvo / 12);
  const mesNormalizado = ((mesAlvo % 12) + 12) % 12;
  const ultimoDiaDoMes = new Date(Date.UTC(anoAlvo, mesNormalizado + 1, 0)).getUTCDate();
  const diaFinal = Math.min(dia, ultimoDiaDoMes);
  const d = new Date(Date.UTC(anoAlvo, mesNormalizado, diaFinal));
  return d.toISOString().slice(0, 10);
}

// Regras de domínio de Parcela e Venda
export function obterSaldoParcela(p: Parcela): number {
  return Math.max(0, Math.round((p.valor - p.valorPago) * 100) / 100);
}

/** RN-27: Aberta (valorPago == 0), Parcial (saldo > 0), Paga (saldo == 0) */
export function obterStatusParcela(p: Parcela): StatusParcela {
  const saldo = obterSaldoParcela(p);
  if (p.valorPago <= 0) return 'Aberta';
  if (saldo > 0) return 'Parcial';
  return 'Paga';
}

/** RN-28: calculado, nunca gravado: Vencimento < hoje && Saldo > 0 */
export function parcelaEstaAtrasada(p: Parcela, hoje: string): boolean {
  return p.vencimento < hoje && obterSaldoParcela(p) > 0;
}

export function diasDeAtrasoParcela(p: Parcela, hoje: string): number {
  if (!parcelaEstaAtrasada(p, hoje)) return 0;
  const [a1, m1, d1] = p.vencimento.split('-').map(Number);
  const [a2, m2, d2] = hoje.split('-').map(Number);
  const utc1 = Date.UTC(a1, m1 - 1, d1);
  const utc2 = Date.UTC(a2, m2 - 1, d2);
  return Math.max(0, Math.round((utc2 - utc1) / (1000 * 60 * 60 * 24)));
}

/** RN-29 a RN-31: cálculo informativo de multa e juros quando ativo na loja */
export function calcularEncargosAtraso(p: Parcela, loja: Loja, hoje: string): {
  saldoOriginal: number;
  multa: number;
  juros: number;
  totalComEncargos: number;
} {
  const saldoOriginal = obterSaldoParcela(p);
  const dias = diasDeAtrasoParcela(p, hoje);
  if (!loja.multaEJurosAtivos || dias <= 0 || saldoOriginal <= 0) {
    return { saldoOriginal, multa: 0, juros: 0, totalComEncargos: saldoOriginal };
  }
  const multa = Math.round(saldoOriginal * (loja.percentualMulta / 100) * 100) / 100;
  const jurosDiario = (loja.percentualJurosMensal / 100) / 30;
  const juros = Math.round(saldoOriginal * jurosDiario * dias * 100) / 100;
  return {
    saldoOriginal,
    multa,
    juros,
    totalComEncargos: Math.round((saldoOriginal + multa + juros) * 100) / 100,
  };
}

/** RN-18: Total = soma dos subtotais dos itens */
export function calcularTotalVenda(venda: Pick<Venda, 'itens'>): number {
  return Math.round(
    venda.itens.reduce((acc, item) => acc + item.quantidade * item.precoUnitario, 0) * 100
  ) / 100;
}

/** RN-19: ValorParcelado = Total - Entrada */
export function calcularValorParceladoVenda(venda: Pick<Venda, 'itens' | 'entrada'>): number {
  return Math.round((calcularTotalVenda(venda) - venda.entrada) * 100) / 100;
}

/** RN-24: Venda fica Quitada quando todas as parcelas estão pagas */
export function calcularStatusVenda(venda: Venda): StatusVenda {
  if (venda.status === 'Devolvida') return 'Devolvida';
  const todasPagas = venda.parcelas.length > 0 && venda.parcelas.every((p) => obterStatusParcela(p) === 'Paga');
  return todasPagas ? 'Quitada' : 'Ativa';
}

/** RN-04: Assinatura atrasada ou cancelada não cria vendas */
export function lojaPodeCriarVendas(loja: Loja): boolean {
  return loja.statusAssinatura === 'EmTeste' || loja.statusAssinatura === 'Ativa';
}

export function formatarMoeda(valor: number): string {
  return valor.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
}

export function formatarDataCurta(dataIso: string): string {
  const [ano, mes, dia] = dataIso.slice(0, 10).split('-');
  return `${dia}/${mes}/${ano}`;
}
