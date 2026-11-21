namespace Cobranca.Api.Telas;

// Formatos que as telas do front-end usam (src/Cobranca.Web/src/types/domain.ts).
// Datas sem hora vão como "yyyy-MM-dd"; o JSON sai em camelCase.

public record LojaDto(
    Guid Id, string Nome, string StatusAssinatura,
    bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita,
    string Cidade, string ClienteDesde, decimal ValorMensalidade, string VencimentoMensalidade, string? UltimoPagamentoMensalidade);

public record UsuarioDto(
    Guid Id, Guid LojaId, string Nome, string Email, string Perfil, bool Ativo,
    double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco, string InicioExpediente, string FimExpediente);

/// <summary>
/// Estoque: para o vendedor, o que está com ele (o carro); para o dono, o total da loja.
/// EstoqueDeposito: o que está no depósito (o vendedor vê para saber o que pode pedir).
/// </summary>
public record ProdutoDto(
    Guid Id, Guid LojaId, string Nome, string Categoria, decimal Preco, string? FotoUrl,
    int Estoque, int QuantidadeAvariada, int EstoqueDeposito, Guid CadastradoPorId, bool Ativo);

public record ClienteDto(
    Guid Id, Guid LojaId, Guid VendedorId, string Nome, string Telefone, string Endereco,
    string Bairro, string? Referencia, double? Latitude, double? Longitude);

public record ItemVendaDto(Guid Id, Guid LojaId, Guid VendaId, Guid ProdutoId, string NomeProduto, int Quantidade, decimal PrecoUnitario);

public record PagamentoDto(Guid Id, Guid LojaId, Guid ParcelaId, decimal Valor, string Forma, DateTime RecebidoEm, Guid RecebidoPorId, string? FotoReciboUrl);

/// <summary>ValorPago inclui os descontos concedidos (o que já abateu do valor da parcela).</summary>
public record ParcelaDto(Guid Id, Guid LojaId, Guid VendaId, int Numero, string Vencimento, decimal Valor, decimal ValorPago, List<PagamentoDto> Pagamentos);

public record AcertoItemDto(Guid ItemVendaId, int QuantidadeVendida, int QuantidadeBrinde);

public record AcertoDto(DateTime RealizadoEm, Guid RealizadoPorId, decimal Desconto, List<AcertoItemDto> Itens);

public record VendaDto(
    Guid Id, Guid LojaId, string Modalidade, Guid ClienteId, Guid VendedorId, DateTime CriadaEm, decimal Entrada,
    string? Frequencia, string? PrevisaoAcerto, AcertoDto? Acerto, string Status, List<ItemVendaDto> Itens, List<ParcelaDto> Parcelas);

/// <summary>Tudo o que as telas da loja precisam, numa chamada só.</summary>
public record DadosLojaDto(string Hoje, LojaDto Loja, List<UsuarioDto> Usuarios, List<ProdutoDto> Produtos, List<ClienteDto> Clientes, List<VendaDto> Vendas);

public record DadosAdminDto(string Hoje, List<LojaDto> Lojas, List<UsuarioDto> Usuarios);

// ---------------------------------------------------------------- Pedidos

public record ClienteNovoReq(
    string Nome, string Telefone, string Logradouro, string Numero, string? Complemento, string Bairro,
    string? Referencia, double? Latitude, double? Longitude, Guid? Id);

public record ItemReq(Guid ProdutoId, int Quantidade);

public record VendaNovaReq(
    Guid? Id, string Modalidade, Guid ClienteId, List<ItemReq> Itens,
    decimal Entrada, string Frequencia, int QuantidadeParcelas, string PrimeiroVencimento, string? PrevisaoAcerto);

public record AcertoReq(Guid? Id, List<AcertoItemDto> Itens, decimal Desconto, int QuantidadeParcelas, string Frequencia);

public record PagamentoReq(Guid? Id, decimal Valor, string Forma, string? FotoReciboUrl);

public record ProdutoNovoReq(string Nome, string Categoria, decimal Preco, int Estoque, string? FotoUrl);
public record PrecoReq(decimal Preco);
public record FotoReq(string? FotoUrl);
public record EstoqueReq(int Diferenca);
public record AtivoReq(bool Ativo);
public record ConfigLojaReq(bool? MultaEJurosAtivos, decimal? PercentualMulta, decimal? PercentualJurosMensal, int? MinutosPorVisita);

public record LojaNovaReq(string Nome, string Cidade, decimal ValorMensalidade, int DiasDeTeste, string DonoNome, string DonoEmail);
public record LojaCriadaDto(Guid LojaId, string DonoEmail, string SenhaTemporaria);
public record SituacaoReq(string Situacao);
