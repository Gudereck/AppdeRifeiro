using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Cobranca.Api.Autenticacao;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Telas;

/// <summary>Quem está logado, tirado do token.</summary>
public static class QuemEsta
{
    public static Guid UsuarioId(this ClaimsPrincipal u) =>
        Guid.TryParse(u.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : Guid.Empty;
    public static string Perfil(this ClaimsPrincipal u) => u.FindFirstValue(LoginEndpoints.ClaimPerfil) ?? "";
    public static bool EhDono(this ClaimsPrincipal u) => u.Perfil() == nameof(PerfilUsuario.Dono);
    public static bool EhVendedor(this ClaimsPrincipal u) => u.Perfil() == nameof(PerfilUsuario.Vendedor);
}

/// <summary>Converte as entidades do domínio para os formatos das telas.</summary>
public static class Leitura
{
    public static DateOnly Hoje() => DateOnly.FromDateTime(DateTime.Now);
    public static string Data(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Hora(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ Loja e mensalidade

    public static async Task<(Assinatura? assinatura, Plano? plano)> AssinaturaAtual(CobrancaDbContext db, Guid lojaId, CancellationToken ct)
    {
        var assinatura = await db.Assinaturas.Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId)
            .OrderBy(a => a.CanceladaEm != null).ThenByDescending(a => a.Inicio)
            .FirstOrDefaultAsync(ct);
        var plano = assinatura is null ? null : await db.Planos.FindAsync([assinatura.PlanoId], ct);
        return (assinatura, plano);
    }

    /// <summary>
    /// Gera as mensalidades que já venceram ou vencem neste mês (depois do teste).
    /// Ainda não há cobrança automática: as mensalidades nascem quando alguém olha a loja.
    /// </summary>
    public static bool GerarMensalidadesDevidas(Assinatura a, Plano plano, DateOnly hoje)
    {
        if (a.CanceladaEm.HasValue || hoje <= a.FimTeste) return false;
        var gerou = false;
        var mes = new DateOnly(a.FimTeste.Year, a.FimTeste.Month, 1);
        var ate = new DateOnly(hoje.Year, hoje.Month, 1);
        for (; mes <= ate; mes = mes.AddMonths(1))
        {
            var vencimento = new DateOnly(mes.Year, mes.Month, a.DiaVencimento);
            if (vencimento <= a.FimTeste || a.Mensalidades.Any(m => m.Competencia == mes)) continue;
            a.GerarMensalidade(mes.Year, mes.Month, plano.ValorMensal);
            gerou = true;
        }
        return gerou;
    }

    public static LojaDto Loja(Loja l, Assinatura? a, Plano? plano, DateOnly hoje)
    {
        var situacao = a?.Situacao(hoje) ?? SituacaoAssinatura.EmTeste;
        var emAberto = a?.Mensalidades.Where(m => m.PagaEm is null).OrderBy(m => m.Vencimento).FirstOrDefault();
        var ultimaCompetencia = a?.Mensalidades.OrderByDescending(m => m.Competencia).FirstOrDefault()?.Competencia;
        DateOnly vencimento = situacao == SituacaoAssinatura.EmTeste && a is not null ? a.FimTeste
            : emAberto?.Vencimento
            ?? (ultimaCompetencia is { } c ? new DateOnly(c.Year, c.Month, a!.DiaVencimento).AddMonths(1) : hoje);
        var ultimoPagamento = a?.Mensalidades.Where(m => m.PagaEm.HasValue).Max(m => m.PagaEm);

        return new LojaDto(
            l.Id, l.NomeFantasia, situacao.ToString(),
            l.MultaEJurosAtivos, l.PercentualMulta, l.PercentualJurosMensal, l.MinutosPorVisita,
            $"{l.Cidade} — {l.UF}", Data(DateOnly.FromDateTime(l.CriadaEm)),
            plano?.ValorMensal ?? 0, Data(vencimento), ultimoPagamento is { } u ? Data(u) : null);
    }

    public static UsuarioDto Usuario(Usuario u) => new(
        u.Id, u.LojaId, u.Nome, u.Email, u.Perfil.ToString(), u.Ativo,
        u.PartidaLatitude, u.PartidaLongitude, u.PartidaEndereco, Hora(u.InicioExpediente), Hora(u.FimExpediente));

    // ------------------------------------------------------------ Clientes

    public static ClienteDto Cliente(Cliente c) => new(
        c.Id, c.LojaId, c.VendedorId, c.Nome, c.Telefone,
        $"{c.Endereco.Logradouro}, {c.Endereco.Numero}{(string.IsNullOrWhiteSpace(c.Endereco.Complemento) ? "" : $" — {c.Endereco.Complemento}")}",
        c.Endereco.Bairro, c.Endereco.Referencia, c.Latitude, c.Longitude);

    // ------------------------------------------------------------ Vendas

    public static IQueryable<Venda> VendasCompletas(CobrancaDbContext db) => db.Vendas
        .Include(v => v.Itens).ThenInclude(i => i.Ocorrencias)
        .Include(v => v.Parcelas).ThenInclude(p => p.Pagamentos)
        .Include(v => v.Parcelas).ThenInclude(p => p.Descontos)
        .Include(v => v.Acerto!).ThenInclude(a => a.Itens).ThenInclude(i => i.Item)
        .AsSplitQuery();

    /// <summary>A frequência não é gravada (3ª forma normal): sai do intervalo entre as duas primeiras parcelas.</summary>
    private static string? Frequencia(IReadOnlyList<Parcela> parcelas)
    {
        if (parcelas.Count < 2) return null;
        var ordenadas = parcelas.OrderBy(p => p.Numero).ToList();
        var dias = ordenadas[1].Vencimento.DayNumber - ordenadas[0].Vencimento.DayNumber;
        return dias == 7 ? "Semanal" : dias == 15 ? "Quinzenal" : "Mensal";
    }

    /// <summary>Variações com o produto carregado (nome e preço), por Id, para descrever os itens das vendas.</summary>
    public static async Task<Dictionary<Guid, Variacao>> VariacoesPorId(CobrancaDbContext db, CancellationToken ct) =>
        await db.Variacoes.AsNoTracking().Include(v => v.Produto).ToDictionaryAsync(v => v.Id, ct);

    private static ItemVendaDto Item(ItemVenda i, IReadOnlyDictionary<Guid, Variacao> variacoes)
    {
        var v = variacoes.GetValueOrDefault(i.VariacaoId);
        return new ItemVendaDto(i.Id, i.LojaId, i.VendaId, v?.ProdutoId ?? Guid.Empty, i.VariacaoId,
            v?.Produto.Nome ?? "Produto", v is null || v.EhPadrao ? null : v.Descricao, i.Quantidade, i.PrecoUnitario);
    }

    public static VendaDto Venda(Venda v, IReadOnlyDictionary<Guid, Variacao> variacoes) => new(
        v.Id, v.LojaId, v.Modalidade.ToString(), v.ClienteId, v.VendedorId, v.CriadaEm, v.Entrada,
        Frequencia(v.Parcelas), v.PrevisaoAcerto is { } p ? Data(p) : null,
        v.Acerto is { } a
            ? new AcertoDto(a.RealizadoEm, a.RealizadoPorId, a.Desconto,
                a.Itens.Select(i => new AcertoItemDto(i.ItemVendaId, i.QuantidadeVendida, i.QuantidadeBrinde)).ToList())
            : null,
        v.Situacao.ToString(),
        v.Itens.Select(i => Item(i, variacoes)).ToList(),
        v.Parcelas.OrderBy(x => x.Numero).Select(x => new ParcelaDto(
            x.Id, x.LojaId, x.VendaId, x.Numero, Data(x.Vencimento), x.Valor, x.ValorPago + x.ValorDescontado,
            x.Pagamentos.OrderBy(g => g.RecebidoEm).Select(g => new PagamentoDto(
                g.Id, g.LojaId, g.ParcelaId, g.Valor, g.Forma.ToString(), g.RecebidoEm, g.RecebidoPorId, g.FotoReciboUrl)).ToList()
        )).ToList());

    // ------------------------------------------------------------ Tudo da loja

    public static async Task<DadosLojaDto> DadosDaLoja(CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var hoje = Hoje();
        var eu = quem.UsuarioId();
        var vendedor = quem.EhVendedor();

        var usuarios = await db.Usuarios.AsNoTracking().OrderBy(u => u.Nome).ToListAsync(ct);
        var lojaId = usuarios.FirstOrDefault(u => u.Id == eu)?.LojaId ?? throw new UnauthorizedAccessException();
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == lojaId, ct);

        var (assinatura, plano) = await AssinaturaAtual(db, lojaId, ct);
        if (assinatura is not null && plano is not null && GerarMensalidadesDevidas(assinatura, plano, hoje))
            await db.SaveChangesAsync(ct);

        var categorias = await db.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nome, ct);
        var produtos = await db.Produtos.AsNoTracking().Include(p => p.Variacoes).OrderBy(p => p.Nome).ToListAsync(ct);
        var locais = await db.LocaisEstoque.AsNoTracking().ToListAsync(ct);
        var saldos = await db.MovimentosEstoque.AsNoTracking()
            .GroupBy(m => new { m.VariacaoId, m.LocalId })
            .Select(g => new { g.Key.VariacaoId, g.Key.LocalId, Saldo = g.Sum(m => m.Quantidade) })
            .ToListAsync(ct);

