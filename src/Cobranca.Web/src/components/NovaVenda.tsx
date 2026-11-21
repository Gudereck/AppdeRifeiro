import React, { useMemo, useState } from 'react';
import { AlertCircle, AlertTriangle, CheckCircle2, ImageOff, Loader2, Minus, Plus, Search } from 'lucide-react';
import { Cliente, FrequenciaParcelas, Loja, Produto, Variacao } from '../types/domain';
import { calcularParcelas, formatarDataCurta, formatarMoeda, lojaPodeCriarVendas, MAXIMO_PARCELAS } from '../services/calculadoraParcelas';
import { somarMeses } from '../services/datas';
import { ErroApi, novoId } from '../services/api';
import type { AvisoEstoque, NovaVenda as PedidoVenda } from '../services/dados';
import { Campo, classeCampo, Folha } from './Folha';

interface NovaVendaProps {
  loja: Loja;
  clientes: Cliente[];
  produtos: Produto[];
  hoje: string;
  clienteInicial?: string;
  /** Lança ErroApi se a API recusar; devolve os avisos de estoque (RN-12). */
  onCriar: (venda: PedidoVenda & { id: string }) => Promise<AvisoEstoque[]>;
  onFechar: () => void;
}

const paraNumero = (s: string) => (s.trim() === '' ? 0 : Number(s.trim().replace(/\./g, '').replace(',', '.')));
const somarDias = (iso: string, dias: number) => {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(a, m - 1, d + dias)).toISOString().slice(0, 10);
};
/** RN-23: a 1ª parcela vence um período depois de hoje, a não ser que o vendedor escolha outra data. */
const vencimentoPadrao = (hoje: string, f: FrequenciaParcelas) =>
  f === 'Semanal' ? somarDias(hoje, 7) : f === 'Quinzenal' ? somarDias(hoje, 15) : somarMeses(hoje, 1);

const FREQUENCIAS: { id: FrequenciaParcelas; rotulo: string }[] = [
  { id: 'Semanal', rotulo: 'Semanal' },
  { id: 'Quinzenal', rotulo: 'Quinzenal' },
  { id: 'Mensal', rotulo: 'Mensal' },
];

