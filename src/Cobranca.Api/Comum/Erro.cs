namespace Cobranca.Api.Comum;

/// <summary>
/// Respostas de erro, todas no formato ProblemDetails com a mensagem em "detail"
/// (é o campo que o site mostra para a pessoa).
/// </summary>
public static class Erro
{
    /// <summary>
    /// 404. Também usado quando o registro existe mas é de outro vendedor:
    /// assim ninguém descobre o que existe fora do que pode ver.
    /// </summary>
    public static IResult NaoEncontrado(string oQue) => Problema(StatusCodes.Status404NotFound, $"{oQue} não encontrado.");

    /// <summary>422: o pedido fere uma regra (ex.: campo faltando, valor fora do permitido).</summary>
    public static IResult Regra(string mensagem) => Problema(StatusCodes.Status422UnprocessableEntity, mensagem);

    /// <summary>403: a pessoa vê o registro, mas o perfil dela não pode fazer isso.</summary>
    public static IResult Proibido(string mensagem) => Problema(StatusCodes.Status403Forbidden, mensagem);

    /// <summary>409: conflito com o que já existe (ex.: e-mail repetido).</summary>
    public static IResult Conflito(string mensagem) => Problema(StatusCodes.Status409Conflict, mensagem);

    public static IResult Problema(int status, string mensagem) => TypedResults.Problem(detail: mensagem, statusCode: status);
}
