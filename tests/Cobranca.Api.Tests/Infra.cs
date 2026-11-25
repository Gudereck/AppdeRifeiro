using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cobranca.Api.Tests;

/// <summary>
/// Os testes de integração usam um PostgreSQL de verdade: o mesmo do .env (ConnectionStrings__Cobranca)
/// ou o de ConnectionStrings__CobrancaTestes. Cada execução cria um banco novo com nome aleatório,
/// aplica as migrations e apaga o banco no fim. Sem conexão configurada, os testes são pulados.
/// </summary>
public static class Banco
{
    public static readonly string? ConexaoBase = Ler();

    private static string? Ler()
    {
        DotNetEnv.Env.TraversePath().NoClobber().Load();
        return Environment.GetEnvironmentVariable("ConnectionStrings__CobrancaTestes")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__Cobranca");
    }

    public static async Task<string> CriarAsync()
    {
        var alvo = new NpgsqlConnectionStringBuilder(ConexaoBase) { Database = $"cobranca_testes_{Guid.NewGuid():N}"[..30] };
        await Executar($"CREATE DATABASE \"{alvo.Database}\"");
        return alvo.ConnectionString;
    }

    public static async Task ApagarAsync(string conexao)
    {
        NpgsqlConnection.ClearAllPools();
        var nome = new NpgsqlConnectionStringBuilder(conexao).Database;
        await Executar($"DROP DATABASE IF EXISTS \"{nome}\" WITH (FORCE)");
    }

    private static async Task Executar(string sql)
    {
        var admin = new NpgsqlConnectionStringBuilder(ConexaoBase) { Database = "postgres", Pooling = false };
        await using var conexao = new NpgsqlConnection(admin.ConnectionString);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    public static CobrancaDbContext Contexto(string conexao, Guid lojaId = default) =>
        new(new DbContextOptionsBuilder<CobrancaDbContext>().UseNpgsql(conexao).Options, new LojaFixa(lojaId));

    private record LojaFixa(Guid LojaId) : ILojaAtual;
}

/// <summary>Teste que precisa do PostgreSQL: pulado quando não há conexão configurada.</summary>
public sealed class FactComBancoAttribute : FactAttribute
{
    public FactComBancoAttribute()
    {
        if (string.IsNullOrWhiteSpace(Banco.ConexaoBase))
            Skip = "Sem banco: configure ConnectionStrings__Cobranca no .env (docker compose up -d).";
    }
}

/// <summary>Uma API e um banco para todos os testes da coleção. Cada teste cria a própria loja.</summary>
public class ApiFixture : IAsyncLifetime
{
    public string Conexao { get; private set; } = "";
    public WebApplicationFactory<Program> Fabrica { get; private set; } = null!;
    /// <summary>E-mails que a API "enviou" (nos testes nada sai de verdade).</summary>
    public CaixaDeEmails Emails { get; } = new();

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(Banco.ConexaoBase)) return;
        Conexao = await Banco.CriarAsync();

        // O Program lê a configuração na inicialização; variável de ambiente vale mais que o .env.
        Environment.SetEnvironmentVariable("ConnectionStrings__Cobranca", Conexao);
        if ((Environment.GetEnvironmentVariable("Jwt__Chave") ?? "").Length < 32)
            Environment.SetEnvironmentVariable("Jwt__Chave", "chave-apenas-para-os-testes-de-integracao-0123456789");

        // Os testes fazem dezenas de logins seguidos do mesmo "IP".
        Environment.SetEnvironmentVariable("Limites__LoginsPorMinuto", "100000");
        Environment.SetEnvironmentVariable("Limites__PedidosDeContaPor15Min", "100000");
        Environment.SetEnvironmentVariable("Site__Endereco", "https://app.teste");

        await using (var db = Banco.Contexto(Conexao)) await db.Database.MigrateAsync();
        Fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testes");
            b.ConfigureTestServices(s => s.AddSingleton<IEnviadorEmail>(Emails));
        });
    }

    public async Task DisposeAsync()
    {
        if (Conexao == "") return;
        await Fabrica.DisposeAsync();
        await Banco.ApagarAsync(Conexao);
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<HttpClient> LogarAsync(string email, string senha = LojaDeTeste.Senha)
    {
        var cliente = Fabrica.CreateClient();
        var resposta = await cliente.PostAsJsonAsync("/auth/login", new { email, senha });
        resposta.EnsureSuccessStatusCode();
        var token = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }
}

[CollectionDefinition("api")]
public class ColecaoApi : ICollectionFixture<ApiFixture>;

/// <summary>Loja com dono, dois vendedores, um cliente de cada e três produtos (um sem estoque, um inativo).</summary>
public class LojaDeTeste
{
    public const string Senha = "senha-de-teste";

    public Guid LojaId { get; private init; }
    public string EmailDono { get; private init; } = "";
    public string EmailVendedor { get; private init; } = "";
    public string EmailOutroVendedor { get; private init; } = "";
    public Guid VendedorId { get; private init; }
    public Guid ClienteId { get; private init; }
    public Guid ClienteDoOutroId { get; private init; }
    public Guid PanelaId { get; private init; }   // R$ 100,00, 5 em estoque
    public Guid ToalhaId { get; private init; }   // R$ 20,00, sem estoque
    public Guid InativoId { get; private init; }

