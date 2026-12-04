using RecompOne.Runtime.Dispatch;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Events;
using RecompOne.Runtime.Memory;
using RecompOne.Runtime.Hle;

namespace Recompiled;

public static partial class WidescreenPatch
{
    public static bool Unstretch => WidescreenOptions.Unstretch;
    public static bool OriginalAspect => WidescreenOptions.OriginalAspect;
    public static bool Zoomed => !WidescreenOptions.Letterbox && !OriginalAspect && !_zoomSuspended;
    public static float StageAspect => WidescreenOptions.Aspect;
    const uint StageOverlayBase = 0x80180000;
    public const int StageWidth = 256;
    public const int StageHeight = 240;
    public const int StageViewTop = 0x14;
    public const int StageViewHeight = 0xCF;

    public static float SourceAspect => (Unstretch ? (float)StageWidth / StageHeight : 4f / 3f) *
                                        (Zoomed ? (float)StageHeight / StageViewHeight : 1f);

    const uint GpuBuffers = 0x8003CB08;
    const uint GpuBufferStride = 0x177F4;
    const uint CurrentBufferPtr = 0x8006C37C;
    const uint BackbufferX = 0x8006C39C;
    const uint BackbufferY = 0x8006C3A0;
    const uint TilemapAddr = 0x80073084;
    const uint BgLayersAddr = 0x800730D8;
    const uint BgLayerStride = 0x30;
    const uint GpuUsageAddr = 0x8009792C;
    const uint ClutIdsAddr = 0x8003C104;

    const uint FadeAddr = 0x8013799C;
    const uint PrimBufAddr = 0x80086FEC;
    const uint PrimStride = 0x34;

    const uint DrawOfs = 0x04;
    const uint DispOfs = 0x60;
    const uint OtOfs = 0x474;
    const uint DrawModesOfs = 0xC74;
    const uint Sprite16Ofs = 0x117F4;
    const int OtSize = 0x200;
    const int MaxDrawModes = 0x400;
    const int MaxSprt16 = 0x280;
    const uint ExtSprite16Base = 0x80200000;
    const int ExtMaxSprt16 = 0x2000;
    const uint ExtSprite16Stride = (uint)ExtMaxSprt16 * 16;
    const int HorizTiles = 17;
    const int VertiTiles = 16;
    const int MaxBgLayers = 16;

    const uint LayerShow = 0x1;
    const uint LayerTpageId = 0x60;
    const uint LayerSemiTrans = 0x80;
    const uint LayerTpageAlt = 0x100;
    const uint LayerClutAlt = 0x200;
    const uint LayerWrapBg = 0x1000;

    static uint Buf(int i) => GpuBuffers + (uint)i * GpuBufferStride;

    public static void Register()
    {
        Display.TargetAspect = StageAspect;
        Event.AddListener<DisplayModeEvent>(OnDisplayMode);
        WidescreenOptions.Aspect.Changed += _ => Refresh();
        WidescreenOptions.OriginalAspect.Changed += _ =>
        {
            _viewPending = true;
            if (!DisplayModeHooks.IsStage) Refresh();
        };
        WidescreenOptions.Unstretch.Changed += _ => Refresh();
        WidescreenOptions.Letterbox.Changed += _ => _viewPending = true;
        Event.AddListener<TilemapRenderedEvent>(ApplyPendingView);
        Event.AddListener<OverlayLoadedEvent>(OnOverlayLoaded);
        RegisterEffectPrims();
        WidescreenSettings.Register();
    }

    static void OnOverlayLoaded(OverlayLoadedEvent e)
    {
        _viewPending = true;
        if (LeavesPrologue(e.Name)) _zoomSuspended = false;
    }

    static bool LeavesPrologue(string overlay) =>
        overlay is not ("st0" or "sel") &&
        Dispatcher.Overlays.TryGetValue(overlay, out var loaded) && loaded.Base == StageOverlayBase;

