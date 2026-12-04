using System.Globalization;
using System.Reflection;
using System.Text;
using RecompOne.Runtime.Bios;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Hle;
using RecompOne.Runtime.Memory;
using Sotn;
using StbImageSharp;

namespace Recompiled;

public static class SecretCredits
{
    public static string Credits =
    """
    CASTLEVANIA
    SYMPHONY OF THE NIGHT
    RECOMPILATION


    A fan project made with love by


    Flaffymg
    DerpPrincess
    wowjinxy
    MottZilla
    eldri7ch



    * SPECIAL THANKS *


    * SymphonyRecomp contributors *

    SkySSAU
    Aceearly1993
    kia100
    GrandMasterEdge



    * Konami and Sony *

    For creating this amazing game
    For making Life more enjoyable
    to all of us


    * The Decompilation Project *

    A big thanks to the decomp project
    and all people involved in it.
    Without it, this project
    would not be possible.

    Xeeynamo
    bismurphy
    sozud
    gamezter
    JoshSchreuder
    hohle
    sonicdcer
    ProjectOblivion


    Onenutmcgee
    joshlory
    synamaxmusic
    ser-pounce
    mkst
    SestrenExsis
    mrmidi
    cram0
    mathisto
    PancakeFriday
    frog404
    christianpaez
    rossimo
    eibrunocorrea
    TomoshibiAkira
    thekiss1864
    dezgeg
    amelenty
    Pyromuffin
    Max-Clark
    NotExactlySiev
    Tegoliro
    bryanr1992
    piratesephiroth
    roeming
    shresthasurav
    TalicZealot
    xanderhall
    Xm3Ga
    ayushrakesh
    gretfrage
    nyxojaele
    smb123w64gb
    Eunonti4815162342
    mishrasamiksha
    Rainchus
    OlivierDoriath
    MrSynAckSter
    kpanicc
    syrofx
    Mamotromico
    bhargavshirin



    And YOU!


    Thank you for playing!














    Weeping may endure for a night,
    but joy cometh in the morning

    Stay strong out there <3
    """;
    
    public static float CreditsSeconds = 100f;
    
    public static float FadeInSeconds = 3f;
    public static float FadeOutSeconds = 2f;
    public static float ImageZoom = 1.12f;
    public static float WaveAmplitude = 2.5f;
    public static float WaveLength = 120f;
    public static float WaveSpeed = 0.015f;
    
    public static float MusicFadeOutSeconds = 3f;
    public static float MusicFadeInSeconds = 4f;
    public static float SongFadeOutSeconds = 2f;
    public static uint SecretSongAddress = 0x800BA07C; //fucking finally aaaaaa
    public static int SecretSongSlot = 3;
    public static int SecretSongVab = 0;
    public static bool SecretSongLoop = true; //its not long enough to loop but maybe if the credits ever get too big =/
    
    const uint GameState = 0x8003C734;
    const uint CurrentBufferPtr = 0x8006C37C;
    const uint BackbufferX = 0x8006C39C;
    const uint BackbufferY = 0x8006C3A0;
    const uint DrawOfs = 0x04;
    const uint DispOfs = 0x60;
    const uint OtOfs = 0x474;
    const int OtSize = 0x200;
    const int Order = OtSize - 1;
    const int GameMainMenu = 8;
    const int FramesPerSecond = 60;
    
    const uint CdVolume = 0x8013B668;
    const uint MuteCd = 0x80139020;
    const uint SeqInfo = 0x800BD1E0;
    const uint SeqPointers = 0x80138F84;
    const uint SeqPlayingId = 0x80139810;
    const uint SeqAccessNum = 0x8013B658;
    
    static readonly Button[] Sequence =
    [
        Button.Up, Button.Up, Button.Down, Button.Down,
        Button.Left, Button.Right, Button.Left, Button.Right,
        Button.Select, Button.Start
    ];
    
    enum Phase { Idle, FadeIn, Rolling, FadeOut }
    
    static Phase _phase;
    static int _progress;
    static int _frame;
    static int _wave;
    
    static int _space = -1;
    static bool _spaceTried;
    
