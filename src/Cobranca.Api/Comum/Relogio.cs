namespace Cobranca.Api.Comum;

/// <summary>
/// "Hoje" no fuso das lojas (Brasília). Vencimentos e atrasos (RN-28) são datas, então
/// usar o dia em UTC faria uma parcela "vencer" às 21h do dia anterior.
/// </summary>
public class Relogio(TimeProvider tempo)
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public DateTime Agora => tempo.GetUtcNow().UtcDateTime;

    public DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(Agora, Fuso));
}