    static void OnDisplayMode(DisplayModeEvent e)
    {
        if (e.Mode == DisplayMode.Stage)
        {
            _zoomSuspended = false;
            _viewPending = true;
        }
        ApplyDisplay(e.Mode);
        if (e.Mode == DisplayMode.Stage && e.Memory is { } m) RefreshFade(e.Context, m);
    }

    public static void Refresh() => ApplyDisplay(DisplayModeHooks.Current);

    static void ApplyDisplay(DisplayMode mode)
    {
        Display.TargetAspect = StageAspect;
        bool stage = mode == DisplayMode.Stage;
        bool wide = !OriginalAspect && mode is DisplayMode.Stage or DisplayMode.Menu or DisplayMode.Title;
        Display.SourceAspect = stage ? SourceAspect : 4f / 3f;
        Display.OutputAspect = 4f / 3f;
        Display.WideAspect = wide ? StageAspect : 0f;
    }

    public static void ConfigStageClip(CpuContext c, IMemory m)
    {
        ApplyStageClip(m, c.A0 != 0);
        if (DisplayModeHooks.IsStage) ApplyStageView(m);
    }

    static bool _viewPending;
    static bool _zoomSuspended;

    static void ApplyPendingView(TilemapRenderedEvent e)
    {
        if (!_viewPending) return;
        _viewPending = false;
        Refresh();
        if (!DisplayModeHooks.IsStage) return;

        var m = e.Memory;
        ApplyStageView(m);
        if (!Zoomed) ClearStageBuffers(m);
    }

    static void SuspendZoom(IMemory m)
    {
        if (!Zoomed) return;
        _zoomSuspended = true;
        Refresh();
        ApplyStageView(m);
        ClearStageBuffers(m);
    }

    static void ClearStageBuffers(IMemory m)
    {
        if (RecompOne.Runtime.Runtime.Gpu is not { } gpu) return;
        for (int i = 0; i < 2; i++)
        {
            uint draw = Buf(i) + DrawOfs;
            gpu.WriteGp0(0x02000000);
            gpu.WriteGp0((uint)(m.ReadU16(draw + 0x02) & 0x100) << 16 | m.ReadU16(draw));
            gpu.WriteGp0((uint)StageHeight << 16 | m.ReadU16(draw + 0x04));
        }
    }

    static void ApplyStageView(IMemory m)
    {
        bool zoomed = Zoomed;
        for (int i = 0; i < 2; i++)
        {
            uint disp = Buf(i) + DispOfs;
            int top = m.ReadU16(disp + 0x02) & 0x100;
            m.WriteU16(disp + 0x02, (ushort)(top + (zoomed ? StageViewTop : 0)));
            m.WriteU16(disp + 0x06, (ushort)(zoomed ? StageViewHeight : StageHeight));
            m.WriteU16(disp + 0x0E, (ushort)(zoomed ? StageViewHeight : 0));
        }
    }

    static void ApplyStageClip(IMemory m, bool bufferOffset)
    {
        ushort buf1Top = (ushort)((bufferOffset ? 0x100 : 0) + StageViewTop);

        for (int i = 0; i < 2; i++)
        {
            uint draw = Buf(i) + DrawOfs;
            m.WriteU16(draw + 0x02, i == 0 ? (ushort)StageViewTop : buf1Top);
            m.WriteU16(draw + 0x06, StageViewHeight);
            m.WriteU8(draw + 0x16, 0);
            m.WriteU8(draw + 0x18, 1);
            m.WriteU8(draw + 0x19, 0);
            m.WriteU8(draw + 0x1A, 0);
            m.WriteU8(draw + 0x1B, 0);
            m.WriteU8(Buf(i) + DispOfs + 0x11, 0);
        }
    }

    public static void SetTitleDisplayBuffer(CpuContext c, IMemory m) => SetupTitleBuffers(m, 512);

    public static void SetTitleDisplayBuffer256(CpuContext c, IMemory m) => SetupTitleBuffers(m, 384);

