using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.QuestGen;
using System.Collections.Generic;
using System.Linq;

namespace OberoniaAurea;

public class QuestNode_GetMultiPartyTalksFactions : QuestNode_GetMutiFactions
{
    public SlateRef<List<Faction>> requestedFactions;

    protected override bool TestRunInt(Slate slate)
    {
        List<Faction> requested = requestedFactions.GetValue(slate);
        if (requested is null)
            return base.TestRunInt(slate);

        InitFactionValidator(slate);
        if (requested.Count < 2 || !requested.All(faction => IsGoodFaction(faction, slate)))
            return false;

        slate.Set(storeAs.GetValue(slate), requested);
        return true;
    }

    protected override void RunInt()
    {
        Slate slate = QuestGen.slate;
        List<Faction> requested = requestedFactions.GetValue(slate);
        if (requested is null)
        {
            base.RunInt();
            return;
        }

        slate.Set(storeAs.GetValue(slate), requested);
        foreach (Faction faction in requested)
        {
            if (!faction.Hidden)
                OAFrame_QuestUtility.AddInvolvedFaction(QuestGen.quest, faction);
        }
    }
}
