using System.Net;
using System.Text.Json.Nodes;

namespace Cobranca.Api.Tests.Infra;

/// <summary>
/// Uma loja nova, criada pelo administrador como na vida real: plano, loja com dono (em teste, RN-03)
/// e dois vendedores cadastrados pelo dono. Cada teste usa a sua, então um não interfere no outro.
/// </summary>
public sealed class LojaDeTeste
{
    public required ApiDeTeste Api { get; init; }
    public required Guid LojaId { get; init; }
    public required Http Dono { get; init; }
    public required Http VendedorA { get; init; }
    public required Http VendedorB { get; init; }
    public required Guid VendedorAId { get; init; }
    public required Guid VendedorBId { get; init; }
    public required string EmailVendedorA { get; init; }
    public const string SenhaPadrao = "senha-boa-123";

    public static async Task<LojaDeTeste> Criar(ApiDeTeste api, int diasDeTeste = 14)
    {
        var admin = await api.Admin();
        var plano = (await admin.Post("/admin/planos", new { nome = "Plano de teste", valorMensal = 99.90m })).Esperar(HttpStatusCode.Created).Id;
        var sufixo = Guid.NewGuid().ToString("N")[..10];
        var documento = string.Concat(Guid.NewGuid().ToByteArray().Take(14).Select(b => (b % 10).ToString()));
        var emailDono = $"dono-{sufixo}@teste.com";
        var loja = (await admin.Post("/admin/lojas", new
        {
            nomeFantasia = $"Loja {sufixo}", documento, cidade = "São Paulo", uf = "SP", planoId = plano, diasDeTeste, diaVencimento = 10,
            dono = new { nome = "Dona Maria", email = emailDono, senha = SenhaPadrao },
        })).Esperar(HttpStatusCode.Created).Id;

        var dono = await api.Entrar(emailDono, SenhaPadrao);
        async Task<(Guid, string)> Vendedor(string nome)
        {
            var email = $"{nome.ToLowerInvariant()}-{sufixo}@teste.com";
            var id = (await dono.Post("/usuarios", new { nome, email, senha = SenhaPadrao, perfil = "Vendedor" })).Esperar(HttpStatusCode.Created).Id;
            return (id, email);
        }
        var (a, emailA) = await Vendedor("Carlos");
        var (b, emailB) = await Vendedor("Fernanda");

        return new LojaDeTeste
        {
            Api = api, LojaId = loja, Dono = dono, VendedorAId = a, VendedorBId = b, EmailVendedorA = emailA,
            VendedorA = await api.Entrar(emailA, SenhaPadrao), VendedorB = await api.Entrar(emailB, SenhaPadrao),
        };
    }

    /// <summary>Cliente do vendedor A (com localização, para poder entrar na rota).</summary>
    public async Task<Guid> Cliente(Http? quem = null, string nome = "Dona Rosa", bool comLocalizacao = true) =>
        (await (quem ?? VendedorA).Post("/clientes", new
        {
            nome, telefone = "11999990000",
            endereco = new { logradouro = "Rua das Flores", numero = "10", bairro = "Centro" },
            latitude = comLocalizacao ? -23.55 : (double?)null, longitude = comLocalizacao ? -46.63 : (double?)null,
        })).Esperar(HttpStatusCode.Created).Id;

    /// <summary>Produto cadastrado pelo dono, com estoque no depósito e uma parte já no carro do vendedor A.</summary>
    public async Task<Guid> Produto(decimal preco = 100m, int noDeposito = 20, int comVendedorA = 10, string nome = "Jogo de panelas")
    {
        var produto = (await Dono.Post("/produtos", new { nome, preco })).Esperar(HttpStatusCode.Created).Id;
        var deposito = await Local("Deposito");
        (await Dono.Post("/estoque/entradas", new { produtoId = produto, localId = deposito, quantidade = noDeposito })).Esperar(HttpStatusCode.OK);
        if (comVendedorA > 0)
            (await Dono.Post("/estoque/transferencias", new
            {
                origemId = deposito, destinoId = await Local("Vendedor", VendedorAId),
                itens = new[] { new { produtoId = produto, quantidade = comVendedorA } },
            })).Esperar(HttpStatusCode.OK);
        return produto;
    }

    public async Task<Guid> Local(string tipo, Guid? responsavel = null)
    {
        var locais = (await Dono.Get("/estoque/locais")).Esperar(HttpStatusCode.OK).Json!.AsArray();
        var local = locais.First(l => l!["tipo"]!.GetValue<string>() == tipo
                                      && (responsavel is null || l["responsavelId"]?.GetValue<string>() == responsavel.ToString()));
        return Guid.Parse(local!["id"]!.GetValue<string>());
    }

    public async Task<int> Saldo(Guid produto, Guid local)
    {
        var saldos = (await Dono.Get($"/estoque/saldos?produtoId={produto}&localId={local}")).Esperar(HttpStatusCode.OK).Json!.AsArray();
        return saldos.Count == 0 ? 0 : saldos[0]!["saldo"]!.GetValue<int>();
    }

    /// <summary>Venda no crediário do vendedor A.</summary>
    public async Task<JsonNode> VendaCrediario(Guid cliente, Guid produto, int quantidade = 1, decimal entrada = 0, int parcelas = 2,
        Guid? id = null, Http? quem = null) =>
        (await (quem ?? VendedorA).Post("/vendas", new
        {
            id, modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade } },
            entrada, frequencia = "Mensal", quantidadeParcelas = parcelas, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
        })).Esperar(HttpStatusCode.Created).Json!;
}

public static class JsonExtras
{
    public static decimal Dec(this JsonNode? n) => n!.GetValue<decimal>();
    public static string Txt(this JsonNode? n) => n!.GetValue<string>();
    public static Guid Gid(this JsonNode? n) => Guid.Parse(n!.GetValue<string>());
}
