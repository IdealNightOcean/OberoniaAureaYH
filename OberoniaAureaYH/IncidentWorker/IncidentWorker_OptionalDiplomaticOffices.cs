using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using System.Linq;
using Verse;

namespace OberoniaAurea;

//外交斡旋确认
public class IncidentWorker_OptionalDiplomaticOffices : OberoniaAurea_Frame.IncidentWorker_GiveQuest
{
    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        Faction faction = ModUtility.OAFaction;
        if (faction is null)
            return false;

        TaggedString letterText = "OA_OptionalDiplomaticOffices".Translate(faction.NameColored, faction.leader);
        ChoiceLetter_OptionalQuest coiceLetter_OptionalQuest = (ChoiceLetter_OptionalQuest)LetterMaker.MakeLetter(label: def.letterLabel,
                                                                                                                  text: letterText,
                                                                                                                  def: def.letterDef,
                                                                                                                  relatedFaction: faction);
        coiceLetter_OptionalQuest.questScriptDef = def.questScriptDef;
        coiceLetter_OptionalQuest.StartTimeout(30000);
        Find.LetterStack.ReceiveLetter(coiceLetter_OptionalQuest);
        return true;
    }
    protected override bool CanFireNowSub(IncidentParms parms)
    {
        if (!base.CanFireNowSub(parms))
            return false;

        Faction oaFaction = ModUtility.OAFaction;
        if (oaFaction is null || oaFaction.PlayerRelationKind != FactionRelationKind.Ally)
            return false;

        return OAFrame_FactionUtility.GetAvailableFactionsOf(
            validationParams: FactionValidationParams.HostileNormalFaction,
            predicater: f => f != oaFaction && f.RelationKindWith(oaFaction) != FactionRelationKind.Hostile).Any();
    }
}
