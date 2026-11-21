using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cobranca.Api.Comum;

public static class Relogio
{
    /// <summary>Horário de Brasília (UTC-3, sem horário de verão desde 2019).</summary>
    public static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    /// <summary>
    /// "Hoje" no horário de Brasília. Vencimentos e atrasos (RN-28) comparam com esta data, não com a data UTC.
    /// </summary>
    public static DateOnly Hoje(this TimeProvider relogio) => DataLocal(relogio.GetUtcNow().UtcDateTime);

    /// <summary>Data de Brasília de um instante gravado em UTC.</summary>
    public static DateOnly DataLocal(DateTime utc) => DateOnly.FromDateTime(utc.Add(FusoBrasilia));

    /// <summary>Instante UTC em que começa o dia em Brasília (para filtrar períodos).</summary>
    public static DateTime InicioDoDia(DateOnly data) => data.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).Subtract(FusoBrasilia);
}

/// <summary>Horários no JSON como "08:30" (aceita também "08:30:00").</summary>
public class HoraMinutoJson : JsonConverter<TimeOnly>
{
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TimeOnly.Parse(reader.GetString()!, CultureInfo.InvariantCulture);

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
}
