import React, { useState } from 'react';
import { Ban, Plus, Wrench, X } from 'lucide-react';
import type { Produto, Variacao } from '../types/domain';
import type { VariacaoApi } from '../services/dados';
import { formatarMoeda } from '../services/calculadoraParcelas';
import { descreverVariacao, temOpcoes } from '../services/variacoes';

export interface AcoesVariacao {
  onAdicionar: (produtoId: string, v: VariacaoApi) => void;
  onAjustarEstoque: (variacaoId: string, delta: number) => void;
  onRegistrarAvaria: (variacaoId: string) => void;
  onAlternarAtivo: (variacao: Variacao) => void;
}

/**
 * Cores e tamanhos de um produto no catálogo do dono: estoque de cada um e o botão para incluir mais.
 * Produto sem opções mostra só o botão "Cor/tamanho".
 */
export function VariacoesProduto({ produto, acoes }: { produto: Produto; acoes: AcoesVariacao }) {
  const [criando, setCriando] = useState(false);
  const comOpcoes = temOpcoes(produto);

  return (
    <div className="mt-3">
      {comOpcoes && (
        <ul className="divide-y divide-slate-100 rounded-xl bg-slate-50 px-3">
          {produto.variacoes.map((v) => {
            const acabou = v.ativo && v.estoque <= 0;
            return (
              <li key={v.id} className={`flex flex-wrap items-center gap-x-3 gap-y-1.5 py-2 ${v.ativo ? '' : 'opacity-60'}`}>
                <div className="min-w-0 flex-1">
                  <p className={`text-sm font-semibold ${v.ativo ? 'text-slate-900' : 'text-slate-500 line-through'}`}>{descreverVariacao(v)}</p>
                  <p className="text-xs tabular-nums text-slate-500">
                    {v.precoProprio !== undefined ? `${formatarMoeda(v.preco)} · ` : ''}
                    {v.codigo ? `cód. ${v.codigo} · ` : ''}
                    <span className={acabou ? 'font-semibold text-red-700' : ''}>
                      {acabou ? (v.estoque < 0 ? `faltam ${-v.estoque}` : 'acabou') : `${v.estoque} em estoque`}
                    </span>
                    {v.quantidadeAvariada > 0 ? ` · ${v.quantidadeAvariada} com defeito` : ''}
                  </p>
                </div>
                <div className="flex shrink-0 gap-1">
                  {v.ativo && produto.ativo && (
                    <>
                      <BotaoPequeno onClick={() => acoes.onAjustarEstoque(v.id, 5)} titulo={`Mais 5 de ${descreverVariacao(v)} no estoque`}>
                        <Plus className="h-3.5 w-3.5" /> 5
                      </BotaoPequeno>
                      <BotaoPequeno onClick={() => acoes.onRegistrarAvaria(v.id)} titulo={`1 ${descreverVariacao(v)} com defeito`}>
                        <Wrench className="h-3.5 w-3.5" />
                      </BotaoPequeno>
                    </>
                  )}
                  <BotaoPequeno
                    onClick={() => acoes.onAlternarAtivo(v)}
                    titulo={v.ativo ? `Parar de vender ${descreverVariacao(v)}` : `Voltar a vender ${descreverVariacao(v)}`}
                  >
                    <Ban className="h-3.5 w-3.5" /> {v.ativo ? 'Parar' : 'Voltar'}
                  </BotaoPequeno>
                </div>
              </li>
            );
          })}
        </ul>
      )}

      {produto.ativo &&
        (criando ? (
          <FormVariacao
            produto={produto}
            onCancelar={() => setCriando(false)}
            onSalvar={(v) => {
              acoes.onAdicionar(produto.id, v);
              setCriando(false);
            }}
          />
        ) : (
          <button
            type="button"
            onClick={() => setCriando(true)}
            className="btn-tactile mt-2 inline-flex items-center gap-1 rounded-lg px-2 py-1 text-sm font-semibold text-emerald-700 hover:bg-emerald-50"
          >
            <Plus className="h-4 w-4" /> Cor/tamanho
          </button>
        ))}
    </div>
  );
}

function BotaoPequeno(props: { onClick: () => void; titulo: string; children: React.ReactNode }) {
  return (
    <button
      type="button"
      onClick={props.onClick}
      title={props.titulo}
      aria-label={props.titulo}
      className="btn-tactile inline-flex h-8 items-center gap-1 rounded-lg bg-white px-2 text-xs font-semibold text-slate-700 shadow-sm ring-1 ring-inset ring-slate-200 hover:bg-slate-50"
    >
      {props.children}
    </button>
  );
}

