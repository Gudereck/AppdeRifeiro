namespace Cobranca.Domain;

/// <summary>RN-03. Calculada pela assinatura (não é gravada).</summary>
public enum SituacaoAssinatura { EmTeste, Ativa, Atrasada, Cancelada }

/// <summary>Perfis dentro de uma loja. O administrador do sistema fica em outra tabela.</summary>
public enum PerfilUsuario { Dono, Vendedor }

/// <summary>
/// Crediário: venda fechada na hora, com parcelas.
/// Consignado: a mercadoria fica com o cliente até o acerto; no acerto se define o que foi vendido.
/// </summary>
public enum ModalidadeVenda { Crediario, Consignado }

/// <summary>RN-20</summary>
public enum FrequenciaParcelas { Semanal, Quinzenal, Mensal }

/// <summary>RN-24 e RN-53. Calculada (não é gravada).</summary>
public enum SituacaoVenda { AguardandoAcerto, Ativa, Quitada, Devolvida }

/// <summary>RN-27. Calculada (não é gravada).</summary>
public enum StatusParcela { Aberta, Parcial, Paga, Perdida }

public enum FormaPagamento { Dinheiro, Pix, Credito, Debito, Cheque }

/// <summary>Onde a mercadoria está: depósito da loja, com um vendedor (carro) ou separada por defeito (RN-48).</summary>
public enum TipoLocalEstoque { Deposito, Vendedor, Avariados }

public enum TipoMovimentoEstoque { Entrada, Ajuste, Transferencia, Venda, RetornoAcerto, Devolucao, Troca, Avaria }

/// <summary>Seção 9.</summary>
public enum TipoOcorrencia { Devolucao, TrocaMesmoProduto, TrocaOutroProduto }

/// <summary>RN-50 e RN-51: como o dinheiro foi acertado.</summary>
public enum AcertoOcorrencia { Nenhum, AbaterSaldo, Estorno, Credito }

/// <summary>O que aconteceu numa visita, com ou sem pagamento.</summary>
public enum ResultadoVisita { Pagou, PagouParte, Vendeu, Acertou, Ausente, PediuPrazo, Recusou, Outro }
