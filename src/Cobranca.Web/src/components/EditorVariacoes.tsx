import React, { useState } from 'react';
import { Ban, Check, Pencil, Plus, Wrench, X } from 'lucide-react';
import { Produto, Variacao } from '../types/domain';
import { acoes, VariacaoNova } from '../services/dados';
import { formatarMoeda } from '../services/calculadoraParcelas';
import { Folha } from './Folha';

type Executar = (acao: () => Promise<unknown>, sucesso?: string) => Promise<string | null>;

const paraNumero = (s: string) => Number(s.trim().replace(/\./g, '').replace(',', '.'));
const paraTexto = (n: number) => n.toFixed(2).replace('.', ',');
const campo =
  'w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20';

/** Confere preço e atributos antes de mandar para a API. Devolve o erro, ou null. */
function validar(cor: string, tamanho: string, voltagem: string, precoTexto: string): string | null {
  const preco = paraNumero(precoTexto);
  if (isNaN(preco) || preco <= 0) return 'O preço precisa ser maior que zero.';
  if (Math.round(preco * 100) / 100 !== preco) return 'Use no máximo 2 casas depois da vírgula.';
  if ([cor, tamanho, voltagem].some((t) => t.trim().length > 40)) return 'Cor, tamanho e voltagem têm no máximo 40 letras.';
  return null;
}

/**
 * Variações do produto: cada combinação de cor, tamanho e voltagem tem o próprio preço e estoque.
 * Produto que ainda não varia tem uma variação "padrão": a primeira variação criada é ela mesma,
 * e fica com o estoque que já existe.
 */
export function EditorVariacoes({ produto, executar, onFechar }: { produto: Produto; executar: Executar; onFechar: () => void }) {
  const soPadrao = produto.variacoes.length === 1 && !produto.variacoes[0].descricao;
  const padrao = produto.variacoes[0];
  const [nova, setNova] = useState({ cor: '', tamanho: '', voltagem: '', preco: soPadrao ? paraTexto(padrao.preco) : '', estoque: '' });
  const [erro, setErro] = useState<string | null>(null);

  const adicionar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!nova.cor.trim() && !nova.tamanho.trim() && !nova.voltagem.trim()) return setErro('Informe ao menos a cor, o tamanho ou a voltagem.');
    const invalido = validar(nova.cor, nova.tamanho, nova.voltagem, nova.preco);
    if (invalido) return setErro(invalido);
    const estoque = nova.estoque.trim() === '' ? 0 : Number(nova.estoque);
    if (!Number.isInteger(estoque) || estoque < 0) return setErro('O estoque inicial é um número inteiro, 0 ou mais.');

    const v: VariacaoNova = { cor: nova.cor, tamanho: nova.tamanho, voltagem: nova.voltagem, preco: paraNumero(nova.preco) };
    const falha = soPadrao
      ? // A primeira variação é a padrão ganhando cor/tamanho/voltagem (o estoque atual fica nela).
        await executar(async () => {
          await acoes.editarVariacao(padrao.id, v);
          if (estoque > 0) await acoes.entradaVariacao(padrao.id, estoque);
        }, 'Variação criada.')
      : await executar(() => acoes.adicionarVariacao(produto.id, { ...v, estoqueInicial: estoque }), 'Variação criada.');
    if (falha) return setErro(falha);
    setNova({ cor: nova.cor, tamanho: '', voltagem: nova.voltagem, preco: nova.preco, estoque: '' }); // agiliza a próxima
    setErro(null);
  };

  const ordenadas = [...produto.variacoes].sort((a, b) => Number(b.ativo) - Number(a.ativo));

  return (
    <Folha titulo="Variações" subtitulo={produto.nome} onFechar={onFechar} largura="max-w-3xl">
      <div className="space-y-5 px-5 py-5">
        {soPadrao ? (
          <p className="rounded-lg bg-slate-50 p-3 text-sm text-slate-700">
            Este produto ainda não tem variações: é vendido a {formatarMoeda(padrao.preco)} e tem {padrao.estoque} no estoque.
            A primeira variação que você criar fica com esse estoque. Depois, cada cor, tamanho ou voltagem tem preço e estoque próprios.
          </p>
        ) : (
          <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200">
            {ordenadas.map((v) => (
              <LinhaVariacao key={v.id} produto={produto} variacao={v} executar={executar} />
            ))}
          </ul>
        )}

        <form onSubmit={adicionar} className="rounded-xl border border-dashed border-slate-300 p-4">
          <p className="mb-3 text-sm font-semibold text-slate-900">{soPadrao ? 'Criar a primeira variação' : 'Nova variação'}</p>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
            <input aria-label="Cor" placeholder="Cor (ex.: Azul)" value={nova.cor} onChange={(e) => { setNova({ ...nova, cor: e.target.value }); setErro(null); }} className={campo} />
            <input aria-label="Tamanho" placeholder="Tamanho (ex.: Casal)" value={nova.tamanho} onChange={(e) => { setNova({ ...nova, tamanho: e.target.value }); setErro(null); }} className={campo} />
            <input aria-label="Voltagem" placeholder="Voltagem (ex.: 220V)" value={nova.voltagem} onChange={(e) => { setNova({ ...nova, voltagem: e.target.value }); setErro(null); }} className={campo} />
            <input aria-label="Preço da variação" placeholder="Preço (R$)" inputMode="decimal" value={nova.preco} onChange={(e) => { setNova({ ...nova, preco: e.target.value }); setErro(null); }} className={`${campo} tabular-nums`} />
            <input aria-label="Estoque inicial" placeholder="Estoque" inputMode="numeric" value={nova.estoque} onChange={(e) => { setNova({ ...nova, estoque: e.target.value }); setErro(null); }} className={`${campo} tabular-nums`} />
          </div>
          <p className="mt-2 text-xs text-slate-500">Deixe em branco o que não se aplica (um liquidificador só tem voltagem, por exemplo).</p>
          {erro && <p role="alert" className="mt-2 text-sm font-medium text-red-700">{erro}</p>}
          <button type="submit" className="btn-tactile mt-3 inline-flex items-center gap-1.5 rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700">
            <Plus className="h-4 w-4" /> Adicionar variação
          </button>
        </form>
      </div>
    </Folha>
  );
}

