using System.IdentityModel.Tokens.Jwt;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Cobranca.Api.Admin;
using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Lojas;
using Cobranca.Api.Seguranca;
using Cobranca.Api.Fotos;
using Cobranca.Api.Telas;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Lê o .env da raiz do projeto (procura nas pastas acima). NoClobber: uma variável
// de ambiente real (ex.: no servidor) vale mais que o arquivo. Sem .env, não faz nada.
DotNetEnv.Env.TraversePath().NoClobber().Load();

// Comando de terminal para cadastrar o administrador do sistema no .env
if (args.Length > 0 && args[0] == "criar-admin") return CriarAdmin.Executar();

const string SessaoRevogada = "A sessão não vale mais.";

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Cobranca")
    ?? throw new InvalidOperationException(
        "Falta a variável ConnectionStrings__Cobranca. Copie .env.example para .env e preencha.");
var login = new ConfiguracaoLogin(builder.Configuration);

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;                    // não anuncia qual servidor é
    o.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB: o maior pedido hoje é um JSON pequeno
});

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()); // "Crediario", "Pix"... como o site usa
    o.SerializerOptions.Converters.Add(new HoraMinutoJson());          // "08:30"
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratamentoDeErros>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(login);
builder.Services.AddSingleton<BloqueioDeLogin>();
builder.Services.AddScoped<ILojaAtual, LojaDoToken>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao)); // EF Core: consultas sempre parametrizadas

// Fotos ficam numa pasta (FOTOS_PASTA); o banco guarda só o endereço.
var pastaFotos = builder.Configuration["FOTOS_PASTA"] is { Length: > 0 } p
    ? p
    : Path.Combine(builder.Environment.ContentRootPath, "..", "..", "dados", "fotos");
builder.Services.AddSingleton<IArmazenamentoFotos>(new FotosEmDisco(pastaFotos));

// RN-06: login com token (JWT) assinado pela JWT_CHAVE
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = ConfiguracaoLogin.Emissor,
        ValidAudience = ConfiguracaoLogin.Emissor,
        IssuerSigningKey = login.Chave,
        NameClaimType = "name",
        RoleClaimType = LoginEndpoints.ClaimPerfil,
        ClockSkew = TimeSpan.FromMinutes(1),
    };
    o.Events = new JwtBearerEvents
    {
        // Token com assinatura válida: confere no banco se a pessoa ainda pode entrar.
        OnTokenValidated = async ctx =>
        {
            var http = ctx.HttpContext;
            var db = http.RequestServices.GetRequiredService<CobrancaDbContext>();
            var hoje = http.RequestServices.GetRequiredService<TimeProvider>().Hoje();
            var usuario = await VerificacaoDeSessao.Conferir(ctx.Principal!, db, login, hoje, http.RequestAborted);
            if (usuario is null)
            {
                Log(http).SessaoRevogada(ctx.Principal!.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, http.Request.Path, http.Ip());
                ctx.Fail(SessaoRevogada);
                return;
            }
            VerificacaoDeSessao.Guardar(http, usuario);
        },
        OnAuthenticationFailed = ctx =>
        {
            if (ctx.Exception.Message != SessaoRevogada)
                Log(ctx.HttpContext).TokenInvalido(ctx.Exception.GetType().Name, ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
            return Task.CompletedTask;
        },
        OnForbidden = ctx =>
        {
            var u = ctx.HttpContext.User;
            Log(ctx.HttpContext).AcessoNegado(u.FindFirst(JwtRegisteredClaimNames.Sub)?.Value,
                u.FindFirst(LoginEndpoints.ClaimPerfil)?.Value, ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
            return Task.CompletedTask;
        },
    };
});

builder.Services.AddAuthorizationBuilder()
    // Padrão: toda rota exige login. Uma rota aberta precisa dizer AllowAnonymous.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Politicas.Admin, p => p.RequireRole(ConfiguracaoLogin.PerfilAdmin))
    .AddPolicy(Politicas.Dono, p => p.RequireRole("Dono").RequireClaim(LoginEndpoints.ClaimLoja))
    .AddPolicy(Politicas.Loja, p => p.RequireRole("Dono", "Vendedor").RequireClaim(LoginEndpoints.ClaimLoja));

// Limites por IP. Configuráveis só para os testes automáticos (que fazem dezenas de logins seguidos);
// em produção ficam os padrões.
var limiteApi = builder.Configuration.GetValue("LIMITE_API_POR_MINUTO", 300);
var limiteLogin = builder.Configuration.GetValue("LIMITE_LOGIN_POR_MINUTO", LoginEndpoints.TentativasPorMinuto);

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) =>
    {
        Log(ctx.HttpContext).LimiteExcedido(ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
        return ValueTask.CompletedTask;
    };
    // Toda a API: 300 requisições por minuto por IP (uso normal fica bem abaixo disso).
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Ip() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limiteApi, Window = TimeSpan.FromMinutes(1) }));
    // Freia quem tenta adivinhar senha: 10 tentativas por minuto por IP (além do bloqueio por e-mail).
    o.AddPolicy(LoginEndpoints.PoliticaLimite, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Ip() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limiteLogin, Window = TimeSpan.FromMinutes(1) }));
});

// A API só é alcançada pelo Caddy (rede interna do Docker), então confiamos no IP que ele repassa.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Sem CORS de propósito: o site e a API estão no mesmo endereço (o Caddy junta os dois),
// então o navegador bloqueia chamadas vindas de qualquer outro site.

var app = builder.Build();

// Comando de terminal para encher um banco vazio com lojas de exemplo. Só em desenvolvimento:
// em produção (ASPNETCORE_ENVIRONMENT diferente de Development) ele se recusa a rodar.
if (args.Length > 0 && args[0] == "semente")
{
    if (!app.Environment.IsDevelopment())
    {
        Console.WriteLine("O comando 'semente' só roda em desenvolvimento. Nada foi feito.");
        return 1;
    }
    return await SementeDemo.Executar(app.Services);
}

// Em produção, para aqui se algo estiver inseguro.
ConferenciaDeAmbiente.Conferir(app.Configuration, app.Environment,
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LogSeguranca.Categoria));

// Em produção (docker-compose.prod.yml) as migrations são aplicadas ao subir a API.
if (app.Configuration.GetValue<bool>("APLICAR_MIGRATIONS"))
{
    using var escopo = app.Services.CreateScope();
    escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>().Database.Migrate();
}

app.Logger.LogInformation("Fotos gravadas em {Pasta}", ((FotosEmDisco)app.Services.GetRequiredService<IArmazenamentoFotos>()).Raiz);

app.UseForwardedHeaders();
app.UseExceptionHandler(); // em produção: resposta genérica, sem pilha de chamadas
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // documentação da API só em desenvolvimento
}

app.MapGet("/saude", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapLogin();
app.MapAdmin();
app.MapRotasDaLoja();
app.MapFotos();
app.MapTelas();

app.Run();
return 0;

static ILogger Log(HttpContext http) =>
    http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LogSeguranca.Categoria);

/// <summary>Visível para os testes (WebApplicationFactory).</summary>
public partial class Program;

/// <summary>Loja do usuário logado, tirada do token. Sem login (ou admin), fica vazia e nada da loja aparece.</summary>
internal class LojaDoToken(IHttpContextAccessor http) : ILojaAtual
{
    public Guid LojaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(LoginEndpoints.ClaimLoja)?.Value, out var id) ? id : Guid.Empty;
}
