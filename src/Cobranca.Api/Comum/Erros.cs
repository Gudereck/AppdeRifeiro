using Cobranca.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cobranca.Api.Comum;

/// <summary>
/// Transforma as exceções conhecidas em respostas claras (ProblemDetails):
/// regra de negócio violada → 422 com o código da regra; registro repetido → 409;
/// registro alterado por outra pessoa ao mesmo tempo → 409.
/// </summary>
public class TratadorDeErros(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        var (status, titulo, regra) = erro switch
        {
            RegraDeNegocioException r => (StatusCodes.Status422UnprocessableEntity, r.Message, r.Regra),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
                "Este registro foi alterado por outra pessoa. Recarregue e tente de novo.", null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (StatusCodes.Status409Conflict, "Já existe um registro com estes dados.", null),
            _ => (0, null, null),
        };
        if (status == 0) return false;

        http.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = erro,
            ProblemDetails =
            {
                Status = status,
                Title = titulo,
                Extensions = regra is null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["regra"] = regra },
            },
        });
    }
}

public static class Respostas
{
    /// <summary>422 no mesmo formato das regras do domínio, para erros de validação da própria API.</summary>
    public static IResult Regra(string regra, string mensagem) =>
        Results.Problem(title: $"{regra}: {mensagem}", statusCode: StatusCodes.Status422UnprocessableEntity,
            extensions: new Dictionary<string, object?> { ["regra"] = regra });

    public static IResult NaoEncontrado(string oque) =>
        Results.Problem(title: $"{oque} não encontrado.", statusCode: StatusCodes.Status404NotFound);
}
