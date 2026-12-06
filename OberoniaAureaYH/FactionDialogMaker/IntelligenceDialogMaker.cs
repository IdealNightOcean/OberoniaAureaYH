using OberoniaAurea_Frame.Utility;
using RimWorld;
using UnityEngine;
using Verse;

namespace OberoniaAurea;

internal static class IntelligenceDialogMaker
{
    /// <summary>
    /// 外交交互选项
    /// </summary>
    internal static DiaOption IntelligenceOpt(FactionDialogCache dialogCache)
    {
        Map map = dialogCache.Map;
        if (map is null)
            return null;
        if (map.GetCountOfThingDef(OARK_ThingDefOf.OARK_IntelligenceNormal) <= 0
            && map.GetCountOfThingDef(OARK_ThingDefOf.OARK_IntelligenceSecret) <= 0)
        {
            return null;
        }

        DiaOption diaOption = new("OARK_CommsConsloe_Intelligence".Translate())
        {
            linkLateBind = () => Intelligence_TypeNode(dialogCache)
        };
        if (!dialogCache.NegotiatorSocialEnabled)
        {
            diaOption.Disable("WorkTypeDisablesOption".Translate(SkillDefOf.Social.label));
        }

        return diaOption;
    }

    private static DiaNode Intelligence_TypeNode(FactionDialogCache dialogCache)
    {
        DiaNode diaNode = new("OARK_CommsConsloe_IntelligenceNode".Translate(dialogCache.Faction.leader.Named(KeyLibrary_NamedArgument.PAWN)));

        DiaOption normalOpt = new(OARK_ThingDefOf.OARK_IntelligenceNormal.LabelCap)
        {
            linkLateBind = () => Intelligence_NumberSelectNode(dialogCache, isSecret: false)
        };
        diaNode.options.Add(normalOpt);

        DiaOption secretOpt = new(OARK_ThingDefOf.OARK_IntelligenceSecret.LabelCap)
        {
            linkLateBind = () => Intelligence_NumberSelectNode(dialogCache, isSecret: true)
        };
        diaNode.options.Add(secretOpt);

        //返回按钮
        diaNode.AddDefaultGoBackOption(linkLateBind: FactionDialogMaker.ResetToRoot(dialogCache.Faction, dialogCache.Negotiator));

        return diaNode;
    }

    private static DiaNode Intelligence_NumberSelectNode(FactionDialogCache dialogCache, bool isSecret)
    {
        ThingDef intelligenceDef = isSecret ? OARK_ThingDefOf.OARK_IntelligenceSecret : OARK_ThingDefOf.OARK_IntelligenceNormal;
        Map map = dialogCache.Map;
        int availableCount = map.GetCountOfThingDef(intelligenceDef);
        DiaNode diaNode = new("OARK_Intelligence_NumberSelectNode".Translate(
            dialogCache.Faction.leader.Named(KeyLibrary_NamedArgument.PAWN),
            intelligenceDef.Named(KeyLibrary_NamedArgument.DEF)));
        float marketValue = intelligenceDef.GetStatValueAbstract(StatDefOf.MarketValue) * (isSecret ? 1.75f : 1.25f);

        AddCountOption(1);
        AddCountOption(5);
        AddCountOption(10);
        AddCountOption(25);
        AddCountOption(50);
        AddCountOption(75);
        AddCountOption(100);
        AddCountOption(500);
        diaNode.AddDefaultGoBackOption(linkLateBind: () => Intelligence_TypeNode(dialogCache));
        return diaNode;

        void AddCountOption(int count)
        {
            DiaOption diaOption = new($"{intelligenceDef.LabelCap} × {count}")
            {
                linkLateBind = () =>
                {
                    if (map.GetCountOfThingDef(intelligenceDef) < count)
                    {
                        Messages.Message("OAFrame_NeedCountOfThing".Translate(intelligenceDef.LabelCap, count), MessageTypeDefOf.RejectInput);
                        return Intelligence_NumberSelectNode(dialogCache, isSecret);
                    }

                    int soldCount = map.DestroyThingsOfDef(intelligenceDef, count);
                    if (soldCount <= 0)
                        return Intelligence_NumberSelectNode(dialogCache, isSecret);

                    int silverGain = Mathf.CeilToInt(marketValue * soldCount);
                    OAFrame_DropPodUtility.DefaultDropThingOfDef(ThingDefOf.Silver, silverGain, map);
                    return FactionDialogUtility.FinallyConfirmNode(
                        text: "OARK_Intelligence_ConfirmNode".Translate(
                            dialogCache.Faction.leader.Named(KeyLibrary_NamedArgument.PAWN),
                            intelligenceDef.Named(KeyLibrary_NamedArgument.DEF),
                            soldCount.Named(KeyLibrary_NamedArgument.Count),
                            silverGain.Named(KeyLibrary_NamedArgument.Value)),
                        faction: dialogCache.Faction,
                        negotiator: dialogCache.Negotiator);
                }
            };

            if (availableCount < count)
                diaOption.Disable("OAFrame_NeedCountOfThing".Translate(intelligenceDef.LabelCap, count));

            diaNode.options.Add(diaOption);
        }
    }
}