function LinhaVariacao({ produto, variacao: v, executar }: { produto: Produto; variacao: Variacao; executar: Executar }) {
  const [editando, setEditando] = useState(false);
  const [f, setF] = useState({ cor: v.cor, tamanho: v.tamanho, voltagem: v.voltagem, preco: paraTexto(v.preco) });
  const [entrada, setEntrada] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const nome = v.descricao || 'Padrão';

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    const invalido = validar(f.cor, f.tamanho, f.voltagem, f.preco);
    if (invalido) return setErro(invalido);
    const falha = await executar(() => acoes.editarVariacao(v.id, { cor: f.cor, tamanho: f.tamanho, voltagem: f.voltagem, preco: paraNumero(f.preco) }), 'Variação salva.');
    if (falha) return setErro(falha);
    setEditando(false);
    setErro(null);
  };

  const darEntrada = async (e: React.FormEvent) => {
    e.preventDefault();
    const n = Number(entrada);
    if (!Number.isInteger(n) || n <= 0) return setErro('Digite quantas unidades chegaram.');
    const falha = await executar(() => acoes.entradaVariacao(v.id, n), `${n} ${produto.nome} ${v.descricao} no estoque.`.trim());
    if (falha) return setErro(falha);
    setEntrada('');
    setErro(null);
  };

  if (editando)
    return (
      <li className="p-3">
        <form onSubmit={salvar} className="grid grid-cols-2 gap-2 sm:grid-cols-[1fr_1fr_1fr_7rem_auto]">
          <input aria-label="Cor" placeholder="Cor" value={f.cor} onChange={(e) => setF({ ...f, cor: e.target.value })} className={campo} />
          <input aria-label="Tamanho" placeholder="Tamanho" value={f.tamanho} onChange={(e) => setF({ ...f, tamanho: e.target.value })} className={campo} />
          <input aria-label="Voltagem" placeholder="Voltagem" value={f.voltagem} onChange={(e) => setF({ ...f, voltagem: e.target.value })} className={campo} />
          <input aria-label="Preço" inputMode="decimal" value={f.preco} onChange={(e) => setF({ ...f, preco: e.target.value })} className={`${campo} tabular-nums`} />
          <div className="flex gap-1">
            <button type="submit" aria-label="Salvar variação" className="btn-tactile rounded-lg bg-emerald-600 p-2 text-white hover:bg-emerald-700"><Check className="h-4 w-4" /></button>
            <button type="button" aria-label="Cancelar" onClick={() => { setEditando(false); setErro(null); }} className="btn-tactile rounded-lg border border-slate-300 p-2 text-slate-600"><X className="h-4 w-4" /></button>
          </div>
        </form>
        <p className="mt-1 text-xs text-slate-500">Mudar o preço não altera vendas já feitas.</p>
        {erro && <p role="alert" className="mt-1 text-sm font-medium text-red-700">{erro}</p>}
      </li>
    );

  return (
    <li className={`flex flex-col gap-2 p-3 sm:flex-row sm:items-center ${v.ativo ? '' : 'bg-slate-50'}`}>
      <div className="min-w-0 flex-1">
        <p className={`font-semibold ${v.ativo ? 'text-slate-900' : 'text-slate-500 line-through'}`}>{nome}</p>
        <p className="text-sm tabular-nums text-slate-600">
          {formatarMoeda(v.preco)} ·{' '}
          <span className={v.ativo && v.estoque <= 0 ? 'font-semibold text-red-700' : ''}>
            {v.estoque < 0 ? `faltam ${-v.estoque}` : `${v.estoque} no estoque`}
          </span>
          {v.quantidadeAvariada > 0 && ` · ${v.quantidadeAvariada} com defeito`}
          {!v.ativo && ' · fora do catálogo'}
        </p>
        {erro && <p role="alert" className="text-sm font-medium text-red-700">{erro}</p>}
      </div>
      <div className="flex flex-wrap items-center gap-1.5">
        {v.ativo && (
          <form onSubmit={darEntrada} className="flex items-center gap-1">
            <input aria-label={`Unidades que chegaram de ${nome}`} placeholder="Qtd." inputMode="numeric" value={entrada} onChange={(e) => { setEntrada(e.target.value); setErro(null); }} className={`${campo} w-16 tabular-nums`} />
            <button type="submit" className="btn-tactile rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50">Entrada</button>
          </form>
        )}
        {v.ativo && (
          <button type="button" title="1 com defeito" aria-label={`1 ${nome} com defeito`} onClick={() => executar(() => acoes.avariaVariacao(v.id), 'Defeito registrado.')} className="btn-tactile rounded-lg border border-slate-300 p-2 text-slate-600 hover:bg-slate-50">
            <Wrench className="h-4 w-4" />
          </button>
        )}
        <button type="button" title="Editar" aria-label={`Editar ${nome}`} onClick={() => { setF({ cor: v.cor, tamanho: v.tamanho, voltagem: v.voltagem, preco: paraTexto(v.preco) }); setEditando(true); }} className="btn-tactile rounded-lg border border-slate-300 p-2 text-slate-600 hover:bg-slate-50">
          <Pencil className="h-4 w-4" />
        </button>
        <button
          type="button"
          title={v.ativo ? 'Tirar do catálogo' : 'Voltar ao catálogo'}
          aria-label={`${v.ativo ? 'Tirar do catálogo' : 'Voltar ao catálogo'}: ${nome}`}
          onClick={() => executar(() => acoes.alternarVariacao(v), v.ativo ? 'Variação fora do catálogo.' : 'Variação de volta ao catálogo.')}
          className="btn-tactile rounded-lg border border-slate-300 p-2 text-slate-600 hover:bg-slate-50"
        >
          <Ban className="h-4 w-4" />
        </button>
      </div>
    </li>
  );
}