    static void SetupTitleBuffers(IMemory m, short width)
    {
        SetDefDrawEnv(m, Buf(0) + DrawOfs, 0, 0, width, 240);
        SetDefDrawEnv(m, Buf(1) + DrawOfs, 0, 256, width, 240);
        SetDefDispEnv(m, Buf(0) + DispOfs, 0, 256, width, 240);
        SetDefDispEnv(m, Buf(1) + DispOfs, 0, 0, width, 240);

        for (int i = 0; i < 2; i++)
        {
            uint draw = Buf(i) + DrawOfs;
            m.WriteU16(draw + 0x02, (ushort)(i == 0 ? 0 : 256));
            m.WriteU16(draw + 0x06, 240);
            m.WriteU8(draw + 0x18, 1);
            m.WriteU8(draw + 0x19, 0);
            m.WriteU8(draw + 0x1A, 0);
            m.WriteU8(draw + 0x1B, 0);
            m.WriteU8(Buf(i) + DispOfs + 0x11, 0);
        }
    }

    static void SetDefDrawEnv(IMemory m, uint env, short x, short y, short w, short h)
    {
        m.WriteU16(env + 0x00, (ushort)x);
        m.WriteU16(env + 0x02, (ushort)y);
        m.WriteU16(env + 0x04, (ushort)w);
        m.WriteU16(env + 0x06, (ushort)h);
        m.WriteU16(env + 0x08, (ushort)x);
        m.WriteU16(env + 0x0A, (ushort)y);
        m.WriteU16(env + 0x0C, 0);
        m.WriteU16(env + 0x0E, 0);
        m.WriteU16(env + 0x10, 0);
        m.WriteU16(env + 0x12, 0);
        m.WriteU16(env + 0x14, 0x0A);
        m.WriteU8(env + 0x16, 1);
        m.WriteU8(env + 0x17, (byte)(h <= 256 ? 1 : 0));
        m.WriteU8(env + 0x18, 0);
        m.WriteU8(env + 0x19, 0);
        m.WriteU8(env + 0x1A, 0);
        m.WriteU8(env + 0x1B, 0);
    }

    static void SetDefDispEnv(IMemory m, uint env, short x, short y, short w, short h)
    {
        m.WriteU16(env + 0x00, (ushort)x);
        m.WriteU16(env + 0x02, (ushort)y);
        m.WriteU16(env + 0x04, (ushort)w);
        m.WriteU16(env + 0x06, (ushort)h);
        m.WriteU16(env + 0x08, 0);
        m.WriteU16(env + 0x0A, 0);
        m.WriteU16(env + 0x0C, 0);
        m.WriteU16(env + 0x0E, 0);
        m.WriteU8(env + 0x10, 0);
        m.WriteU8(env + 0x11, 0);
        m.WriteU8(env + 0x12, 0);
        m.WriteU8(env + 0x13, 0);
    }

    static int StageMargin() => DisplayModeHooks.IsStage ? Display.WideMargin(256) : 0;

    static void LayoutFadePrims(IMemory m, uint fadePrim, int width)
    {
        int margin = width == 256 ? StageMargin() : 0;
        int half = width / 2;
        uint prim = PrimBufAddr + fadePrim * PrimStride;
        for (int i = 0; prim != 0; i++)
        {
            bool right = (i & 1) != 0;
            m.WriteU16(prim + 0x08, (ushort)(short)(right ? half : -margin));
            m.WriteU16(prim + 0x0A, 0);
            m.WriteU8(prim + 0x0C, (byte)(half + margin));
            m.WriteU8(prim + 0x0D, 0xF0);
            m.WriteU8(prim + 0x04, 0);
            m.WriteU8(prim + 0x05, 0);
            m.WriteU8(prim + 0x06, 0);
            m.WriteU16(prim + 0x26, 0x1FD);
            m.WriteU16(prim + 0x32, 8);
            prim = m.ReadU32(prim);
        }
    }

