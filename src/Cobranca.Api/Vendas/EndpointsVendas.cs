using Cobranca.Api.Comum;
using Cobranca.Api.Fotos;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Vendas;

public record ItemPedido(Guid ProdutoId, int Quantidade);

/// <summary>
/// Crediário: entrada, frequência, quantidade de parcelas e primeiro vencimento.
/// Consignado: só a previsão de acerto. O preço de cada item vem do cadastro do produto (RN-17), nunca do pedido.
/// </summary>
public record NovaVenda(Guid? Id, ModalidadeVenda Modalidade, Guid ClienteId, Guid? VendedorId, List<ItemPedido>? Itens,
    decimal Entrada, FrequenciaParcelas Frequencia, int QuantidadeParcelas, DateOnly? PrimeiroVencimento, DateOnly? PrevisaoAcerto,
    List<Guid>? CreditoIds, DateTimeOffset? CriadaEm, string? AssinaturaClienteUrl);

public record ResultadoItemPedido(Guid ItemVendaId, int QuantidadeVendida, int QuantidadeBrinde);
public record PedidoAcerto(List<ResultadoItemPedido>? Itens, decimal Desconto, int QuantidadeParcelas, FrequenciaParcelas Frequencia,
    DateTimeOffset? RealizadoEm, string? AssinaturaClienteUrl);

public record PedidoOcorrencia(Guid ItemVendaId, TipoOcorrencia Tipo, int Quantidade, bool ComDefeito, string? Motivo,
    AcertoOcorrencia Acerto, decimal Valor, Guid? ProdutoNovoId, string? FotoUrl);

/// <summary>Seção 5 (vendas), consignado e seção 9 (trocas e devoluções).</summary>
public static class EndpointsVendas
{
    public static void MapVendas(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/vendas").WithTags("Vendas");
        g.MapGet("", Listar);
        g.MapGet("/{id:guid}", Obter);
        g.MapPost("", Criar);
        g.MapPost("/{id:guid}/acerto", Acertar);
        g.MapPost("/{id:guid}/ocorrencias", RegistrarOcorrencia);
    }

    private static async Task<IResult> Listar(Guid? clienteId, Guid? vendedorId, ModalidadeVenda? modalidade, SituacaoVenda? situacao,
        DateOnly? desde, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var q = db.VendasVisiveis(eu).AsNoTracking();
        if (clienteId is { } c) q = q.Where(v => v.ClienteId == c);
        if (vendedorId is { } vd) q = q.Where(v => v.VendedorId == vd);
        if (modalidade is { } m) q = q.Where(v => v.Modalidade == m);
        if (desde is { } d) { var inicio = Relogio.InicioDoDia(d); q = q.Where(v => v.CriadaEm >= inicio); }
        var vendas = await q.Completas().OrderByDescending(v => v.CriadaEm).ToListAsync();
        if (situacao is { } s) vendas = vendas.Where(v => v.Situacao == s).ToList(); // calculada: filtra depois de carregar
        return Results.Ok(await Mapeamento.Montar(db, vendas, relogio.GetUtcNow().UtcDateTime, relogio.Hoje()));
    }

    private static async Task<IResult> Obter(Guid id, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var venda = await db.VendasVisiveis(eu).AsNoTracking().Completas().FirstOrDefaultAsync(v => v.Id == id);
        return venda is null ? Erro.NaoEncontrado("Venda") : Results.Ok(await Uma(db, venda, relogio));
    }

    /// <summary>
    /// RN-04 (assinatura), RN-11 (baixa do estoque de quem vende), RN-16 (vendedor só vende para os seus clientes),
    /// RN-17 a RN-23 (no domínio). O id pode vir do celular (RN-40): reenviar não duplica.
    /// </summary>
    private static async Task<IResult> Criar(NovaVenda p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (p.Id is { } idInformado && await db.Vendas.IgnoreQueryFilters().AnyAsync(v => v.Id == idInformado))
        {
            var ja = await db.VendasVisiveis(eu).AsNoTracking().Completas().FirstOrDefaultAsync(v => v.Id == idInformado);
            return ja is null ? Erro.Conflito("Já existe uma venda com este id.") : Results.Ok(await Uma(db, ja, relogio));
        }
        if (p.Itens is not { Count: > 0 }) return Erro.Regra("Uma venda tem pelo menos 1 item.");

        var cliente = await db.ClientesVisiveis(eu).FirstOrDefaultAsync(c => c.Id == p.ClienteId);
        if (cliente is null) return Erro.NaoEncontrado("Cliente");

        var vendedorId = eu.EhVendedor ? eu.UsuarioId : p.VendedorId ?? cliente.VendedorId;
        var vendedor = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == vendedorId && u.Ativo);
        if (vendedor is null) return Erro.Regra("Vendedor não encontrado ou desativado.");