        var meuCarro = locais.Where(l => l.ResponsavelId == eu).Select(l => l.Id).ToHashSet();
        var semAvariados = locais.Where(l => l.Tipo != TipoLocalEstoque.Avariados).Select(l => l.Id).ToHashSet();
        var soAvariados = locais.Where(l => l.Tipo == TipoLocalEstoque.Avariados).Select(l => l.Id).ToHashSet();
        var soDeposito = locais.Where(l => l.Tipo == TipoLocalEstoque.Deposito).Select(l => l.Id).ToHashSet();
        int SaldoEm(Guid variacaoId, HashSet<Guid> ids) =>
            saldos.Where(s => s.VariacaoId == variacaoId && ids.Contains(s.LocalId)).Sum(s => s.Saldo);

        VariacaoDto Variacao(Variacao v) => new(
            v.Id, v.Cor, v.Tamanho, v.Codigo, v.Preco, v.PrecoProprio, v.FotoUrl, v.Ativo,
            SaldoEm(v.Id, vendedor ? meuCarro : semAvariados), SaldoEm(v.Id, soAvariados), SaldoEm(v.Id, soDeposito));

        var produtosDto = produtos.Select(p =>
        {
            var variacoes = p.Variacoes
                .OrderBy(v => v.Cor ?? "").ThenBy(v => v.Tamanho ?? "")
                .Select(Variacao).ToList();
            return new ProdutoDto(
                p.Id, p.LojaId, p.Nome, p.CategoriaId is { } c ? categorias.GetValueOrDefault(c, "Outros") : "Outros",
                p.Preco, p.FotoUrl,
                variacoes.Sum(v => v.Estoque), variacoes.Sum(v => v.QuantidadeAvariada), variacoes.Sum(v => v.EstoqueDeposito),
                p.CadastradoPorId, p.Ativo, variacoes);
        }).ToList();

        // RN-16: o vendedor só vê os próprios clientes (e as vendas deles)
        var clientes = await db.Clientes.AsNoTracking()
            .Where(c => !vendedor || c.VendedorId == eu).OrderBy(c => c.Nome).ToListAsync(ct);
        var idsClientes = clientes.Select(c => c.Id).ToHashSet();
        var vendas = await VendasCompletas(db).AsNoTracking()
            .Where(v => idsClientes.Contains(v.ClienteId)).OrderBy(v => v.CriadaEm).ToListAsync(ct);
        var nomes = produtos.SelectMany(p => p.Variacoes).ToDictionary(v => v.Id);

        return new DadosLojaDto(
            Data(hoje), Loja(loja, assinatura, plano, hoje),
            usuarios.Select(Usuario).ToList(), produtosDto,
            clientes.Select(Cliente).ToList(), vendas.Select(v => Venda(v, nomes)).ToList());
    }
}
