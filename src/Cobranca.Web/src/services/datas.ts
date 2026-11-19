/** Dias de `de` até `ate` (datas YYYY-MM-DD). Negativo se `ate` vem antes. */
export function diasEntre(de: string, ate: string): number {
  const [a1, m1, d1] = de.split('-').map(Number);
  const [a2, m2, d2] = ate.split('-').map(Number);
  return Math.round((Date.UTC(a2, m2 - 1, d2) - Date.UTC(a1, m1 - 1, d1)) / 86_400_000);
}

/** "terça-feira, 17 de novembro" */
export function dataPorExtenso(iso: string): string {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(a, m - 1, d).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' });
}

/** Soma meses mantendo o dia; se o dia não existe no mês, vai para o último dia (como AddMonths no C#). */
export function somarMeses(iso: string, meses: number): string {
  const [a, m, d] = iso.split('-').map(Number);
  const ultimoDia = new Date(Date.UTC(a, m - 1 + meses + 1, 0)).getUTCDate();
  const r = new Date(Date.UTC(a, m - 1 + meses, Math.min(d, ultimoDia)));
  return r.toISOString().slice(0, 10);
}

export function plural(n: number, singular: string, pluralForma: string) {
  return `${n} ${n === 1 ? singular : pluralForma}`;
}

/** "hoje", "há 3 dias", "em 5 dias" */
export function quandoRelativo(hoje: string, data: string): string {
  const d = diasEntre(hoje, data);
  if (d === 0) return 'hoje';
  if (d === 1) return 'amanhã';
  if (d === -1) return 'ontem';
  return d > 0 ? `em ${d} dias` : `há ${-d} dias`;
}

/** Data (YYYY-MM-DD) de um instante ISO no fuso de Brasília: um pagamento às 22h não pode cair no dia seguinte. */
export function dataEmBrasilia(iso: string): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date(iso));
}

/** "Bom dia", "Boa tarde" ou "Boa noite" pela hora de Brasília. */
export function saudacao(agora = new Date()): string {
  const hora = Number(new Intl.DateTimeFormat('pt-BR', { hour: 'numeric', hourCycle: 'h23', timeZone: 'America/Sao_Paulo' }).format(agora));
  return hora < 12 ? 'Bom dia' : hora < 18 ? 'Boa tarde' : 'Boa noite';
}
