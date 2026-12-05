using OberoniaAurea_Frame;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace OberoniaAurea;

public class QuestNode_UrbanConstructionRequest : QuestNode_InitiateCategoryTradeRequest
{
    protected override bool TestRunInt(Slate slate)
    {
        WorldObject settlement = worldObject.GetValue(slate);
        return base.TestRunInt(slate)
            && !Find.QuestManager.ActiveQuestsListForReading.Any(q =>
                q.root == OARK_QuestScriptDefOf.OA_UrbanConstruction
                && q.State is QuestState.NotYetAccepted or QuestState.Ongoing
                && q.PartsListForReading.OfType<QuestPart_InitiateCategoryTradeRequest>().Any(part => part.worldObject == settlement));
    }

    protected override void RunInt()
    {
        Slate slate = QuestGen.slate;
        Quest quest = QuestGen.quest;
        WorldObject settlement = worldObject.GetValue(slate);
        string targetTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("settlement");
        slate.Set("constructionFulfilledSignal", targetTag + ".CategoryTradeRequestFulfilled");
        quest.AddPart(new QuestPart_UrbanConstructionRequest
        {
            worldObject = settlement,
            requestedCategoryDef = requestedCategoryDef.GetValue(slate),
            requestedCount = requestedCount.GetValue(slate),
            requestDuration = duration.GetValue(slate),
            requestAllowInsectMeat = allowInsectMeat.GetValue(slate),
            requestAllowHumanlikeMeat = allowHumanlikeMeat.GetValue(slate),
            inSignal = QuestGenUtility.HardcodedSignalWithQuestID(inSignal.GetValue(slate)) ?? slate.Get<string>("inSignal"),
            targetTag = targetTag
        });
        quest.AddPart(new QuestPart_RequirementsToAcceptUrbanConstruction { settlement = settlement });
    }
}

public class QuestPart_UrbanConstructionRequest : QuestPart_InitiateCategoryTradeRequest
{
    public string targetTag;
    private bool HasTargetTag => !string.IsNullOrEmpty(targetTag) && worldObject?.questTags?.Contains(targetTag) is true;
    private int OrderExpiryTick => quest.acceptanceTick + requestDuration;

    public override IEnumerable<Faction> InvolvedFactions => worldObject?.Faction is { } faction ? [faction] : [];

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        if (quest.State != QuestState.Ongoing || string.IsNullOrEmpty(inSignal) || signal.tag != inSignal)
            return;

        if (HasTargetTag)
            return;

        if (worldObject is not { Spawned: true }
            || worldObject.GetComponent<CategoryTradeRequestComp>() is not { ActiveRequest: false } request)
        {
            quest.End(QuestEndOutcome.Unknown);
            return;
        }

        request.InitTradeRequest(
            requestedCategoryDef: requestedCategoryDef,
            requestedCount: requestedCount,
            requestedDuration: requestDuration,
            allowInsectMeat: requestAllowInsectMeat,
            allowHumanlikeMeat: requestAllowHumanlikeMeat);

        QuestUtility.AddQuestTag(worldObject, targetTag);
    }

    public override void Cleanup()
    {
        if (HasTargetTag && OrderExpiryTick > Find.TickManager.TicksGame)
        {
            worldObject.GetComponent<CategoryTradeRequestComp>()?.Disable();
        }
        RemoveTargetTag();
        inSignal = null;
        requestedCategoryDef = null;
        requestedCount = 0;
        requestDuration = 0;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref targetTag, nameof(targetTag));
    }

    private void RemoveTargetTag()
    {
        if (HasTargetTag)
        {
            worldObject.questTags.RemoveAll(tag => tag == targetTag);
        }
    }
}

public class QuestPart_RequirementsToAcceptUrbanConstruction : QuestPart_RequirementsToAccept
{
    public WorldObject settlement;

    public override AcceptanceReport CanAccept()
    {
        if (settlement is not { Spawned: true } || settlement.GetComponent<CategoryTradeRequestComp>() is not { } request)
        {
            string questName = quest?.name;
            string questIdentifier = string.IsNullOrWhiteSpace(questName)
                ? quest?.root?.defName ?? OARK_QuestScriptDefOf.OA_UrbanConstruction.defName
                : questName;
            return new AcceptanceReport("OARK_QuestUnavailable".Translate(questIdentifier));
        }
        if (request.ActiveRequest)
        {
            return new AcceptanceReport("OARK_UrbanConstructionRequestBusy".Translate());
        }
        return true;
    }

    public override void Cleanup()
    {
        base.Cleanup();
        settlement = null;
        quest.RemovePart(this);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref settlement, nameof(settlement));
    }
}
