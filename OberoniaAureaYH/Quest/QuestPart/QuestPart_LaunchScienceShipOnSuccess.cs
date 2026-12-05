using RimWorld;
using Verse;

namespace OberoniaAurea;

public class QuestPart_LaunchScienceShipOnSuccess : QuestPart
{
    public ScienceShipLaunchSite launchSite;

    public override void Notify_PreCleanup()
    {
        base.Notify_PreCleanup();
        if (quest.State == QuestState.EndedSuccess)
        {
            launchSite?.LaunchShip();
        }
    }

    public override void Cleanup()
    {
        base.Cleanup();
        launchSite = null;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref launchSite, nameof(launchSite));
    }
}