    static int _text = -1;
    static int _textWidth, _textHeight;
    static string? _textSource;
    static int _textLayoutWidth;
    
    static bool _audio;
    static short _savedCd;
    static byte _savedMute;
    static uint _songPointer;
    static float _cdLevel = 1f;
    static float _cdTarget = 1f;
    static bool _songStarted;
    static bool _songFading;
    static float _songLevel;
    static int _songIndex;
    static byte _songMode;
    
    public static void PreUpdateGame(CpuContext c, IMemory m)
    {
        if (!QualityOfLife.EasterEggs || m.ReadU32(GameState) != GameMainMenu)
        {
            if (_phase != Phase.Idle) StopSong(c, m);
            _phase = Phase.Idle;
            _progress = 0;
            return;
        }
        
        if (_phase != Phase.Idle)
        {
            SwallowInput(m);
            return;
        }
        
        ushort tapped = m.ReadU16(Game.PadsAddr + 4);
        if (tapped == 0) return;
        
        if ((tapped & (ushort)Sequence[_progress]) != 0) _progress++;
        else if ((tapped & (ushort)Button.Up) != 0) _progress = _progress >= 2 ? 2 : 1;
        else _progress = 0;
        
        if (_progress < Sequence.Length) return;
        
        _progress = 0;
        _phase = Phase.FadeIn;
        _frame = 0;
        SwallowInput(m);
        StartAudio(m);
    }
    
    public static void PostUpdateGame(CpuContext c, IMemory m)
    {
        UpdateAudio(c, m);
        if (_phase == Phase.Idle) return;
        
        int fadeIn = Math.Max(1, (int)(FadeInSeconds * FramesPerSecond));
        int rolling = Math.Max(1, (int)(CreditsSeconds * FramesPerSecond));
        int fadeOut = Math.Max(1, (int)(FadeOutSeconds * FramesPerSecond));
        
        _frame++;
        _wave++;
        float alpha;
        float scroll = 0f;
        bool text = false;
        switch (_phase)
        {
            case Phase.FadeIn:
                alpha = Math.Min(1f, _frame / (float)fadeIn);
                if (_frame >= fadeIn) Advance(Phase.Rolling);
                break;
            case Phase.Rolling:
                alpha = 1f;
                scroll = Math.Min(1f, _frame / (float)rolling);
                text = true;
                if (_frame >= rolling)
                {
                    Advance(Phase.FadeOut);
                    _songFading = true;
                }
                break;
            default:
                alpha = Math.Max(0f, 1f - _frame / (float)fadeOut);
                if (_frame >= fadeOut) Advance(Phase.Idle);
                break;
        }
        
        Draw(m, alpha, scroll, text);
    }
    
    static void StartAudio(IMemory m)
    {
        if (!_audio)
        {
            _savedCd = (short)m.ReadU16(CdVolume);
            _savedMute = m.ReadU8(MuteCd);
        }
        _audio = true;
        _cdTarget = 0f;
        _songStarted = false;
        _songFading = false;
        _songLevel = 1f;
    }
    
    static void UpdateAudio(CpuContext c, IMemory m)
    {
        if (!_audio) return;
        
        float down = 1f / Math.Max(1f, MusicFadeOutSeconds * FramesPerSecond);
        float up = 1f / Math.Max(1f, MusicFadeInSeconds * FramesPerSecond);
        _cdLevel = _cdLevel > _cdTarget ? Math.Max(_cdTarget, _cdLevel - down) : Math.Min(_cdTarget, _cdLevel + up);
        
        m.WriteU16(CdVolume, (ushort)(short)MathF.Round(_savedCd * _cdLevel));
        m.WriteU8(MuteCd, _cdTarget <= 0f && _cdLevel <= 0f ? (byte)1 : _savedMute);
        
        if (!_songStarted && !_songFading && _cdLevel <= 0f) StartSong(c, m);
        
        if (_songFading)
        {
            if (_songStarted && SongPlaying(m))
            {
                _songLevel = Math.Max(0f, _songLevel - 1f / Math.Max(1f, SongFadeOutSeconds * FramesPerSecond));
                int seq = (int)MathF.Round(m.ReadU8(SeqInfo + (uint)_songIndex * 3) * _songLevel);
                Call(c, m, SoTN_main.SsSeqSetVol, m.ReadU16(SeqAccessNum), (uint)seq, (uint)seq);
                if (_songLevel <= 0f) StopSong(c, m);
            }
            else
            {
                StopSong(c, m);
            }
        }
        
        if (_cdTarget >= 1f && _cdLevel >= 1f)
        {
            m.WriteU16(CdVolume, (ushort)_savedCd);
            m.WriteU8(MuteCd, _savedMute);
            _audio = false;
        }
    }
    
