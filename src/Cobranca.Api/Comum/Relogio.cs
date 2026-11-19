namespace Cobranca.Api.Comum;

public static class Relogio
{
    /// <summary>
    /// "Hoje" no horário de Brasília (UTC-3, sem horário de verão desde 2019).
    /// Vencimentos e atrasos (RN-28) comparam com esta data, não com a data UTC.
    /// </summary>
    public static DateOnly Hoje(this TimeProvider relogio) =>
        DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime.AddHours(-3));
}
