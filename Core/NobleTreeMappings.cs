using System.Collections.Generic;

namespace MnBEnnobleTroop
{
  internal sealed class NobleTreeMapping
  {
    public NobleTreeMapping(string cultureId, string sourceId, string targetId)
    {
      CultureId = cultureId;
      SourceId = sourceId;
      TargetId = targetId;
    }

    public string CultureId { get; }
    public string SourceId { get; }
    public string TargetId { get; }
  }

  internal static class NobleTreeMappings
  {
    public static readonly IReadOnlyList<NobleTreeMapping> All = new List<NobleTreeMapping>
        {
            new NobleTreeMapping("empire", "imperial_infantryman", "imperial_vigla_recruit"),
            new NobleTreeMapping("aserai", "aserai_mameluke_soldier", "aserai_youth"),
            new NobleTreeMapping("sturgia", "sturgian_warrior", "sturgian_warrior_son"),
            new NobleTreeMapping("vlandia", "vlandian_spearman", "vlandian_gallant"),
            new NobleTreeMapping("battania", "battanian_skirmisher", "battanian_highborn_warrior"),
            new NobleTreeMapping("khuzait", "khuzait_raider", "khuzait_qanqli")
        };
  }
}