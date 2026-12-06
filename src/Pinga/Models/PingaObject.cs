using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pinga;

/// <summary>
/// Base dos modelos de resposta. Campo que o SDK ainda não conhece não é erro: fica em
/// <see cref="AdditionalProperties"/>, porque a API pode acrescentar campo a qualquer momento.
/// </summary>
public abstract class PingaObject
{
    /// <summary>Campos da resposta que este modelo ainda não declara.</summary>
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