    public static void InitFade(CpuContext c, IMemory m)
    {
        _fadeWidth = 256;
        c.A0 = 1;
        c.A1 = 4;
        SoTN_dra.AllocPrimitives(c, m);
        uint fadePrim = c.V0;
        m.WriteU32(FadeAddr + 0x0, fadePrim);
        LayoutFadePrims(m, fadePrim, 256);
        m.WriteU32(FadeAddr + 0x8, 0);
        m.WriteU32(FadeAddr + 0xC, 0);

        c.A0 = 4;
        c.A1 = 1;
        SoTN_dra.AllocPrimitives(c, m);
        uint mapPrim = c.V0;
        m.WriteU32(FadeAddr + 0x4, mapPrim);
        uint prim = PrimBufAddr + mapPrim * PrimStride;
        m.WriteU8(prim + 0x0C, 0);
        m.WriteU8(prim + 0x0D, 0);
        m.WriteU8(prim + 0x18, 0xFF);
        m.WriteU8(prim + 0x19, 0);
        m.WriteU8(prim + 0x24, 0);
        m.WriteU8(prim + 0x25, 0xFF);
        m.WriteU8(prim + 0x30, 0xFF);
        m.WriteU8(prim + 0x31, 0xFF);
        m.WriteU16(prim + 0x1A, 0x1D);
        m.WriteU16(prim + 0x0E, 0x1C0);
        m.WriteU16(prim + 0x26, 0x1FE);
        m.WriteU16(prim + 0x32, 8);
    }

    static int _fadeWidth = 256;

    public static void SetFadeWidth(CpuContext c, IMemory m)
    {
        _fadeWidth = (int)c.A0;
        LayoutFadePrims(m, m.ReadU32(FadeAddr), _fadeWidth);
    }

    public static bool RefreshFade(CpuContext c, IMemory m)
    {
        if (!OriginalAspect)
        {
            uint fadePrim = m.ReadU32(FadeAddr);
            if (fadePrim != 0) LayoutFadePrims(m, fadePrim, _fadeWidth);
        }
        return true;
    }

    struct Layer
    {
        public uint Layout, GfxPage, GfxIndex, Clut, Flags;
        public int Order, RoomW, RoomH, ScrollX, ScrollY, TpageBase;
        public bool Wrap, SemiTrans, ClutAlt, Mirror;
    }

    public static void RenderTilemapWide(CpuContext c, IMemory m)
    {
        uint buf = m.ReadU32(CurrentBufferPtr);
        uint ot = buf + OtOfs;
        int bbX = (int)m.ReadU32(BackbufferX);
        int bbY = (int)m.ReadU32(BackbufferY);
        int marginCols = (StageMargin() + 15) / 16;

        uint sp16 = m.ReadU32(GpuUsageAddr + 0x14);
        uint dm = m.ReadU32(GpuUsageAddr + 0x00);

        Span<Layer> layers = stackalloc Layer[1 + MaxBgLayers];
        int n = 0;

        bool fgVisible = false;
        uint hide = m.ReadU32(TilemapAddr + 0x28);
        if (hide > 0)
            m.WriteU32(TilemapAddr + 0x28, hide - 1);
        else if (ReadLayer(m, TilemapAddr, out var fg))
        {
            layers[n++] = fg;
            fgVisible = true;
        }

        for (int l = 0; l < MaxBgLayers; l++)
        {
            uint addr = BgLayersAddr + (uint)l * BgLayerStride;
            hide = m.ReadU32(addr + 0x28);
            if (hide > 0) { m.WriteU32(addr + 0x28, hide - 1); continue; }
            if (ReadLayer(m, addr, out var bg))
            {
                bg.Mirror = l == 0 && !bg.Wrap && MirrorBackground(m, addr);
                layers[n++] = bg;
            }
        }

        uint pool = ExtSprite16Base + (buf == Buf(1) ? ExtSprite16Stride : 0u);
        BeginMirror(buf);
        DrawSpikeRoomExtraLeftTiles(c, m, StageMargin());

        bool bgMargins = StageOverlay(m)?.Name.ToLowerInvariant() is not ("wrp" or "rwrp");
        for (int i = 0; i < n; i++)
        {
            bool foreground = i == 0 && fgVisible;
            DrawLayer(m, in layers[i], buf, pool, ot, bbX, bbY, foreground || bgMargins ? marginCols : 0,
                ref sp16, ref dm, foreground);
        }

        m.WriteU32(GpuUsageAddr + 0x14, sp16);
        m.WriteU32(GpuUsageAddr + 0x00, dm);

        //AdjustCavernFog(c, m);

        Event.Dispatch(new TilemapRenderedEvent
        {
            Context = c,
            Memory = m,
            ScrollX = S16(m, TilemapScrollXHi),
            ScrollY = S16(m, TmScrollYHi),
            LayersVisible = n > 0,
        });
    }