    public static async Task<LojaDeTeste> CriarAsync(string conexao, SituacaoAssinatura situacao = SituacaoAssinatura.Ativa)
    {
        var sufixo = Guid.NewGuid().ToString("N")[..10];
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var cnpj = Random.Shared.NextInt64(10_000_000_000_000, 99_999_999_999_999).ToString(); // 14 dígitos, único por teste
        var loja = new Loja("Loja " + sufixo, cnpj, "São Paulo", "SP", DateTime.UtcNow);
        var plano = new Plano("Plano " + sufixo, 100m);
        var assinatura = situacao switch
        {
            SituacaoAssinatura.EmTeste => new Assinatura(loja.Id, plano.Id, hoje, 30, 10),
            _ => new Assinatura(loja.Id, plano.Id, hoje.AddMonths(-2), 0, 1),
        };
        // Em dia: todas as mensalidades até hoje pagas. Atrasada: as mesmas, mas sem pagar.
        var mensalidades = situacao == SituacaoAssinatura.EmTeste ? [] : assinatura.GerarMensalidadesAte(hoje, 100m);
        if (situacao == SituacaoAssinatura.Ativa) foreach (var m in mensalidades) m.RegistrarPagamento(hoje);
        if (situacao == SituacaoAssinatura.Atrasada && !mensalidades.Any(m => m.EstaAtrasada(hoje)))
            throw new InvalidOperationException("Cenário de teste sem mensalidade vencida.");
        if (situacao == SituacaoAssinatura.Cancelada) assinatura.Cancelar(DateTime.UtcNow);

        var hash = Senhas.GerarHash(Senha);
        var dono = new Usuario(loja.Id, "Dono", $"dono-{sufixo}@teste.com", hash, PerfilUsuario.Dono);
        var vendedor = new Usuario(loja.Id, "Carlos", $"carlos-{sufixo}@teste.com", hash, PerfilUsuario.Vendedor);
        var outro = new Usuario(loja.Id, "Bia", $"bia-{sufixo}@teste.com", hash, PerfilUsuario.Vendedor);
        var endereco = new Endereco("Rua A", "10", "Centro", "São Paulo", "SP");
        var cliente = new Cliente(Guid.CreateVersion7(), loja.Id, vendedor.Id, "Maria", "11999990000", endereco);
        var clienteDoOutro = new Cliente(Guid.CreateVersion7(), loja.Id, outro.Id, "João", "11999990001", endereco);
        var panela = new Produto(loja.Id, "Panela", 100m, dono.Id);
        var toalha = new Produto(loja.Id, "Toalha", 20m, dono.Id);
        var inativo = new Produto(loja.Id, "Fora de linha", 50m, dono.Id);
        inativo.Desativar();

        await using var db = Banco.Contexto(conexao, loja.Id);
        db.AddRange(plano, loja, assinatura, dono, vendedor, outro, cliente, clienteDoOutro, panela, toalha, inativo);
        var deposito = LocalEstoque.Deposito(loja.Id);
        var doVendedor = LocalEstoque.DoVendedor(vendedor);
        db.LocaisEstoque.AddRange(deposito, LocalEstoque.Avariados(loja.Id), doVendedor, LocalEstoque.DoVendedor(outro));
        // As panelas já estão com o vendedor (o dono transferiu do depósito): ele vende do próprio estoque.
        db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(panela.VariacaoUnica, doVendedor, 5, dono.Id));
        await db.SaveChangesAsync();

        return new LojaDeTeste
        {
            LojaId = loja.Id, EmailDono = dono.Email, EmailVendedor = vendedor.Email, EmailOutroVendedor = outro.Email,
            VendedorId = vendedor.Id, ClienteId = cliente.Id, ClienteDoOutroId = clienteDoOutro.Id,
            PanelaId = panela.Id, ToalhaId = toalha.Id, InativoId = inativo.Id,
        };
    }

    public object NovaVenda(Guid? clienteId = null, int panelas = 1, int toalhas = 0, decimal entrada = 0m, int parcelas = 2, Guid? id = null)
    {
        var itens = new List<object> { new { produtoId = PanelaId, quantidade = panelas } };
        if (toalhas > 0) itens.Add(new { produtoId = ToalhaId, quantidade = toalhas });
        return new { id, clienteId = clienteId ?? ClienteId, itens, entrada, frequencia = "Mensal", quantidadeParcelas = parcelas };
    }
}

public record EmailEnviado(string Para, string Assunto, string Texto);

public class CaixaDeEmails : IEnviadorEmail
{
    private readonly List<EmailEnviado> _enviados = [];

    public Task<bool> EnviarAsync(string para, string nome, string assunto, string texto, CancellationToken ct)
    {
        lock (_enviados) _enviados.Add(new EmailEnviado(para, assunto, texto));
        return Task.FromResult(true);
    }

    public EmailEnviado? UltimoPara(string email)
    {
        lock (_enviados) return _enviados.LastOrDefault(e => e.Para == email);
    }
}
