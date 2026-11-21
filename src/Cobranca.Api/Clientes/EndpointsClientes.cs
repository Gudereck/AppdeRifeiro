using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Clientes;

public record EnderecoDto(string? Logradouro, string? Numero, string? Bairro, string? Cidade, string? UF,
    string? Complemento = null, string? Cep = null, string? Referencia = null);

/// <summary>Cliente com o resumo do que deve (calculado das parcelas, nunca gravado).</summary>
public record ClienteDto(Guid Id, string Nome, string Telefone, string? Cpf, EnderecoDto Endereco, double? Latitude, double? Longitude,
    Guid VendedorId, string VendedorNome, decimal EmAberto, decimal Atrasado, int MaiorAtrasoDias, decimal CreditoDisponivel);

public record NovoCliente(Guid? Id, string? Nome, string? Telefone, string? Cpf, EnderecoDto? Endereco,
    double? Latitude, double? Longitude, Guid? VendedorId);

public record AlteracaoCliente(string? Nome, string? Telefone, string? Cpf, EnderecoDto? Endereco, double? Latitude, double? Longitude);

public record Transferencia(Guid VendedorId);

/// <summary>RN-52: crédito do cliente (de uma devolução). Disponível até ser usado como entrada numa venda.</summary>
public record CreditoDto(Guid Id, decimal Valor, Guid? OcorrenciaId, Guid? UsadoNaVendaId, DateTime CriadoEm);

/// <summary>Seção 4 (RN-14 a RN-16).</summary>
public static class EndpointsClientes
{
    public static void MapClientes(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/clientes").WithTags("Clientes");
        g.MapGet("", Listar);
        g.MapGet("/{id:guid}", Obter);
        g.MapGet("/{id:guid}/creditos", Creditos);
        g.MapPost("", Criar);
        g.MapPut("/{id:guid}", Alterar);
        g.MapPost("/{id:guid}/transferir", Transferir).RequireAuthorization(Politicas.Dono);
    }

