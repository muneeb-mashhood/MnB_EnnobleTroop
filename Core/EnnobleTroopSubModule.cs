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
using HarmonyLib;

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

    private static Harmony harmony;

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
      base.OnGameStart(game, gameStarterObject);

      if (harmony == null)
      {
        harmony = new Harmony("sy.MnBEnnobleTroop");
        harmony.PatchAll();
      }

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
            if (validationLogEnabled)
            {
              explicitDetails.Add("[Explicit][DIAGNOSTIC] Reflection dump:\n" + GetReflectionDiagnostics(source));
            }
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
          // If source already upgrades to an intermediate troop that itself upgrades to the desired elite,
          // avoid adding a direct basic->elite mapping (prevents skipping a tier).
          var skipBecauseIntermediate = false;
          try
          {
            var existing = basic?.UpgradeTargets;
            if (existing != null)
            {
              foreach (var intermediate in existing)
              {
                if (intermediate == null) continue;
                try
                {
                  if (HasUpgradeTarget(intermediate, elite))
                  {
                    genericAlready++;
                    fallbackDetails.Add($"[Fallback][{cultureId}] {basic.StringId} -> {elite.StringId} | status=Skipped reason=HasIntermediateUpgrade intermediate={intermediate.StringId}");
                    skipBecauseIntermediate = true;
                    break;
                  }
                }
                catch { }
              }
            }
          }
          catch { }

          if (skipBecauseIntermediate)
          {
            continue;
          }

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
            if (validationLogEnabled)
            {
              fallbackDetails.Add("[Fallback][DIAGNOSTIC] Reflection dump:\n" + GetReflectionDiagnostics(basic));
            }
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

    private static string GetReflectionDiagnostics(CharacterObject source)
    {
      try
      {
        var sb = new StringBuilder();
        var type = source.GetType();
        sb.AppendLine($"Type: {type.FullName}");

        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        sb.AppendLine("Methods (add/upgrade candidates):");
        foreach (var m in type.GetMethods(flags).OrderBy(x => x.Name))
        {
          try
          {
            var name = m.Name;
            if (name.IndexOf("add", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0 && !string.Equals(name, "AddUpgradeTarget", StringComparison.OrdinalIgnoreCase) && !string.Equals(name, "AddUpgradeTargets", StringComparison.OrdinalIgnoreCase))
            {
              continue;
            }
            var parameters = m.GetParameters();
            var paramTypes = string.Join(",", parameters.Select(p => p.ParameterType.Name + " " + p.Name));
            sb.AppendLine($" - {name}({paramTypes})");
          }
          catch { }
        }

        sb.AppendLine("Fields (upgrade-like):");
        foreach (var f in type.GetFields(flags).OrderBy(x => x.Name))
        {
          try
          {
            if (f.FieldType == null) continue;
            if (!typeof(IEnumerable).IsAssignableFrom(f.FieldType)) continue;
            if (f.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var value = f.GetValue(source);
            var isList = value is IList;
            var hasAdd = value != null && value.GetType().GetMethods(flags).Any(mm => string.Equals(mm.Name, "Add", StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($" - {f.Name}: FieldType={f.FieldType.Name} valueNull={(value==null)} isList={isList} hasAdd={hasAdd}");
          }
          catch { }
        }

        sb.AppendLine("Properties (upgrade-like):");
        foreach (var p in type.GetProperties(flags).OrderBy(x => x.Name))
        {
          try
          {
            if (p.PropertyType == null) continue;
            if (!typeof(IEnumerable).IsAssignableFrom(p.PropertyType)) continue;
            if (p.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0) continue;
            object value = null;
            try { value = p.GetValue(source); } catch { }
            var isList = value is IList;
            var hasAdd = value != null && value.GetType().GetMethods(flags).Any(mm => string.Equals(mm.Name, "Add", StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($" - {p.Name}: PropType={p.PropertyType.Name} valueNull={(value==null)} isList={isList} hasAdd={hasAdd}");
          }
          catch { }
        }

        return sb.ToString();
      }
      catch (Exception ex)
      {
        return "(failed to gather diagnostics: " + ex.Message + ")";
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
      try
      {
        if (source?.UpgradeTargets == null)
        {
          return string.Empty;
        }

        return string.Join(",", source.UpgradeTargets.Where(x => x != null).Select(x => x.StringId));
      }
      catch
      {
        // Some CharacterObject implementations may throw when accessing UpgradeTargets
        // Treat as no upgrade targets available and continue.
        return string.Empty;
      }
    }

    private static bool HasUpgradeTarget(CharacterObject source, CharacterObject target)
    {
      try
      {
        return source.UpgradeTargets != null && source.UpgradeTargets.Any(upgrade => upgrade != null && upgrade.StringId == target.StringId);
      }
      catch
      {
        // Accessing UpgradeTargets may throw (NotSupported); treat as no target present to allow add attempts
        return false;
      }
    }

    private static bool TryAddWithMethod(CharacterObject source, CharacterObject target, out string reason)
    {
      reason = "NoMethodFound";
      var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
      var methods = source.GetType().GetMethods(flags);
      foreach (var method in methods)
      {
        // Prefer explicit AddUpgradeTarget(s) methods
        if (string.Equals(method.Name, "AddUpgradeTarget", StringComparison.OrdinalIgnoreCase)
            || string.Equals(method.Name, "AddUpgradeTargets", StringComparison.OrdinalIgnoreCase))
        {
          var parameters = method.GetParameters();
          if (parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(typeof(CharacterObject)))
          {
            try
            {
              method.Invoke(source, new object[] { target });
              reason = $"Method:{method.Name}";
              return true;
            }
            catch
            {
              continue;
            }
          }
        }

        // Fallback: try any method that looks like it can add or upgrade (broader heuristics)
        try
        {
          var parameters2 = method.GetParameters();
          if (parameters2.Length == 1)
          {
            var pType = parameters2[0].ParameterType;
            if (pType.IsAssignableFrom(typeof(CharacterObject)))
            {
              if (method.Name.IndexOf("add", StringComparison.OrdinalIgnoreCase) >= 0 || method.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0)
              {
                try { method.Invoke(source, new object[] { target }); reason = $"Method:{method.Name}"; return true; } catch { }
              }
            }
            else if (pType.IsAssignableFrom(typeof(string)))
            {
              // some methods may accept a string id
              if (method.Name.IndexOf("add", StringComparison.OrdinalIgnoreCase) >= 0 || method.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0)
              {
                try { method.Invoke(source, new object[] { target.StringId }); reason = $"Method:{method.Name}"; return true; } catch { }
              }
            }
            else if (pType.IsArray)
            {
              var elemType = pType.GetElementType();
              if (elemType != null && elemType.IsAssignableFrom(typeof(CharacterObject)))
              {
                try
                {
                  // build new array from existing via property if available, else empty
                  object existing = null;
                  try { existing = source.GetType().GetProperty("UpgradeTargets", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(source); } catch { }
                  Array newArr;
                  if (existing is Array exArr)
                  {
                    var len = exArr.Length;
                    newArr = Array.CreateInstance(elemType, len + 1);
                    Array.Copy(exArr, newArr, len);
                    newArr.SetValue(target, len);
                  }
                  else
                  {
                    newArr = Array.CreateInstance(elemType, 1);
                    newArr.SetValue(target, 0);
                  }
                  method.Invoke(source, new object[] { newArr });
                  reason = $"MethodArray:{method.Name}";
                  return true;
                }
                catch { }
              }
            }
          }
        }
        catch
        {
          // ignore and continue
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
          try
          {
            list.Add(target);
            reason = $"IListField:{field.Name}";
            return true;
          }
          catch
          {
            // collection might be read-only; continue trying other fields
            continue;
          }
        }

        // If the field is an array (e.g. CharacterObject[]), replace it with a new array containing the added target
        if (value is Array arr)
        {
          try
          {
            var elemType = arr.GetType().GetElementType();
            if (elemType != null && elemType.IsAssignableFrom(typeof(CharacterObject)))
            {
              var len = arr.Length;
              var newArr = Array.CreateInstance(elemType, len + 1);
              Array.Copy(arr, newArr, len);
              newArr.SetValue(target, len);
              field.SetValue(source, newArr);
              reason = $"ArrayField:{field.Name}";
              return true;
            }
          }
          catch
          {
            continue;
          }
        }

        var addMethod = value.GetType().GetMethod("Add", flags, null, new[] { typeof(CharacterObject) }, null);
        if (addMethod != null)
        {
          try
          {
            addMethod.Invoke(value, new object[] { target });
            reason = $"CollectionAddField:{field.Name}";
            return true;
          }
          catch
          {
            continue;
          }
        }

        var genericAdd = value.GetType().GetMethods(flags)
            .FirstOrDefault(m => string.Equals(m.Name, "Add", StringComparison.OrdinalIgnoreCase)
                                 && m.GetParameters().Length == 1
                                 && m.GetParameters()[0].ParameterType.IsAssignableFrom(typeof(CharacterObject)));
        if (genericAdd != null)
        {
          try
          {
            genericAdd.Invoke(value, new object[] { target });
            reason = $"GenericAddField:{field.Name}";
            return true;
          }
          catch
          {
            continue;
          }
        }
      }

      // Try properties as well (some implementations expose collections via properties)
      var properties = source.GetType().GetProperties(flags);
      foreach (var prop in properties)
      {
        try
        {
          if (prop.PropertyType == null)
            continue;

          if (!typeof(IEnumerable).IsAssignableFrom(prop.PropertyType))
            continue;

          if (prop.Name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0)
            continue;

          var valueProp = prop.GetValue(source);
          if (valueProp == null)
            continue;

          if (valueProp is IList listProp)
          {
            try
            {
              listProp.Add(target);
              reason = $"IListProperty:{prop.Name}";
              return true;
            }
            catch
            {
              continue;
            }
          }

          // If the property is an array (e.g. CharacterObject[]) and has a setter, set a new array with the appended target
          if (valueProp is Array arrProp)
          {
            try
            {
              var elemType = arrProp.GetType().GetElementType();
              if (elemType != null && elemType.IsAssignableFrom(typeof(CharacterObject)))
              {
                var len = arrProp.Length;
                var newArr = Array.CreateInstance(elemType, len + 1);
                Array.Copy(arrProp, newArr, len);
                newArr.SetValue(target, len);
                try
                {
                  prop.SetValue(source, newArr);
                }
                catch
                {
                  // fallback to setting backing field if property setter throws
                  var backing = source.GetType().GetField("<" + prop.Name + ">k__BackingField", flags);
                  if (backing != null)
                  {
                    backing.SetValue(source, newArr);
                  }
                }
                reason = $"ArrayProperty:{prop.Name}";
                return true;
              }
            }
            catch
            {
              continue;
            }
          }

          var addMethodProp = valueProp.GetType().GetMethod("Add", flags, null, new[] { typeof(CharacterObject) }, null);
          if (addMethodProp != null)
          {
            try
            {
              addMethodProp.Invoke(valueProp, new object[] { target });
              reason = $"CollectionAddProperty:{prop.Name}";
              return true;
            }
            catch
            {
              continue;
            }
          }

          var genericAddProp = valueProp.GetType().GetMethods(flags)
              .FirstOrDefault(m => string.Equals(m.Name, "Add", StringComparison.OrdinalIgnoreCase)
                                   && m.GetParameters().Length == 1
                                   && m.GetParameters()[0].ParameterType.IsAssignableFrom(typeof(CharacterObject)));
          if (genericAddProp != null)
          {
            try
            {
              genericAddProp.Invoke(valueProp, new object[] { target });
              reason = $"GenericAddProperty:{prop.Name}";
              return true;
            }
            catch
            {
              continue;
            }
          }
        }
        catch
        {
          continue;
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