        var ids = p.Itens.Select(i => i.ProdutoId).Distinct().ToList();
        var produtos = await db.Produtos.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        if (produtos.Count != ids.Count) return Erro.Regra("Produto não encontrado.");

        var criadaEm = relogio.Quando(p.CriadaEm);
        await Lancamentos.ExigirPeriodoAberto(db, vendedorId, Relogio.DataLocal(criadaEm));
        var situacaoLoja = SituacaoDaLoja.ParaVendas(await SituacaoDaLoja.Calcular(db, eu.LojaId, relogio.Hoje()));
        var itens = p.Itens.Select(i => new ItemNovo(produtos[i.ProdutoId], i.Quantidade)).ToList();
        var id = p.Id ?? Guid.CreateVersion7();

        Venda venda;
        if (p.Modalidade == ModalidadeVenda.Crediario)
        {
            if (p.PrimeiroVencimento is not { } primeiro) return Erro.Regra("Informe o primeiro vencimento.");
            venda = Venda.Criar(id, situacaoLoja, cliente, vendedorId, criadaEm, itens, p.Entrada, p.Frequencia, p.QuantidadeParcelas, primeiro);
        }
        else
        {
            if (p.PrevisaoAcerto is not { } previsao) return Erro.Regra("Informe a previsão de acerto.");
            if (p.Entrada != 0 || p.CreditoIds is { Count: > 0 }) return Erro.Regra("O consignado não tem entrada: o valor é definido no acerto.");
            venda = Venda.CriarConsignado(id, situacaoLoja, cliente, vendedorId, criadaEm, itens, previsao);
        }

        // RN-52: crédito do cliente usado como (parte da) entrada.
        if (p.CreditoIds is { Count: > 0 } creditoIds)
        {
            var creditos = await db.Creditos.Where(c => creditoIds.Contains(c.Id) && c.ClienteId == cliente.Id).ToListAsync();
            if (creditos.Count != creditoIds.Distinct().Count()) return Erro.Regra("Crédito não encontrado para este cliente.");
            if (creditos.Sum(c => c.Valor) > venda.Entrada) return Erro.Regra("Os créditos usados passam do valor da entrada.");
            foreach (var c in creditos) c.UsarNa(venda);
        }

