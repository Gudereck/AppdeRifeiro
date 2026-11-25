import React from 'react';

/**
 * Marca Vertize: um V desenhado como rota, com duas hastes que ligam três pontos (os "vértices",
 * as casas dos clientes). O ponto de baixo é o destino: onde o pagamento foi recebido.
 *
 * Versões:
 * - "cor": hastes verdes em fundo claro (padrão);
 * - "clara": hastes claras, para fundo verde ou escuro (ícone do app, tela de login);
 * - "mono": uma cor só (a do texto em volta), para impressão em preto.
 */
type Versao = 'cor' | 'clara' | 'mono';

const CORES: Record<Versao, { esquerda: string; direita: string; furo: string; anel: string }> = {
  cor: { esquerda: '#047857', direita: '#10B981', furo: '#FFFFFF', anel: '#047857' },
  clara: { esquerda: '#F6F8F7', direita: '#A7F3D0', furo: '#0E2A22', anel: '#F6F8F7' },
  mono: { esquerda: 'currentColor', direita: 'currentColor', furo: '#FFFFFF', anel: 'currentColor' },
};

export function SimboloVertize({ versao = 'cor', tamanho = 40, className, furo }: { versao?: Versao; tamanho?: number; className?: string; furo?: string }) {
  const c = CORES[versao];
  const corFuro = furo ?? c.furo;
  return (
    <svg viewBox="0 0 100 100" width={tamanho} height={tamanho} className={className} role="img" aria-label="Vertize">
      <line x1="24" y1="26" x2="50" y2="75" stroke={c.esquerda} strokeWidth="22" strokeLinecap="round" />
      <line x1="76" y1="25" x2="50" y2="75" stroke={c.direita} strokeWidth="22" strokeLinecap="round" />
      <circle cx="24" cy="26" r="6.5" fill={corFuro} />
      <circle cx="76" cy="25" r="6.5" fill={corFuro} />
      <circle cx="50" cy="75" r="8.5" fill={corFuro} stroke={c.anel} strokeWidth="4" />
    </svg>
  );
}

/** Símbolo + "Vertize" + frase de apoio (opcional). `clara` para fundo escuro. */
export function MarcaVertize({
  clara = false,
  tamanho = 40,
  frase = false,
  className = '',
}: {
  clara?: boolean;
  tamanho?: number;
  frase?: boolean;
  className?: string;
}) {
  return (
    <span className={`inline-flex items-center gap-3 ${className}`}>
      <SimboloVertize versao={clara ? 'clara' : 'cor'} tamanho={tamanho} />
      <span className="flex flex-col">
        <span
          className={clara ? 'text-[#F6F8F7]' : 'text-[#0E2A22]'}
          style={{ fontFamily: "'Sora', 'Plus Jakarta Sans', sans-serif", fontWeight: 800, fontSize: tamanho * 0.62, lineHeight: 1, letterSpacing: '-0.02em' }}
        >
          Vertize
        </span>
        {frase && (
          <span className={`mt-1 text-sm font-medium ${clara ? 'text-emerald-100/90' : 'text-slate-600'}`}>
            Venda e cobrança na <span className={clara ? 'text-emerald-300' : 'text-emerald-700'}>rota certa</span>
          </span>
        )}
      </span>
    </span>
  );
}
