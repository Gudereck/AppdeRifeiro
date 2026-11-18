namespace Cobranca.Domain;

/// <summary>RN-03. Calculada pela assinatura (não é gravada).</summary>
public enum SituacaoAssinatura { EmTeste, Ativa, Atrasada, Cancelada }

/// <summary>Perfis dentro de uma loja. O administrador do sistema fica em outra tabela.</summary>
public enum PerfilUsuario { Dono, Vendedor }

/// <summary>RN-20</summary>
public enum FrequenciaParcelas { Semanal, Quinzenal, Mensal }

/// <summary>RN-24 e RN-53. Calculada (não é gravada).</summary>
public enum SituacaoVenda { Ativa, Quitada, Devolvida }

/// <summary>RN-27. Calculada (não é gravada).</summary>
public enum StatusParcela { Aberta, Parcial, Paga }

public enum TipoMovimentoEstoque { Entrada, Venda, Devolucao, Troca, Avaria, Ajuste }

/// <summary>RN-48: o avariado fica separado do disponível.</summary>
public enum LocalEstoque { Disponivel, Avariado }

/// <summary>Seção 9.</summary>
public enum TipoOcorrencia { Devolucao, TrocaMesmoProduto, TrocaOutroProduto }

/// <summary>RN-50 e RN-51: como o dinheiro foi acertado.</summary>
public enum AcertoOcorrencia { Nenhum, AbaterSaldo, Estorno, Credito }
