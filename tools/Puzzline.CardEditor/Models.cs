using System.Text.Json.Serialization;

namespace Puzzline.CardEditor;

public sealed class ModConfig
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("cards")]
    public List<CardDefinition> Cards { get; set; } = new();
}

public sealed class CardDefinition
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("key")]
    public string Key { get; set; } = "NewCard";

    [JsonPropertyName("nameZh")]
    public string NameZh { get; set; } = "新卡牌";

    [JsonPropertyName("nameEn")]
    public string NameEn { get; set; } = "New Card";

    [JsonPropertyName("descriptionZh")]
    public string DescriptionZh { get; set; } = "";

    [JsonPropertyName("descriptionEn")]
    public string DescriptionEn { get; set; } = "";

    [JsonPropertyName("leftTabs")]
    public List<bool> LeftTabs { get; set; } = new() { false, false, false };

    [JsonPropertyName("rightTabs")]
    public List<bool> RightTabs { get; set; } = new() { false, false, false };

    [JsonPropertyName("effects")]
    public List<string> Effects { get; set; } = new();

    [JsonPropertyName("decks")]
    public List<string> Decks { get; set; } = new() { "CustomOriginal" };

    [JsonPropertyName("templateCardId")]
    public string? TemplateCardId { get; set; }

    public override string ToString()
    {
        var state = Enabled ? "●" : "○";
        return $"{state} {NameZh}  [{Key}]";
    }
}

public sealed class EffectCatalog
{
    [JsonPropertyName("ordinaryCardEffectCount")]
    public int OrdinaryCardEffectCount { get; set; }

    [JsonPropertyName("selectableEffectCount")]
    public int SelectableEffectCount { get; set; }

    [JsonPropertyName("tutorialEffectCount")]
    public int TutorialEffectCount { get; set; }

    [JsonPropertyName("globalEffectCount")]
    public int GlobalEffectCount { get; set; }

    [JsonPropertyName("timingCount")]
    public int TimingCount { get; set; }

    [JsonPropertyName("timings")]
    public List<string> Timings { get; set; } = new();

    [JsonPropertyName("effects")]
    public List<EffectInfo> Effects { get; set; } = new();
}

public sealed class EffectInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("sourceField")]
    public string SourceField { get; set; } = "";

    [JsonPropertyName("timings")]
    public List<string> Timings { get; set; } = new();

    [JsonPropertyName("operationKinds")]
    public List<string> OperationKinds { get; set; } = new();

    [JsonPropertyName("warnings")]
    public List<string> Warnings { get; set; } = new();

    [JsonPropertyName("custom")]
    public bool Custom { get; set; }

    public override string ToString()
    {
        return Custom ? $"★ {Id}" : Id;
    }
}