export function NovaVenda({ loja, clientes, produtos, hoje, clienteInicial, onCriar, onFechar }: NovaVendaProps) {
  // O id nasce com o formulário: se a internet cair e o vendedor tocar de novo, a API reconhece e não duplica.
  const [id, setId] = useState(novoId);
  const [clienteId, setClienteId] = useState(clienteInicial ?? '');
  const [qtd, setQtd] = useState<Record<string, number>>({});
  const [busca, setBusca] = useState('');
  const [entradaTexto, setEntradaTexto] = useState('');
  const [frequencia, setFrequencia] = useState<FrequenciaParcelas>('Mensal');
  const [parcelas, setParcelas] = useState(3);
  const [vencimento, setVencimento] = useState(() => vencimentoPadrao(hoje, 'Mensal'));
  const [vencimentoEditado, setVencimentoEditado] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [feita, setFeita] = useState<{ total: number; avisos: AvisoEstoque[] } | null>(null);

  // Cada variação ativa (cor, tamanho, voltagem) é uma linha, com o preço e o estoque dela.
  const linhas = useMemo(
    () =>
      produtos
        .filter((p) => p.ativo)
        .sort((a, b) => a.nome.localeCompare(b.nome))
        .flatMap((produto) => produto.variacoes.filter((v) => v.ativo).map((variacao) => ({ produto, variacao }))),
    [produtos],
  );
  const termo = busca.trim().toLowerCase();
  const lista = linhas.filter(
    ({ produto: p, variacao: v }) =>
      !termo || p.nome.toLowerCase().includes(termo) || p.categoria.toLowerCase().includes(termo) || v.descricao.toLowerCase().includes(termo),
  );
  const escolhidos = linhas.filter(({ variacao }) => (qtd[variacao.id] ?? 0) > 0);
  const total = Math.round(escolhidos.reduce((s, { variacao: v }) => s + v.preco * qtd[v.id], 0) * 100) / 100;
  const entrada = paraNumero(entradaTexto);
  const parcelado = Math.round((total - entrada) * 100) / 100;
  const ordenados = [...clientes].sort((a, b) => a.nome.localeCompare(b.nome));

  // As mesmas regras da API, para mostrar o problema antes de enviar.
  const problema =
    escolhidos.length === 0 ? 'Escolha pelo menos um produto.'
    : isNaN(entrada) || entrada < 0 ? 'A entrada não pode ser negativa.'
    : Math.round(entrada * 100) / 100 !== entrada ? 'Use no máximo 2 casas depois da vírgula na entrada.'
    : entrada >= total ? 'A entrada precisa ser menor que o total (o resto é parcelado).'
    : vencimento < hoje ? 'A 1ª parcela não pode vencer antes de hoje.'
    : !clienteId ? 'Escolha o cliente.'
    : null;
  const previa = !problema ? calcularParcelas(parcelado, parcelas, frequencia, vencimento) : [];
  const faltaEstoque = escolhidos.filter(({ variacao: v }) => qtd[v.id] > v.estoque);
  const nomeCompleto = (p: Produto, v: Variacao) => (v.descricao ? `${p.nome} (${v.descricao})` : p.nome);

  const mudar = (v: Variacao, delta: number) => {
    setErro(null);
    setQtd((q) => ({ ...q, [v.id]: Math.max(0, (q[v.id] ?? 0) + delta) }));
  };

  const escolherFrequencia = (f: FrequenciaParcelas) => {
    setFrequencia(f);
    if (!vencimentoEditado) setVencimento(vencimentoPadrao(hoje, f));
  };

  const confirmar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (problema) return setErro(problema);
    setEnviando(true);
    setErro(null);
    try {
      const avisos = await onCriar({
        id,
        clienteId,
        itens: escolhidos.map(({ produto, variacao }) => ({ produtoId: produto.id, variacaoId: variacao.id, quantidade: qtd[variacao.id] })),
        entrada,
        frequencia,
        quantidadeParcelas: parcelas,
        primeiroVencimento: vencimento,
      });
      setFeita({ total, avisos });
    } catch (x) {
      setErro(x instanceof ErroApi ? x.message : 'Não foi possível registrar a venda. Tente de novo.');
    } finally {
      setEnviando(false);
    }
  };

  const recomecar = () => {
    setId(novoId());
    setQtd({});
    setEntradaTexto('');
    setFeita(null);
  };

  // RN-04: loja com mensalidade atrasada ou cancelada não abre venda.
  if (!lojaPodeCriarVendas(loja)) {
    return (
      <Folha titulo="Nova venda" onFechar={onFechar}>
        <div className="flex items-start gap-3 p-5">
          <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-amber-600" />
          <p className="text-sm text-slate-700">
            A loja está com a mensalidade do sistema em atraso, por isso não dá para registrar vendas novas agora. As cobranças
            continuam normais. Fale com o dono da loja.
          </p>
        </div>
      </Folha>
    );
  }

  if (feita) {
    const cliente = clientes.find((c) => c.id === clienteId);
    return (
      <Folha titulo="Venda registrada" onFechar={onFechar}>
        <div className="space-y-4 p-5">
          <p className="flex items-center gap-2 text-base font-semibold text-emerald-700">
            <CheckCircle2 className="h-5 w-5" /> {formatarMoeda(feita.total)} para {cliente?.nome}
          </p>
          {feita.avisos.length > 0 && (
            <div className="flex items-start gap-3 rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />
              <p className="text-amber-900">
                O estoque ficou negativo em: {feita.avisos.map((a) => `${a.nome} (${a.estoque})`).join(', ')}. A loja já foi
                avisada para repor.
              </p>
            </div>
          )}
          <div className="flex gap-3">
            <button type="button" onClick={recomecar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
              Outra venda
            </button>
            <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700">
              Pronto
            </button>
          </div>
        </div>
      </Folha>
    );
  }

  return (
    <Folha titulo="Nova venda" subtitulo="O preço de cada produto fica guardado como está hoje." onFechar={onFechar} largura="max-w-2xl">
      <form onSubmit={confirmar} className="space-y-6 px-5 py-5">
        {/* 1. Cliente */}
        <Campo rotulo="Cliente">
          {ordenados.length === 0 ? (
            <p className="rounded-lg bg-slate-50 px-3 py-2.5 text-sm text-slate-600">
              Você ainda não tem clientes. Feche esta janela e cadastre um em "Meus clientes".
            </p>
          ) : (
            <select value={clienteId} onChange={(e) => { setClienteId(e.target.value); setErro(null); }} className={classeCampo}>
              <option value="">Escolha o cliente</option>
              {ordenados.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.nome}{c.bairro ? ` · ${c.bairro}` : ''}
                </option>
              ))}
            </select>
          )}
        </Campo>

        {/* 2. Produtos */}
        <div>
          <div className="mb-2 flex items-end justify-between gap-3">
            <span className="text-sm font-semibold text-slate-800">Produtos</span>
            <div className="relative w-48">
              <Search className="absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
              <input type="search" value={busca} onChange={(e) => setBusca(e.target.value)} placeholder="Buscar" className={`${classeCampo} py-1.5 pl-8`} />
            </div>
          </div>
          <ul className="max-h-72 divide-y divide-slate-100 overflow-y-auto rounded-xl border border-slate-200">
            {lista.map(({ produto: p, variacao: v }) => {
              const n = qtd[v.id] ?? 0;
              const nome = nomeCompleto(p, v);
              return (
                <li key={v.id} className={`flex items-center gap-3 p-2.5 ${n > 0 ? 'bg-emerald-50/60' : ''}`}>
                  <div className="flex h-11 w-11 shrink-0 items-center justify-center overflow-hidden rounded-lg bg-slate-100 text-slate-400">
                    {p.fotoUrl ? <img src={p.fotoUrl} alt="" className="h-full w-full object-cover" /> : <ImageOff className="h-4 w-4" />}
                  </div>
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-semibold text-slate-900">{p.nome}</p>
                    {v.descricao && <p className="truncate text-sm font-medium text-slate-700">{v.descricao}</p>}
                    <p className="text-sm tabular-nums text-slate-600">
                      {formatarMoeda(v.preco)} ·{' '}
                      <span className={v.estoque - n < 0 ? 'font-semibold text-red-700' : v.estoque > 0 ? 'text-emerald-700' : 'text-red-700'}>
                        {v.estoque > 0 ? `${v.estoque} no estoque` : 'sem estoque'}
                      </span>
                    </p>
                  </div>
                  <div className="flex items-center gap-1">
                    {n > 0 && (
                      <>
                        <button type="button" onClick={() => mudar(v, -1)} aria-label={`Tirar um ${nome}`} className="btn-tactile rounded-lg border border-slate-300 p-1.5 text-slate-700 hover:bg-white">
                          <Minus className="h-4 w-4" />
                        </button>
                        <span className="w-7 text-center font-bold tabular-nums">{n}</span>
                      </>
                    )}
                    <button type="button" onClick={() => mudar(v, 1)} aria-label={`Adicionar um ${nome}`} className="btn-tactile rounded-lg bg-emerald-600 p-1.5 text-white hover:bg-emerald-700">
                      <Plus className="h-4 w-4" />
                    </button>
                  </div>
                </li>
              );
            })}
            {lista.length === 0 && <li className="p-4 text-center text-sm text-slate-600">Nenhum produto encontrado.</li>}
          </ul>
          {faltaEstoque.length > 0 && (
            <p className="mt-2 flex items-start gap-1.5 text-sm text-amber-800">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
              Falta estoque de {faltaEstoque.map(({ produto, variacao }) => nomeCompleto(produto, variacao)).join(', ')}. A venda pode ser feita, e a loja é avisada para repor.
            </p>
          )}
        </div>

        {/* 3. Pagamento */}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Campo rotulo="Entrada (R$)" dica="Deixe vazio se não houver entrada.">
            <input inputMode="decimal" value={entradaTexto} onChange={(e) => { setEntradaTexto(e.target.value); setErro(null); }} placeholder="0,00" className={`${classeCampo} tabular-nums`} />
          </Campo>
          <Campo rotulo="Número de parcelas">
            <select value={parcelas} onChange={(e) => setParcelas(Number(e.target.value))} className={classeCampo}>
              {Array.from({ length: MAXIMO_PARCELAS }, (_, i) => i + 1).map((n) => (
                <option key={n} value={n}>{n}x</option>
              ))}
            </select>
          </Campo>
          <div>
            <span className="mb-1 block text-sm font-semibold text-slate-800">De quanto em quanto tempo</span>
            <div className="grid grid-cols-3 gap-1 rounded-lg bg-slate-100 p-1">
              {FREQUENCIAS.map((f) => (
                <button
                  key={f.id}
                  type="button"
                  onClick={() => escolherFrequencia(f.id)}
                  aria-pressed={frequencia === f.id}
                  className={`rounded-md py-1.5 text-sm font-semibold ${frequencia === f.id ? 'bg-white text-emerald-700 shadow-sm' : 'text-slate-600'}`}
                >
                  {f.rotulo}
                </button>
              ))}
            </div>
          </div>
          <Campo rotulo="1ª parcela vence em">
            <input
              type="date"
              value={vencimento}
              min={hoje}
              onChange={(e) => { setVencimento(e.target.value); setVencimentoEditado(true); setErro(null); }}
              className={classeCampo}
            />
          </Campo>
        </div>

        {/* 4. Resumo */}
        <div className="rounded-xl bg-slate-50 p-4">
          <div className="flex items-baseline justify-between">
            <span className="text-sm text-slate-600">Total</span>
            <span className="text-2xl font-bold tabular-nums text-slate-900">{formatarMoeda(total)}</span>
          </div>
          {entrada > 0 && (
            <p className="text-right text-sm tabular-nums text-slate-600">
              Entrada {formatarMoeda(entrada)} · parcelado {formatarMoeda(Math.max(0, parcelado))}
            </p>
          )}
          {previa.length > 0 && (
            <ul className="mt-3 grid grid-cols-2 gap-x-4 gap-y-1 border-t border-slate-200 pt-3 text-sm tabular-nums sm:grid-cols-3">
              {previa.map((p) => (
                <li key={p.numero} className="flex justify-between gap-2">
                  <span className="text-slate-600">{p.numero}ª · {formatarDataCurta(p.vencimento)}</span>
                  <span className="font-semibold text-slate-900">{formatarMoeda(p.valor)}</span>
                </li>
              ))}
            </ul>
          )}
        </div>

        {erro && (
          <p role="alert" className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
            <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {erro}
          </p>
        )}

        <div className="flex gap-3">
          <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
            Cancelar
          </button>
          <button
            type="submit"
            disabled={enviando}
            className="btn-tactile inline-flex flex-[2] items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70"
          >
            {enviando && <Loader2 className="h-4 w-4 animate-spin" />}
            {enviando ? 'Registrando…' : total > 0 ? `Confirmar venda de ${formatarMoeda(total)}` : 'Confirmar venda'}
          </button>
        </div>
      </form>
    </Folha>
  );
}
