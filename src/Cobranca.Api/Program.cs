using System.Text.Json.Serialization;
using Cobranca.Api.Comum;
using Cobranca.Api.Endpoints;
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
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Dono, p => p.RequireRole(nameof(PerfilUsuario.Dono)));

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

if (args.FirstOrDefault() == CriarLoja.Comando)
    return await CriarLoja.ExecutarAsync(app.Services, args[1..]);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await DadosDemo.CriarSeVazioAsync(app.Services, app.Logger);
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

await app.RunAsync();
return 0;

/// <summary>Visível para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
