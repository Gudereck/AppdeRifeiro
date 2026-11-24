using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Cobranca.Api.Autenticacao;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Cobranca.Api.Tests.Infra;

/// <summary>
/// Sobe a API de verdade (WebApplicationFactory) contra um PostgreSQL de verdade, num banco criado
/// só para esta execução e apagado no fim. O servidor vem da variável TESTES_POSTGRES, por exemplo:
///   TESTES_POSTGRES="Host=localhost;Port=5432;Username=cobranca;Password=..."
/// (o banco do docker-compose.yml serve). Sem ela, os testes da API são pulados.
/// </summary>
public sealed class ApiDeTeste : IAsyncLifetime
{
    public const string VariavelServidor = "TESTES_POSTGRES";
    public const string AdminEmail = "admin@testes.rotacred";
    public const string AdminSenha = "senha-do-admin-123";

    private readonly string _banco = $"cobranca_testes_{Guid.NewGuid():N}"[..28];
    private string _servidor = "";
    private WebApplicationFactory<Program>? _fabrica;
    private readonly string _pastaFotos = Path.Combine(Path.GetTempPath(), "rotacred-testes-" + Guid.NewGuid().ToString("N"));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task InitializeAsync()
    {
        _servidor = Environment.GetEnvironmentVariable(VariavelServidor) ?? "";
        if (_servidor.Length == 0) return; // testes pulados (ver FatoComBanco)

        var conexao = new NpgsqlConnectionStringBuilder(_servidor) { Database = _banco }.ConnectionString;
        // Variáveis de ambiente valem mais que o .env (NoClobber no Program).
        Environment.SetEnvironmentVariable("ConnectionStrings__Cobranca", conexao);
        Environment.SetEnvironmentVariable("JWT_CHAVE", Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        Environment.SetEnvironmentVariable("ADMIN_EMAIL", AdminEmail);
        Environment.SetEnvironmentVariable("ADMIN_SENHA_HASH", Senhas.GerarHash(AdminSenha));
        Environment.SetEnvironmentVariable("APLICAR_MIGRATIONS", "true");
        Environment.SetEnvironmentVariable("FOTOS_PASTA", _pastaFotos);
        Environment.SetEnvironmentVariable("LIMITE_LOGIN_POR_MINUTO", "100000");
        Environment.SetEnvironmentVariable("LIMITE_API_POR_MINUTO", "100000");

        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("environment", "Development"));
        using var _ = _fabrica.CreateClient(); // sobe a API (aplica as migrations no banco novo)
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_fabrica is not null) await _fabrica.DisposeAsync();
        if (_servidor.Length == 0) return;
        NpgsqlConnection.ClearAllPools();
        await using var c = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_servidor) { Database = "postgres" }.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_banco}\" WITH (FORCE)", c);
        await cmd.ExecuteNonQueryAsync();
        if (Directory.Exists(_pastaFotos)) Directory.Delete(_pastaFotos, recursive: true);
    }

    /// <summary>
    /// Mexe direto no banco, só para preparar situações que a API (de propósito) não permite criar,
    /// como uma assinatura que começou meses atrás.
    /// </summary>
    public async Task Sql(string comando, params (string Nome, object Valor)[] parametros)
    {
        await using var c = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_servidor) { Database = _banco }.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(comando, c);
        foreach (var (nome, valor) in parametros) cmd.Parameters.AddWithValue(nome, valor);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Cliente HTTP sem login.</summary>
    public Http Anonimo() => new(_fabrica!.CreateClient());

    public async Task<Http> Entrar(string email, string senha)
    {
        var http = Anonimo();
        var r = await http.Post("/auth/login", new { email, senha });
        Assert.True(r.Status == HttpStatusCode.OK, $"login de {email} falhou: {r.Status} {r.Texto}");
        http.Token = r.Json!["token"]!.GetValue<string>();
        return http;
    }

    public Task<Http> Admin() => Entrar(AdminEmail, AdminSenha);
}

[CollectionDefinition(Nome)]
public class ColecaoApi : ICollectionFixture<ApiDeTeste>
{
    public const string Nome = "API";
}

/// <summary>Teste que precisa do PostgreSQL: pulado (com aviso) se TESTES_POSTGRES não estiver definida.</summary>
public sealed class FatoComBancoAttribute : FactAttribute
{
    public FatoComBancoAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ApiDeTeste.VariavelServidor)))
            Skip = $"Defina {ApiDeTeste.VariavelServidor} (servidor PostgreSQL) para rodar os testes da API.";
    }
}

public record Resposta(HttpStatusCode Status, string Texto)
{
    public JsonNode? Json => Texto.Length == 0 ? null : JsonNode.Parse(Texto);
    public string? Detalhe => Json?["detail"]?.GetValue<string>();
    public Guid Id => Guid.Parse(Json!["id"]!.GetValue<string>());

    public Resposta Esperar(HttpStatusCode esperado)
    {
        Assert.True(Status == esperado, $"esperado {(int)esperado} {esperado}, veio {(int)Status} {Status}: {Texto}");
        return this;
    }
}

/// <summary>Cliente HTTP com o token de quem entrou.</summary>
public sealed class Http(HttpClient cliente)
{
    public string? Token { get; set; }

    public Task<Resposta> Get(string url) => Enviar(new HttpRequestMessage(HttpMethod.Get, url));
    public Task<Resposta> Delete(string url) => Enviar(new HttpRequestMessage(HttpMethod.Delete, url));
    public Task<Resposta> Post(string url, object? corpo = null) =>
        Enviar(new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo ?? new { }, options: ApiDeTeste.Json) });
    public Task<Resposta> Put(string url, object corpo) =>
        Enviar(new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(corpo, options: ApiDeTeste.Json) });

    public async Task<Resposta> Enviar(HttpRequestMessage pedido)
    {
        if (Token is not null) pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        using var r = await cliente.SendAsync(pedido);
        return new Resposta(r.StatusCode, await r.Content.ReadAsStringAsync());
    }
}
