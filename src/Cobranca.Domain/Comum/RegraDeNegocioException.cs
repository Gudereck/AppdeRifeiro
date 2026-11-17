namespace Cobranca.Domain.Comum;

/// <summary>Lançada quando uma operação viola uma regra do doc (ex.: "RN-19").</summary>
public class RegraDeNegocioException(string regra, string mensagem)
    : Exception($"{regra}: {mensagem}")
{
    public string Regra { get; } = regra;
}
