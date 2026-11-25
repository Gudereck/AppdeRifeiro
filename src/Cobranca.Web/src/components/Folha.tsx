import React, { useEffect } from 'react';
import { createPortal } from 'react-dom';
import { X } from 'lucide-react';

/** Janela que sobe de baixo no celular e fica centralizada no computador (o mesmo visual do recebimento). */
export function Folha(props: {
  titulo: string;
  subtitulo?: string;
  onFechar: () => void;
  children: React.ReactNode;
  largura?: string;
  /** false: só fecha pelo X ou por um botão (ex.: tela com uma senha que não aparece de novo). */
  fecharAoClicarFora?: boolean;
}) {
  const { onFechar } = props;
  useEffect(() => {
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && onFechar();
    window.addEventListener('keydown', esc);
    return () => window.removeEventListener('keydown', esc);
  }, [onFechar]);

  // Renderiza direto no <body>: dentro de uma seção com animação (transform), o "fixed" ficaria preso à seção
  // e a janela apareceria cortada com a página rolada.
  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-end justify-center bg-slate-950/50 sm:items-center sm:p-4"
      onClick={props.fecharAoClicarFora === false ? undefined : onFechar}
      role="dialog"
      aria-modal="true"
      aria-label={props.titulo}
    >
      <div
        className={`animate-vaul-sheet max-h-[94vh] w-full overflow-y-auto rounded-t-2xl bg-white shadow-modal sm:rounded-2xl ${props.largura ?? 'max-w-lg'}`}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex justify-center pt-2.5 sm:hidden">
          <div className="h-1.5 w-10 rounded-full bg-slate-300" />
        </div>
        <div className="sticky top-0 z-10 flex items-start justify-between gap-4 border-b border-slate-200 bg-white px-5 pb-3 pt-3">
          <div className="min-w-0">
            <h2 className="text-lg font-bold text-slate-900">{props.titulo}</h2>
            {props.subtitulo && <p className="text-sm text-slate-600">{props.subtitulo}</p>}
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
        {props.children}
      </div>
    </div>,
    document.body,
  );
}

export const classeCampo =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20';

export function Campo(props: { rotulo: string; children: React.ReactNode; dica?: string; className?: string }) {
  return (
    <label className={`block ${props.className ?? ''}`}>
      <span className="mb-1 block text-sm font-semibold text-slate-800">{props.rotulo}</span>
      {props.children}
      {props.dica && <span className="mt-1 block text-xs text-slate-500">{props.dica}</span>}
    </label>
  );
}
