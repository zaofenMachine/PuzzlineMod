using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Cysharp.Threading.Tasks;
using I2.Loc;
using Newtonsoft.Json;
using Room;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Puzzline.MoreCards;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "dev.puzzlinemod.morecards";
    public const string PluginName = "Puzzline More Cards";
    public const string PluginVersion = "0.2.0";

    private const string ConfigFileName = "puzzline-more-cards.json";
    private const string DrawSelfEffectKey = "CodexDraw2Self";

    private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<CardDefinition> cardDefinitions = new List<CardDefinition>();
    private string configPath;

    private void Awake()
    {
        configPath = Path.Combine(Paths.ConfigPath, ConfigFileName);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded");
        EnsureCustomEffects();
        Logger.LogInfo(
            $"Effect registry: original={Effect.OriginalEffects.Count} " +
            $"(unique={Effect.OriginalEffects.Select(effect => effect.ID).Distinct().Count()}), " +
            $"global={Effect.GlobalEffects.Count}");
        LoadCardDefinitions();
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartCoroutine(InjectWhenReady(SceneManager.GetActiveScene()));
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(InjectWhenReady(scene));
    }

    private void EnsureCustomEffects()
    {
        if (Effect.OriginalEffects.Any(effect => effect != null && effect.ID == DrawSelfEffectKey))
        {
            return;
        }

        _ = new CardEffect
        {
            ID = DrawSelfEffectKey,
            TriggeredEffect = new List<Effect.Operation>
            {
                new Effect.Operation
                {
                    Timing = new List<Timing> { Timing.OnPlay },
                    FuncUniTask = (player, card) =>
                    {
                        SyncAction.ShowCardPlayEffect(card, true);
                        SyncAction.DealCards(player, 2);
                        return UniTask.CompletedTask;
                    },
                },
            },
        };

        Logger.LogInfo($"Registered custom effect '{DrawSelfEffectKey}' (played card owner draws 2)");
    }

    private void LoadCardDefinitions()
    {
        try
        {
            if (!File.Exists(configPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(configPath));
                File.WriteAllText(configPath, JsonConvert.SerializeObject(CreateDefaultConfig(), Formatting.Indented));
                Logger.LogInfo($"Created default card configuration: {configPath}");
            }

            var config = JsonConvert.DeserializeObject<ModConfig>(File.ReadAllText(configPath));
            cardDefinitions.Clear();
            cardDefinitions.AddRange((config?.Cards ?? new List<CardDefinition>())
                .Where(definition => definition != null && definition.Enabled));
            Logger.LogInfo($"Loaded {cardDefinitions.Count} enabled card definition(s) from {configPath}");
            foreach (var definition in cardDefinitions)
            {
                Logger.LogInfo(
                    $"Definition '{definition.Key}': left={TabsToShape(NormalizeTabs(definition.LeftTabs))}, " +
                    $"right={TabsToShape(NormalizeTabs(definition.RightTabs))}, " +
                    $"effects={string.Join(",", definition.Effects)}");
            }
        }
        catch (Exception exception)
        {
            Logger.LogError($"Failed to load card configuration '{configPath}': {exception}");
            cardDefinitions.Clear();
            cardDefinitions.Add(CreateDefaultCard());
        }
    }

    private IEnumerator InjectWhenReady(Scene scene)
    {
        for (var frame = 0; frame < 300; frame++)
        {
            var localized = EnsureLocalization();
            var decks = Resources.FindObjectsOfTypeAll<Deck>()
                .Where(deck => deck != null && deck.DeckList != null)
                .ToArray();

            if (decks.Any(deck => deck.DeckList.Any(card => card != null)))
            {
                var loadedCards = EnsureCards(decks, out var injectedDeckEntries);
                var status = loadedCards == cardDefinitions.Count ? "PASS" : "FAIL";
                Logger.LogInfo(
                    $"SELF_TEST {status}: scene={scene.name}, cards={loadedCards}/{cardDefinitions.Count}, " +
                    $"deckEntries={injectedDeckEntries}, localization={localized}");
                yield break;
            }

            yield return null;
        }

        Logger.LogWarning($"No card decks became available in scene '{scene.name}'.");
    }

    private int EnsureCards(IReadOnlyCollection<Deck> decks, out int injectedDeckEntries)
    {
        injectedDeckEntries = 0;
        var loadedCards = 0;
        var allCards = decks.SelectMany(deck => deck.DeckList).Where(card => card != null).ToList();
        var knownEffectIds = new HashSet<string>(
            Effect.OriginalEffects.Where(effect => effect != null).Select(effect => effect.ID));
        var usedKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var definition in cardDefinitions)
        {
            if (!TryNormalizeDefinition(definition, knownEffectIds, usedKeys, out var reason))
            {
                Logger.LogError($"Skipped card '{definition?.Key ?? "<null>"}': {reason}");
                continue;
            }

            var cardId = BuildCardId(definition);
            var card = allCards.FirstOrDefault(candidate => candidate.ID == cardId);
            if (card == null)
            {
                var template = FindTemplate(definition, allCards);
                if (template == null)
                {
                    Logger.LogError($"Skipped card '{definition.Key}': no OriginalCard template was available.");
                    continue;
                }

                card = CreateCard(definition, template, cardId);
                allCards.Add(card);
            }

            foreach (var deckName in definition.Decks.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var deck = decks.FirstOrDefault(item => string.Equals(item.Name, deckName, StringComparison.OrdinalIgnoreCase));
                if (deck == null)
                {
                    Logger.LogWarning($"Card '{definition.Key}' requested unknown deck '{deckName}'.");
                    continue;
                }

                if (!deck.DeckList.Any(candidate => candidate != null && candidate.ID == cardId))
                {
                    deck.DeckList.Add(card);
                    Logger.LogInfo($"Added {cardId} to deck '{deck.Name}' ({deck.DeckList.Count} cards)");
                }

                injectedDeckEntries++;
            }

            loadedCards++;
        }

        return loadedCards;
    }

    private static bool TryNormalizeDefinition(
        CardDefinition definition,
        ISet<string> knownEffectIds,
        ISet<string> usedKeys,
        out string reason)
    {
        if (definition == null)
        {
            reason = "definition is null";
            return false;
        }

        definition.Key = (definition.Key ?? string.Empty).Trim();
        if (definition.Key.Length == 0 || definition.Key.Any(character => !char.IsLetterOrDigit(character)))
        {
            reason = "key must contain only letters and digits";
            return false;
        }

        if (!usedKeys.Add(definition.Key))
        {
            reason = "duplicate key";
            return false;
        }

        definition.LeftTabs = NormalizeTabs(definition.LeftTabs);
        definition.RightTabs = NormalizeTabs(definition.RightTabs);
        definition.Effects = (definition.Effects ?? new List<string>())
            .Where(effect => !string.IsNullOrWhiteSpace(effect)).Select(effect => effect.Trim()).ToList();
        definition.Decks = (definition.Decks ?? new List<string>())
            .Where(deck => !string.IsNullOrWhiteSpace(deck)).Select(deck => deck.Trim()).ToList();

        if (definition.Effects.Count == 0)
        {
            reason = "at least one effect is required";
            return false;
        }

        var unknown = definition.Effects.Where(effect => !knownEffectIds.Contains(effect)).ToArray();
        if (unknown.Length > 0)
        {
            reason = "unknown effect(s): " + string.Join(", ", unknown);
            return false;
        }

        if (definition.Decks.Count == 0)
        {
            definition.Decks.Add("CustomOriginal");
        }

        reason = null;
        return true;
    }

    private static List<bool> NormalizeTabs(IReadOnlyList<bool> tabs)
    {
        return Enumerable.Range(0, 3)
            .Select(index => tabs != null && index < tabs.Count && tabs[index]).ToList();
    }

    private static OriginalCard FindTemplate(CardDefinition definition, IReadOnlyCollection<OriginalCard> cards)
    {
        if (!string.IsNullOrWhiteSpace(definition.TemplateCardId))
        {
            var requested = cards.FirstOrDefault(card => card.ID == definition.TemplateCardId);
            if (requested != null)
            {
                return requested;
            }
        }

        var firstEffect = definition.Effects.FirstOrDefault();
        return cards.FirstOrDefault(card => card.EffectKeys != null && card.EffectKeys.Contains(firstEffect))
            ?? cards.FirstOrDefault(card => !card.IsFieldCard);
    }

    private static OriginalCard CreateCard(CardDefinition definition, OriginalCard template, string cardId)
    {
        var card = UnityEngine.Object.Instantiate(template);
        var leftShape = TabsToShape(definition.LeftTabs);
        var rightShape = TabsToShape(definition.RightTabs);
        var term = "PuzzlineMod" + definition.Key;

        card.name = $"M000_{definition.Key}_{leftShape}_{rightShape}";
        card.hideFlags = HideFlags.HideAndDontSave;
        SetPrivateField(card, "_uid", "MOD_" + definition.Key);
        SetPrivateField(card, "_id", cardId);
        SetPrivateField(card, "_nameTerm", term);
        SetPrivateField(card, "_effectTerm", term);
        SetPrivateField(card, "_isToken", false);
        SetPrivateField(card, "_isSimplePlayEffect", definition.Effects.Count == 1);
        SetPrivateField(card, "_isOptCard", false);
        SetPrivateField(card, "_isComplicateEffect", definition.Effects.Count > 1);
        SetPrivateField(card, "_isFieldCard", false);
        SetPrivateField(card, "_leftTabs", definition.LeftTabs.ToList());
        SetPrivateField(card, "_rightTabs", definition.RightTabs.ToList());
        SetPrivateField(card, "_effectKeys", definition.Effects.ToList());
        return card;
    }

    private bool EnsureLocalization()
    {
        if (LocalizationManager.Sources == null || LocalizationManager.Sources.Count == 0)
        {
            return false;
        }

        var source = LocalizationManager.Sources[0];
        if (source == null || source.mLanguages == null || source.mLanguages.Count == 0)
        {
            return false;
        }

        foreach (var definition in cardDefinitions)
        {
            var term = "PuzzlineMod" + definition.Key;
            SetLocalizedTerm(source, "CardName/" + term,
                ValueOrFallback(definition.NameEn, definition.Key),
                ValueOrFallback(definition.NameZh, definition.NameEn, definition.Key));
            SetLocalizedTerm(source, "CardEffect/" + term,
                ValueOrFallback(definition.DescriptionEn, string.Join(" + ", definition.Effects ?? new List<string>())),
                ValueOrFallback(definition.DescriptionZh, definition.DescriptionEn,
                    string.Join(" + ", definition.Effects ?? new List<string>())));
        }

        LocalizationManager.LocalizeAll(true);
        return true;
    }

    private static string ValueOrFallback(params string[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
    }

    private static void SetLocalizedTerm(LanguageSourceData source, string termName, string english, string chinese)
    {
        var term = source.AddTerm(termName, eTermType.Text, false);
        for (var index = 0; index < source.mLanguages.Count; index++)
        {
            var code = source.mLanguages[index].Code ?? string.Empty;
            term.SetTranslation(index,
                code.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? chinese : english);
        }
    }

    private static string BuildCardId(CardDefinition definition)
    {
        return $"{definition.Key}_{TabsToShape(definition.LeftTabs)}_{TabsToShape(definition.RightTabs)}";
    }

    private static string TabsToShape(IEnumerable<bool> tabs)
    {
        return new string(tabs.Select(tab => tab ? 'O' : 'X').ToArray());
    }

    private static void SetPrivateField<T>(OriginalCard card, string fieldName, T value)
    {
        var field = typeof(OriginalCard).GetField(fieldName, PrivateInstance);
        if (field == null)
        {
            throw new MissingFieldException(typeof(OriginalCard).FullName, fieldName);
        }

        field.SetValue(card, value);
    }

    private static ModConfig CreateDefaultConfig()
    {
        return new ModConfig { Version = 1, Cards = new List<CardDefinition> { CreateDefaultCard() } };
    }

    private static CardDefinition CreateDefaultCard()
    {
        return new CardDefinition
        {
            Enabled = true,
            Key = "CodexProbe",
            NameZh = "Codex 测试卡",
            NameEn = "Codex Probe",
            DescriptionZh = "抽2张牌。（Mod 验证卡）",
            DescriptionEn = "Draw 2 cards. (Mod verification card)",
            LeftTabs = new List<bool> { true, true, false },
            RightTabs = new List<bool> { false, false, true },
            Effects = new List<string> { DrawSelfEffectKey },
            Decks = new List<string> { "All", "Basic", "CustomOriginal", "Highlander" },
        };
    }
}

public sealed class ModConfig
{
    [JsonProperty("version")]
    public int Version { get; set; } = 1;

    [JsonProperty("cards")]
    public List<CardDefinition> Cards { get; set; } = new List<CardDefinition>();
}

public sealed class CardDefinition
{
    [JsonProperty("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonProperty("key")]
    public string Key { get; set; }

    [JsonProperty("nameZh")]
    public string NameZh { get; set; }

    [JsonProperty("nameEn")]
    public string NameEn { get; set; }

    [JsonProperty("descriptionZh")]
    public string DescriptionZh { get; set; }

    [JsonProperty("descriptionEn")]
    public string DescriptionEn { get; set; }

    [JsonProperty("leftTabs")]
    public List<bool> LeftTabs { get; set; } = new List<bool>();

    [JsonProperty("rightTabs")]
    public List<bool> RightTabs { get; set; } = new List<bool>();

    [JsonProperty("effects")]
    public List<string> Effects { get; set; } = new List<string>();

    [JsonProperty("decks")]
    public List<string> Decks { get; set; } = new List<string>();

    [JsonProperty("templateCardId")]
    public string TemplateCardId { get; set; }
}