        if (EnderecoFoto.Conferir(p.AssinaturaClienteUrl, eu.LojaId, TipoFoto.Assinaturas) is { } assinatura) venda.RegistrarAssinatura(assinatura);
        db.Vendas.Add(venda);
        db.MovimentosEstoque.AddRange(venda.GerarSaidasDeEstoque(await Locais.DeQuemVende(db, vendedor)));
        await db.SaveChangesAsync();
        return Results.Created($"/vendas/{venda.Id}", await Uma(db, venda, relogio));
    }

    /// <summary>
    /// Acerto do consignado: o que o cliente ficou, o que ganhou de brinde, desconto.
    /// O resto volta para o estoque de quem vendeu; o valor a pagar vira parcela(s), a primeira vencendo no dia.
    /// </summary>
    private static async Task<IResult> Acertar(Guid id, PedidoAcerto p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var venda = await db.VendasVisiveis(eu).Completas().FirstOrDefaultAsync(v => v.Id == id);
        if (venda is null) return Erro.NaoEncontrado("Venda");
        if (p.Itens is null) return Erro.Regra("Informe o resultado de todos os itens deixados.");
        var itens = venda.Itens.ToDictionary(i => i.Id);
        if (p.Itens.Any(r => !itens.ContainsKey(r.ItemVendaId))) return Erro.Regra("Item não pertence a esta venda.");

        var realizadoEm = relogio.Quando(p.RealizadoEm);
        await Lancamentos.ExigirPeriodoAberto(db, venda.VendedorId, Relogio.DataLocal(realizadoEm));
        var acerto = venda.Acertar(Guid.CreateVersion7(), realizadoEm, eu.UsuarioId,
            p.Itens.Select(r => new ResultadoItemAcerto(itens[r.ItemVendaId], r.QuantidadeVendida, r.QuantidadeBrinde)),
            p.Desconto, p.QuantidadeParcelas < 1 ? 1 : p.QuantidadeParcelas, p.Frequencia);

        if (EnderecoFoto.Conferir(p.AssinaturaClienteUrl, eu.LojaId, TipoFoto.Assinaturas) is { } assinatura) acerto.RegistrarAssinatura(assinatura);
        db.Novos(acerto);
        db.Novos(venda.Parcelas);
        var vendedor = await db.Usuarios.FirstAsync(u => u.Id == venda.VendedorId);
        db.MovimentosEstoque.AddRange(acerto.GerarRetornos(await Locais.DeQuemVende(db, vendedor)));
        await db.SaveChangesAsync();
        return Results.Ok(await Uma(db, venda, relogio));
    }

    /// <summary>
    /// Seção 9: devolução ou troca de um item (RN-46 a RN-52). A mercadoria volta para o estoque de quem vendeu
    /// (ou para os avariados, se tiver defeito); na troca, o produto entregue sai de lá.
    /// Acerto do dinheiro: AbaterSaldo (desconto nas parcelas em aberto, da última para a primeira),
    /// Credito (vira crédito do cliente, RN-52), Estorno (devolvido em dinheiro) ou Nenhum.
    /// </summary>
    private static async Task<IResult> RegistrarOcorrencia(Guid id, PedidoOcorrencia p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var venda = await db.VendasVisiveis(eu).Completas().FirstOrDefaultAsync(v => v.Id == id);
        if (venda is null) return Erro.NaoEncontrado("Venda");
        if (venda.Situacao == SituacaoVenda.AguardandoAcerto)
            return Erro.Regra("Consignado ainda sem acerto: o que o cliente não quiser volta no próprio acerto.");
        var item = venda.Itens.FirstOrDefault(i => i.Id == p.ItemVendaId);
        if (item is null) return Erro.Regra("Item não pertence a esta venda.");
        if (string.IsNullOrWhiteSpace(p.Motivo)) return Erro.Regra("Informe o motivo.");
        if (p.Acerto == AcertoOcorrencia.Nenhum && p.Valor != 0) return Erro.Regra("Sem acerto de dinheiro, o valor é zero.");
        if (p.Acerto != AcertoOcorrencia.Nenhum && (p.Valor <= 0 || decimal.Round(p.Valor, 2) != p.Valor))
            return Erro.Regra("Informe o valor do acerto (maior que zero, até 2 casas decimais).");

        Produto? produtoNovo = null;
        if (p.ProdutoNovoId is { } novoId && (produtoNovo = await db.Produtos.FirstOrDefaultAsync(x => x.Id == novoId && x.Ativo)) is null)
            return Erro.Regra("Produto novo não encontrado ou fora do catálogo.");

        var agora = relogio.GetUtcNow().UtcDateTime;
        var ocorrencia = new Ocorrencia(item, p.Tipo, p.Quantidade, p.ComDefeito, p.Motivo, agora, eu.UsuarioId, p.Acerto, p.Valor, produtoNovo,
            EnderecoFoto.Conferir(p.FotoUrl, eu.LojaId, TipoFoto.Ocorrencias));
        db.Novos(ocorrencia);

        var vendedor = await db.Usuarios.FirstAsync(u => u.Id == venda.VendedorId);
        var localDoVendedor = await Locais.DeQuemVende(db, vendedor);
        var destino = p.ComDefeito ? await Locais.Avariados(db, eu.LojaId) : localDoVendedor;
        db.MovimentosEstoque.Add(MovimentoEstoque.Retorno(ocorrencia, item.ProdutoId, p.Quantidade, destino, eu.UsuarioId));
        if (p.Tipo != TipoOcorrencia.Devolucao)
            db.MovimentosEstoque.Add(MovimentoEstoque.SaidaPorTroca(ocorrencia, produtoNovo?.Id ?? item.ProdutoId, p.Quantidade, localDoVendedor, eu.UsuarioId));

        if (p.Acerto == AcertoOcorrencia.AbaterSaldo)
        {
            var falta = p.Valor;
            foreach (var parcela in venda.Parcelas.Where(x => x.Saldo > 0 && !x.Perdida).OrderByDescending(x => x.Numero))
            {
                if (falta == 0) break;
                var abater = Math.Min(falta, parcela.Saldo);
                db.Novos(parcela.ConcederDesconto(abater, $"Ocorrência: {p.Motivo.Trim()}", agora, eu.UsuarioId));
                db.TravarVersao(parcela);
                falta -= abater;
            }
            if (falta > 0) return Erro.Regra("O valor a abater passa do que o cliente ainda deve nesta venda.");
        }
        else if (p.Acerto == AcertoOcorrencia.Credito)
        {
            var cliente = await db.Clientes.FirstAsync(c => c.Id == venda.ClienteId);
            db.Creditos.Add(new Credito(cliente, p.Valor, ocorrencia));
        }

        await db.SaveChangesAsync();
        return Results.Ok(await Uma(db, venda, relogio));
    }

    private static async Task<VendaDto> Uma(CobrancaDbContext db, Venda venda, TimeProvider relogio) =>
        (await Mapeamento.Montar(db, [venda], relogio.GetUtcNow().UtcDateTime, relogio.Hoje()))[0];
}
