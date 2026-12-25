using System.Text.Json.Serialization;

namespace TarcoinDailies;

public record ModConfig
{
    [JsonPropertyName("multiplier")]
    public double Multiplier { get; set; }
}