    static void StartSong(CpuContext c, IMemory m)
    {
        _songIndex = Math.Clamp(SecretSongSlot, 1, 5);
        _songStarted = true;
        uint pointer = SeqPointers + (uint)_songIndex * 4;
        _songPointer = m.ReadU32(pointer);
        m.WriteU32(pointer, SecretSongAddress);
        uint mode = SeqInfo + (uint)_songIndex * 3 + 2;
        _songMode = m.ReadU8(mode);
        m.WriteU8(mode, (byte)(((SecretSongVab & 0xF) << 4) | (SecretSongLoop ? 1 : 0)));
        Call(c, m, SoTN_dra.PlaySfx, 0x200u | (uint)_songIndex);
    }
    
    static bool SongPlaying(IMemory m) => m.ReadU8(SeqPlayingId) == _songIndex && _songIndex != 0;
    
    static void StopSong(CpuContext c, IMemory m)
    {
        if (_songStarted)
        {
            if (SongPlaying(m)) Call(c, m, SoTN_dra.StopSeq);
            m.WriteU8(SeqInfo + (uint)_songIndex * 3 + 2, _songMode);
            m.WriteU32(SeqPointers + (uint)_songIndex * 4, _songPointer);
            _songStarted = false;
        }
        _songFading = false;
        _cdTarget = 1f;
    }
    
    static void Call(CpuContext c, IMemory m, Action<CpuContext, IMemory> fn, uint a0 = 0, uint a1 = 0, uint a2 = 0)
    {
        var snap = c.Snapshot();
        c.A0 = a0;
        c.A1 = a1;
        c.A2 = a2;
        fn(c, m);
        c.Restore(snap);
    }
    
    static void Advance(Phase next)
    {
        _phase = next;
        _frame = 0;
    }
    
    static void SwallowInput(IMemory m)
    {
        m.WriteU16(Game.PadsAddr + 0, 0);
        m.WriteU16(Game.PadsAddr + 4, 0);
        m.WriteU16(Game.PadsAddr + 6, 0);
    }
    
    static void Draw(IMemory m, float alpha, float scroll, bool text)
    {
        if (alpha <= 0f) return;
        if (!EnsureSpace()) return;
        
        uint buffer = m.ReadU32(CurrentBufferPtr);
        if (buffer == 0) return;
        uint draw = buffer + DrawOfs;
        uint disp = buffer + DispOfs;
        int bx = (int)m.ReadU32(BackbufferX);
        int by = (int)m.ReadU32(BackbufferY);
        int left = (short)m.ReadU16(draw + 0x00) - (short)m.ReadU16(draw + 0x08) - bx;
        int top = (short)m.ReadU16(draw + 0x02) - (short)m.ReadU16(draw + 0x0A) - by;
        int width = (short)m.ReadU16(draw + 0x04);
        int height = (short)m.ReadU16(draw + 0x06);
        if (width <= 0 || height <= 0) return;
        
        int area = (short)m.ReadU16(disp + 0x04);
        if (area <= 0 || area > width) area = width;
        int margin = Display.WideMargin(area) + 2;
        float pixel = 4f / 3f * height / area;
        
        GpuPrims.SetOrderingTable(buffer + OtOfs, OtSize);
        
        byte cut = (byte)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255);
        float x0 = bx + left + (width - area) / 2, y0 = by + top;
        float x1 = x0 + area;
        Shade(x0 - margin, y0, x1 + margin, y0 + height, cut);
        