    static uint _spikeExtraPrimIndex;

    static void EnsureSpikeExtraPrims(CpuContext c, IMemory m)
    {
        if (_spikeExtraPrimIndex != 0) return;
        var snap = c.Snapshot();
        c.A0 = 4;
        c.A1 = 16;
        SoTN_dra.AllocPrimitives(c, m);
        _spikeExtraPrimIndex = c.V0;
        c.Restore(snap);
    }

    static void DrawSpikeRoomExtraLeftTiles(CpuContext c, IMemory m, int margin)
    {
        if (OriginalAspect || !DisplayModeHooks.IsStage) return;
        if (margin <= 0) return;

        string? stage = StageOverlay(m)?.Name.ToLowerInvariant();
        if (stage is not ("cat" or "rcat")) return;

        var darkFn = StageSym(m, "EntitySpikeRoomDarkness");
        if (darkFn.Addr != 0)
        {
            for (int i = StageEntityStart; i < TotalEntityCount; i++)
                if (m.ReadU32(PedAt(i) + EntPfnUpdate) == darkFn.Addr) return;
        }

        var tiledFn = StageSym(m, "func_us_801B87E8");
        if (tiledFn.Addr == 0) tiledFn = StageSym(m, "func_us_801B87E8_from_cat");
        bool hasTiled = false;
        if (tiledFn.Addr != 0)
        {
            for (int i = StageEntityStart; i < TotalEntityCount; i++)
                if (m.ReadU32(PedAt(i) + EntPfnUpdate) == tiledFn.Addr) { hasTiled = true; break; }
        }
        if (!hasTiled) return;

        EnsureSpikeExtraPrims(c, m);
        if (_spikeExtraPrimIndex == 0 || _spikeExtraPrimIndex == 0xFFFFFFFFu) return;

        int scrollX = S16(m, TilemapScrollXHi);
        int baseX = -scrollX;
        while (baseX < -62) baseX += 62;

        int extraCols = (margin + 61) / 62 + 1;
        if (extraCols < 2) extraCols = 2;
        if (extraCols > 8) extraCols = 8;

        uint prim = PrimBufAddr + _spikeExtraPrimIndex * PrimStride;
        for (int idx = 0; idx < 16 && prim != 0; idx++)
        {
            int k = idx / 2;
            int row = idx % 2;

            if (k < extraCols)
            {
                int x = baseX - 62 * k;
                int y = row == 0 ? 0x1C : 0x7B;

                m.WriteU16(prim + 0x08, (ushort)x);
                m.WriteU16(prim + 0x0A, (ushort)y);
                m.WriteU16(prim + 0x14, (ushort)(x + 0x3E));
                m.WriteU16(prim + 0x16, (ushort)y);
                m.WriteU16(prim + 0x20, (ushort)x);
                m.WriteU16(prim + 0x22, (ushort)(y + 0x5F));
                m.WriteU16(prim + 0x2C, (ushort)(x + 0x3E));
                m.WriteU16(prim + 0x2E, (ushort)(y + 0x5F));

                m.WriteU8(prim + 0x0C, 0x01);
                m.WriteU8(prim + 0x0D, 0x81);
                m.WriteU8(prim + 0x18, 0x3F);
                m.WriteU8(prim + 0x19, 0x81);
                m.WriteU8(prim + 0x24, 0x01);
                m.WriteU8(prim + 0x25, 0xDE);
                m.WriteU8(prim + 0x30, 0x3F);
                m.WriteU8(prim + 0x31, 0xDE);

                m.WriteU16(prim + 0x0E, 0x8F);
                m.WriteU16(prim + 0x1A, 0x0F);
                m.WriteU16(prim + 0x26, 0x20);
                m.WriteU16(prim + 0x32, 0x0002);
            }
            else
            {
                m.WriteU16(prim + 0x32, 0x0008);
            }

            prim = m.ReadU32(prim);
        }
    }

