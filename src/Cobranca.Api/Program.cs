using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;
using Cobranca.Api.Comum;
using Cobranca.Api.Endpoints;
using Cobranca.Api.Fotos;
using Cobranca.Api.Telas;
using Cobranca.Domain;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Lê o .env da raiz do projeto (procura nas pastas acima). NoClobber: uma variável
// de ambiente real (ex.: no servidor) vale mais que o arquivo. Sem .env, não faz nada.
DotNetEnv.Env.TraversePath().NoClobber().Load();

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Cobranca")
    ?? throw new InvalidOperationException(
        "Falta a variável ConnectionStrings__Cobranca. Copie .env.example para .env e preencha.");

var jwt = builder.Configuration.GetSection("Jwt").Get<OpcoesJwt>() ?? new OpcoesJwt();
if (jwt.Chave.Length < 32)
    throw new InvalidOperationException(
        "Falta a variável Jwt__Chave (mínimo 32 caracteres). Copie .env.example para .env e preencha.");

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Relogio>();
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<EmissorDeToken>();
builder.Services.AddSingleton(builder.Configuration.GetSection("Arquivos").Get<OpcoesArquivos>() ?? new OpcoesArquivos());
builder.Services.AddSingleton<Arquivos>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UsuarioLogado>();
builder.Services.AddScoped<ILojaAtual, LojaDoToken>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao));

// Fotos das telas (recibo, assinatura, ocorrência, despesa, produto) ficam numa pasta (FOTOS_PASTA); o banco guarda só o endereço.
var pastaFotos = builder.Configuration["FOTOS_PASTA"] is { Length: > 0 } p
    ? p
    : Path.Combine(builder.Environment.ContentRootPath, "..", "..", "dados", "fotos");
builder.Services.AddSingleton<IArmazenamentoFotos>(new FotosEmDisco(pastaFotos));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantém "sub", "loja" e "perfil" com esses nomes
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emissor,
            ValidAudience = jwt.Emissor,
            IssuerSigningKey = jwt.ChaveDeAssinatura(),
            NameClaimType = Claims.Nome,
            RoleClaimType = Claims.Perfil,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
// Padrão: só gente de dentro de uma loja. O administrador usa as rotas /admin, que pedem a política dele.
builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
        .RequireRole(nameof(PerfilUsuario.Dono), nameof(PerfilUsuario.Vendedor)).Build())
    .AddPolicy(Politicas.Dono, p => p.RequireRole(nameof(PerfilUsuario.Dono)))
    .AddPolicy(Politicas.Admin, p => p.RequireRole(Politicas.PerfilAdmin))
    .AddPolicy(Politicas.Logado, p => p.RequireAuthenticatedUser());

// Limite de tentativas por IP: login (contra adivinhar senha) e "esqueci a senha" (contra spam de e-mail).
var loginsPorMinuto = builder.Configuration.GetValue("Limites:LoginsPorMinuto", 10);
var pedidosDeContaPor15Min = builder.Configuration.GetValue("Limites:PedidosDeContaPor15Min", 5);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(Limites.Login, http => RateLimitPartition.GetFixedWindowLimiter(Limites.Ip(http),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginsPorMinuto, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(Limites.Conta, http => RateLimitPartition.GetFixedWindowLimiter(Limites.Ip(http),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = pedidosDeContaPor15Min, Window = TimeSpan.FromMinutes(15) }));
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "application/problem+json";
        await ctx.HttpContext.Response.WriteAsync(
            "{\"title\":\"Muitas tentativas. Espere alguns minutos e tente de novo.\",\"status\":429}", ct);
    };
});

// A API fica atrás do Caddy: o IP real de quem acessa vem no X-Forwarded-For.
// Pode confiar em qualquer proxy porque a API não fica exposta na internet, só o Caddy.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// E-mail: SMTP quando configurado no .env; senão, só registra no log.
var email = builder.Configuration.GetSection("Email").Get<OpcoesEmail>() ?? new OpcoesEmail();
builder.Services.AddSingleton(email);
builder.Services.AddSingleton(builder.Configuration.GetSection("Site").Get<OpcoesSite>() ?? new OpcoesSite());
if (email.Configurado) builder.Services.AddSingleton<IEnviadorEmail, EnviadorSmtp>();
else builder.Services.AddSingleton<IEnviadorEmail, EnviadorSemSmtp>();

// Gera as mensalidades das lojas todo dia (a do mês aparece no dia 1º).
builder.Services.AddHostedService<GeradorDeMensalidades>();

// O front (Vite) roda em outra porta durante o desenvolvimento.
var origens = builder.Configuration["Cors:Origens"]?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Em produção (Docker) o banco é atualizado ao iniciar: Banco__MigrarAoIniciar=true.
if (app.Configuration.GetValue<bool>("Banco:MigrarAoIniciar"))
{
    using var escopo = app.Services.CreateScope();
    await escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>().Database.MigrateAsync();
}

switch (args.FirstOrDefault())
{
    case CriarLoja.Comando: return await CriarLoja.ExecutarAsync(app.Services, args[1..]);
    case Comandos.CriarAdmin: return await Comandos.CriarAdminAsync(app.Services, args[1..]);
    case Comandos.RedefinirSenha: return await Comandos.RedefinirSenhaAsync(app.Services, args[1..]);
    case "semente":
        // Lojas e vendas de exemplo para ver as telas. Nunca em produção.
        if (!app.Environment.IsDevelopment())
        {
            Console.WriteLine("O comando 'semente' só roda em desenvolvimento. Nada foi feito.");
            return 1;
        }
        return await SementeDemo.Executar(app.Services);
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/saude", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Fotos dos produtos. O nome é aleatório (não dá para adivinhar), por isso não pede login: assim o <img> do navegador abre direto.
app.MapGet("/arquivos/{nome}", (string nome, Arquivos arquivos, HttpContext http) =>
{
    if (!Arquivos.NomeValido(nome)) return Results.NotFound();
    var caminho = Path.Combine(arquivos.PastaCompleta, nome);
    if (!File.Exists(caminho)) return Results.NotFound();
    http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    var tipo = Path.GetExtension(nome) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
    return Results.File(caminho, tipo);
}).AllowAnonymous();

AutenticacaoEndpoints.Mapear(app);
ProdutosEndpoints.Mapear(app);
ClientesEndpoints.Mapear(app);
VendasEndpoints.Mapear(app);
EquipeEndpoints.Mapear(app);
AdminEndpoints.Mapear(app);
app.MapFotos();
app.MapTelas();

await app.RunAsync();
return 0;

/// <summary>Visível para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