        byte shade = (byte)Math.Clamp((int)MathF.Round(alpha * 128f), 0, 128);
        float tall = Math.Max(height, (area + WaveAmplitude * 2f) * pixel) * Math.Max(1f, ImageZoom);
        float wide = tall / pixel;
        float sx = x0 + (area - wide) / 2f;
        float sy = y0 + (height - tall) / 2f;
        for (int row = 0; row < height; row++)
        {
            float py = y0 + row;
            float v0 = (py - sy) / tall;
            float v1 = (py + 1 - sy) / tall;
            float dx = WaveAmplitude * MathF.Sin(row * MathF.Tau / WaveLength + _wave * WaveSpeed);
            float lx = Math.Max(x0, sx + dx), rx = Math.Min(x1, sx + wide + dx);
            if (rx <= lx) continue;
            float u0 = (lx - sx - dx) / wide, u1 = (rx - sx - dx) / wide;
            GpuPrims.Quad(Order,
                new PrimVertex(lx, py, u0, v0, shade, shade, shade),
                new PrimVertex(rx, py, u1, v0, shade, shade, shade),
                new PrimVertex(lx, py + 1, u0, v1, shade, shade, shade),
                new PrimVertex(rx, py + 1, u1, v1, shade, shade, shade),
                _space, semiTrans: true, blend: 1, raw: false);
        }
        
        if (!text) return;
        if (!EnsureText(m, (int)(area * pixel) - 32)) return;
        
