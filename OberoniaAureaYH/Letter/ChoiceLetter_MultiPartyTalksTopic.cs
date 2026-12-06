using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;
using Verse.Grammar;

namespace OberoniaAurea;

public class ChoiceLetter_MultiPartyTalksTopic : ChoiceLetter
{
    public WorldObject_MultiPartyTalks talksSite;
    private float topicNegotiationAbility = 1f;
    private bool isSeriousTopic;
    private List<Faction> topicFactions;

    private bool CanResolve => talksSite is { CanAttend: true, IsWorking: true, AssociatedFixedCaravan: not null }
                               && !ArchivedOnly;

    public override bool CanDismissWithRightClick => false;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref talksSite, nameof(talksSite));
        Scribe_Values.Look(ref topicNegotiationAbility, nameof(topicNegotiationAbility), 1f);
        Scribe_Values.Look(ref isSeriousTopic, nameof(isSeriousTopic), defaultValue: false);
        Scribe_Collections.Look(ref topicFactions, nameof(topicFactions), LookMode.Reference);
    }

    public void InitMultiPartyTalksLetter(WorldObject_MultiPartyTalks talksSite, float topicNegotiationAbility, bool isSeriousTopic, IEnumerable<Faction> factions)
    {
        this.talksSite = talksSite;
        this.topicNegotiationAbility = topicNegotiationAbility;
        this.isSeriousTopic = isSeriousTopic;
        topicFactions ??= [];
        topicFactions.AddRange(factions);
        this.Text = TopicInfoText();
    }

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (!CanResolve)
            {
                yield return Option_Close;
                yield break;
            }

            yield return Option_DeepStatement;
            yield return Option_ShallowStatement;
            yield return Option_Ignore;

            yield return Option_Postpone;
        }
    }

    private DiaOption Option_DeepStatement => new("OARK_MultiPartyTalksTopic_DeepStatement".Translate())
    {
        action = () => ResolveTopic(() => Statement(isDeepStatement: true)),
        resolveTree = true
    };

    private DiaOption Option_ShallowStatement => new("OARK_MultiPartyTalksTopic_ShallowStatement".Translate())
    {
        action = () => ResolveTopic(() => Statement(isDeepStatement: false)),
        resolveTree = true
    };

    private DiaOption Option_Ignore => new("OARK_MultiPartyTalksTopic_Ingore".Translate())
    {
        action = () => ResolveTopic(Ignore),
        resolveTree = true
    };

    private void ResolveTopic(Action action)
    {
        if (!CanResolve)
            return;

        try
        {
            action();
        }
        catch (Exception ex)
        {
            Log.Error($"[OARK] 多方会谈议题结算失败：\n{ex}");
        }
        finally
        {
            talksSite?.OnTopicSettled();
            Find.LetterStack.RemoveLetter(this);
        }
    }

    public override void Removed()
    {
        base.Removed();
        talksSite = null;
        topicFactions = null;
    }

    private bool IsSuccessfulTopic()
    {
        float usedBaseline = talksSite.ApplyPlayerLeaderBonus(topicNegotiationAbility);
        float pawnNegotiationAbility = OAFrame_PawnUtility.GetMaxStatOfPawns(
            pawns: talksSite.AssociatedFixedCaravan.PawnsListForReading,
            statDef: StatDefOf.NegotiationAbility);
        InteractionOutcome outcome = DiplomacyUtility.DetermineOutcomeCommon(usedBaseline, pawnNegotiationAbility);
        return outcome >= InteractionOutcome.Neutral;
    }

    private void Ignore()
    {
        StringBuilder textBuilder = new(256);
        if (talksSite?.AssociatedFixedCaravan is not null)
        {
            (Pawn negotiator, _) = OAFrame_PawnUtility.GetMaxStatPawn(talksSite.AssociatedFixedCaravan.PawnsListForReading, StatDefOf.NegotiationAbility);

            if (negotiator?.needs?.mood is not null)
            {
                negotiator.needs.mood.thoughts.memories.TryGainMemory(OARK_ThoughtDefOf.OARK_TravelAtPublicCost);
                textBuilder.AppendLine("OARK_MultiPartyTalksTopic_IngoreOutcome".Translate(negotiator.Named(KeyLibrary_NamedArgument.PAWN)));
            }
        }

        Dialog_NodeTreeWithFactionInfo confirmNodeTree = OAFrame_DiaUtility.DefaultConfirmDiaNodeTreeWithFactionInfo(textBuilder.ToString(), talksSite?.Faction);
        Find.WindowStack.Add(confirmNodeTree);

        textBuilder.Insert(0, "\n");
        textBuilder.Insert(0, this.Text);
        this.Text = textBuilder.ToTaggedString();

        if (Rand.Chance(0.6f))
        {
            ExtraTopicEvent(isDeepStatement: false, isSuccessful: false, easterEggAvailable: true);
        }
    }

    private void Statement(bool isDeepStatement)
    {
        TopicRewardData rewardData = new();
        bool isSuccessful = IsSuccessfulTopic();
        if (isDeepStatement)
        {
            rewardData.NegotiatorXP = 2000;
            rewardData.IntelligenceDraftCount = 25 + Mathf.Min(75, Mathf.CeilToInt(talksSite.BaselineNegotiationAbility / 0.1f) * (isSeriousTopic ? 2 : 1));

            if (isSuccessful)
            {
                rewardData.BaselineAdjust = -Rand.Range(0.05f, 0.1f);
                rewardData.AssistPoints = isSeriousTopic ? 10 : 5;
                rewardData.RoyalFavor = isSeriousTopic ? 5 : 2;

                rewardData.OrganizerGoodwill = 10;
                rewardData.TopicFactionsGoodwill = 10;
                rewardData.OtherFactionsGoodwill = Rand.Bool ? 0 : 5;
            }
            else
            {
                rewardData.BaselineAdjust = 0.05f;
                rewardData.OrganizerGoodwill = -10;
                rewardData.TopicFactionsGoodwill = -10;
                rewardData.OtherFactionsGoodwill = Rand.Bool ? 0 : -5;
            }
        }
        else
        {
            rewardData.NegotiatorXP = 1000;
            rewardData.IntelligenceDraftCount = 10 + Mathf.Min(75, Mathf.CeilToInt(talksSite.BaselineNegotiationAbility / 0.15f) * (isSeriousTopic ? 2 : 1));

            if (isSuccessful)
            {
                rewardData.BaselineAdjust = -0.05f;

                rewardData.OrganizerGoodwill = 5;
                rewardData.TopicFactionsGoodwill = 5;
            }
            else
            {
                rewardData.TopicFactionsGoodwill = -5;
            }
        }

        ApplyCommonReward(ref rewardData);

        StringBuilder textBuilder = new(256);
        textBuilder.AppendLine(RewardDataText(rewardData, isSuccessful));

        Dialog_NodeTreeWithFactionInfo confirmNodeTree = OAFrame_DiaUtility.DefaultConfirmDiaNodeTreeWithFactionInfo(textBuilder.ToString(), talksSite?.Faction);
        Find.WindowStack.Add(confirmNodeTree);

        textBuilder.Insert(0, "\n");
        textBuilder.Insert(0, this.Text);
        this.Text = textBuilder.ToTaggedString();

        if (Rand.Chance(0.4f))
        {
            ExtraTopicEvent(isDeepStatement, isSuccessful, easterEggAvailable: false);
        }
    }

    private void ExtraTopicEvent(bool isDeepStatement, bool isSuccessful, bool easterEggAvailable)
    {
        MultiPartyTalksTopicEventDef.EventType eventType = MultiPartyTalksTopicEventDef.EventType.None;
        eventType |= (isDeepStatement ? MultiPartyTalksTopicEventDef.EventType.Serious : MultiPartyTalksTopicEventDef.EventType.Normal);
        if (easterEggAvailable)
            eventType |= MultiPartyTalksTopicEventDef.EventType.EasterEgg;

        (Pawn negotiator, _) = OAFrame_PawnUtility.GetMaxStatPawn(talksSite.AssociatedFixedCaravan.PawnsListForReading, StatDefOf.NegotiationAbility);

        MultiPartyTalksTopicEventData eventData = new(this.talksSite, this.topicFactions, negotiator);

        MultiPartyTalksTopicEventDef eventDef = DefDatabase<MultiPartyTalksTopicEventDef>.AllDefsListForReading
            .Where(d => MultiPartyTalksUtility.CanTriggerTopicEvent(d, eventType, isSuccessful, eventData))
            .RandomElementWithFallback();

        if (eventDef is null)
            return;

        eventDef.Worker.TryTriggerEvent(eventData);
    }

    private void ApplyCommonReward(ref TopicRewardData rewardData)
    {
        Faction ofPlayer = Faction.OfPlayer;
        Faction organizer = talksSite.Faction;

        if (rewardData.BaselineAdjust != 0f)
        {
            float previousBaseline = talksSite.BaselineNegotiationAbility;
            talksSite.AdjustBaselineNegotiationAbility(rewardData.BaselineAdjust);
            rewardData.BaselineAdjust = talksSite.BaselineNegotiationAbility - previousBaseline;
        }

        if (rewardData.AssistPoints != 0)
        {
            OAInteractHandler handler = OAInteractHandler.Instance;
            int previousPoints = handler.AssistPoints;
            handler.AdjustAssistPoints(rewardData.AssistPoints);
            rewardData.AssistPoints = handler.AssistPoints - previousPoints;
        }

        if (rewardData.OrganizerGoodwill != 0)
        {
            ofPlayer.TryAffectGoodwillWith(other: organizer,
                                           goodwillChange: rewardData.OrganizerGoodwill,
                                           reason: OARK_HistoryEventDefOf.OARK_DiplomacyInteraction,
                                           lookTarget: talksSite);
        }

        if (rewardData.TopicFactionsGoodwill != 0)
        {
            foreach (Faction f in topicFactions)
            {
                if (f != organizer)
                {
                    ofPlayer.TryAffectGoodwillWith(other: f,
                                                   goodwillChange: rewardData.TopicFactionsGoodwill,
                                                   reason: OARK_HistoryEventDefOf.OARK_DiplomacyInteraction,
                                                   lookTarget: talksSite);
                }
            }
        }

        if (rewardData.OtherFactionsGoodwill != 0)
        {
            bool hasOtherFactions = false;
            foreach (Faction f in talksSite.ParticipantFactions)
            {
                if (f == organizer || topicFactions.Contains(f))
                    continue;

                ofPlayer.TryAffectGoodwillWith(other: f,
                                               goodwillChange: rewardData.OtherFactionsGoodwill,
                                               reason: OARK_HistoryEventDefOf.OARK_DiplomacyInteraction,
                                               lookTarget: talksSite);
                hasOtherFactions = true;
            }
            if (!hasOtherFactions)
                rewardData.OtherFactionsGoodwill = 0;
        }

        if (!topicFactions.Any(f => f != organizer))
            rewardData.TopicFactionsGoodwill = 0;

        FixedCaravan fixedCaravan = talksSite.AssociatedFixedCaravan;
        if (fixedCaravan is null)
            return;

        if (rewardData.IntelligenceDraftCount > 0)
        {
            List<Thing> gifts = OAFrame_ThingUtility.GenerateThingListSplitByStack(OARK_ThingDefOf.OARK_IntelligenceDraft, rewardData.IntelligenceDraftCount);
            OAFrame_FixedCaravanUtility.GiveThings(fixedCaravan, gifts);
        }

        (Pawn negotiator, _) = OAFrame_PawnUtility.GetMaxStatPawn(fixedCaravan.PawnsListForReading, StatDefOf.NegotiationAbility);

        if (negotiator?.royalty is not null && organizer.def.HasRoyalTitles)
        {
            if (rewardData.RoyalFavor != 0)
                negotiator.royalty.GainFavor(organizer, rewardData.RoyalFavor);
        }
        else
        {
            rewardData.RoyalFavor = 0;
        }

        if (negotiator?.skills is not null)
            negotiator.skills.Learn(SkillDefOf.Social, rewardData.NegotiatorXP);
        else
            rewardData.NegotiatorXP = 0;
    }

    private string RewardDataText(TopicRewardData rewardData, bool successful)
    {
        GrammarRequest grammarRequest = new();
        grammarRequest.Includes.Add(OARK_RulePackDef.OARK_MultiPartyTalks_TopicOutcome);

        grammarRequest.Rules.AddRange(GrammarUtility.RulesForFaction(KeyLibrary_NamedArgument.FACTION, talksSite.Faction));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.BaselineAdjust), OAFrame_TextUtility.ColoredPercentString(rewardData.BaselineAdjust, includeSign: true, reverse: true)));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.AssistPoints), OAFrame_TextUtility.ColoredIntString(rewardData.AssistPoints, includeSign: true)));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.RoyalFavor), OAFrame_TextUtility.ColoredIntString(rewardData.RoyalFavor, includeSign: true)));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.IntelligenceDraftCount), rewardData.IntelligenceDraftCount.ToString()));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.OrganizerGoodwill), OAFrame_TextUtility.ColoredIntString(rewardData.OrganizerGoodwill, includeSign: true)));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.TopicFactionsGoodwill), OAFrame_TextUtility.ColoredIntString(rewardData.TopicFactionsGoodwill, includeSign: true)));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.OtherFactionsGoodwill), OAFrame_TextUtility.ColoredIntString(rewardData.OtherFactionsGoodwill, includeSign: true)));
        grammarRequest.Rules.Add(new Rule_String(KeyLibrary_NamedArgument.TopicFactionsName,
            string.Join(", ", topicFactions.Where(f => f != talksSite.Faction).Select(f => f.NameColored))));
        grammarRequest.Rules.Add(new Rule_String(nameof(rewardData.NegotiatorXP), rewardData.NegotiatorXP.ToString()));

        grammarRequest.Constants.Add(nameof(rewardData.BaselineAdjust), rewardData.BaselineAdjust.ToString("0.###"));
        grammarRequest.Constants.Add(nameof(rewardData.AssistPoints), rewardData.AssistPoints.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.RoyalFavor), rewardData.RoyalFavor.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.IntelligenceDraftCount), rewardData.IntelligenceDraftCount.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.OrganizerGoodwill), rewardData.OrganizerGoodwill.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.TopicFactionsGoodwill), rewardData.TopicFactionsGoodwill.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.OtherFactionsGoodwill), rewardData.OtherFactionsGoodwill.ToString());
        grammarRequest.Constants.Add(nameof(rewardData.NegotiatorXP), rewardData.NegotiatorXP.ToString());
        grammarRequest.Constants.Add(nameof(successful), successful.ToString());

        return GrammarResolver.Resolve("r_text", grammarRequest);
    }

    private string TopicInfoText()
    {
        GrammarRequest grammarRequest = new();
        grammarRequest.Includes.Add(OARK_RulePackDef.OARK_MultiPartyTalks_TopicInfo);

        grammarRequest.Rules.Add(new Rule_String(KeyLibrary_NamedArgument.TopicFactionsName, string.Join(", ", topicFactions.Select(f => f.NameColored))));

        grammarRequest.Constants.Add("isFirstTopic", (talksSite.TriggeredTopics == 1).ToString());
        grammarRequest.Constants.Add("isLastTopic", (talksSite.TriggeredTopics >= talksSite.TotalTopics).ToString());
        grammarRequest.Constants.Add(nameof(isSeriousTopic), isSeriousTopic.ToString());

        return GrammarResolver.Resolve("r_text", grammarRequest);
    }

    private struct TopicRewardData
    {
        public float BaselineAdjust { get; set; }
        public int AssistPoints { get; set; }
        public int RoyalFavor { get; set; }
        public int IntelligenceDraftCount { get; set; }
        public int OrganizerGoodwill { get; set; }
        public int TopicFactionsGoodwill { get; set; }
        public int OtherFactionsGoodwill { get; set; }
        public int NegotiatorXP { get; set; }
    }
}
