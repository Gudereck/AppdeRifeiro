// Espelho fiel de src/Cobranca.Domain

export type StatusAssinatura = 'EmTeste' | 'Ativa' | 'Atrasada' | 'Cancelada';
/** Admin = você, dono do sistema: vê todas as lojas e as mensalidades. Não pertence a nenhuma loja. */
export type PerfilUsuario = 'Admin' | 'Dono' | 'Vendedor';
export type FrequenciaParcelas = 'Semanal' | 'Quinzenal' | 'Mensal';
/** Crediário: fecha na hora com parcelas. Consignado: a mercadoria fica com o cliente até o acerto. */
export type ModalidadeVenda = 'Crediario' | 'Consignado';
export type StatusVenda = 'AguardandoAcerto' | 'Ativa' | 'Quitada' | 'Devolvida';
export type FormaPagamento = 'Dinheiro' | 'Pix' | 'Credito' | 'Debito' | 'Cheque';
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

export interface Produto {
  id: string;
  lojaId: string;
  nome: string;
  categoria: string;
  preco: number; // RN-09 (> 0), RN-21 (máx 2 casas decimais)
  fotoUrl?: string;
  // RN-12: pode ficar negativo por causa das vendas offline.
  // Para o vendedor, é o que está com ele (o carro); para o dono, o total da loja.
  estoque: number;
  /** O que está no depósito da loja (o vendedor vê para saber o que pode pedir). */
  estoqueDeposito?: number;
  // RN-48: produtos avariados
  quantidadeAvariada: number;
  // RN-10: só histórico, não dá posse
  cadastradoPorId: string;
  // RN-13: produto com vendas não é excluído, só desativado
  ativo: boolean;
  /** Cores/tamanhos. Produto sem opções tem uma só, a padrão (sem cor nem tamanho). */
  variacoes: Variacao[];
}

/** Uma versão vendável do produto: é ela que tem estoque e vai na venda. */
export interface Variacao {
  id: string;
  cor?: string;
  tamanho?: string;
  codigo?: string;
  /** O preço que vale: o próprio ou, se não tiver, o do produto. */
  preco: number;
  precoProprio?: number;
  fotoUrl?: string;
  ativo: boolean;
  /** Mesma regra do produto: do vendedor = o que está com ele; do dono = total da loja. */
  estoque: number;
  quantidadeAvariada: number;
  estoqueDeposito?: number;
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
  /** A cor/tamanho que foi vendida. */
  variacaoId?: string;
  nomeProduto: string;
  /** "Azul · Queen"; vazio quando o produto não tem opções. */
  variacao?: string;
  quantidade: number;
  // RN-17: preço congelado no momento da venda
  precoUnitario: number;
}

export interface Pagamento {
  id: string;
  lojaId: string;
  parcelaId: string;
  valor: number; // RN-25 (> 0), RN-26 (<= saldo da parcela)
  /** Pagamento dividido = vários pagamentos, cada um com uma forma. Sem forma = dinheiro (dados antigos). */
  forma?: FormaPagamento;
  recebidoEm: string; // ISO
  recebidoPorId: string;
  /** Endereço da foto do recibo no servidor (mesmo nome do banco: Pagamento.FotoReciboUrl). */
  fotoReciboUrl?: string;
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

/** Resultado de cada item no acerto. A quantidade devolvida é calculada: deixado − vendido − brinde. */
export interface AcertoItem {
  itemVendaId: string;
  quantidadeVendida: number;
  quantidadeBrinde: number;
}

/** Acerto do consignado: o que o cliente ficou. O valor a pagar vira parcela(s). */
export interface Acerto {
  realizadoEm: string; // ISO
  realizadoPorId: string;
  desconto: number;
  itens: AcertoItem[];
}

export interface Venda {
  id: string;
  lojaId: string;
  /** Sem modalidade = crediário (dados antigos). */
  modalidade?: ModalidadeVenda;
  clienteId: string;
  vendedorId: string;
  criadaEm: string; // ISO
  entrada: number;  // RN-19: >= 0 e < Total (consignado: sempre 0)
  /** Só informativo; o que vale são as datas das parcelas. */
  frequencia?: FrequenciaParcelas;
  /** Só no consignado: quando voltar para o acerto (YYYY-MM-DD). */
  previsaoAcerto?: string;
  acerto?: Acerto;
  status: StatusVenda; // RN-24: Quitada quando todas as parcelas estão pagas
  itens: ItemVenda[];
  parcelas: Parcela[];
  criadaOffline?: boolean;
}
