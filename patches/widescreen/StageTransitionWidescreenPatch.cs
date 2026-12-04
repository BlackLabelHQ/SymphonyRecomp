using RecompOne.Runtime.Events;
using RecompOne.Runtime.Hle;
using RecompOne.Runtime.Memory;

namespace Recompiled;

//when transitioning betwen rooms the game makes a rect copy to display while it is messing with the vram (so you dont see chaos lol) this makes it extend to widescreen margins making copies there too!! (thanks grandmasteredge for the idea)
public static partial class WidescreenPatch
{
    const uint TransitionGameState = 0x8003C734;
    const uint TransitionGamePlay = 2;
    const int PlayLoadStageChr = 5;
    const int PlayWaitStagePrg = 10;
    const int TransitionCaptureOrder = 0;
    const int TransitionDrawOrder = OtSize - 1;
    
    static int _transitionImage = -1;
    static int _transitionTop;
    static int _transitionHeight;
    static int _transitionMargin;
    
    static void ExtendStageTransition(TilemapRenderedEvent e)
    {
        var m = e.Memory;
        int step = (int)m.ReadU32(GameStepAddr);
        bool loading = m.ReadU32(TransitionGameState) == TransitionGamePlay && step is >= PlayLoadStageChr and <= PlayWaitStagePrg;
        
        if (OriginalAspect || Margin <= 0 || !loading)
        {
            StopStageTransition();
            return;
        }
        
        GpuPrims.SetOrderingTable(m.ReadU32(CurrentBufferPtr) + OtOfs, OtSize);
        
        if (_transitionImage < 0)
        {
            if (step != PlayLoadStageChr) return;
            _transitionTop = Zoomed ? StageViewTop : 0;
            _transitionHeight = Zoomed ? StageViewHeight : StageHeight;
            _transitionMargin = Margin;
            _transitionImage = GpuPrims.Capture(TransitionCaptureOrder);
            if (_transitionImage < 0) return;
        }
        
        GpuPrims.Sprite(TransitionDrawOrder, _transitionImage,
            -_transitionMargin, _transitionTop, StageWidth + _transitionMargin * 2, _transitionHeight);
    }
    
    static void StopStageTransition()
    {
        if (_transitionImage >= 0) GpuPrims.ReleaseImage(_transitionImage);
        _transitionImage = -1;
    }
}
