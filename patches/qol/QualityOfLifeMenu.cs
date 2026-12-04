using RecompOne.Runtime.Events;
using RecompOne.UI;

namespace Recompiled;

public static class QualityOfLifeMenu
{
    public static void Register()
    {
        Event.AddListener<RuntimeReadyEvent>(_ => QualityOfLife.Load());
        Event.AddListener<OverlayLoadedEvent>(e =>
        {
            if (QualityOfLife.DebugStageSelect && (e.Name == "no3" || e.Name == "sel"))
                e.Memory?.WriteU16(0x801B4A38, 4);
        });
        foreach (var option in QualityOfLifeOptions.All)
            option.Changed += _ => QualityOfLife.Load();
        PanelManager.Register(new QualityOfLifePanel());

        MenuRegistry.Menu("menu.misc").After("menu.mods").Panel<QualityOfLifePanel>("panel.qol");
    }
}