    public static void PostCavernFog(CpuContext c, IMemory m)
    {
        if (OriginalAspect || !DisplayModeHooks.IsStage) return;

        int margin = StageMargin();
        if (margin <= 0) return;

        uint fn = StageSym(m, "func_us_801C4228").Addr;
        if (fn == 0) return;

        for (int i = StageEntityStart; i < TotalEntityCount; i++)
        {
            uint e = PedAt(i);
            if (m.ReadU32(e + EntPfnUpdate) != fn) continue;

            uint p1 = m.ReadU32(e + 0x7C);
            uint p2 = p1 != 0 ? m.ReadU32(p1) : 0;
            uint p3 = p2 != 0 ? m.ReadU32(p2) : 0;
            uint p4 = p3 != 0 ? m.ReadU32(p3) : 0;
            if (p4 == 0) return;

            int scrollX = S16(m, TilemapScrollXHi);
            int scrollY = S16(m, TmScrollYHi);
            int right = 0x110 + margin;

            int x = scrollX > 0x90 ? S16(m, PlayerPosXHi) + 0x10 : 0x120 - scrollX;
            int y0 = 0x550 - scrollY;
            int y1 = y0 + 0x80;
            if (y1 <= 0 || x >= right) return;

            SetFogQuad(m, p1, x, x + 0x30, y0, y1);
            m.WriteU8(p1 + 0x04, 0); m.WriteU8(p1 + 0x05, 0); m.WriteU8(p1 + 0x06, 0);
            m.WriteU8(p1 + 0x1C, 0); m.WriteU8(p1 + 0x1D, 0); m.WriteU8(p1 + 0x1E, 0);
            m.WriteU8(p1 + 0x10, 0xFF); m.WriteU8(p1 + 0x11, 0xFF); m.WriteU8(p1 + 0x12, 0xFF);
            m.WriteU8(p1 + 0x28, 0xFF); m.WriteU8(p1 + 0x29, 0xFF); m.WriteU8(p1 + 0x2A, 0xFF);
            m.WriteU16(p1 + 0x32, 0x40 | 0x10 | 0x04 | 0x02 | 0x01);

            SetFogQuad(m, p2, x + 1, x + 3, y0, y1);
            m.WriteU8(p2 + 0x04, 7); m.WriteU8(p2 + 0x05, 7); m.WriteU8(p2 + 0x06, 0);
            m.WriteU8(p2 + 0x1C, 7); m.WriteU8(p2 + 0x1D, 7); m.WriteU8(p2 + 0x1E, 0);
            m.WriteU8(p2 + 0x10, 8); m.WriteU8(p2 + 0x11, 8); m.WriteU8(p2 + 0x12, 0);
            m.WriteU8(p2 + 0x28, 8); m.WriteU8(p2 + 0x29, 8); m.WriteU8(p2 + 0x2A, 0);
            m.WriteU16(p2 + 0x26, 0xC1);
            m.WriteU16(p2 + 0x32, 0x20 | 0x10 | 0x04 | 0x02 | 0x01);

            x += 3;
            SetFogQuad(m, p3, x, x + 0x2D, y0, y1);
            foreach (uint o in new uint[] { 0x04, 0x10, 0x1C, 0x28 })
            {
                m.WriteU8(p3 + o, 0x10); m.WriteU8(p3 + o + 1, 0x10); m.WriteU8(p3 + o + 2, 0);
            }
            m.WriteU16(p3 + 0x26, 0xC1);
            m.WriteU16(p3 + 0x32, 0x20 | 0x10 | 0x04 | 0x02 | 0x01);

            x += 0x2D;
            if (x < right)
            {
                SetFogQuad(m, p4, x, right, y0, y1);
                m.WriteU16(p4 + 0x32, 0x02);
            }
            else
            {
                m.WriteU16(p4 + 0x32, 0x08);
            }
            return;
        }
    }

