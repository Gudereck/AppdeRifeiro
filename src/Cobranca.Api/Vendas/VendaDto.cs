using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Vendas;

public record PagamentoDto(Guid Id, Guid ParcelaId, decimal Valor, FormaPagamento Forma, DateTime RecebidoEm, Guid RecebidoPorId, string? FotoReciboUrl);
public record DescontoDto(Guid Id, decimal Valor, string Motivo, DateTime ConcedidoEm, Guid ConcedidoPorId);

/// <summary>Valor pago, descontado, saldo, status e atraso são calculados das parcelas e pagamentos (RN-26 a RN-28).</summary>
public record ParcelaDto(Guid Id, Guid VendaId, int Numero, DateOnly Vencimento, decimal Valor, decimal ValorPago, decimal ValorDescontado,
    decimal Saldo, StatusParcela Status, bool Atrasada, int DiasDeAtraso, DateTime? PerdaRegistradaEm,
    List<PagamentoDto> Pagamentos, List<DescontoDto> Descontos);

public record OcorrenciaDto(Guid Id, TipoOcorrencia Tipo, int Quantidade, bool ComDefeito, string Motivo, Guid? ProdutoNovoId, decimal? PrecoNovo,
    AcertoOcorrencia Acerto, decimal Valor, string? FotoUrl, DateTime RegistradaEm, Guid RegistradaPorId);

public record ItemVendaDto(Guid Id, Guid ProdutoId, string NomeProduto, int Quantidade, decimal PrecoUnitario, decimal Subtotal,
    int QuantidadeDevolvida, List<OcorrenciaDto> Ocorrencias);

public record AcertoItemDto(Guid ItemVendaId, int QuantidadeVendida, int QuantidadeBrinde, int QuantidadeDevolvida);
public record AcertoDto(Guid Id, DateTime RealizadoEm, Guid RealizadoPorId, decimal Desconto, decimal ValorVendido, decimal ValorAPagar,
    decimal Eficiencia, string? AssinaturaClienteUrl, List<AcertoItemDto> Itens);

/// <summary>Venda completa. Total, valor parcelado, saldo e situação são calculados (RN-18, RN-19, RN-24).</summary>
public record VendaDto(Guid Id, ModalidadeVenda Modalidade, Guid ClienteId, string ClienteNome, Guid VendedorId, string VendedorNome,
    DateTime CriadaEm, decimal Entrada, DateOnly? PrevisaoAcerto, decimal Total, decimal ValorParcelado, decimal Saldo,
    SituacaoVenda Situacao, bool DentroDoPrazoDeArrependimento, string? AssinaturaClienteUrl,
    List<ItemVendaDto> Itens, List<ParcelaDto> Parcelas, AcertoDto? Acerto);

public static class Mapeamento
{
    public static ParcelaDto Dto(Parcela p, DateOnly hoje) => new(p.Id, p.VendaId, p.Numero, p.Vencimento, p.Valor, p.ValorPago,
        p.ValorDescontado, p.Saldo, p.Status, p.EstaAtrasada(hoje), p.DiasDeAtraso(hoje), p.PerdaRegistradaEm,
        p.Pagamentos.OrderBy(x => x.RecebidoEm)
            .Select(x => new PagamentoDto(x.Id, x.ParcelaId, x.Valor, x.Forma, x.RecebidoEm, x.RecebidoPorId, x.FotoReciboUrl)).ToList(),
        p.Descontos.OrderBy(x => x.ConcedidoEm)
            .Select(x => new DescontoDto(x.Id, x.Valor, x.Motivo, x.ConcedidoEm, x.ConcedidoPorId)).ToList());

    /// <summary>Monta as vendas (já carregadas com Consultas.Completas) com nomes de cliente, vendedor e produto.</summary>
    public static async Task<List<VendaDto>> Montar(CobrancaDbContext db, IReadOnlyList<Venda> vendas, DateTime agora, DateOnly hoje)
    {
        var clienteIds = vendas.Select(v => v.ClienteId).Distinct().ToList();
        var produtoIds = vendas.SelectMany(v => v.Itens.Select(i => i.ProdutoId)).Distinct().ToList();
        var clientes = await db.Clientes.AsNoTracking().Where(c => clienteIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome);
        var produtos = await db.Produtos.AsNoTracking().Where(p => produtoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Nome);
        var usuarios = await db.Usuarios.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Nome);

        return vendas.Select(v => new VendaDto(v.Id, v.Modalidade, v.ClienteId, clientes.GetValueOrDefault(v.ClienteId, ""),
            v.VendedorId, usuarios.GetValueOrDefault(v.VendedorId, ""), v.CriadaEm, v.Entrada, v.PrevisaoAcerto, v.Total, v.ValorParcelado,
            v.Parcelas.Where(p => !p.Perdida).Sum(p => Math.Max(0, p.Saldo)), v.Situacao,
            Ocorrencia.DentroDoPrazoDeArrependimento(v, agora), v.AssinaturaClienteUrl,
            v.Itens.Select(i => new ItemVendaDto(i.Id, i.ProdutoId, produtos.GetValueOrDefault(i.ProdutoId, ""), i.Quantidade, i.PrecoUnitario,
                i.Subtotal, i.QuantidadeDevolvida,
                i.Ocorrencias.OrderBy(o => o.RegistradaEm).Select(o => new OcorrenciaDto(o.Id, o.Tipo, o.Quantidade, o.ComDefeito, o.Motivo,
                    o.ProdutoNovoId, o.PrecoNovo, o.Acerto, o.Valor, o.FotoUrl, o.RegistradaEm, o.RegistradaPorId)).ToList())).ToList(),
            v.Parcelas.OrderBy(p => p.Numero).Select(p => Dto(p, hoje)).ToList(),
            v.Acerto is { } a
                ? new AcertoDto(a.Id, a.RealizadoEm, a.RealizadoPorId, a.Desconto, a.ValorVendido, a.ValorAPagar, a.Eficiencia, a.AssinaturaClienteUrl,
                    a.Itens.Select(i => new AcertoItemDto(i.ItemVendaId, i.QuantidadeVendida, i.QuantidadeBrinde, i.QuantidadeDevolvida)).ToList())
                : null)).ToList();
    }
}
