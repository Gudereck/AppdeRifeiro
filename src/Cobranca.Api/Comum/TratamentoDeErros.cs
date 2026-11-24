using Cobranca.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cobranca.Api.Comum;

/// <summary>
/// Transforma exceções conhecidas em respostas claras, com a mensagem em "detail":
/// - regra de negócio violada (ex.: pagamento acima do saldo, RN-26) → 422 com o código da regra;
/// - duas pessoas mexendo no mesmo registro ao mesmo tempo → 409;
/// - restrição do banco (registro repetido, texto longo demais) → 409 ou 422;
/// - pedido recusado pelo servidor (ex.: envio grande demais) → o código dele (413, 400).
/// Qualquer outro erro vira 500 genérico: detalhes e pilha de chamadas ficam só no log, nunca na resposta.
/// </summary>
public class TratamentoDeErros(IProblemDetailsService problemas, ILogger<TratamentoDeErros> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        var (status, mensagem, regra) = erro switch
        {
            RegraDeNegocioException r => (422, r.Message, r.Regra),
            // Pedido recusado pelo próprio servidor (corpo grande demais, formulário malformado): mantém o código dele.
            BadHttpRequestException b => (b.StatusCode, b.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "O envio passa do tamanho permitido." : "Pedido inválido.", null),
            DbUpdateConcurrencyException => (409, "Outra pessoa alterou este registro ao mesmo tempo. Atualize e tente de novo.", null),
            DbUpdateException { InnerException: PostgresException pg } => DoBanco(pg),
            _ => (0, "", null),
        };
        if (status == 0) return false; // segue para o 500 padrão

        if (erro is DbUpdateException) log.LogWarning("Restrição do banco: {Mensagem}", erro.InnerException?.Message);
        http.Response.StatusCode = status;
        var detalhes = new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = { Status = status, Detail = mensagem },
        };
        if (regra is not null) detalhes.ProblemDetails.Extensions["regra"] = regra;
        return await problemas.TryWriteAsync(detalhes);
    }

    private static (int, string, string?) DoBanco(PostgresException pg) => pg.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation => (409, "Já existe um registro com esses dados.", null),
        PostgresErrorCodes.StringDataRightTruncation => (422, "Um dos textos é longo demais.", null),
        PostgresErrorCodes.ForeignKeyViolation => (409, "Este registro está ligado a outros e não pode ser alterado assim.", null),
        PostgresErrorCodes.CheckViolation => (422, "Um dos valores está fora do permitido.", null),
        _ => (0, "", null),
    };
}
