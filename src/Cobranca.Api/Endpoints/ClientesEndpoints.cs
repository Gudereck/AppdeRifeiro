using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record EnderecoDto(string Logradouro, string Numero, string Bairro, string Cidade, string UF,
    string? Complemento = null, string? Cep = null, string? Referencia = null)
{
    public Endereco ParaDominio() => new(Logradouro?.Trim() ?? "", Numero?.Trim() ?? "", Bairro?.Trim() ?? "",
        Cidade?.Trim() ?? "", (UF ?? "").Trim().ToUpperInvariant(), Vazio(Complemento),
        Cep is null ? null : Vazio(new string(Cep.Where(char.IsDigit).ToArray())), Vazio(Referencia));

    public static EnderecoDto De(Endereco e) => new(e.Logradouro, e.Numero, e.Bairro, e.Cidade, e.UF, e.Complemento, e.Cep, e.Referencia);

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

/// <summary>Id opcional: o celular gera quando cadastra offline (RN-40). VendedorId só vale para o dono.</summary>
public record ClientePedido(Guid? Id, string Nome, string Telefone, EnderecoDto Endereco,
    double? Latitude, double? Longitude, Guid? VendedorId);

public record ClienteAlteracao(string Nome, string Telefone, EnderecoDto Endereco, double? Latitude, double? Longitude);

public record ClienteResposta(Guid Id, Guid VendedorId, string Nome, string Telefone, EnderecoDto Endereco,
    double? Latitude, double? Longitude, bool TemLocalizacao)
{
    public static ClienteResposta De(Cliente c) => new(c.Id, c.VendedorId, c.Nome, c.Telefone, EnderecoDto.De(c.Endereco),
        c.Latitude, c.Longitude, c.TemLocalizacao);
}

public record TransferenciaPedido(Guid VendedorId);

/// <summary>Seção 4. O vendedor cadastra e vê só os clientes dele (RN-16); o dono vê todos.</summary>
public static class ClientesEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/clientes").RequireAuthorization().WithTags("Clientes");

        g.MapGet("", async (UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct, string? busca, string? bairro, Guid? vendedorId) =>
        {
            var consulta = Consultas.ClientesVisiveis(db, eu).AsNoTracking();
            if (eu.EhDono && vendedorId is not null) consulta = consulta.Where(c => c.VendedorId == vendedorId);
            if (!string.IsNullOrWhiteSpace(bairro)) consulta = consulta.Where(c => EF.Functions.ILike(c.Endereco.Bairro, bairro.Trim()));
            if (!string.IsNullOrWhiteSpace(busca))
            {
                var termo = $"%{busca.Trim()}%";
                consulta = consulta.Where(c => EF.Functions.ILike(c.Nome, termo) || EF.Functions.ILike(c.Telefone, termo));
            }
            var clientes = await consulta.OrderBy(c => c.Nome).ToListAsync(ct);
            return Results.Ok(clientes.Select(ClienteResposta.De));
        });

        g.MapGet("/{id:guid}", async (Guid id, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var cliente = await Consultas.ClientesVisiveis(db, eu).AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
            return cliente is null ? Respostas.NaoEncontrado("Cliente") : Results.Ok(ClienteResposta.De(cliente));
        });

        g.MapPost("", async (ClientePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.Endereco is null) return Respostas.Regra("RN-14", "Nome, telefone e endereço são obrigatórios.");

            Guid vendedorId;
            if (eu.EhVendedor) vendedorId = eu.Id; // RN-16: quem cadastra fica com o cliente
            else if (pedido.VendedorId is { } v && await db.Usuarios.AnyAsync(u => u.Id == v && u.Ativo, ct)) vendedorId = v;
            else return Respostas.Regra("RN-16", "Escolha o vendedor responsável pelo cliente.");

            // Reenvio do celular (sincronização): devolve o que já foi gravado.
            if (pedido.Id is { } idExistente &&
                await Consultas.ClientesVisiveis(db, eu).FirstOrDefaultAsync(c => c.Id == idExistente, ct) is { } jaGravado)
                return Results.Ok(ClienteResposta.De(jaGravado));

            var cliente = new Cliente(pedido.Id ?? Guid.CreateVersion7(), eu.LojaId, vendedorId,
                pedido.Nome ?? "", pedido.Telefone ?? "", pedido.Endereco.ParaDominio());
            if (DefinirLocalizacao(cliente, pedido.Latitude, pedido.Longitude) is { } erro) return erro;

            db.Clientes.Add(cliente);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/clientes/{cliente.Id}", ClienteResposta.De(cliente));
        });

        g.MapPut("/{id:guid}", async (Guid id, ClienteAlteracao pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var cliente = await Consultas.ClientesVisiveis(db, eu).FirstOrDefaultAsync(c => c.Id == id, ct);
            if (cliente is null) return Respostas.NaoEncontrado("Cliente");
            if (pedido.Endereco is null) return Respostas.Regra("RN-14", "Nome, telefone e endereço são obrigatórios.");

            cliente.AlterarContato(pedido.Nome ?? "", pedido.Telefone ?? "");
            var endereco = pedido.Endereco.ParaDominio();
            if (endereco != cliente.Endereco) cliente.AlterarEndereco(endereco); // limpa a localização antiga
            if (DefinirLocalizacao(cliente, pedido.Latitude, pedido.Longitude) is { } erro) return erro;

            await db.SaveChangesAsync(ct);
            return Results.Ok(ClienteResposta.De(cliente));
        });

        // Dúvida em aberto "Troca de vendedor": a suposição é que só o dono transfere.
        g.MapPost("/{id:guid}/transferir", async (Guid id, TransferenciaPedido pedido, CobrancaDbContext db, CancellationToken ct) =>
        {
            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (cliente is null) return Respostas.NaoEncontrado("Cliente");
            if (!await db.Usuarios.AnyAsync(u => u.Id == pedido.VendedorId && u.Ativo, ct))
                return Respostas.NaoEncontrado("Vendedor");
            cliente.TransferirPara(pedido.VendedorId);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ClienteResposta.De(cliente));
        }).RequireAuthorization(Politicas.Dono);
    }

    private static IResult? DefinirLocalizacao(Cliente cliente, double? latitude, double? longitude)
    {
        if (latitude is null && longitude is null) return null;
        if (latitude is not { } lat || longitude is not { } lng || lat is < -90 or > 90 || lng is < -180 or > 180)
            return Respostas.Regra("RN-15", "Informe latitude e longitude válidas, as duas juntas.");
        cliente.DefinirLocalizacao(lat, lng);
        return null;
    }
}
