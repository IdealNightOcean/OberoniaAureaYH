using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.QuestGen;
using System;
using System.Linq;
using System.Text;
using Verse;
using Verse.Grammar;

namespace OberoniaAurea;

public static class ScienceDepartmentDialogUtility
{
    public delegate void GrammarRequestAction(ref GrammarRequest request);

    public static Action<DiaNode, FactionDialogCache> ExtendMainNode;
    public static GrammarRequestAction SalutationRequestProcesser;
    public static GrammarRequestAction ProgressRequestProcesser;

    private static int mapGravlitePanelCount = -1;
    private static int totalGTAP = -1;

    public static void ClearStaticCache()
    {
        ExtendMainNode = null;
        SalutationRequestProcesser = null;
        ProgressRequestProcesser = null;
        mapGravlitePanelCount = -1;
        totalGTAP = -1;
    }

    /// <summary>
    /// 科学部交互
    /// </summary>
    public static DiaOption AccessScienceDepartment(Pawn negotiator, Faction faction)
    {
        TaggedString taggedString = "OARK_AccessScienceDepartment".Translate();
        DiaOption diaOption = new(taggedString);
        if (!ModsConfig.OdysseyActive)
        {
            diaOption.Disable(null);
            return diaOption;
        }

        FactionDialogCache dialogCache = new(negotiator, faction);
        if (dialogCache.PlayerRelationKind != FactionRelationKind.Ally)
        {
            diaOption.Disable("MustBeAlly".Translate());
        }
        else
        {
            diaOption.linkLateBind = () => AccessScienceDepartmentNode(dialogCache);
        }

        return diaOption;
    }

