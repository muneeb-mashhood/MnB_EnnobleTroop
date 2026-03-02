using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;

namespace MnBEnnobleTroop
{
  internal static class UpgradeDebugLog
  {
    private static readonly object Sync = new object();
    private static readonly string LogPath = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
      "Mount and Blade II Bannerlord",
      "Configs",
      "ModLogs",
      "MnB_EnnobleTroop.upgrade.log");

    public static void Write(string message)
    {
      try
      {
        var directory = Path.GetDirectoryName(LogPath);
        if (!string.IsNullOrEmpty(directory))
        {
          Directory.CreateDirectory(directory);
        }

        lock (Sync)
        {
          File.AppendAllText(
            LogPath,
            $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}",
            Encoding.UTF8);
        }
      }
      catch
      {
      }
    }
  }

  [HarmonyPatch(typeof(PartyVM), "ExecuteUpgrade")]
  public class PartyVM_ExecuteUpgrade_Patch
  {
    private static readonly Dictionary<string, int> MappedUsedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public static bool Prefix(PartyVM __instance, PartyCharacterVM troop, int upgradeTargetType, ref int maxUpgradeCount)
    {
      if (troop?.Character?.UpgradeTargets == null)
      {
        return true;
      }

      if (upgradeTargetType < 0 || upgradeTargetType >= troop.Character.UpgradeTargets.Length)
      {
        return true;
      }

      try
      {
        troop.InitializeUpgrades();
      }
      catch
      {
      }

      var target = troop.Character.UpgradeTargets[upgradeTargetType];
      var available = GetUpgradeAvailableCount(troop, upgradeTargetType);

      if (IsExplicitMappedUpgrade(troop.Character, target))
      {
        var mappedBaseline = GetMappedBaselineAvailableCount(troop, upgradeTargetType);
        if (mappedBaseline >= 0)
        {
          var key = BuildMappedKey(troop.Side, troop.Character.StringId, target.StringId);
          var used = GetMappedUsedCount(key);
          available = Math.Max(0, mappedBaseline - used);
          UpgradeDebugLog.Write(
            $"MappedBudget side={troop.Side} source={troop.Character.StringId} target={target.StringId} baseline={mappedBaseline} used={used} available={available}");
        }
      }

      var requested = maxUpgradeCount;
      var sourceCount = troop.Troop.Number;

      if (available >= 0)
      {
        if (maxUpgradeCount <= 0)
        {
          maxUpgradeCount = available;
        }
        else
        {
          maxUpgradeCount = Math.Min(maxUpgradeCount, available);
        }
      }

      if (sourceCount > 0)
      {
        maxUpgradeCount = Math.Min(maxUpgradeCount, sourceCount);
      }

      UpgradeDebugLog.Write(
        $"ExecuteUpgrade side={troop.Side} source={troop.Character.StringId} target={target.StringId} " +
        $"upgradeIndex={upgradeTargetType} requestedMax={requested} available={available} clampedMax={maxUpgradeCount} " +
        $"sourceCount={sourceCount} isEntire={__instance.IsEntireStackModifierActive} isFive={__instance.IsFiveStackModifierActive}");

      if (available == 0)
      {
        UpgradeDebugLog.Write(
          $"ExecuteUpgrade BLOCKED side={troop.Side} source={troop.Character.StringId} target={target.StringId} " +
          $"upgradeIndex={upgradeTargetType} requestedMax={requested} available={available}");
        return false;
      }

      return true;
    }

    internal static bool TryRegisterMappedUpgrade(PartyScreenLogic.PartyRosterSide side, CharacterObject source, CharacterObject target, int totalNumber)
    {
      if (source == null || target == null || totalNumber <= 0 || !IsExplicitMappedUpgrade(source, target))
      {
        return false;
      }

      var key = BuildMappedKey(side, source.StringId, target.StringId);
      var current = GetMappedUsedCount(key);
      MappedUsedCounts[key] = current + totalNumber;
      UpgradeDebugLog.Write(
        $"MappedBudgetConsume side={side} source={source.StringId} target={target.StringId} added={totalNumber} newUsed={MappedUsedCounts[key]}");
      return true;
    }

    internal static int GetMappedAvailableForUi(PartyCharacterVM troop, int selectedUpgradeIndex)
    {
      if (troop?.Character?.UpgradeTargets == null || selectedUpgradeIndex < 0 || selectedUpgradeIndex >= troop.Character.UpgradeTargets.Length)
      {
        return -1;
      }

      var target = troop.Character.UpgradeTargets[selectedUpgradeIndex];
      if (!IsExplicitMappedUpgrade(troop.Character, target))
      {
        return -1;
      }

      var baseline = GetMappedBaselineAvailableCount(troop, selectedUpgradeIndex);
      if (baseline < 0)
      {
        return -1;
      }

      var key = BuildMappedKey(troop.Side, troop.Character.StringId, target.StringId);
      var used = GetMappedUsedCount(key);
      return Math.Max(0, baseline - used);
    }

    private static int GetUpgradeAvailableCount(PartyCharacterVM troop, int upgradeTargetType)
    {
      if (troop?.Upgrades == null || upgradeTargetType < 0 || upgradeTargetType >= troop.Upgrades.Count)
      {
        return -1;
      }

      var vm = troop.Upgrades[upgradeTargetType];
      return vm == null ? -1 : vm.AvailableUpgrades;
    }

    private static int GetMappedBaselineAvailableCount(PartyCharacterVM troop, int selectedUpgradeIndex)
    {
      if (troop?.Character?.UpgradeTargets == null || troop.Upgrades == null)
      {
        return -1;
      }

      var baseline = -1;
      for (var i = 0; i < troop.Character.UpgradeTargets.Length; i++)
      {
        if (i == selectedUpgradeIndex || i >= troop.Upgrades.Count)
        {
          continue;
        }

        var otherTarget = troop.Character.UpgradeTargets[i];
        if (otherTarget == null || IsExplicitMappedUpgrade(troop.Character, otherTarget))
        {
          continue;
        }

        var other = troop.Upgrades[i];
        if (other != null)
        {
          baseline = Math.Max(baseline, other.AvailableUpgrades);
        }
      }

      return baseline;
    }

    private static bool IsExplicitMappedUpgrade(CharacterObject source, CharacterObject target)
    {
      if (source == null || target == null)
      {
        return false;
      }

      return NobleTreeMappings.All.Any(mapping =>
          string.Equals(mapping.SourceId, source.StringId, StringComparison.OrdinalIgnoreCase)
          && string.Equals(mapping.TargetId, target.StringId, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildMappedKey(PartyScreenLogic.PartyRosterSide side, string sourceId, string targetId)
    {
      return side + "|" + sourceId + "|" + targetId;
    }

    private static int GetMappedUsedCount(string key)
    {
      int value;
      return MappedUsedCounts.TryGetValue(key, out value) ? value : 0;
    }
  }

  [HarmonyPatch(typeof(PartyCharacterVM), "InitializeUpgrades")]
  public class PartyCharacterVM_InitializeUpgrades_Patch
  {
    public static void Postfix(PartyCharacterVM __instance)
    {
      if (__instance?.Character?.UpgradeTargets == null || __instance.Upgrades == null)
      {
        return;
      }

      for (var i = 0; i < __instance.Character.UpgradeTargets.Length && i < __instance.Upgrades.Count; i++)
      {
        var target = __instance.Character.UpgradeTargets[i];
        if (!PartyVM_ExecuteUpgrade_Patch_IsExplicitMappedUpgrade(__instance.Character, target))
        {
          continue;
        }

        var entry = __instance.Upgrades[i];
        if (entry == null)
        {
          continue;
        }

        var mappedAvailable = PartyVM_ExecuteUpgrade_Patch.GetMappedAvailableForUi(__instance, i);
        if (mappedAvailable >= 0)
        {
          entry.AvailableUpgrades = mappedAvailable;
          entry.IsAvailable = mappedAvailable > 0;
          entry.IsInsufficient = mappedAvailable <= 0;
          UpgradeDebugLog.Write(
            $"InitializeUpgrades mapped source={__instance.Character.StringId} target={target.StringId} mappedAvailable={mappedAvailable} side={__instance.Side}");
        }
      }

      var maxAvailable = 0;
      for (var i = 0; i < __instance.Upgrades.Count; i++)
      {
        if (__instance.Upgrades[i] != null)
        {
          maxAvailable = Math.Max(maxAvailable, __instance.Upgrades[i].AvailableUpgrades);
        }
      }

      __instance.NumOfUpgradeableTroops = maxAvailable;
      __instance.IsTroopUpgradable = maxAvailable > 0;
    }

    private static bool PartyVM_ExecuteUpgrade_Patch_IsExplicitMappedUpgrade(CharacterObject source, CharacterObject target)
    {
      if (source == null || target == null)
      {
        return false;
      }

      return NobleTreeMappings.All.Any(mapping =>
          string.Equals(mapping.SourceId, source.StringId, StringComparison.OrdinalIgnoreCase)
          && string.Equals(mapping.TargetId, target.StringId, StringComparison.OrdinalIgnoreCase));
    }
  }

  [HarmonyPatch(typeof(PartyVM), "UpgradeTroop")]
  public class PartyVM_UpgradeTroop_Patch
  {
    public struct SeedState
    {
      public bool Seeded;
      public CharacterObject Target;
      public int SourceBefore;
      public int TargetBefore;
      public int TargetAfter;
      public PartyScreenLogic.PartyRosterSide Side;
    }

    public static void Prefix(PartyVM __instance, PartyScreenLogic.PartyCommand command, ref SeedState __state)
    {
      __state = default(SeedState);

      try
      {
        if (command?.Character?.UpgradeTargets == null)
        {
          return;
        }

        if (command.UpgradeTarget < 0 || command.UpgradeTarget >= command.Character.UpgradeTargets.Length)
        {
          return;
        }

        var side = command.RosterSide;
        var roster = __instance?.PartyScreenLogic?.MemberRosters[(uint)side];
        if (roster == null)
        {
          return;
        }

        var target = command.Character.UpgradeTargets[command.UpgradeTarget];
        __state.Target = target;
        __state.Side = side;
        __state.SourceBefore = roster.GetTroopCount(command.Character);
        __state.TargetBefore = roster.GetTroopCount(target);

        if (roster.FindIndexOfTroop(target) == -1)
        {
          roster.AddToCounts(target, 1);
          __state.Seeded = true;
          UpgradeDebugLog.Write(
            $"UpgradeTroop.Prefix SEED side={side} source={command.Character.StringId} target={target.StringId} " +
            $"totalNumber={command.TotalNumber} sourceBefore={__state.SourceBefore} targetBefore={__state.TargetBefore}");
        }
        else
        {
          UpgradeDebugLog.Write(
            $"UpgradeTroop.Prefix existing side={side} source={command.Character.StringId} target={target.StringId} " +
            $"totalNumber={command.TotalNumber} sourceBefore={__state.SourceBefore} targetBefore={__state.TargetBefore}");
        }
      }
      catch (Exception exception)
      {
        UpgradeDebugLog.Write($"UpgradeTroop.Prefix ERROR {exception.GetType().Name}: {exception.Message}");
      }
    }

    public static void Postfix(PartyVM __instance, PartyScreenLogic.PartyCommand command, SeedState __state)
    {
      try
      {
        var roster = __instance?.PartyScreenLogic?.MemberRosters[(uint)__state.Side];
        if (roster == null || __state.Target == null || command?.Character == null)
        {
          return;
        }

        __state.TargetAfter = roster.GetTroopCount(__state.Target);

        if (__state.Seeded)
        {
          roster.AddToCounts(__state.Target, -1);
        }

        var sourceAfter = roster.GetTroopCount(command.Character);
        var targetAfterCleanup = roster.GetTroopCount(__state.Target);

        var mappedConsumed = PartyVM_ExecuteUpgrade_Patch.TryRegisterMappedUpgrade(
          __state.Side,
          command.Character,
          __state.Target,
          command.TotalNumber);

        if (mappedConsumed)
        {
          var baselineIndex = GetPrimaryNativeUpgradeIndex(command.Character, command.UpgradeTarget);
          if (baselineIndex >= 0)
          {
            var xpCostPerTroop = command.Character.GetUpgradeXpCost(PartyBase.MainParty, baselineIndex);
            if (xpCostPerTroop > 0)
            {
              var currentXp = roster.GetElementXp(command.Character);
              var intendedSpend = xpCostPerTroop * Math.Max(0, command.TotalNumber);
              var xpSpend = Math.Min(currentXp, Math.Max(0, intendedSpend));
              if (xpSpend > 0)
              {
                roster.AddToCounts(command.Character, 0, false, 0, -xpSpend);
              }

              UpgradeDebugLog.Write(
                $"MappedXPSync side={__state.Side} source={command.Character.StringId} target={__state.Target.StringId} " +
                $"baselineIndex={baselineIndex} xpCostPerTroop={xpCostPerTroop} totalNumber={command.TotalNumber} " +
                $"currentXpBefore={currentXp} xpSpend={xpSpend} currentXpAfter={roster.GetElementXp(command.Character)}");
            }
          }
        }

        var sourceIndex = roster.FindIndexOfTroop(command.Character);
        if (sourceIndex >= 0)
        {
          var sourceVm = __instance.MainPartyTroops?.FirstOrDefault(vm => vm != null && vm.Side == __state.Side && vm.Character == command.Character);
          if (sourceVm != null)
          {
            sourceVm.Troop = roster.GetElementCopyAtIndex(sourceIndex);
            sourceVm.InitializeUpgrades();
            sourceVm.ThrowOnPropertyChanged();
            UpgradeDebugLog.Write(
              $"SourceVMRefresh side={__state.Side} source={command.Character.StringId} sourceIndex={sourceIndex} troopNum={sourceVm.Troop.Number}");
          }
        }

        UpgradeDebugLog.Write(
          $"UpgradeTroop.Postfix side={__state.Side} source={command.Character.StringId} target={__state.Target.StringId} " +
          $"totalNumber={command.TotalNumber} seeded={__state.Seeded} sourceBefore={__state.SourceBefore} sourceAfter={sourceAfter} " +
          $"targetBefore={__state.TargetBefore} targetAfterRaw={__state.TargetAfter} targetAfterCleanup={targetAfterCleanup}");
      }
      catch (Exception exception)
      {
        UpgradeDebugLog.Write($"UpgradeTroop.Postfix ERROR {exception.GetType().Name}: {exception.Message}");
      }
    }

    private static int GetPrimaryNativeUpgradeIndex(CharacterObject source, int mappedIndex)
    {
      if (source?.UpgradeTargets == null)
      {
        return -1;
      }

      for (var i = 0; i < source.UpgradeTargets.Length; i++)
      {
        if (i == mappedIndex)
        {
          continue;
        }

        var candidate = source.UpgradeTargets[i];
        if (candidate == null)
        {
          continue;
        }

        if (!IsMappedPair(source.StringId, candidate.StringId))
        {
          return i;
        }
      }

      return -1;
    }

    private static bool IsMappedPair(string sourceId, string targetId)
    {
      if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId))
      {
        return false;
      }

      return NobleTreeMappings.All.Any(mapping =>
          string.Equals(mapping.SourceId, sourceId, StringComparison.OrdinalIgnoreCase)
          && string.Equals(mapping.TargetId, targetId, StringComparison.OrdinalIgnoreCase));
    }
  }
}