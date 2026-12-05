using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.QuestGen;
using System.Collections.Generic;
using Verse;
using Verse.AI.Group;

namespace OberoniaAurea;

public class JobDriver_TalkWithProspectingLeader : JobDriver_TalkWithAtOnce
{
    protected override void TalkAction(Pawn talker, Pawn talkWith)
    {
        Find.WindowStack.Add(TalkTree(talker, talkWith));
    }

    private static Dialog_NodeTreeWithFactionInfo TalkTree(Pawn pawn, Pawn talkWith)
    {
        DiaNode rootNode = new("OARK_TalkWithProspectingLeader".Translate(pawn, talkWith));
        DiaOption acceptOpt = new("OARK_ProspectingLeader_Serve".Translate())
        {
            action = delegate { AcceptResult(talkWith); },
            resolveTree = true
        };

        DiaOption rejectOpt = new("OARK_ProspectingLeader_Reject".Translate())
        {
            action = delegate { IgnoreResult(talkWith); },
            resolveTree = true
        };
        rootNode.options.Add(acceptOpt);
        rootNode.options.Add(rejectOpt);

        return new Dialog_NodeTreeWithFactionInfo(rootNode, talkWith.Faction);
    }

    private static void AcceptResult(Pawn leader)
    {
        Map map = leader.Map;
        Faction faction = leader.Faction;
        if (map is null || leader.Dead || !faction.IsOAFaction() || faction.HostileTo(Faction.OfPlayer))
        {
            return;
        }

        Lord lord = leader.GetLord();
        List<Pawn> pawns = [];
        if (PawnValidator(leader))
            pawns.Add(leader);

        if (lord is not null)
        {
            foreach (Pawn pawn in lord.ownedPawns)
            {
                if (pawn != leader && PawnValidator(pawn))
                {
                    pawns.Add(pawn);
                }
            }
            if (pawns.Count <= 0)
                return;

            if (lord.LordJob is ILordJobWithTalk talkILordJob)
            {
                talkILordJob.DisableTalk(dismiss: false);
            }
            lord.RemoveAllPawns();
        }

        if (pawns.Count <= 0)
            return;

        Slate slate = new();
        slate.Set("map", map);
        slate.Set("pawns", pawns);
        if (!OAFrame_QuestUtility.TryGenerateQuestAndMakeAvailable(quest: out _,
                                                                   scriptDef: OARK_QuestScriptDefOf.OARK_ProspectingTeam,
                                                                   slate: slate,
                                                                   forced: true,
                                                                   target: map))
        {
            LordMaker.MakeNewLord(faction, new LordJob_ExitMapBest(), map, pawns);
        }

        bool PawnValidator(Pawn p)
        {
            return p.Spawned && !p.Dead && p.Map == map && p.Faction == faction;
        }
    }

    private static void IgnoreResult(Pawn leader)
    {
        Lord lord = leader.GetLord();
        List<Pawn> pawns = [];
        if (lord is null)
        {
            pawns.Add(leader);
        }
        else
        {
            pawns.AddRange(lord.ownedPawns);
            lord.RemoveAllPawns();
        }
        LordMaker.MakeNewLord(leader.Faction, new LordJob_ExitMapBest(), leader.MapHeld, pawns);
        IntVec3 pos = leader.PositionHeld;
        Map map = leader.MapHeld;

        TaggedString label;
        TaggedString text;
        if (Faction.OfPlayer.def.defName == "OA_RK_PlayerFaction" || Faction.OfPlayer.def.defName == "OA_RK_PlayerFaction_B")
        {
            label = "OARK_LetterLabel_ProspectingTeamReject_OA".Translate();
            text = "OARK_Letter_ProspectingTeamReject_OA".Translate();

            Thing flowerCakes = ThingMaker.MakeThing(OARK_ThingDefOf.Oberonia_Aurea_Chanwu_AB);
            flowerCakes.stackCount = 10;
            GenPlace.TryPlaceThing(flowerCakes, pos, map, ThingPlaceMode.Near);
            Thing Silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            Silver.stackCount = 200;
            GenPlace.TryPlaceThing(Silver, pos, map, ThingPlaceMode.Near);

            leader.Faction?.TryAffectGoodwillWith(Faction.OfPlayer, 50, reason: OARK_HistoryEventDefOf.OARK_ProspectingTeam);
        }
        else
        {
            label = "OARK_LetterLabel_ProspectingTeamReject".Translate();
            text = "OARK_Letter_ProspectingTeamReject".Translate();
        }

        Find.LetterStack.ReceiveLetter(label: label,
                                       text: text,
                                       textLetterDef: LetterDefOf.NeutralEvent,
                                       lookTargets: new LookTargets(pos, map),
                                       relatedFaction: leader.Faction);
    }
}
