// Espelho fiel de src/Cobranca.Domain

export type StatusAssinatura = 'EmTeste' | 'Ativa' | 'Atrasada' | 'Cancelada';
/** Admin = você, dono do sistema: vê todas as lojas e as mensalidades. Não pertence a nenhuma loja. */
export type PerfilUsuario = 'Admin' | 'Dono' | 'Vendedor';
export type FrequenciaParcelas = 'Semanal' | 'Quinzenal' | 'Mensal';
export type StatusVenda = 'Ativa' | 'Quitada' | 'Devolvida';
export type StatusParcela = 'Aberta' | 'Parcial' | 'Paga';

export interface Loja {
  id: string;
  nome: string;
  statusAssinatura: StatusAssinatura;
  // RN-29 a RN-31: multa e juros vêm desligados
  multaEJurosAtivos: boolean;
  percentualMulta: number;
  percentualJurosMensal: number;
  // RN-36: tempo padrão de cada visita na rota
  minutosPorVisita: number;
  // Mensalidade que a loja paga pelo sistema (vista pelo Admin)
  cidade: string;
  uf?: string;
  clienteDesde: string;             // YYYY-MM-DD
  valorMensalidade: number;
  vencimentoMensalidade: string;    // YYYY-MM-DD, próxima mensalidade a pagar
  ultimoPagamentoMensalidade?: string; // YYYY-MM-DD
}

export interface Usuario {
  id: string;
  lojaId: string; // vazio para o Admin
  nome: string;
  email: string;
  perfil: PerfilUsuario;
  ativo: boolean; // RN-07: desativado não loga, mas o histórico fica
  // RN-35: ponto de partida e expediente para a rota
  partidaLatitude?: number;
  partidaLongitude?: number;
  partidaEndereco?: string;
  inicioExpediente: string; // HH:mm
  fimExpediente: string;    // HH:mm
}

/** Combinação vendável do produto. Cor, tamanho e voltagem vêm vazios quando não se aplicam. */
export interface Variacao {
  id: string;
  cor: string;
  tamanho: string;
  voltagem: string;
  /** "Azul · Casal · 220V"; vazio na variação padrão (produto que não varia). */
  descricao: string;
  preco: number;
  estoque: number;
  quantidadeAvariada: number;
  precisaReposicao: boolean;
  ativo: boolean;
}

export interface Produto {
  id: string;
  lojaId: string;
  nome: string;
  categoria: string;
  preco: number; // RN-09 (> 0), RN-21 (máx 2 casas decimais)
  fotoUrl?: string;
  // RN-12: pode ficar negativo por causa das vendas offline
  estoque: number;
  // RN-48: produtos avariados
  quantidadeAvariada: number;
  // RN-10: só histórico, não dá posse
  cadastradoPorId: string;
  // RN-13: produto com vendas não é excluído, só desativado
  ativo: boolean;
  /** Pelo menos uma. O preço do produto é o menor entre elas ("a partir de"); o estoque, a soma. */
  variacoes: Variacao[];
}

export interface Cliente {
  id: string;
  lojaId: string;
  // RN-16: cada cliente pertence a um único vendedor
  vendedorId: string;
  nome: string;     // RN-14 obrigatório
  telefone: string; // RN-14 obrigatório
  endereco: string; // RN-14 obrigatório
  bairro?: string;
  referencia?: string;
  // RN-15: sem localização, o cliente fica fora da rota
  latitude?: number;
  longitude?: number;
}

export interface ItemVenda {
  id: string;
  lojaId: string;
  vendaId: string;
  produtoId: string;
  nomeProduto: string;
  quantidade: number;
  // RN-17: preço congelado no momento da venda
  precoUnitario: number;
}

export interface Pagamento {
  id: string;
  lojaId: string;
  parcelaId: string;
  valor: number; // RN-25 (> 0), RN-26 (<= saldo da parcela)
  recebidoEm: string; // ISO
  recebidoPorId: string;
  fotoNotinhaUrl?: string;
  sincronizadoOffline?: boolean;
}

export interface Parcela {
  id: string;
  lojaId: string;
  vendaId: string;
  numero: number;
  vencimento: string; // YYYY-MM-DD (DateOnly)
  valor: number;
  // RN-26
  valorPago: number;
  pagamentos: Pagamento[];
}

export interface Venda {
  id: string;
  lojaId: string;
  clienteId: string;
  vendedorId: string;
  criadaEm: string; // ISO
  entrada: number;  // RN-19: >= 0 e < Total
  frequencia: FrequenciaParcelas;
  status: StatusVenda; // RN-24: Quitada quando todas as parcelas estão pagas
  itens: ItemVenda[];
  parcelas: Parcela[];
  criadaOffline?: boolean;
}