        float tw = _textWidth / pixel;
        float tx = x0 + (area - tw) / 2f;
        float ty = y0 + height - (height + _textHeight) * scroll;
        GpuPrims.Quad(Order,
            new PrimVertex(tx, ty, 0f, 0f, shade, shade, shade),
            new PrimVertex(tx + tw, ty, 1f, 0f, shade, shade, shade),
            new PrimVertex(tx, ty + _textHeight, 0f, 1f, shade, shade, shade),
            new PrimVertex(tx + tw, ty + _textHeight, 1f, 1f, shade, shade, shade),
            _text, raw: false);
    }
    
    static void Shade(float l, float t, float r, float b, byte cut)
    {
        GpuPrims.Quad(Order,
            new PrimVertex(l, t, cut, cut, cut),
            new PrimVertex(r, t, cut, cut, cut),
            new PrimVertex(l, b, cut, cut, cut),
            new PrimVertex(r, b, cut, cut, cut),
            semiTrans: true, blend: 2, raw: false);
    }
    
    static bool EnsureSpace()
    {
        if (_space >= 0) return true;
        if (_spaceTried) return false;
        _spaceTried = true;
        
        var asm = Assembly.GetExecutingAssembly();
        string? name = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(".eastereggs.space.png", StringComparison.OrdinalIgnoreCase));
        if (name == null) return false;
        using var stream = asm.GetManifestResourceStream(name);
        if (stream == null) return false;
        var img = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        _space = GpuPrims.RegisterImage(img.Data, img.Width, img.Height);
        return _space >= 0;
    }
    
    const int GlyphSize = 16;
    const int GlyphRows = 15;
    const int GlyphBytes = 30;
    const int LineHeight = 18;
    const int SpaceWidth = 6;
    const int Tracking = 1;
    
    static bool EnsureText(IMemory m, int layoutWidth)
    {
        layoutWidth = Math.Max(64, layoutWidth);
        if (_text >= 0 && _textSource == Credits && _textLayoutWidth == layoutWidth) return true;
        
        var lines = Layout(m, Credits, layoutWidth);
        int width = layoutWidth;
        int height = Math.Max(1, lines.Count * LineHeight);
        byte[] rgba = new byte[width * height * 4];
        
        for (int l = 0; l < lines.Count; l++)
        {
            var glyphs = lines[l];
            int lineWidth = LineWidth(glyphs);
            int pen = (width - lineWidth) / 2;
            int baseY = l * LineHeight;
            foreach (var g in glyphs)
            {
                if (g.Address != 0)
                {
                    for (int y = 0; y < GlyphRows; y++)
                    {
                        int bits = (m.ReadU8(g.Address + (uint)(y * 2)) << 8) | m.ReadU8(g.Address + (uint)(y * 2 + 1));
                        for (int x = g.Left; x <= g.Right; x++)
                        {
                            if ((bits & (0x8000 >> x)) == 0) continue;
                            int px = pen + x - g.Left;
                            if ((uint)px >= (uint)width) continue;
                            int i = ((baseY + y) * width + px) * 4;
                            rgba[i] = rgba[i + 1] = rgba[i + 2] = rgba[i + 3] = 255;
                        }
                    }
                }
                pen += g.Advance;
            }
        }
        
        if (_text >= 0) GpuPrims.ReleaseImage(_text);
        _text = GpuPrims.RegisterImage(rgba, width, height);
        _textWidth = width;
        _textHeight = height;
        _textSource = Credits;
        _textLayoutWidth = layoutWidth;
        return _text >= 0;
    }
    
    readonly record struct Glyph(uint Address, int Left, int Right, int Advance);
    
    static int LineWidth(List<Glyph> line)
    {
        int w = 0;
        foreach (var g in line) w += g.Advance;
        return Math.Max(0, w - Tracking);
    }
    
    static List<List<Glyph>> Layout(IMemory m, string text, int maxWidth)
    {
        var lines = new List<List<Glyph>>();
        foreach (string paragraph in text.Replace("\r", "").Split('\n'))
        {
            var line = new List<Glyph>();
            int width = 0;
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var glyphs = new List<Glyph>();
                int wordWidth = 0;
                foreach (char ch in Plain(word))
                {
                    var g = GlyphOf(m, ch);
                    glyphs.Add(g);
                    wordWidth += g.Advance;
                }
                
                int needed = line.Count == 0 ? wordWidth : SpaceWidth + wordWidth;
                if (line.Count > 0 && width + needed > maxWidth)
                {
                    lines.Add(line);
                    line = new List<Glyph>();
                    width = 0;
                    needed = wordWidth;
                }
                
                if (line.Count > 0) line.Add(new Glyph(0, 0, 0, SpaceWidth));
                line.AddRange(glyphs);
                width += needed;
            }
            lines.Add(line);
        }
        return lines;
    }
    
    static string Plain(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString();
    }
    
    static Glyph GlyphOf(IMemory m, char ch)
    {
        ushort sjis = ToSjis(ch);
        uint addr = sjis == 0 ? 0xFFFFFFFFu : KromFont.Krom2RawAdd(sjis);
        if (addr == 0xFFFFFFFFu) return new Glyph(0, 0, 0, SpaceWidth);
        
        int mask = 0;
        for (int y = 0; y < GlyphRows; y++)
            mask |= (m.ReadU8(addr + (uint)(y * 2)) << 8) | m.ReadU8(addr + (uint)(y * 2 + 1));
        if (mask == 0) return new Glyph(0, 0, 0, SpaceWidth);
        
        int left = 0, right = GlyphSize - 1;
        while ((mask & (0x8000 >> left)) == 0) left++;
        while ((mask & (0x8000 >> right)) == 0) right--;
        return new Glyph(addr, left, right, right - left + 1 + Tracking);
    }
    
    static ushort ToSjis(char ch)
    {
        if (ch >= '0' && ch <= '9') return (ushort)(0x824F + (ch - '0'));
        if (ch >= 'A' && ch <= 'Z') return (ushort)(0x8260 + (ch - 'A'));
        if (ch >= 'a' && ch <= 'z') return (ushort)(0x8281 + (ch - 'a'));
        return ch switch
        {
            ',' => 0x8143,
            '.' => 0x8144,
            ':' => 0x8146,
            ';' => 0x8147,
            '?' => 0x8148,
            '!' => 0x8149,
            '_' => 0x8151,
            '-' => 0x815D,
            '/' => 0x815E,
            '\'' => 0x8166,
            '"' => 0x8168,
            '(' => 0x8169,
            ')' => 0x816A,
            '[' => 0x816D,
            ']' => 0x816E,
            '+' => 0x817B,
            '=' => 0x8181,
            '<' => 0x8183,
            '>' => 0x8184,
            '$' => 0x8190,
            '%' => 0x8193,
            '#' => 0x8194,
            '&' => 0x8195,
            '*' => 0x8196,
            '@' => 0x8197,
            _ => 0
        };
    }
}