    static void SetFogQuad(IMemory m, uint p, int x0, int x1, int y0, int y1)
    {
        m.WriteU16(p + 0x08, (ushort)x0);
        m.WriteU16(p + 0x20, (ushort)x0);
        m.WriteU16(p + 0x14, (ushort)x1);
        m.WriteU16(p + 0x2C, (ushort)x1);
        m.WriteU16(p + 0x0A, (ushort)y0);
        m.WriteU16(p + 0x16, (ushort)y0);
        m.WriteU16(p + 0x22, (ushort)y1);
        m.WriteU16(p + 0x2E, (ushort)y1);
    }

    static bool ReadLayer(IMemory m, uint addr, out Layer L)
    {
        L = default;
        uint flags = m.ReadU32(addr + 0x1C);
        if ((flags & LayerShow) == 0) return false;
        uint tileDef = m.ReadU32(addr + 0x04);
        if (tileDef == 0) return false;
        L.Layout = m.ReadU32(addr + 0x00);
        L.GfxPage = m.ReadU32(tileDef + 0x00);
        L.GfxIndex = m.ReadU32(tileDef + 0x04);
        L.Clut = m.ReadU32(tileDef + 0x08);
        L.Order = (int)m.ReadU32(addr + 0x18);
        L.Flags = flags;
        L.RoomW = (int)m.ReadU32(addr + 0x20) * 16;
        L.RoomH = (int)m.ReadU32(addr + 0x24) * 16;
        L.ScrollX = (int)m.ReadU32(addr + 0x08) >> 16;
        L.ScrollY = (int)m.ReadU32(addr + 0x0C) >> 16;
        L.Wrap = (flags & LayerWrapBg) != 0;
        L.SemiTrans = (flags & LayerSemiTrans) != 0;
        L.ClutAlt = (flags & LayerClutAlt) != 0;
        L.TpageBase = L.SemiTrans ? (int)(flags & LayerTpageId) : 0;
        return true;
    }

    static readonly TilemapLayerDrawnEvent _layerEvent = new();

