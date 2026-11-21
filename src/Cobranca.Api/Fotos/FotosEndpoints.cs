using System.Security.Claims;
using Cobranca.Api.Autenticacao;
using Microsoft.Net.Http.Headers;

namespace Cobranca.Api.Fotos;

public record FotoEnviada(string Chave, string Url);

public static class FotosEndpoints
{
    /// <summary>A foto já chega reduzida pelo celular (~100 KB); 5 MB é folga para quem envia direto.</summary>
    public const long TamanhoMaximo = 5 * 1024 * 1024;

    public static void MapFotos(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/fotos").WithTags("Fotos");

        // Envio: multipart/form-data com o campo "arquivo". Login obrigatório; a loja vem do token.
        grupo.MapPost("/{tipo}", Enviar)
            .RequireAuthorization()
            .DisableAntiforgery() // a API usa token no cabeçalho, não cookie: não há CSRF
            .WithMetadata(new LimiteTamanho(TamanhoMaximo + 64 * 1024));

        // Leitura: foto de produto é pública; as outras só para a própria loja.
        // AllowAnonymous: a rota é aberta para a foto pública; as privadas conferem a loja dentro de Ler.
        grupo.MapGet("/{lojaId:guid}/{tipo}/{arquivo}", Ler).AllowAnonymous();
    }

    private static async Task<IResult> Enviar(string tipo, HttpRequest req, ClaimsPrincipal usuario, IArmazenamentoFotos armazenamento, CancellationToken ct)
    {
        if (!TiposFoto.TryParse(tipo, out var t)) return Results.Problem(detail: "Tipo de foto desconhecido.", statusCode: 404);
        if (!Guid.TryParse(usuario.FindFirstValue(LoginEndpoints.ClaimLoja), out var lojaId))
            return Results.Problem(detail: "Só quem é de uma loja envia fotos.", statusCode: 403);
        // RN-10: o catálogo é da loja; quem cuida dele é o dono.
        if (t == TipoFoto.Produtos && usuario.FindFirstValue(LoginEndpoints.ClaimPerfil) != "Dono")
            return Results.Problem(detail: "Só o dono altera a foto dos produtos.", statusCode: 403);

        if (!req.HasFormContentType) return Results.Problem(detail: "Envie a foto no campo \"arquivo\".", statusCode: 400);
        var form = await req.ReadFormAsync(ct);
        var arquivo = form.Files.GetFile("arquivo");
        if (arquivo is null || arquivo.Length == 0) return Results.Problem(detail: "Envie a foto no campo \"arquivo\".", statusCode: 400);
        if (arquivo.Length > TamanhoMaximo) return Results.Problem(detail: "A foto passa de 5 MB.", statusCode: 413);

        await using var entrada = arquivo.OpenReadStream();
        var cabecalho = new byte[12];
        var lidos = await entrada.ReadAtLeastAsync(cabecalho, cabecalho.Length, throwOnEndOfStream: false, ct);
        var formato = FormatoImagem.Detectar(cabecalho.AsSpan(0, lidos));
        if (formato is null) return Results.Problem(detail: "O arquivo não é uma foto (JPG, PNG ou WebP).", statusCode: 415);
        entrada.Position = 0;

        var chave = await armazenamento.SalvarAsync(lojaId, t, formato, entrada, ct);
        return Results.Ok(new FotoEnviada(chave, $"/fotos/{chave}"));
    }

    private static IResult Ler(Guid lojaId, string tipo, string arquivo, HttpContext http, IArmazenamentoFotos armazenamento)
    {
        if (!TiposFoto.TryParse(tipo, out var t) || !FotosEmDisco.NomeValido().IsMatch(arquivo)) return Results.NotFound();

        if (!TiposFoto.Publica(t))
        {
            // Responde 404 (e não 403) para quem não é da loja: não confirma que a foto existe.
            var minhaLoja = http.User.FindFirstValue(LoginEndpoints.ClaimLoja);
            if (http.User.Identity?.IsAuthenticated != true) return Results.Unauthorized();
            if (minhaLoja != lojaId.ToString()) return Results.NotFound();
        }

        var conteudo = armazenamento.Abrir(lojaId, t, arquivo);
        if (conteudo is null) return Results.NotFound();

        var formato = FormatoImagem.PorExtensao(Path.GetExtension(arquivo).TrimStart('.'))!;
        // O nome nunca muda de conteúdo, então o navegador pode guardar a foto de vez.
        http.Response.Headers[HeaderNames.CacheControl] = TiposFoto.Publica(t)
            ? "public, max-age=31536000, immutable"
            : "private, max-age=86400";
        http.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        return Results.File(conteudo, formato.ContentType);
    }
}

/// <summary>Limite de tamanho do corpo só neste endpoint.</summary>
internal sealed class LimiteTamanho(long limite) : Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata
{
    public long? MaxRequestBodySize => limite;
}
