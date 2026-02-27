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
    private static IReadOnlyList<NobleTreeMapping> _all;
    public static IReadOnlyList<NobleTreeMapping> All
    {
      get
      {
        if (_all == null)
        {
          _all = LoadMappings();
        }
        return _all;
      }
    }

    private static IReadOnlyList<NobleTreeMapping> LoadMappings()
    {
      var path = System.IO.Path.Combine("_Module", "ModuleData", "ennobletroop.mappings.json");
      if (!System.IO.File.Exists(path))
      {
        return GetDefaultMappings();
      }
      try
      {
        var json = System.IO.File.ReadAllText(path);
        var mappings = new List<NobleTreeMapping>();
        // Very simple JSON extraction (no external library)
        var regex = new System.Text.RegularExpressions.Regex(
            @"\{\s*""cultureId""\s*:\s*""([^""]+)""\s*,\s*""sourceId""\s*:\s*""([^""]+)""\s*,\s*""targetId""\s*:\s*""([^""]+)""\s*\}");
        var matches = regex.Matches(json);
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
          if (match.Groups.Count == 4)
          {
            mappings.Add(new NobleTreeMapping(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value));
          }
        }
        if (mappings.Count > 0)
          return mappings;
      }
      catch { }
      return GetDefaultMappings();
    }

    private static IReadOnlyList<NobleTreeMapping> GetDefaultMappings() => new List<NobleTreeMapping>
    {
      new NobleTreeMapping("empire", "imperial_infantryman", "imperial_vigla_recruit"),
      new NobleTreeMapping("aserai", "aserai_mameluke_soldier", "aserai_youth"),
      new NobleTreeMapping("sturgia", "sturgian_warrior", "sturgian_warrior_son"),
      new NobleTreeMapping("vlandia", "vlandian_spearman", "vlandian_gallant"),
      new NobleTreeMapping("battania", "battanian_skirmisher", "battanian_highborn_warrior"),
      new NobleTreeMapping("khuzait", "khuzait_raider", "khuzait_qanqli"),
      // WarSails (NavalDLC) mapping
      new NobleTreeMapping("nord", "nord_drengr", "nord_ungmann")
    };
  }
}