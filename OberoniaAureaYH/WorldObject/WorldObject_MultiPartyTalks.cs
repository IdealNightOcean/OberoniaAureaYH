using OberoniaAurea_Frame;
using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;

namespace OberoniaAurea;

public class WorldObject_MultiPartyTalks : WorldObject_InteractWithFixedCaravanBase
{
    public int TotalTopics => Mathf.Max(0, participantFactions.Count - 1);
    private int triggeredTopics;
    public int TriggeredTopics => triggeredTopics;
    private int settledTopics;
    private bool completed;

    public bool CanAttend => Spawned && Faction is not null && !completed;

    private float baselineNegotiationAbility = 0.75f;
    private float testPawnNegotiationAbility = 1f;

    public float BaselineNegotiationAbility => baselineNegotiationAbility;
    private string OutcomePropExplanation { get; set; } = string.Empty;

    public override int TicksNeeded => 2500;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref triggeredTopics, nameof(triggeredTopics), 0);
        Scribe_Values.Look(ref settledTopics, nameof(settledTopics), 0);
        Scribe_Values.Look(ref baselineNegotiationAbility, nameof(baselineNegotiationAbility), 0.75f);
        Scribe_Values.Look(ref completed, nameof(completed), false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            if (Faction is not null && !participantFactions.Any(f => f == Faction))
            {
                InitializeParticipants();
            }
            else
            {
                SetBaselineNegotiationAbility(baselineNegotiationAbility);
            }
        }
    }

    public void AdjustBaselineNegotiationAbility(float change) => SetBaselineNegotiationAbility(baselineNegotiationAbility + change);

    public void SetBaselineNegotiationAbility(float newbaseline)
    {
        baselineNegotiationAbility = float.IsFinite(newbaseline) ? Mathf.Max(DiplomacyUtility.MinimumBaseline, newbaseline) : 0.75f;
        RefreshOutcomePropsExplanation();
    }

    public void OnTopicSettled()
    {
        settledTopics = Mathf.Min(settledTopics + 1, triggeredTopics);
        if (settledTopics >= TotalTopics)
            ticksRemaining = 0;
    }

    public override void PostAdd()
    {
        base.PostAdd();
        InitializeParticipants();
    }

    private void InitializeParticipants()
    {
        if (Faction is not null && !participantFactions.Contains(Faction))
            participantFactions.Add(Faction);

        float initBaseline = MultiPartyTalksUtility.CalculateBaselineNegotiationAbility(participantFactions, resultOnly: true, out _);
        SetBaselineNegotiationAbility(initBaseline);
    }

    public override string GetInspectString()
    {
        StringBuilder sb = new(64);
        sb.AppendLine(base.GetInspectString());
        sb.AppendLine("OARK_MultiPartyTalks_Topics".Translate(TotalTopics.Named("TotalTopics"), triggeredTopics.Named("TriggeredTopics"), settledTopics.Named("SettledTopics")));
        sb.Append("OARK_MultiPartyTalks_Baseline".Translate(baselineNegotiationAbility.ToStringPercent("0.##").Named(KeyLibrary_NamedArgument.Value)));

        if (OAFrame_GamePlayUtility.GodMode)
        {
            sb.AppendLine();
            sb.AppendLine("————————");
            sb.AppendLine("DEV: ");
            sb.AppendLine($"测试谈判能力：{testPawnNegotiationAbility.ToStringPercent()}");
            if (!String.IsNullOrEmpty(OutcomePropExplanation))
            {
                sb.Append(OutcomePropExplanation);
            }
        }
        return sb.ToString();
    }

    public override bool StartWork(Caravan caravan)
    {
        if (!CanAttend)
            return false;

        Pawn pawn = BestCaravanPawnUtility.FindBestDiplomat(caravan);
        if (pawn is null)
        {
            Messages.Message("OAFrame_MessageNoDiplomat".Translate(), caravan, MessageTypeDefOf.NegativeEvent, historical: false);
            return false;
        }

        if (base.StartWork(caravan))
        {
            RefreshOutcomePropsExplanation();
            return true;
        }

        return false;
    }

    protected override void TickInterval(int delta)
    {
        if (completed)
        {
            Destroy();
            return;
        }

        if (isWorking && associatedFixedCaravan is not { Destroyed: false })
            EndWork(interrupt: true, convertToCaravan: false);

        base.TickInterval(delta);
        if (completed && !Destroyed)
            Destroy();
    }

    protected override void WorkTickInterval(int delta)
    {
        if ((ticksRemaining -= delta) > 0)
            return;

        int pendingTopics = 0;
        List<Letter> letters = Find.LetterStack.LettersListForReading;
        for (int i = letters.Count - 1; i >= 0; i--)
        {
            if (letters[i] is not ChoiceLetter_MultiPartyTalksTopic topic || topic.talksSite != this)
                continue;

            if (topic.TimeoutPassed)
                Find.LetterStack.RemoveLetter(topic);
            else
                pendingTopics++;
        }
        // Expired or missing letters still count toward completion.
        settledTopics = Mathf.Max(settledTopics, triggeredTopics - pendingTopics);
        if (settledTopics >= TotalTopics)
        {
            EndWork();
            return;
        }

        ticksRemaining = TicksNeeded;
        if (triggeredTopics < TotalTopics)
            TriggerTopics();
    }

    protected override void InterruptWork() { }

    protected override void FinishWork()
    {
        if (completed)
            return;

        completed = true;
        try
        {
            (Pawn negotiator, float pawnNegotiationAbility) = OAFrame_PawnUtility.GetMaxStatPawn(associatedFixedCaravan.PawnsListForReading, StatDefOf.NegotiationAbility);
            if (negotiator is null)
                pawnNegotiationAbility = Rand.Range(0.8f, 1.2f);

            InteractionOutcome outcomeType = DiplomacyUtility.DetermineOutcomeCommon(ApplyPlayerLeaderBonus(baselineNegotiationAbility), pawnNegotiationAbility);
            DiplomacyUtility.TryApplyDiplomacyEffect("应用多方会谈结果", () => ApplyOutcome(outcomeType, associatedFixedCaravan, negotiator));
            QuestUtility.SendQuestTargetSignals(questTags, "Resolved", this.Named(KeyLibrary_NamedArgument.SUBJECT));
        }
        catch (Exception ex)
        {
            Log.Error($"[OARK] 多方会谈结算失败：\n{ex}");
            try
            {
                if (AssociatedQuest is { Historical: false } quest)
                    quest.End(QuestEndOutcome.Fail, sendLetter: true);
            }
            catch (Exception endException)
            {
                Log.Error($"[OARK] 无法结束多方会谈任务：\n{endException}");
            }
        }
    }

    public override void Destroy()
    {
        base.Destroy();
        List<Letter> letters = Find.LetterStack?.LettersListForReading;
        if (letters is null)
            return;

        for (int i = letters.Count - 1; i >= 0; i--)
        {
            if (letters[i] is ChoiceLetter_MultiPartyTalksTopic topic && topic.talksSite == this)
                Find.LetterStack.RemoveLetter(topic);
        }
    }

    public override void PostConvertToCaravan(Caravan caravan)
    {
        base.PostConvertToCaravan(caravan);
        RefreshOutcomePropsExplanation();
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo gizmo in base.GetGizmos())
            yield return gizmo;

        if (!DebugSettings.ShowDevGizmos)
            yield break;

        yield return new Command_Action
        {
            defaultLabel = "baseline +10%",
            action = () => AdjustBaselineNegotiationAbility(0.1f)
        };
        yield return new Command_Action
        {
            defaultLabel = "baseline -10%",
            action = () => AdjustBaselineNegotiationAbility(-0.1f)
        };
        yield return new Command_Action
        {
            defaultLabel = "testAbility +10%",
            action = () =>
            {
                testPawnNegotiationAbility += 0.1f;
                RefreshOutcomePropsExplanation();
            }
        };
        yield return new Command_Action
        {
            defaultLabel = "testAbility -10%",
            action = () =>
            {
                testPawnNegotiationAbility -= 0.1f;
                RefreshOutcomePropsExplanation();
            }
        };
        yield return new Command_Action
        {
            defaultLabel = "trigger topic",
            action = TriggerTopics
        };
        yield return new Command_Action
        {
            defaultLabel = "settle topic",
            action = OnTopicSettled
        };
    }

    internal float ApplyPlayerLeaderBonus(float baseline)
    {
        Pawn leader = Faction.OfPlayer?.leader;
        return leader is not null && associatedFixedCaravan?.PawnsListForReading.Contains(leader) == true
            ? baseline * 0.95f
            : baseline;
    }

    private void RefreshOutcomePropsExplanation()
    {
        StringBuilder textBuilder = new(64);
        float usedBaseline = baselineNegotiationAbility;

        textBuilder.AppendLine($"测试概率分布：根据 {nameof(testPawnNegotiationAbility)} 计算");
        textBuilder.Append(DiplomacyUtility.OutcomeProbabilityInfo(usedBaseline, testPawnNegotiationAbility));

        if (associatedFixedCaravan is not null)
        {
            float pawnNegotiationAbility = OAFrame_PawnUtility.GetMaxStatOfPawns(associatedFixedCaravan.PawnsListForReading, StatDefOf.NegotiationAbility);
            textBuilder.AppendLine();
            textBuilder.AppendLine("远行队实际概率分布：");
            textBuilder.Append(DiplomacyUtility.OutcomeProbabilityInfo(ApplyPlayerLeaderBonus(usedBaseline), pawnNegotiationAbility));
        }

        OutcomePropExplanation = textBuilder.ToString();
    }

    private void TriggerTopics()
    {
        if (!CanAttend || !isWorking || triggeredTopics >= TotalTopics)
            return;

        triggeredTopics++;

        bool seriousTopic = Rand.Chance(0.3f);
        float topicNegotiationAbility = seriousTopic ? Rand.Range(1.15f, 1.35f) : Rand.Range(0.75f, 1f);
        List<Faction> topicFactions = participantFactions.TakeRandomElements(2).ToList();

        ChoiceLetter_MultiPartyTalksTopic letter = (ChoiceLetter_MultiPartyTalksTopic)LetterMaker.MakeLetter(
            label: "OARK_MultiPartyTalks_NewTopic".Translate(),
            text: string.Empty,
            def: OARK_LetterDefOf.OARK_MultiPartyTalksTopic,
            relatedFaction: this.Faction,
            quest: this.AssociatedQuest);
        letter.InitMultiPartyTalksLetter(this, topicNegotiationAbility, seriousTopic, topicFactions);
        letter.StartTimeout(3 * 2500);
        Find.LetterStack.ReceiveLetter(letter);
    }

    private void ApplyOutcome(InteractionOutcome outcomeType, FixedCaravan fixedCaravan, Pawn negotiator)
    {
        DiplomacyRewardData rewardDate = new();
        SetCommonRewardData(rewardDate, outcomeType);

        StringBuilder outcomeBuilder = new(128);
        TaggedString outcomeLabel = $"OARK_InteractionOutcomeLabel_{outcomeType}".Translate();
        outcomeBuilder.AppendLine("OARK_MultiPartyTalks_OutcomeLetterText".Translate(outcomeLabel.Named("OutcomeLabel")));
        Faction ofPlayer = Faction.OfPlayer;
        Faction organizerFaction = this.Faction;

        if (rewardDate.OrganizerFactionGoodwill != 0 && organizerFaction is not null)
        {
            ofPlayer.TryAffectGoodwillWith(
                other: organizerFaction,
                goodwillChange: rewardDate.OrganizerFactionGoodwill,
                canSendMessage: false,
                canSendHostilityLetter: false,
                reason: rewardDate.HistoryEvent);

            outcomeBuilder.AppendLine("OARK_MultiPartyTalks_OrganizerFactionGoodwill".Translate(
                organizerFaction.Named(KeyLibrary_NamedArgument.FACTION),
                OAFrame_TextUtility.ColoredIntNamedArgument(rewardDate.OrganizerFactionGoodwill, KeyLibrary_NamedArgument.Goodwill, includeSign: true)));
        }

        if (rewardDate.OtherFactionGoodwill != 0 && participantFactions.Any(f => f != organizerFaction))
        {
            foreach (Faction faction in participantFactions)
            {
                if (faction == organizerFaction)
                    continue;

                ofPlayer.TryAffectGoodwillWith(
                    other: faction,
                    goodwillChange: rewardDate.OtherFactionGoodwill,
                    canSendMessage: false,
                    canSendHostilityLetter: false,
                    reason: rewardDate.HistoryEvent);
            }
            outcomeBuilder.AppendLine("OARK_MultiPartyTalks_FactionGoodwill".Translate(
                OAFrame_TextUtility.ColoredIntNamedArgument(rewardDate.OtherFactionGoodwill, KeyLibrary_NamedArgument.Goodwill, includeSign: true)));
        }

        if (rewardDate.AssistPoints != 0)
        {
            OAInteractHandler.Instance.AdjustAssistPoints(rewardDate.AssistPoints);
            outcomeBuilder.AppendLine("OARK_MultiPartyTalks_AssistPoints".Translate(
                organizerFaction.Named(KeyLibrary_NamedArgument.FACTION),
                OAFrame_TextUtility.ColoredIntNamedArgument(rewardDate.AssistPoints, KeyLibrary_NamedArgument.Value, includeSign: true)));
        }

        if (outcomeType == InteractionOutcome.CriticalSuccess && organizerFaction is not null && fixedCaravan is { PawnsCount: > 0 })
        {
            DiplomacyUtility.TryApplyDiplomacyEffect("发放多方会谈礼物", () =>
            {
                ThingSetMakerParams parms = default;
                parms.makingFaction = organizerFaction;
                parms.techLevel = organizerFaction.def.techLevel;
                parms.maxTotalMass = 20f;
                parms.totalMarketValueRange = new FloatRange(500f, 1200f);
                parms.tile = Tile;
                rewardDate.Gifts.AddRange(ThingSetMakerDefOf.Reward_ItemsStandard.root.Generate(parms));
                if (rewardDate.Gifts.NullOrEmpty())
                    return;

                OAFrame_FixedCaravanUtility.GiveThings(fixedCaravan, rewardDate.Gifts);
                outcomeBuilder.AppendLine("OARK_MultiPartyTalks_Gifts".Translate(GenLabel.ThingsLabel(rewardDate.Gifts).Named("Gifts")));
            });
        }
        if (negotiator is not null)
        {
            if (rewardDate.RoyalFavor != 0 && organizerFaction?.def?.HasRoyalTitles == true && negotiator.royalty is not null)
            {
                DiplomacyUtility.TryApplyDiplomacyEffect("发放多方会谈帝国贡献", () =>
                {
                    negotiator.royalty.GainFavor(organizerFaction, rewardDate.RoyalFavor);
                    outcomeBuilder.AppendLine("PeaceTalksRoyalFavorGain".Translate(negotiator.LabelShort, rewardDate.RoyalFavor.ToString(), organizerFaction.Named(KeyLibrary_NamedArgument.FACTION), negotiator.Named(KeyLibrary_NamedArgument.PAWN)));
                });
            }

            if (negotiator.skills is not null)
            {
                DiplomacyUtility.TryApplyDiplomacyEffect("发放多方会谈经验", () =>
                {
                    negotiator.skills.Learn(SkillDefOf.Social, 6000f);
                    outcomeBuilder.AppendLine("PeaceTalksSocialXPGain".Translate(negotiator.LabelShort, 6000f.ToString("F0"), negotiator.Named(KeyLibrary_NamedArgument.PAWN)));
                });
            }
        }

        if (outcomeType == InteractionOutcome.CriticalFailure)
        {
            List<Faction> targetFactions = participantFactions.Where(f => f != organizerFaction && !f.HostileTo(ofPlayer) && !f.def.permanentEnemy).TakeRandomElements(2).ToList();
            if (!targetFactions.NullOrEmpty())
            {
                foreach (Faction f in targetFactions)
                {
                    int goodwillToMakeHostile = ofPlayer.GoodwillToMakeHostile(f) - 10;
                    ofPlayer.TryAffectGoodwillWith(
                        other: f,
                        goodwillChange: goodwillToMakeHostile,
                        canSendMessage: false,
                        canSendHostilityLetter: false,
                        reason: rewardDate.HistoryEvent);
                }
                string factionNames = string.Join(", ", targetFactions.Select(f => f.NameColored));
                outcomeBuilder.AppendLine("OARK_MultiPartyTalks_BecomeHostile".Translate(factionNames.Named(KeyLibrary_NamedArgument.FactionNames)));
            }
        }
        if (outcomeType == InteractionOutcome.CriticalSuccess)
        {
            List<Faction> targetFactions = participantFactions.Where(f => f != organizerFaction && f.HostileTo(ofPlayer) && !f.def.permanentEnemy).TakeRandomElements(2).ToList();
            if (!targetFactions.NullOrEmpty())
            {
                foreach (Faction f in targetFactions)
                {
                    int goodwillToMakeNonHostile = Mathf.Max(0, -ofPlayer.GoodwillWith(f)) + 15;
                    ofPlayer.TryAffectGoodwillWith(
                        other: f,
                        goodwillChange: goodwillToMakeNonHostile,
                        canSendMessage: false,
                        canSendHostilityLetter: false,
                        reason: rewardDate.HistoryEvent);
                }
                string factionNames = string.Join(", ", targetFactions.Select(f => f.NameColored));
                outcomeBuilder.AppendLine("OARK_MultiPartyTalks_BecomeNonHostile".Translate(factionNames.Named(KeyLibrary_NamedArgument.FactionNames)));
            }
        }

        Find.LetterStack.ReceiveLetter(
            label: "OARK_MultiPartyTalks_OutcomeLetterLabel".Translate(outcomeLabel.Named("OutcomeLabel")),
            text: outcomeBuilder.ToTaggedString(),
            textLetterDef: rewardDate.LetterDef,
            lookTargets: fixedCaravan,
            relatedFaction: organizerFaction);
    }

    private void SetCommonRewardData(DiplomacyRewardData rewardDate, InteractionOutcome outcomeType)
    {
        switch (outcomeType)
        {
            case InteractionOutcome.CriticalFailure:
                {
                    rewardDate.LetterDef = LetterDefOf.NegativeEvent;
                    rewardDate.HistoryEvent = HistoryEventDefOf.PeaceTalksDisaster;
                    rewardDate.OrganizerFactionGoodwill = -50;
                    rewardDate.OtherFactionGoodwill = -40;
                    break;
                }
            case InteractionOutcome.Failure:
                {
                    rewardDate.LetterDef = LetterDefOf.NegativeEvent;
                    rewardDate.HistoryEvent = HistoryEventDefOf.PeaceTalksBackfire;
                    rewardDate.OrganizerFactionGoodwill = -20;
                    rewardDate.OtherFactionGoodwill = -20;
                    break;
                }
            case InteractionOutcome.Neutral:
                {
                    rewardDate.LetterDef = LetterDefOf.NeutralEvent;
                    rewardDate.HistoryEvent = OARK_HistoryEventDefOf.OARK_PeaceTalksNormal;
                    rewardDate.OrganizerFactionGoodwill = 5;
                    rewardDate.OtherFactionGoodwill = 5;
                    break;
                }
            case InteractionOutcome.Success:
                {
                    rewardDate.LetterDef = LetterDefOf.PositiveEvent;
                    rewardDate.HistoryEvent = HistoryEventDefOf.PeaceTalksSuccess;
                    rewardDate.OrganizerFactionGoodwill = 30;
                    rewardDate.OtherFactionGoodwill = 20;
                    rewardDate.AssistPoints = Mathf.CeilToInt(baselineNegotiationAbility / 0.16f);
                    rewardDate.RoyalFavor = Mathf.CeilToInt(baselineNegotiationAbility / 0.4f);
                    break;
                }
            case InteractionOutcome.CriticalSuccess:
                {
                    rewardDate.LetterDef = LetterDefOf.PositiveEvent;
                    rewardDate.HistoryEvent = HistoryEventDefOf.PeaceTalksTriumph;
                    rewardDate.OrganizerFactionGoodwill = 60;
                    rewardDate.OtherFactionGoodwill = 40;
                    rewardDate.AssistPoints = Mathf.CeilToInt(baselineNegotiationAbility / 0.08f);
                    rewardDate.RoyalFavor = Mathf.CeilToInt(baselineNegotiationAbility / 0.2f);
                    break;
                }
            default:
                {
                    rewardDate.LetterDef = LetterDefOf.NeutralEvent;
                    rewardDate.HistoryEvent = OARK_HistoryEventDefOf.OARK_PeaceTalksNormal;
                    break;
                }
        }
    }

}
