using Cobranca.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;

namespace Cobranca.Api.Comum;

/// <summary>
/// Regra de negócio violada (ex.: pagamento acima do saldo, RN-26) vira 422 com a mensagem da regra.
/// Qualquer outro erro vira 500 genérico: detalhes e pilha de chamadas ficam só no log, nunca na resposta.
/// </summary>
public class TratamentoDeErros(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        if (erro is not RegraDeNegocioException regra) return false; // segue para o 500 padrão

        http.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = { Status = 422, Title = regra.Message, Extensions = { ["regra"] = regra.Regra } },
        });
    }
}
