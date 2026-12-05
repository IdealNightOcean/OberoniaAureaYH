using RimWorld;
using Verse;

namespace OberoniaAurea;

public class CompOaBatteryGenerator : CompPowerPlant
{
    private readonly string nodeName = "oaBatteryGenerator";
    private bool loadedGeneratorNode;

    public override void PostExposeData()
    {
        if (Scribe.mode == LoadSaveMode.ResolvingCrossRefs && !loadedGeneratorNode)
            return;

        bool enteredNode = Scribe.EnterNode(nodeName);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
            loadedGeneratorNode = enteredNode;

        if (!enteredNode)
            return;

        try
        {
            base.PostExposeData();
        }
        finally
        {
            Scribe.ExitNode();
        }
    }
}
