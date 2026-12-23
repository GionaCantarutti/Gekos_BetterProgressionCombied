using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression;

public record AdvancedConfig
{
    public required AdvancedSecureContainerChanges advancedSecureContainerChanges { get; init; }
    public required AdditionalQuestRewards additionalQuestRewards { get; init; }
    // Key = traderId
    public required Dictionary<string, CustomTradeList> customTrades { get; init; }
    public required Dictionary<string, TemplateItem> customItems { get; init; }
    public required Dictionary<string, List<StimulatorBuff>> customBuffs { get; init; }
    public required Dictionary<string, CustomLocale> customLocales { get; init; }

    public record AdvancedSecureContainerChanges
    {
        public required AdditionalQuestRewards additionalQuestRewards { get; init; }
    }

    public record AdditionalQuestRewards
    {
        // Key = questId
        public required Dictionary<string, Reward> started { get; init; }

        // Key = questId
        public required Dictionary<string, Reward> success { get; init; }
    }

    public record CustomTrade
    {
        public required List<Item> items { get; init; }
        public required Dictionary<string, List<List<BarterScheme>>> barterScheme { get; init; }
        public required Dictionary<string, int> loyalLevelItems { get; init; }
        public required Dictionary<string, QuestLock> questLocks { get; init; }
    }

    [JsonConverter(typeof(CustomTradeListConverter))]
    public class CustomTradeList : List<CustomTrade>
    {
    }

    // A trader can be given either a single custom trade or a list of them
    public class CustomTradeListConverter : JsonConverter<CustomTradeList>
    {
        public override CustomTradeList Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var list = new CustomTradeList();

            if (reader.TokenType != JsonTokenType.StartArray)
            {
                list.Add(JsonSerializer.Deserialize<CustomTrade>(ref reader, options)!);
                return list;
            }

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                list.Add(JsonSerializer.Deserialize<CustomTrade>(ref reader, options)!);
            }

            return list;
        }

        public override void Write(Utf8JsonWriter writer, CustomTradeList value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var trade in value) JsonSerializer.Serialize(writer, trade, options);
            writer.WriteEndArray();
        }
    }

    public record CustomLocale
    {
        public required string Name { get; init; }
        public required string ShortName { get; init; }
        public required string Description { get; init; }
    }

    public record QuestLock
    {
        public required string quest { get; init; }
        public required string rewardId { get; init; }
        public required string targetId { get; init; }
    }
}