    public static DiaNode AccessScienceDepartmentNode(FactionDialogCache dialogCache)
    {
        DiaNode diaNode;

        ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
        if (!sdInteractHandler.IsInitGravQuestCompleted)
        {
            diaNode = new("OARK_AccessScienceDepartmentInfo_Empty".Translate(dialogCache.Faction.leader).CapitalizeFirst());
            diaNode.options.Add(new DiaOption("GoBack".Translate())
            {
                linkLateBind = FactionDialogMaker.ResetToRoot(dialogCache.Faction, dialogCache.Negotiator)
            });
            return diaNode;
        }


        mapGravlitePanelCount = OAFrame_MapUtility.AmountSendableThing(dialogCache.Map, ThingDefOf.GravlitePanel);
        totalGTAP = ScienceDepartmentInteractHandler.Instance.GravTechAssistPoints;

        diaNode = new(GetScienceDepartmentSalutation());

        diaNode.options.Add(AcquireDataBeacon(dialogCache));

        diaNode.options.Add(DonateGravcore(dialogCache));

        diaNode.options.Add(FactionDialogUtility.DiaOptionWithCooldown(text: "OARK_DonateGravlitePanel".Translate(),
                                                                       key: "DonateGravlitePanel",
                                                                       linkLateBind: () => DonateGravlitePanelNode(dialogCache)));

        if (sdInteractHandler.GravResearchAssistLendPawn is not null)
        {
            diaNode.options.Add(QuestDonateGravlitePanel(dialogCache));
        }

        diaNode.options.Add(SailorAssistance(dialogCache));

        diaNode.options.Add(ExchangeForSDAssistance(dialogCache));

        diaNode.options.Add(new DiaOption("OARK_CovertGTAP".Translate())
        {
            linkLateBind = () => CovertGTAPNode(dialogCache)
        });

        ExtendMainNode?.Invoke(diaNode, dialogCache);

        if (Prefs.DevMode)
        {
            diaNode.options.Add(new DiaOption("(Debug) GravTechPoints +10000")
            {
                action = delegate { ScienceDepartmentInteractHandler.Instance.AddGravTechPoints(10000, byPlayer: false); }
            });
            diaNode.options.Add(new DiaOption("(Debug) GravTechAssistPoints +100")
            {
                action = delegate { ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(100); }
            });
            diaNode.options.Add(new DiaOption("(Debug) GravTechAssistPoints -100")
            {
                action = delegate { ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-100); }
            });
            diaNode.options.Add(new DiaOption("(Debug) Refresh")
            {
                linkLateBind = () => AccessScienceDepartmentNode(dialogCache)
            });
        }

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = FactionDialogMaker.ResetToRoot(dialogCache.Faction, dialogCache.Negotiator)
        });

        return diaNode;
    }

    private static DiaOption AcquireDataBeacon(FactionDialogCache dialogCache)
    {
        int cooldownTicksLeft = ModUtility.CooldownManager.GetCooldownTicksLeft(KeyLibrary_CDRecord.AcquireDataBeacon);

        DiaOption diaOption = new("OARK_AcquireDataBeacon".Translate());
        if (cooldownTicksLeft > 0)
        {
            diaOption.Disable("WaitTime".Translate(cooldownTicksLeft.ToStringTicksToPeriod()));
        }
        else
        {
            diaOption.action = delegate
            {
                Thing beacon = ThingMaker.MakeThing(OARK_ThingDefOf.OARK_GravDataBeacon);
                if (beacon.def.CanHaveFaction)
                {
                    beacon.SetFaction(Faction.OfPlayer);
                }
                Thing beaconMini = MinifyUtility.TryMakeMinified(beacon);
                OAFrame_DropPodUtility.DefaultDropSingleThing(beaconMini, dialogCache.Map, dialogCache.Faction);
                ModUtility.CooldownManager.RegisterRecord(KeyLibrary_CDRecord.AcquireDataBeacon, cdTicks: 120 * 60000, removeWhenExpired: true);
            };
            diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode(text: "OARK_AcquireDataBeaconConfirm".Translate(),
                                                                                   faction: dialogCache.Faction,
                                                                                   negotiator: dialogCache.Negotiator);
        }

        return diaOption;
    }

    private static DiaOption DonateGravcore(FactionDialogCache dialogCache)
    {
        int cooldownTicksLeft = ModUtility.CooldownManager.GetCooldownTicksLeft(KeyLibrary_CDRecord.DonateGravcore);
        int count = dialogCache.Map.listerThings.ThingsOfDef(ThingDefOf.Gravcore).Count;

        DiaOption diaOption = new("OARK_DonateGravcore".Translate());
        if (cooldownTicksLeft > 0)
        {
            diaOption.Disable("WaitTime".Translate(cooldownTicksLeft.ToStringTicksToPeriod()));
        }
        else if (count < 1)
        {
            diaOption.Disable("OAFrame_NeedCountOfThing".Translate(ThingDefOf.Gravcore.LabelCap, 1));
        }
        else
        {
            diaOption.action = delegate
            {
                dialogCache.Map.listerThings.ThingsOfDef(ThingDefOf.Gravcore)?.FirstOrFallback(null)?.SplitOff(1).Destroy();
                ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
                sdInteractHandler.AddGravTechPoints(1000, byPlayer: true);
                sdInteractHandler.AdjustGravTechAssistPoint(150);
                ModUtility.CooldownManager.RegisterRecord(KeyLibrary_CDRecord.DonateGravcore, cdTicks: 10 * 60000, removeWhenExpired: true);
            };
            diaOption.linkLateBind = () => new DiaNode("OARK_DonateGravcoreConfirm".Translate(1000, 150))
            {
                options = { FactionDialogUtility.OKToRoot(dialogCache.Faction, dialogCache.Negotiator) }
            };
        }

        return diaOption;
    }

    private static DiaOption SailorAssistance(FactionDialogCache dialogCache)
    {
        int cooldownTicksLeft = ModUtility.CooldownManager.GetCooldownTicksLeft("SailorAssistance");
        DiaOption diaOption = new("OARK_SailorAssistance".Translate());
        if (cooldownTicksLeft > 0)
        {
            diaOption.Disable("WaitTime".Translate(cooldownTicksLeft.ToStringTicksToPeriod()));
        }
        else if (totalGTAP < 200)
        {
            diaOption.Disable("OARK_GravTechAssistPointsNotEnough".Translate(200));
        }
        else
        {
            diaOption.linkLateBind = delegate
            {
                ScienceDepartmentInteractHandler handler = ScienceDepartmentInteractHandler.Instance;
                TaggedString resultText;
                if (handler.GravTechAssistPoints < 200)
                {
                    resultText = "OARK_GravTechAssistPointsNotEnough".Translate(200);
                }
                else
                {
                    QuestScriptDef scriptDef = OARK_QuestScriptDefOf.OARK_ScienceDepartment_SailorsAssistance;
                    Slate slate = new();
                    slate.Set("map", dialogCache.Map);
                    if (OAFrame_QuestUtility.TryGenerateQuestAndMakeAvailable(out _, scriptDef, slate, target: dialogCache.Map))
                    {
                        handler.AdjustGravTechAssistPoint(-200);
                        resultText = "OARK_SailorAssistanceConfirm".Translate(200);
                    }
                    else
                    {
                        Log.Error($"[OARO] 任务{scriptDef.defName} 生成失败。");
                        resultText = "OARK_QuestGenerationFailed".Translate(scriptDef.defName);
                    }
                }
                return new DiaNode(resultText)
                {
                    options = { FactionDialogUtility.OKToRoot(dialogCache.Faction, dialogCache.Negotiator) }
                };
            };
        }
        return diaOption;
    }

    private static DiaNode DonateGravlitePanelNode(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_DonateGravlitePanelInfo".Translate());

        diaNode.options.Add(DonateOption(20));
        diaNode.options.Add(DonateOption(100));
        diaNode.options.Add(DonateOption(500));

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = () => AccessScienceDepartmentNode(dialogCache)
        });

        return diaNode;

        DiaOption DonateOption(int count)
        {
            int gainGTP = count * 5;
            int gainGTAP = count / 2;
            DiaOption diaOption = new("OARK_DonateGravlitePanelDetail".Translate(count));
            if (mapGravlitePanelCount < count)
            {
                diaOption.Disable(null);
            }
            else
            {
                diaOption.action = delegate
                {
                    TradeUtility.LaunchThingsOfType(ThingDefOf.GravlitePanel, count, dialogCache.Map, null);
                    ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
                    sdInteractHandler.AddGravTechPoints(gainGTP, byPlayer: true);
                    sdInteractHandler.AdjustGravTechAssistPoint(gainGTAP);
                    ModUtility.CooldownManager.RegisterRecord(KeyLibrary_CDRecord.DonateGravlitePanel, cdTicks: 10 * 60000, removeWhenExpired: false);
                };
                diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_DonateGravlitePanelDetailConfirm".Translate(count, gainGTP, gainGTAP),
                                                                                       dialogCache.Faction,
                                                                                       dialogCache.Negotiator);
            }

            return diaOption;
        }
    }

    private static DiaOption QuestDonateGravlitePanel(FactionDialogCache dialogCache)
    {
        Pawn researcher = ScienceDepartmentInteractHandler.Instance.GravResearchAssistLendPawn;
        QuestPart_GravTechAssistWatcher assistWatcher = QuestPart_GravTechAssistWatcher.FindActiveFor(researcher);
        string questDefName = OARK_QuestScriptDefOf.OARK_GravResearchAssistance.defName;
        int cooldownTicksLeft = ModUtility.CooldownManager.GetCooldownTicksLeft(KeyLibrary_CDRecord.QuestGravlitePanel);

        DiaOption diaOption = new("OARK_QuestDonateGravlitePanel".Translate(researcher));
        if (assistWatcher is null)
        {
            diaOption.Disable("OARK_QuestUnavailable".Translate(questDefName));
            return diaOption;
        }
        if (cooldownTicksLeft > 0)
        {
            diaOption.Disable("WaitTime".Translate(cooldownTicksLeft.ToStringTicksToPeriod()));
            return diaOption;
        }

        if (mapGravlitePanelCount < 20)
        {
            diaOption.Disable("OAFrame_NeedCount".Translate(20));
            return diaOption;
        }

        diaOption.linkLateBind = delegate
        {
            ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
            if (sdInteractHandler.GravResearchAssistLendPawn != researcher
                || QuestPart_GravTechAssistWatcher.FindActiveFor(researcher) != assistWatcher)
            {
                string questName = assistWatcher.quest?.name;
                string questIdentifier = string.IsNullOrWhiteSpace(questName) ? questDefName : questName;
                return FactionDialogUtility.FinallyConfirmNode("OARK_QuestUnavailable".Translate(questIdentifier), dialogCache.Faction, dialogCache.Negotiator);
            }
            if (OAFrame_MapUtility.AmountSendableThing(dialogCache.Map, ThingDefOf.GravlitePanel) < 20)
            {
                return FactionDialogUtility.FinallyConfirmNode("OAFrame_NeedCount".Translate(20), dialogCache.Faction, dialogCache.Negotiator);
            }

            TradeUtility.LaunchThingsOfType(ThingDefOf.GravlitePanel, 20, dialogCache.Map, null);
            sdInteractHandler.AddGravTechPoints(500, byPlayer: true);
            sdInteractHandler.AdjustGravTechAssistPoint(50);
            assistWatcher.RecordDonation(researchPoints: 500, grantedAssistPoints: 50);
            ModUtility.CooldownManager.RegisterRecord("QuestGravlitePanel", cdTicks: 5 * 60000, removeWhenExpired: false);
            return FactionDialogUtility.FinallyConfirmNode("OARK_QuestDonateGravlitePanelConfirm".Translate(researcher, 20, 500, 50),
                                                           dialogCache.Faction, dialogCache.Negotiator);
        };
        return diaOption;
    }

    private static DiaNode CovertGTAPNode(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_CovertGTAPInfo".Translate());

        diaNode.options.Add(new DiaOption("OARK_CovertGTAPToAP".Translate())
        {
            linkLateBind = () => CovertGTAPToAP(dialogCache)
        });

        diaNode.options.Add(new DiaOption("OARK_CovertGTAPToSliver".Translate())
        {
            linkLateBind = () => CovertGTAPToSliver(dialogCache)
        });


        diaNode.options.Add(new DiaOption("OARK_ExchangeForTechPrint".Translate())
        {
            linkLateBind = () => ExchangeForTechPrint(dialogCache)
        });

        diaNode.options.Add(FactionDialogUtility.DiaOptionWithCooldown(text: "OARK_ExchangeForSpecialEquipment".Translate(),
                                                                       key: "ExchangeGravEquipment",
                                                                       linkLateBind: () => ExchangeForSpecialEquipmentNode(dialogCache)));

        DiaOption backOpt = new("GoBack".Translate())
        {
            linkLateBind = () => AccessScienceDepartmentNode(dialogCache)
        };
        diaNode.options.Add(backOpt);

        return diaNode;
    }

    private static DiaNode CovertGTAPToAP(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_CovertGTAPToAPInfo".Translate() + "\n\n" + "OARK_GravTechAssistPoints".Translate(totalGTAP));

        CovertOption(10);
        CovertOption(50);
        CovertOption(100);
        CovertOption(200);
        CovertOption(500);
        CovertOption(1000);
        CovertOption(2000);

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = () => CovertGTAPNode(dialogCache)
        });

        return diaNode;

        void CovertOption(int gtap)
        {
            int gainAP = gtap / 10;
            DiaOption diaOption = new("OARK_CovertGTAPToAPDetail".Translate(gtap, gainAP));
            if (totalGTAP < gtap)
            {
                diaOption.Disable(null);
            }
            else
            {
                diaOption.action = delegate
                {
                    OAInteractHandler.Instance.AdjustAssistPoints(gainAP);
                    ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-gtap);
                };
                diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_CovertGTAPToAPConfirm".Translate(gtap, gainAP),
                                                                                       dialogCache.Faction,
                                                                                       dialogCache.Negotiator);
            }

            diaNode.options.Add(diaOption);
        }
    }

    private static DiaNode CovertGTAPToSliver(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_CovertGTAPToSliverInfo".Translate() + "\n\n" + "OARK_GravTechAssistPoints".Translate(totalGTAP));

        CovertOption(10);
        CovertOption(50);
        CovertOption(100);
        CovertOption(200);
        CovertOption(500);
        CovertOption(1000);
        CovertOption(2000);

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = () => CovertGTAPNode(dialogCache)
        });

        return diaNode;

        void CovertOption(int gtap)
        {
            int gainSliver = gtap * 15;
            DiaOption diaOption = new("OARK_CovertGTAPToSliverDetail".Translate(gtap, gainSliver));
            if (totalGTAP < gtap)
            {
                diaOption.Disable(null);
            }
            else
            {
                diaOption.action = delegate
                {
                    OAFrame_DropPodUtility.DefaultDropThingOfDef(ThingDefOf.Silver, gainSliver, dialogCache.Map, dialogCache.Faction);
                    ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-gtap);
                };
                diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_CovertGTAPToSliverConfirm".Translate(gtap, gainSliver),
                                                                                       dialogCache.Faction,
                                                                                       dialogCache.Negotiator);
            }

            diaNode.options.Add(diaOption);
        }
    }

    private static DiaNode ExchangeForTechPrint(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_ExchangeForTechPrintInfo".Translate() + "\n\n" + "OARK_GravTechAssistPoints".Translate(totalGTAP));
        int curGravTechStage = ScienceDepartmentInteractHandler.Instance.CurGravTechStage;

        IOrderedEnumerable<DiaBuyableTechPrintDef> allBuyableTechPrintDefs = DefDatabase<DiaBuyableTechPrintDef>.AllDefsListForReading.OrderBy(d => d.gravTechAssistPoints);
        foreach (DiaBuyableTechPrintDef item in allBuyableTechPrintDefs)
        {
            TechPrintOption(item);
        }

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = () => CovertGTAPNode(dialogCache)
        });
        return diaNode;

        void TechPrintOption(DiaBuyableTechPrintDef dbtpDef)
        {
            ThingDef techPrint = dbtpDef.TechPrintDef;
            int gtapNeeded = dbtpDef.gravTechAssistPoints;

            DiaOption diaOption = new("OARK_ExchangeForTechPrintDetail".Translate(techPrint.label, gtapNeeded));
            if (curGravTechStage < dbtpDef.gravTechStage)
            {
                diaOption.Disable("OARK_GravTechStageNeedAbove".Translate(dbtpDef.gravTechStage - 1));
            }
            else if (totalGTAP < gtapNeeded)
            {
                diaOption.Disable(null);
            }
            else
            {
                diaOption.action = delegate
                {
                    OAFrame_DropPodUtility.DefaultDropSingleThingOfDef(techPrint, dialogCache.Map, dialogCache.Faction);
                    ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-gtapNeeded);
                };
                diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_ExchangeForTechPrintConfirm".Translate(techPrint.LabelCap, gtapNeeded),
                                                                                       dialogCache.Faction,
                                                                                       dialogCache.Negotiator);
            }

            diaNode.options.Add(diaOption);
        }
    }

    private static DiaNode ExchangeForSpecialEquipmentNode(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_ExchangeForSpecialEquipmentInfo".Translate() + "\n\n" + "OARK_GravTechAssistPoints".Translate(totalGTAP));

        if (ModsConfig.BiotechActive)
        {
            EquipmentOption(OARK_RimWorldDefOf.DeathrestCapacitySerum, 100);
            EquipmentOption(ThingDefOf.ArchiteCapsule, 100);
        }

        EquipmentOption(OARK_RimWorldDefOf.SentienceCatalyst, 100);
        EquipmentOption(OARK_RimWorldDefOf.BroadshieldCore, 200);
        EquipmentOption(OARK_RimWorldDefOf.VanometricPowerCell, 300);
        EquipmentOption(ThingDefOf.PsychicAmplifier, 500);

        if (ModsConfig.BiotechActive)
        {
            EquipmentOption(ThingDefOf.Mechlink, 1500);
        }

        diaNode.options.Add(new DiaOption("GoBack".Translate())
        {
            linkLateBind = () => CovertGTAPNode(dialogCache)
        });

        return diaNode;

        void EquipmentOption(ThingDef thingDef, int gtap)
        {
            DiaOption diaOption = new("OARK_ExchangeForSpecialEquipmentDetail".Translate(thingDef.LabelCap, gtap));
            if (totalGTAP < gtap)
            {
                diaOption.Disable(null);
            }
            else
            {
                diaOption.action = delegate
                {
                    OAFrame_DropPodUtility.DefaultDropSingleThingOfDef(thingDef, dialogCache.Map, dialogCache.Faction);
                    ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-gtap);
                    ModUtility.CooldownManager.RegisterRecord(KeyLibrary_CDRecord.ExchangeGravEquipment, cdTicks: 15 * 60000, removeWhenExpired: true);
                };
                diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_ExchangeForSpecialEquipmentConfirm".Translate(thingDef.LabelCap),
                                                                                       dialogCache.Faction,
                                                                                       dialogCache.Negotiator);
            }
            diaNode.options.Add(diaOption);
        }
    }

    private static DiaOption ExchangeForSDAssistance(FactionDialogCache dialogCache)
    {
        DiaOption diaOption = new("OARK_ExchangeForSDAssistance".Translate());

        if (totalGTAP < 100)
        {
            diaOption.Disable("OARK_GravTechAssistPointsNotEnough".Translate(100));
        }
        else
        {
            diaOption.action = delegate
            {
                OAFrame_DropPodUtility.DefaultDropSingleThingOfDef(OARK_ThingDefOf.OARK_SDCommunicationEquipment, dialogCache.Map, dialogCache.Faction);
                ScienceDepartmentInteractHandler.Instance.AdjustGravTechAssistPoint(-100);
            };
            diaOption.linkLateBind = () => FactionDialogUtility.FinallyConfirmNode("OARK_ExchangeForSDAssistanceConfirm".Translate(OARK_ThingDefOf.OARK_SDCommunicationEquipment.LabelCap, 100),
                                                                                   dialogCache.Faction,
                                                                                   dialogCache.Negotiator);
        }

        return diaOption;
    }

    private static readonly string[] gravTechPointsStageArr =
        [
            "OARK_GravTechPointsStage_I",
            "OARK_GravTechPointsStage_II",
            "OARK_GravTechPointsStage_III",
            "OARK_GravTechPointsStage_Max",
        ];

    private static TaggedString GetScienceDepartmentSalutation()
    {
        StringBuilder stringBuilder = new(GetSalutationText());

        stringBuilder.AppendLine();
        stringBuilder.AppendInNewLine(GetProgressText());

        stringBuilder.AppendLine();
        ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
        int gravTechPoints = sdInteractHandler.GravTechPoints;
        int stageStrIndex = sdInteractHandler.CurGravTechStage - 1;
        if (stageStrIndex >= ScienceDepartmentInteractHandler.MaxGravTechStageIndex)
        {
            stringBuilder.AppendInNewLine(gravTechPointsStageArr[gravTechPointsStageArr.Length - 1].Translate(gravTechPoints));
        }
        else
        {
            stringBuilder.AppendInNewLine(gravTechPointsStageArr[stageStrIndex].Translate(gravTechPoints, ScienceDepartmentInteractHandler.GravTechStageBoundary[stageStrIndex + 1]));
        }

        stringBuilder.AppendInNewLine("OARK_PlayerTechPoints".Translate(sdInteractHandler.PlayerTechPoints));
        stringBuilder.AppendInNewLine("OARK_GravTechAssistPoints".Translate(totalGTAP));
        if (sdInteractHandler.GravTechPointEMBlockDays > 0)
        {
            stringBuilder.AppendInNewLine("OARK_GravTechPointEMBlockDays".Translate(sdInteractHandler.GravTechPointEMBlockDays).Colorize(ColorLibrary.RedReadable));
        }

        return stringBuilder.ToTaggedString();
    }

    private static string GetSalutationText()
    {
        if (ScienceDepartmentInteractHandler.Instance.TodayDutyText.NullOrEmpty() || GenDate.DaysPassed >= ScienceDepartmentInteractHandler.Instance.NextShiftWorkDay)
        {
            ScienceDepartmentInteractHandler.Instance.NextShiftWorkDay = GenDate.DaysPassed + 1;
            ScienceDepartmentInteractHandler.Instance.TodayDutyText = GetNewSalutationText();
        }

        return ScienceDepartmentInteractHandler.Instance.TodayDutyText;
    }

    private static string GetNewSalutationText()
    {
        GrammarRequest grammarRequest = new();
        grammarRequest.Includes.Add(OARK_RulePackDef.OARK_RulePack_SalutationText);

        GrammarRequest backupRequest = grammarRequest;
        try
        {
            SalutationRequestProcesser?.Invoke(ref grammarRequest);
        }
        catch (Exception ex)
        {
            Log.Error("[OARK] 处理科研部问候语文法请求时发生异常：\n" + ex);
            grammarRequest = backupRequest;
        }
        return GenText.CapitalizeAsTitle(GrammarResolver.Resolve("r_text", grammarRequest));
    }

    private static string GetProgressText()
    {
        ScienceDepartmentInteractHandler sdInteractHandler = ScienceDepartmentInteractHandler.Instance;
        if (ModUtility.CooldownManager.HasRecordOfKey(KeyLibrary_CDRecord.EconomyReviewing))
        {
            GrammarRequest grammarRequest_em = new();
            grammarRequest_em.Includes.Add(OARK_RulePackDef.OARK_RulePack_ProgressText_EM);
            return GenText.CapitalizeAsTitle(GrammarResolver.Resolve("r_text", grammarRequest_em));
        }

        if (Rand.Chance(0.2f) && sdInteractHandler.GravResearchAssistLendPawn is not null)
        {
            return "OARK_ScienceDepartmentProgress_Assist".Translate(sdInteractHandler.GravResearchAssistLendPawn);
        }

        GrammarRequest grammarRequest = new();
        grammarRequest.Includes.Add(OARK_RulePackDef.OARK_RulePack_ProgressText);

        int ticksSinceLastActive = ModUtility.CooldownManager.GetTicksSinceLastActive(KeyLibrary_CDRecord.DonateGravlitePanel);
        if (ticksSinceLastActive > 0 && ticksSinceLastActive.TicksToDays() < 10f)
        {
            grammarRequest.Constants.Add("gravlitePanel", true.ToString());
        }
        else
        {
            ticksSinceLastActive = ModUtility.CooldownManager.GetTicksSinceLastActive(KeyLibrary_CDRecord.QuestGravlitePanel);
            if (ticksSinceLastActive > 0 && ticksSinceLastActive.TicksToDays() < 10f)
            {
                grammarRequest.Constants.Add("gravlitePanel", true.ToString());
            }
        }

        ticksSinceLastActive = ModUtility.CooldownManager.GetTicksSinceLastActive(KeyLibrary_CDRecord.GravDataBeacon);
        if (ticksSinceLastActive > 0 && ticksSinceLastActive.TicksToDays() < 10f)
        {
            grammarRequest.Constants.Add("gravDataBeacon", true.ToString());
        }
        ticksSinceLastActive = ModUtility.CooldownManager.GetTicksSinceLastActive(KeyLibrary_CDRecord.GravTechStageUpgrade);
        if (ticksSinceLastActive > 0 && ticksSinceLastActive.TicksToDays() < 10f)
        {
            grammarRequest.Constants.Add("gravTechStageUpgrade", true.ToString());
        }
        if (sdInteractHandler.LastEconomyReviewTick > 0 && (Find.TickManager.gameStartAbsTick - sdInteractHandler.LastEconomyReviewTick).TicksToDays() < 10f)
        {
            grammarRequest.Constants.Add("economyReviewOutcome", sdInteractHandler.LastEconomyReviewOutcome.ToString());
        }

        GrammarRequest backupRequest = grammarRequest;
        try
        {
            ProgressRequestProcesser?.Invoke(ref grammarRequest);
        }
        catch (Exception ex)
        {
            Log.Error("[OARK] 处理科研部进度文法请求时发生异常：\n" + ex);
            grammarRequest = backupRequest;
        }

        return GenText.CapitalizeAsTitle(GrammarResolver.Resolve("r_text", grammarRequest));

    }
}
