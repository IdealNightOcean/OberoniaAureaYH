using OberoniaAurea_Frame.Utility;
using RimWorld;
using RimWorld.QuestGen;
using System.Collections.Generic;
using Verse;

namespace OberoniaAurea;

public class ChoiceLetter_OptionalQuest : ChoiceLetter
{
    public QuestScriptDef questScriptDef;
    public override bool CanDismissWithRightClick => false;

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (ArchivedOnly)
            {
                yield return Option_Close;
                yield break;
            }
            DiaOption optionAccept = new("AcceptButton".Translate())
            {
                action = delegate
                {
                    Find.LetterStack.RemoveLetter(this);
                    if (!OAFrame_QuestUtility.TryGenerateQuestAndMakeAvailable(out quest, questScriptDef, new Slate()))
                    {
                        string questDefName = questScriptDef.defName;
                        Log.Error($"[OARO] 任务{questDefName} 生成失败。");
                        Messages.Message("OARK_QuestGenerationFailed".Translate(questDefName), MessageTypeDefOf.RejectInput);
                    }
                },
                resolveTree = true
            };

            DiaOption optionReject = new("RejectLetter".Translate())
            {
                action = delegate
                {
                    Find.LetterStack.RemoveLetter(this);
                },
                resolveTree = true
            };

            yield return optionAccept;
            yield return optionReject;
            if (lookTargets.IsValid())
            {
                yield return Option_JumpToLocationAndPostpone;
            }
            yield return Option_Postpone;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref questScriptDef, nameof(questScriptDef));
    }
}
