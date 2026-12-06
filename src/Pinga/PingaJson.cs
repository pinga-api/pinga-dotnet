using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pinga;

/// <summary>Opções de <see cref="System.Text.Json"/> usadas pelo SDK: snake_case, sem nulos, campo desconhecido ignorado.</summary>
public static class PingaJson
{
    /// <summary>
    /// Nomes em snake_case (os do wire), nulos omitidos na escrita, números aceitos também como string, e
    /// campo desconhecido ignorado: a API pode acrescentar campo a qualquer momento.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DictionaryKeyPolicy = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