    /// <summary>busca: nome, telefone, bairro ou CPF. vendedorId: só para o dono filtrar.</summary>
    private static async Task<IResult> Listar(string? busca, Guid? vendedorId, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var q = db.ClientesVisiveis(eu).AsNoTracking();
        if (eu.EhDono && vendedorId is { } v) q = q.Where(c => c.VendedorId == v);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var t = $"%{busca.Trim()}%";
            q = q.Where(c => EF.Functions.ILike(c.Nome, t) || EF.Functions.ILike(c.Telefone, t)
                             || EF.Functions.ILike(c.Endereco.Bairro, t) || (c.Cpf != null && EF.Functions.ILike(c.Cpf, t)));
        }
        var clientes = await q.OrderBy(c => c.Nome).ToListAsync();
        return Results.Ok(await Montar(db, clientes, relogio.Hoje()));
    }

    private static async Task<IResult> Obter(Guid id, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var c = await db.ClientesVisiveis(eu).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return c is null ? Erro.NaoEncontrado("Cliente") : Results.Ok((await Montar(db, [c], relogio.Hoje()))[0]);
    }

    /// <summary>Créditos do cliente, os disponíveis primeiro.</summary>
    private static async Task<IResult> Creditos(Guid id, Sessao eu, CobrancaDbContext db)
    {
        if (!await db.ClientesVisiveis(eu).AnyAsync(c => c.Id == id)) return Erro.NaoEncontrado("Cliente");
        return Results.Ok(await db.Creditos.AsNoTracking().Where(c => c.ClienteId == id)
            .OrderBy(c => c.UsadoNaVendaId != null).ThenBy(c => c.CriadoEm)
            .Select(c => new CreditoDto(c.Id, c.Valor, c.OcorrenciaId, c.UsadoNaVendaId, c.CriadoEm)).ToListAsync());
    }

    /// <summary>
    /// RN-14. O vendedor cadastra para si mesmo; o dono escolhe o vendedor (RN-16).
    /// O id pode vir do celular (RN-40): mandar de novo o mesmo cadastro não duplica.
    /// </summary>
    private static async Task<IResult> Criar(NovoCliente n, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (n.Id is { } idInformado && await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idInformado) is { } existente)
            return eu.PodeAtender(existente.VendedorId)
                ? Results.Ok((await Montar(db, [existente], relogio.Hoje()))[0])
                : Erro.Conflito("Já existe um cliente com este id.");

        var vendedorId = eu.EhDono ? n.VendedorId ?? eu.UsuarioId : eu.UsuarioId;
        if (vendedorId != eu.UsuarioId && !await db.Usuarios.AnyAsync(u => u.Id == vendedorId && u.Ativo))
            return Erro.Regra("Vendedor não encontrado ou desativado.");

        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == eu.LojaId);
        if (Endereco(n.Endereco, loja) is not { } endereco) return Erro.Regra("Nome, telefone e endereço são obrigatórios.");

        var cliente = new Cliente(n.Id ?? Guid.CreateVersion7(), eu.LojaId, vendedorId, n.Nome ?? "", n.Telefone ?? "", endereco);
        if (await AplicarCpfELocal(cliente, n.Cpf, n.Latitude, n.Longitude, db) is { } erro) return erro;
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return Results.Created($"/clientes/{cliente.Id}", (await Montar(db, [cliente], relogio.Hoje()))[0]);
    }

    /// <summary>Mudar o endereço apaga a localização antiga, a não ser que venha uma nova junto.</summary>
    private static async Task<IResult> Alterar(Guid id, AlteracaoCliente a, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var cliente = await db.ClientesVisiveis(eu).FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is null) return Erro.NaoEncontrado("Cliente");
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == eu.LojaId);
        if (Endereco(a.Endereco, loja) is not { } endereco) return Erro.Regra("Nome, telefone e endereço são obrigatórios.");

        cliente.AlterarContato(a.Nome ?? "", a.Telefone ?? "");
        if (endereco != cliente.Endereco) cliente.AlterarEndereco(endereco);
        if (await AplicarCpfELocal(cliente, a.Cpf, a.Latitude, a.Longitude, db) is { } erro) return erro;
        await db.SaveChangesAsync();
        return Results.Ok((await Montar(db, [cliente], relogio.Hoje()))[0]);
    }

    /// <summary>Dúvida em aberto "Troca de vendedor": a suposição é que só o dono faz. As vendas antigas mantêm quem vendeu.</summary>
    private static async Task<IResult> Transferir(Guid id, Transferencia t, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is null) return Erro.NaoEncontrado("Cliente");
        if (!await db.Usuarios.AnyAsync(u => u.Id == t.VendedorId && u.Ativo)) return Erro.Regra("Vendedor não encontrado ou desativado.");
        cliente.TransferirPara(t.VendedorId);
        await db.SaveChangesAsync();
        return Results.Ok((await Montar(db, [cliente], relogio.Hoje()))[0]);
    }

    /// <summary>Cidade e UF vazias usam as da loja (a maioria dos clientes é da mesma cidade).</summary>
    private static Endereco? Endereco(EnderecoDto? e, Loja loja)
    {
        if (e is null) return null;
        static string? Limpo(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var cep = Limpo(e.Cep) is { } c ? new string(c.Where(char.IsDigit).ToArray()) : null;
        return new Endereco(Limpo(e.Logradouro) ?? "", Limpo(e.Numero) ?? "", Limpo(e.Bairro) ?? "",
            Limpo(e.Cidade) ?? loja.Cidade, (Limpo(e.UF) ?? loja.UF).ToUpperInvariant(),
            Limpo(e.Complemento), cep is { Length: > 0 } ? cep : null, Limpo(e.Referencia));
    }

    private static async Task<IResult?> AplicarCpfELocal(Cliente c, string? cpf, double? latitude, double? longitude, CobrancaDbContext db)
    {
        c.DefinirCpf(cpf);
        if (c.Cpf is { } doc && await db.Clientes.AnyAsync(x => x.Cpf == doc && x.Id != c.Id))
            return Erro.Conflito("Já existe um cliente com este CPF.");
        if (latitude.HasValue != longitude.HasValue) return Erro.Regra("Informe latitude e longitude juntas.");
        if (latitude is { } lat && longitude is { } lon)
        {
            if (lat is < -90 or > 90 || lon is < -180 or > 180) return Erro.Regra("Coordenadas inválidas.");
            c.DefinirLocalizacao(lat, lon);
        }
        return null;
    }

    /// <summary>Monta os clientes com o resumo da dívida (RN-28) e do crédito (RN-52).</summary>
    internal static async Task<List<ClienteDto>> Montar(CobrancaDbContext db, IReadOnlyList<Cliente> clientes, DateOnly hoje)
    {
        var ids = clientes.Select(c => c.Id).ToList();
        var vendaDoCliente = await db.Vendas.AsNoTracking().Where(v => ids.Contains(v.ClienteId))
            .ToDictionaryAsync(v => v.Id, v => v.ClienteId);
        var vendaIds = vendaDoCliente.Keys.ToList();
        var parcelas = await db.ParcelasComValores().AsNoTracking().Where(p => vendaIds.Contains(p.VendaId)).ToListAsync();
        var porCliente = parcelas.ToLookup(p => vendaDoCliente[p.VendaId]);
        var creditos = await db.Creditos.AsNoTracking().Where(c => ids.Contains(c.ClienteId) && c.UsadoNaVendaId == null)
            .GroupBy(c => c.ClienteId).ToDictionaryAsync(g => g.Key, g => g.Sum(c => c.Valor));
        var nomes = await db.NomesDeUsuarios();

        return clientes.Select(c =>
        {
            var abertas = porCliente[c.Id].Where(p => p.Saldo > 0 && !p.Perdida).ToList();
            var e = c.Endereco;
            return new ClienteDto(c.Id, c.Nome, c.Telefone, c.Cpf,
                new EnderecoDto(e.Logradouro, e.Numero, e.Bairro, e.Cidade, e.UF, e.Complemento, e.Cep, e.Referencia),
                c.Latitude, c.Longitude, c.VendedorId, nomes.GetValueOrDefault(c.VendedorId, ""),
                abertas.Sum(p => p.Saldo), abertas.Where(p => p.EstaAtrasada(hoje)).Sum(p => p.Saldo),
                abertas.Select(p => p.DiasDeAtraso(hoje)).DefaultIfEmpty(0).Max(), creditos.GetValueOrDefault(c.Id));
        }).ToList();
    }
}
