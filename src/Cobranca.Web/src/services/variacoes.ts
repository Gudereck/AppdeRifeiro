import type { ItemVenda, Produto, Variacao } from '../types/domain';

/** Variação sem cor nem tamanho: o produto não tem opções. */
export const ehPadrao = (v: Variacao) => !v.cor && !v.tamanho;

/** "Azul · Queen", "Azul", "Queen" ou "" na padrão. */
export const descreverVariacao = (v: Pick<Variacao, 'cor' | 'tamanho'>) => [v.cor, v.tamanho].filter(Boolean).join(' · ');

/** O produto tem cores/tamanhos para escolher (e não só a padrão). */
export const temOpcoes = (p: Produto) => p.variacoes.some((v) => !ehPadrao(v));

/** Variações que podem ser vendidas, na ordem de exibição. */
export const variacoesAtivas = (p: Produto) => (p.ativo ? p.variacoes.filter((v) => v.ativo) : []);

/** "Edredom (Azul · Queen)" ou só o nome. */
export const nomeComVariacao = (produto: string, variacao?: string) => (variacao ? `${produto} (${variacao})` : produto);

export const nomeDoItem = (i: Pick<ItemVenda, 'nomeProduto' | 'variacao'>) => nomeComVariacao(i.nomeProduto, i.variacao);

/** Menor e maior preço entre as variações ativas ("R$ 109,90 a R$ 129,90" quando variam). */
export function faixaDePreco(p: Produto): [number, number] {
  const precos = variacoesAtivas(p).map((v) => v.preco);
  if (precos.length === 0) return [p.preco, p.preco];
  return [Math.min(...precos), Math.max(...precos)];
}