    static void DrawLayer(IMemory m, in Layer L, uint buf, uint pool, uint ot, int bbX, int bbY,
        int marginCols, ref uint sp16, ref uint dm, bool foreground)
    {
        int subX = L.ScrollX & 0xF, startTx = L.ScrollX >> 4;
        int subY = L.ScrollY & 0xF, startTy = L.ScrollY >> 4;
        if (L.Wrap) { startTx &= 0xF; startTy &= 0xF; }

        uint cmd = L.SemiTrans ? 0x7Fu : 0x7Du;
        int y0 = bbY - subY;
        for (int i = 0; i < VertiTiles; i++, y0 += 16)
        {
            int ty = startTy + i;
            if (L.Wrap) ty &= 0xF;
            if (ty < 0) continue;
            if (ty >= L.RoomH) break;
            int row = ty * L.RoomW;
            int x0 = bbX - subX - marginCols * 16;
            for (int j = -marginCols; j < HorizTiles + marginCols; j++, x0 += 16)
            {
                int tx = startTx + j;
                if (L.Wrap) tx &= 0xF;
                if (L.Mirror && (tx < 0 || tx >= L.RoomW))
                {
                    DrawMirroredTile(m, in L, ot, row, tx, x0, y0);
                    continue;
                }
                if (tx < 0) continue;
                if (tx >= L.RoomW) break;
                ushort tile = m.ReadU16(L.Layout + (uint)(row + tx) * 2);
                if (tile == 0) continue;
                if (sp16 >= ExtMaxSprt16) continue;

                byte g = m.ReadU8(L.GfxIndex + tile);
                byte u = (byte)(g << 4);
                byte v = (byte)(g & 0xF0);
                byte page = m.ReadU8(L.GfxPage + tile);
                byte clutIdx = m.ReadU8(L.Clut + tile);
                ushort clut = m.ReadU16(ClutIdsAddr + (uint)((L.ClutAlt ? 0x100 : 0) + clutIdx) * 2);

                uint prim = pool + sp16 * 16;
                AddPrim(m, ot, L.Order + page, prim, 3);
                m.WriteU32(prim + 4, cmd << 24 | 0x808080);
                m.WriteU32(prim + 8, (uint)(ushort)y0 << 16 | (ushort)x0);
                m.WriteU32(prim + 12, (uint)clut << 16 | (uint)v << 8 | u);
                sp16++;
            }
        }

        _layerEvent.Context = null;
        _layerEvent.Memory = m;
        _layerEvent.Foreground = foreground;
        _layerEvent.Layout = L.Layout;
        _layerEvent.Columns = L.RoomW;
        _layerEvent.Rows = L.RoomH;
        _layerEvent.Wrap = L.Wrap;
        _layerEvent.Pool = pool;
        _layerEvent.Ot = ot;
        _layerEvent.GfxPage = L.GfxPage;
        _layerEvent.GfxIndex = L.GfxIndex;
        _layerEvent.ClutTable = L.Clut;
        _layerEvent.Cmd = cmd;
        _layerEvent.ClutBase = L.ClutAlt ? 0x100u : 0u;
        _layerEvent.Order = L.Order;
        _layerEvent.BackbufferX = bbX;
        _layerEvent.BackbufferY = bbY;
        _layerEvent.ScrollX = L.ScrollX;
        _layerEvent.ScrollY = L.ScrollY;
        _layerEvent.Sprites = sp16;
        _layerEvent.MaxSprites = ExtMaxSprt16;
        _layerEvent.TpageBase = 8 + L.TpageBase + ((L.Flags & LayerTpageAlt) != 0 ? 0x80 : 0);
        _layerEvent.DrawModesAddr = buf + DrawModesOfs;
        _layerEvent.DrawModes = dm;
        _layerEvent.MaxDrawModes = MaxDrawModes;
        Event.Dispatch(_layerEvent);
        sp16 = _layerEvent.Sprites;
        dm = _layerEvent.DrawModes;

        for (int i = 0; i < 24; i++)
        {
            if (dm >= MaxDrawModes) break;
            int tpage = i + 8 + L.TpageBase;
            if ((L.Flags & LayerTpageAlt) != 0) tpage += 0x80;
            uint prim = buf + DrawModesOfs + dm * 12;
            AddPrim(m, ot, L.Order + i, prim, 2);
            m.WriteU32(prim + 4, 0xE1000000u | ((uint)tpage & 0x9FF));
            m.WriteU32(prim + 8, 0xE2000000u);
            dm++;
        }
    }

    static void AddPrim(IMemory m, uint ot, int idx, uint prim, uint len)
    {
        if ((uint)idx >= OtSize) return;
        uint entry = ot + (uint)idx * 4;
        uint old = m.ReadU32(entry);
        m.WriteU32(prim, len << 24 | (old & 0xFFFFFFu));
        m.WriteU32(entry, (old & 0xFF000000u) | (prim & 0xFFFFFFu));
    }
}
