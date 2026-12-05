using OberoniaAurea_Frame;
using RimWorld;
using RimWorld.QuestGen;
using System.Collections.Generic;
using Verse;

namespace OberoniaAurea;

public class QuestNode_Root_ProspectingTeam : QuestNode_Root_RefugeeBase
{
    protected override bool TestRunInt(Slate slate)
    {
        Faction oaFaction = ModUtility.OAFaction;
        if (oaFaction is null || oaFaction.HostileTo(Faction.OfPlayer))
        {
            return false;

        if (slate.Get<List<Pawn>>("pawns").NullOrEmpty())
            return false;

        return base.TestRunInt(slate);
    }


    protected override Faction GetOrGenerateFaction()
    {
        QuestGen.slate.Set(IsMainFactionSlate, true);
        return ModUtility.OAFaction;
    }

    protected override bool InitQuestParameter()
    {
        Slate slate = QuestGen.slate;
        Map map = slate.Get<Map>("map");
        List<Pawn> pawns = slate.Get<List<Pawn>>("pawns");
        if (map is null || pawns.NullOrEmpty())
            return false;

        questParameter = new QuestParameter()
        {
            allowAssaultColony = false,
            allowBadThought = false,
            allowJoinOffer = false,

            LodgerCount = pawns.Count,
            ChildCount = 0,

            goodwillSuccess = Faction.OfPlayer.def == OARK_ModDefOf.OA_RK_PlayerFaction ? 100 : 50,
            goodwillFailure = -12,
            rewardValueRange = new FloatRange(300f, 500f) * Find.Storyteller.difficulty.EffectiveQuestRewardValueFactor,
            questDurationTicks = 60000
        };

        slate.Set(UniqueQuestDescSlate, true);
        slate.SetIfNone(UniqueLeavingLetterSlate, false);

        return true;
    }

    protected override List<Pawn> GeneratePawns(string lodgerRecruitedSignal = null)
    {
        return QuestGen.slate.Get<List<Pawn>>("pawns");
    }

    protected override void PawnArrival(string lodgerArrivalSignal)
    {
        QuestGen.quest.JoinPlayer(questParameter.map.Parent, questParameter.pawns, joinPlayer: true);
        QuestGen.quest.SendSignals(outSignals: [lodgerArrivalSignal]);
    }

    protected override void SetPawnsLeaveComp(string lodgerArrivalSignal, string inSignalRemovePawn)
    {
        Quest quest = QuestGen.quest;

        string specialRewardSignal = QuestGen.GenerateNewSignal("Lodger_GiveSpecialReward");
        quest.Delay(delayTicks: questParameter.questDurationTicks,
            inner: null,
            inSignalEnable: lodgerArrivalSignal,
            outSignalComplete: specialRewardSignal,
            debugLabel: "DeepDrillRewardDelay");

        QuestPart_ProspectingTeamReward questPart_ProspectingTeamReward = new()
        {
            insSignal = specialRewardSignal,
            inSignalRemovePawn = inSignalRemovePawn,
            leader = questParameter.pawns[0],
            mapParent = questParameter.map.Parent,
            faction = questParameter.faction,
            pawns = []
        };
        questPart_ProspectingTeamReward.pawns.AddRange(questParameter.pawns);
        quest.AddPart(questPart_ProspectingTeamReward);

        base.SetPawnsLeaveComp(lodgerArrivalSignal, inSignalRemovePawn);
    }
}
