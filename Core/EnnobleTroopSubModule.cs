using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace MnBEnnobleTroop
{
  public class EnnobleTroopSubModule : MBSubModuleBase
  {
    private const string LoggingConfigRelativePath = "ModuleData\\ennobletroop.settings.json";

    private static readonly string ValidationLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Mount and Blade II Bannerlord",
        "Configs",
        "ModLogs",
        "MnB_EnnobleTroop.validation.log");

    private static bool? _validationLogEnabled;

    private bool _validated;

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
      base.OnGameStart(game, gameStarterObject);

      if (_validated)
      {
        return;
      }

      _validated = true;

      if (game.GameType is Campaign && gameStarterObject is CampaignGameStarter campaignGameStarter)
      {
        campaignGameStarter.AddBehavior(new EnnobleTroopBehavior());
        InformationManager.DisplayMessage(new InformationMessage(
            "[EnnobleTroop] Registered campaign behavior. Mapping will run at session launch.",
            Color.FromUint(0xFF44CC66)));
        return;
      }

      EnsureMappings("OnGameStart");
    }

    internal static void EnsureMappingsFromBehavior()
    {
      EnsureMappings("OnSessionLaunched");
    }

    private static void EnsureMappings(string stage)
    {
      var validationLogEnabled = IsValidationLogEnabled();

      var explicitlyManagedCultures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var explicitAdded = 0;
      var explicitAlready = 0;
      var explicitFailed = 0;
      var explicitDetails = new List<string>();

      foreach (var mapping in NobleTreeMappings.All)
      {
        explicitlyManagedCultures.Add(mapping.CultureId);

        try
        {
          var source = ResolveCharacterObject(mapping.SourceId);
          var target = ResolveCharacterObject(mapping.TargetId);

          if (source == null || target == null)
          {
            explicitFailed++;
            explicitDetails.Add($"[Explicit][{mapping.CultureId}] {mapping.SourceId} -> {mapping.TargetId} | status=MissingObject resolvedSource={(source == null ? "null" : source.StringId)} resolvedTarget={(target == null ? "null" : target.StringId)}");
            continue;
          }

          var beforeTargets = GetUpgradeTargetList(source);
          var status = EnsureUpgradeLink(source, target, out var debugReason);
          if (status == LinkStatus.Added)
          {
            explicitAdded++;
            explicitDetails.Add($"[Explicit][{mapping.CultureId}] {mapping.SourceId} -> {mapping.TargetId} | status=Added sourceResolved={source.StringId} targetResolved={target.StringId} beforeTargets=[{beforeTargets}] reason={debugReason}");
          }
          else if (status == LinkStatus.AlreadyPresent)
          {
            explicitAlready++;
            explicitDetails.Add($"[Explicit][{mapping.CultureId}] {mapping.SourceId} -> {mapping.TargetId} | status=AlreadyPresent sourceResolved={source.StringId} targetResolved={target.StringId} beforeTargets=[{beforeTargets}] reason={debugReason}");
          }
          else
          {
            explicitFailed++;
            explicitDetails.Add($"[Explicit][{mapping.CultureId}] {mapping.SourceId} -> {mapping.TargetId} | status=Failed sourceResolved={source.StringId} targetResolved={target.StringId} beforeTargets=[{beforeTargets}] reason={debugReason}");
          }
        }
        catch (Exception exception)
        {
          explicitFailed++;
          explicitDetails.Add($"[Explicit][{mapping.CultureId}] {mapping.SourceId} -> {mapping.TargetId} | status=Error:{exception.GetType().Name}");
        }
      }

      var genericAdded = 0;
      var genericAlready = 0;
      var genericFailed = 0;
      var fallbackDetails = new List<string>();

      foreach (var culture in MBObjectManager.Instance.GetObjectTypeList<CultureObject>())
      {
        if (culture == null)
        {
          continue;
        }

        var cultureId = culture.StringId;
        if (string.IsNullOrEmpty(cultureId) || explicitlyManagedCultures.Contains(cultureId))
        {
          continue;
        }

        var basic = culture.BasicTroop;
        var elite = culture.EliteBasicTroop;

        if (basic == null || elite == null)
        {
          fallbackDetails.Add($"[Fallback][{cultureId}] status=Skipped reason=MissingBasicOrElite");
          continue;
        }

        if (basic.StringId == elite.StringId)
        {
          fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=Skipped reason=SameTroop");
          continue;
        }

        try
        {
          var status = EnsureUpgradeLink(basic, elite, out var debugReason);
          if (status == LinkStatus.Added)
          {
            genericAdded++;
            fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=Added reason={debugReason}");
          }
          else if (status == LinkStatus.AlreadyPresent)
          {
            genericAlready++;
            fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=AlreadyPresent reason={debugReason}");
          }
          else
          {
            genericFailed++;
            fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=Failed reason={debugReason}");
          }
        }
        catch (Exception exception)
        {
          genericFailed++;
          fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=Error:{exception.GetType().Name}");
        }
      }

      if (validationLogEnabled)
      {
        WriteValidationLog(
            stage,
            explicitDetails,
            fallbackDetails,
            explicitAdded,
            explicitAlready,
            explicitFailed,
            genericAdded,
            genericAlready,
            genericFailed);

        InformationManager.DisplayMessage(new InformationMessage(
            $"[EnnobleTroop] Validation log written: {ValidationLogPath}",
            Color.FromUint(0xFF44CC66)));
      }
      else
      {
        InformationManager.DisplayMessage(new InformationMessage(
            "[EnnobleTroop] Validation log disabled by config.",
            Color.FromUint(0xFFFFAA00)));
      }

      InformationManager.DisplayMessage(new InformationMessage(
          $"[EnnobleTroop] stage={stage}, explicit added={explicitAdded}, explicit existing={explicitAlready}, explicit failed={explicitFailed}",
          Color.FromUint(0xFF44CC66)));

      InformationManager.DisplayMessage(new InformationMessage(
          $"[EnnobleTroop] stage={stage}, generic added={genericAdded}, generic existing={genericAlready}, generic failed={genericFailed}",
          Color.FromUint(0xFF44CC66)));
    }

    private static bool IsValidationLogEnabled()
    {
      if (_validationLogEnabled.HasValue)
      {
        return _validationLogEnabled.Value;
      }

      _validationLogEnabled = LoadValidationLogEnabled();
      return _validationLogEnabled.Value;
    }

    private static bool LoadValidationLogEnabled()
    {
      const bool defaultValue = true;

      foreach (var configPath in GetConfigCandidates())
      {
        try
        {
          if (!File.Exists(configPath))
          {
            continue;
          }

          var json = File.ReadAllText(configPath);
          var match = Regex.Match(json, "\"enableValidationLog\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
          if (!match.Success)
          {
            continue;
          }

          return string.Equals(match.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
          return defaultValue;
        }
      }

      return defaultValue;
    }

    private static IEnumerable<string> GetConfigCandidates()
    {
      var candidates = new List<string>();

      try
      {
        if (!string.IsNullOrEmpty(BasePath.Name))
        {
          candidates.Add(Path.Combine(BasePath.Name, "Modules", "MnB_EnnobleTroop", LoggingConfigRelativePath));
        }
      }
      catch
      {
      }

      candidates.Add(Path.Combine("_Module", LoggingConfigRelativePath));
      candidates.Add(Path.Combine("ModuleData", "ennobletroop.settings.json"));

      return candidates;
    }

    private static void WriteValidationLog(
        string stage,
        IReadOnlyList<string> explicitDetails,
        IReadOnlyList<string> fallbackDetails,
        int explicitAdded,
        int explicitAlready,
        int explicitFailed,
        int genericAdded,
        int genericAlready,
        int genericFailed)
    {
      try
      {
        var directory = Path.GetDirectoryName(ValidationLogPath);
        if (!string.IsNullOrEmpty(directory))
        {
          Directory.CreateDirectory(directory);
        }

        var builder = new StringBuilder();
        builder.AppendLine($"=== MnB_EnnobleTroop Validation {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
        builder.AppendLine($"Stage: {stage}");
        builder.AppendLine($"ExplicitSummary: added={explicitAdded}, existing={explicitAlready}, failed={explicitFailed}");
        builder.AppendLine($"FallbackSummary: added={genericAdded}, existing={genericAlready}, failed={genericFailed}");

        builder.AppendLine("-- ExplicitMappings --");
        if (explicitDetails.Count == 0)
        {
          builder.AppendLine("(none)");
        }
        else
        {
          foreach (var line in explicitDetails)
          {
            builder.AppendLine(line);
          }
        }

        builder.AppendLine("-- FallbackMappings --");
        if (fallbackDetails.Count == 0)
        {
          builder.AppendLine("(none)");
        }
        else
        {
          foreach (var line in fallbackDetails)
          {
            builder.AppendLine(line);
          }
        }

        builder.AppendLine();
        File.AppendAllText(ValidationLogPath, builder.ToString());
      }
      catch
      {
        InformationManager.DisplayMessage(new InformationMessage(
            "[EnnobleTroop] Failed to write validation log.",
            Color.FromUint(0xFFFFAA00)));
      }
    }

    private static CharacterObject ResolveCharacterObject(string id)
    {
      if (string.IsNullOrEmpty(id))
      {
        return null;
      }

      var direct = MBObjectManager.Instance.GetObject<CharacterObject>(id);
      if (direct != null)
      {
        return direct;
      }

      if (!id.StartsWith("NPCCharacter.", StringComparison.OrdinalIgnoreCase))
      {
        return MBObjectManager.Instance.GetObject<CharacterObject>($"NPCCharacter.{id}");
      }

      var trimmed = id.Substring("NPCCharacter.".Length);
      return MBObjectManager.Instance.GetObject<CharacterObject>(trimmed);
    }

    private static LinkStatus EnsureUpgradeLink(CharacterObject source, CharacterObject target, out string debugReason)
    {
      debugReason = string.Empty;

      if (source == null || target == null)
      {
        debugReason = "SourceOrTargetNull";
        return LinkStatus.Failed;
      }

      if (HasUpgradeTarget(source, target))
      {
        debugReason = "AlreadyHasTarget";
        return LinkStatus.AlreadyPresent;
      }

      if (TryAddWithMethod(source, target, out var methodReason) && HasUpgradeTarget(source, target))
      {
        debugReason = methodReason;
        return LinkStatus.Added;
      }

      if (TryAddWithField(source, target, out var fieldReason) && HasUpgradeTarget(source, target))
      {
        debugReason = fieldReason;
        return LinkStatus.Added;
      }

      debugReason = $"NoWritableCollection method={methodReason} field={fieldReason}";
      return LinkStatus.Failed;
    }

    private static string GetUpgradeTargetList(CharacterObject source)
    {
      if (source?.UpgradeTargets == null)
      {
        return string.Empty;
      }

      return string.Join(",", source.UpgradeTargets.Where(x => x != null).Select(x => x.StringId));
    }

    private static bool HasUpgradeTarget(CharacterObject source, CharacterObject target)
    {
      return source.UpgradeTargets != null && source.UpgradeTargets.Any(upgrade => upgrade != null && upgrade.StringId == target.StringId);
    }

    private static bool TryAddWithMethod(CharacterObject source, CharacterObject target, out string reason)
    {
      reason = "NoMethodFound";
      var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
      var methods = source.GetType().GetMethods(flags);
      foreach (var method in methods)
      {
        if (!string.Equals(method.Name, "AddUpgradeTarget", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(method.Name, "AddUpgradeTargets", StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        var parameters = method.GetParameters();
        if (parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(typeof(CharacterObject)))
        {
          method.Invoke(source, new object[] { target });
          reason = $"Method:{method.Name}";
          return true;
        }
      }

      return false;
    }

    private static bool TryAddWithField(CharacterObject source, CharacterObject target, out string reason)
    {
      reason = "NoFieldFound";
      var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
      var fields = source.GetType().GetFields(flags);

      foreach (var field in fields)
      {
        if (field.FieldType == null)
        {
          continue;
        }

        if (!typeof(IEnumerable).IsAssignableFrom(field.FieldType))
        {
          continue;
        }

        if (field.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0)
        {
          continue;
        }

        var value = field.GetValue(source);
        if (value == null)
        {
          continue;
        }

        if (value is IList list)
        {
          list.Add(target);
          reason = $"IListField:{field.Name}";
          return true;
        }

        var addMethod = value.GetType().GetMethod("Add", flags, null, new[] { typeof(CharacterObject) }, null);
        if (addMethod != null)
        {
          addMethod.Invoke(value, new object[] { target });
          reason = $"CollectionAddField:{field.Name}";
          return true;
        }

        var genericAdd = value.GetType().GetMethods(flags)
            .FirstOrDefault(m => string.Equals(m.Name, "Add", StringComparison.OrdinalIgnoreCase)
                                 && m.GetParameters().Length == 1
                                 && m.GetParameters()[0].ParameterType.IsAssignableFrom(typeof(CharacterObject)));
        if (genericAdd != null)
        {
          genericAdd.Invoke(value, new object[] { target });
          reason = $"GenericAddField:{field.Name}";
          return true;
        }
      }

      return false;
    }

    private enum LinkStatus
    {
      Added,
      AlreadyPresent,
      Failed
    }
  }
}
