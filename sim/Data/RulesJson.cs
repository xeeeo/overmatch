using System.Text.Json.Serialization;

namespace Overmatch.Sim.Data;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(UnitDef))]
[JsonSerializable(typeof(BuildingDef))]
[JsonSerializable(typeof(WeaponDef))]
[JsonSerializable(typeof(UpgradeDef))]
[JsonSerializable(typeof(FactionDef))]
[JsonSerializable(typeof(MapDef))]
[JsonSerializable(typeof(AiProfile))]
[JsonSerializable(typeof(PowerDef))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, float>>), TypeInfoPropertyName = "ArmourRows")]
internal partial class RulesJson : JsonSerializerContext { }