const paraNumero = (s: string) => Number(s.trim().replace(/\./g, '').replace(',', '.'));

function FormVariacao(props: { produto: Produto; onCancelar: () => void; onSalvar: (v: VariacaoApi) => void }) {
  const [cor, setCor] = useState('');
  const [tamanho, setTamanho] = useState('');
  const [preco, setPreco] = useState('');
  const [estoque, setEstoque] = useState('');
  const [codigo, setCodigo] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  // Se o produto ainda não tem opções, a primeira cor/tamanho fica com o estoque que já existe.
  const primeira = !temOpcoes(props.produto);
  const estoqueAtual = props.produto.variacoes[0]?.estoque ?? 0;

  const salvar = (e: React.FormEvent) => {
    e.preventDefault();
    if (!cor.trim() && !tamanho.trim()) return setErro('Informe a cor ou o tamanho.');
    const repetida = props.produto.variacoes.some(
      (v) => (v.cor ?? '').toLowerCase() === cor.trim().toLowerCase() && (v.tamanho ?? '').toLowerCase() === tamanho.trim().toLowerCase(),
    );
    if (repetida) return setErro('Essa cor/tamanho já existe neste produto.');
    const p = preco.trim() ? paraNumero(preco) : undefined;
    if (p !== undefined && (isNaN(p) || p <= 0 || Math.round(p * 100) / 100 !== p)) return setErro('Preço inválido.');
    const q = estoque.trim() ? parseInt(estoque, 10) : 0;
    if (isNaN(q) || q < 0) return setErro('Estoque inválido.');
    props.onSalvar({
      cor: cor.trim() || undefined,
      tamanho: tamanho.trim() || undefined,
      codigo: codigo.trim() || undefined,
      preco: p,
      estoque: q,
    });
  };

  return (
    <form onSubmit={salvar} className="mt-2 space-y-3 rounded-xl bg-slate-50 p-3" noValidate>
      <div className="flex items-center justify-between">
        <p className="text-sm font-bold text-slate-900">Nova cor/tamanho</p>
        <button type="button" onClick={props.onCancelar} className="rounded-full p-1 text-slate-500 hover:bg-white" aria-label="Cancelar">
          <X className="h-4 w-4" />
        </button>
      </div>
      <div className="grid grid-cols-2 gap-2">
        <label className="block">
          <span className="mb-1 block text-xs font-semibold text-slate-700">Cor</span>
          <input value={cor} onChange={(e) => (setCor(e.target.value), setErro(null))} placeholder="Ex.: Azul" className="campo py-2" autoFocus />
        </label>
        <label className="block">
          <span className="mb-1 block text-xs font-semibold text-slate-700">Tamanho</span>
          <input value={tamanho} onChange={(e) => (setTamanho(e.target.value), setErro(null))} placeholder="Ex.: Queen" className="campo py-2" />
        </label>
        <label className="block">
          <span className="mb-1 block text-xs font-semibold text-slate-700">Preço (opcional)</span>
          <input
            value={preco}
            onChange={(e) => (setPreco(e.target.value), setErro(null))}
            inputMode="decimal"
            placeholder={formatarMoeda(props.produto.preco)}
            className="campo py-2 tabular-nums"
          />
        </label>
        <label className="block">
          <span className="mb-1 block text-xs font-semibold text-slate-700">{primeira ? 'Chegou mais' : 'Estoque'}</span>
          <input value={estoque} onChange={(e) => (setEstoque(e.target.value), setErro(null))} inputMode="numeric" placeholder="0" className="campo py-2 tabular-nums" />
        </label>
        <label className="col-span-2 block">
          <span className="mb-1 block text-xs font-semibold text-slate-700">Código de barras ou referência (opcional)</span>
          <input value={codigo} onChange={(e) => (setCodigo(e.target.value), setErro(null))} className="campo py-2" />
        </label>
      </div>
      {primeira && estoqueAtual !== 0 && (
        <p className="text-xs text-slate-600">
          As {estoqueAtual} unidades que já estão no estoque passam a ser desta cor/tamanho. Depois, cadastre as outras.
        </p>
      )}
      {erro && <p className="text-sm font-medium text-red-700">{erro}</p>}
      <button type="submit" className="btn-primario w-full py-2">
        <Plus className="h-4 w-4" /> Adicionar
      </button>
    </form>
  );
}
