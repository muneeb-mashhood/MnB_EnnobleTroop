using TaleWorlds.CampaignSystem;

namespace MnBEnnobleTroop
{
  internal sealed class EnnobleTroopBehavior : CampaignBehaviorBase
  {
    public override void RegisterEvents()
    {
      CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    private static void OnSessionLaunched(CampaignGameStarter campaignGameStarter)
    {
      EnnobleTroopSubModule.EnsureMappingsFromBehavior();
    }
  }
}
