using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using Verse;

namespace OberoniaAurea;

public class IncidentWorker_ProspectingTeam : IncidentWorker_VisitorGroupBase
{
    private const int TeamSize = 4;

    protected override float TraderChance => 1f;
    protected override int? DurationTicks => 20000;

    private LordJob_VisitColonyTalkable tempLordJob;

    public override bool FactionCanBeGroupSource(Faction f, IncidentParms parms, bool desperate = false)
    {
        return f.IsOAFaction() && !f.HostileTo(Faction.OfPlayer);
    }

    protected override bool CanFireNowSub(IncidentParms parms)
    {
        if (ModUtility.OAFaction is null || ModUtility.OAFaction.HostileTo(Faction.OfPlayer))
        {
            return false;
        }
        return base.CanFireNowSub(parms);
    }

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        parms.faction = ModUtility.OAFaction;
        if (!FactionCanBeGroupSource(parms.faction, parms))
            return false;

        try
        {
            tempLordJob = null;
            return base.TryExecuteWorker(parms);
        }
        finally
        {
            tempLordJob = null;
        }
    }

    protected override LordJob_VisitColonyBase CreateLordJob(IncidentParms parms, List<Pawn> pawns)
    {
        RCellFinder.TryFindRandomSpotJustOutsideColony(pawns[0], out IntVec3 result);
        tempLordJob = new LordJob_VisitColonyTalkable(parms.faction, result, DurationTicks);
        return tempLordJob;
    }

    protected override List<Pawn> GeneratePawns(IncidentParms parms)
    {
        Map map = (Map)parms.target;
        PawnKindDef kind = OARK_PawnGenerateDefOf.OA_RK_Court_Member_Exploration;
        List<Pawn> pawns = new(TeamSize);
        try
        {
            PawnGenerationRequest request = OAFrame_PawnGenerateUtility.CommonPawnGenerationRequest(kind, parms.faction, map.Tile, forceNew: true);

            for (int i = 0; i < TeamSize; i++)
            {
                Pawn pawn = PawnGenerator.GeneratePawn(request);
                if (pawn is null)
                    continue;

                pawns.Add(pawn);
                pawn.health.AddHediff(OARK_HediffDefOf.OARK_Hediff_ExplorationFatigue);
            }

            if (pawns.Count < TeamSize)
                Log.Warning($"[OARK] 勘探队仅生成了 {pawns.Count}/{TeamSize} 名队员。生成请求：{request}");

            return pawns;

        }
        catch (Exception ex)
        {
            Log.Error($"[OARK] 生成或初始化勘探队员时出现异常。角色类型：{kind?.defName}，派系：{parms.faction}\n{ex}");
        }

        foreach (Pawn pawn in pawns)
        {
            Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
        }
        return null;
    }

    protected override void PostTraderResolved(IncidentParms parms, List<Pawn> pawns, Pawn trader)
    {
        trader ??= pawns.RandomElement();
        tempLordJob.SetTalkAction(trader, OARK_ModDefOf.OARK_Job_TalkWithProspectingLeader);

        Find.LetterStack.ReceiveLetter(label: "OARK_LetterLabel_ProspectingTeam".Translate(),
                                       text: "OARK_Letter_ProspectingTeam".Translate(trader),
                                       textLetterDef: LetterDefOf.PositiveEvent,
                                       lookTargets: new LookTargets(pawns),
                                       relatedFaction: parms.faction);
    }
}
