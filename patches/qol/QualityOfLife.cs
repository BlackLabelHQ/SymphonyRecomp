using RecompOne.Runtime.Context;
using RecompOne.Runtime.Memory;
using RecompOne.Runtime.Config;
using Sotn;

namespace Recompiled;

public static class QualityOfLifeOptions
{
    public static readonly Option<bool> ColorBlind = Options.Bool("qol.color_blind");
    public static readonly Option<bool> RemoveFlashing = Options.Bool("qol.remove_flashing");
    public static readonly Option<bool> BugFixes = Options.Bool("qol.bug_fixes");
    public static readonly Option<bool> ClearFile = Options.Bool("qol.clear_file");
    public static readonly Option<bool> AntiFreeze = Options.Bool("qol.anti_freeze");
    public static readonly Option<bool> InfiniteWingSmash = Options.Bool("qol.infinite_wing_smash");
    public static readonly Option<bool> UseEasySpellInput = Options.Bool("qol.easy_spell_input");
    public static readonly Option<bool> IncreaseInvincibilityFrames =
        Options.Bool("qol.invincibility_frames");

    public static readonly Option<bool> SkipPrologue = Options.Bool("qol.skip_prologue");

    public static readonly Option<bool> RestoreFairySong = Options.Bool("qol.fairy_song");
    public static readonly Option<bool> DebugHitboxes = Options.Bool("qol.debug_hitboxes");
    public static readonly Option<bool> DebugPrint = Options.Bool("qol.debug_print");
    public static readonly Option<bool> DebugStageSelect = Options.Bool("qol.debug_stage_select");
    public static readonly Option<bool> EasterEggs = Options.Bool("qol.easter_eggs", true);

    public static IEnumerable<Option<bool>> All =>
    [
        ColorBlind, RemoveFlashing, BugFixes, ClearFile, AntiFreeze, InfiniteWingSmash, UseEasySpellInput,
        IncreaseInvincibilityFrames, SkipPrologue, RestoreFairySong, DebugHitboxes, DebugPrint, DebugStageSelect, EasterEggs
    ];
}

internal class QualityOfLife
{
    public static bool ColorBlind;
    public static bool RemoveFlashing;
    public static bool BugFixes;
    public static bool ClearFile;
    public static bool AntiFreeze;
    public static bool InfiniteWingSmash;
    public static bool UseEasySpellInput;
    public static bool IncreaseInvincibilityFrames;
    public static bool SkipPrologue;

    /* Enhancements */
    public static bool RestoreFairySong;
    public static bool DebugHitboxes;
    public static bool DebugPrint;
    public static bool DebugStageSelect;
    public static bool EasterEggs;

    public static void Load()
    {
        /* Toggles */
        ColorBlind = QualityOfLifeOptions.ColorBlind;
        RemoveFlashing = QualityOfLifeOptions.RemoveFlashing;
        BugFixes = QualityOfLifeOptions.BugFixes;
        ClearFile = QualityOfLifeOptions.ClearFile;
        AntiFreeze = QualityOfLifeOptions.AntiFreeze;
        InfiniteWingSmash = QualityOfLifeOptions.InfiniteWingSmash;
        UseEasySpellInput = QualityOfLifeOptions.UseEasySpellInput;
        IncreaseInvincibilityFrames = QualityOfLifeOptions.IncreaseInvincibilityFrames;
        SkipPrologue = QualityOfLifeOptions.SkipPrologue;

        /* Enhancements */
        RestoreFairySong = QualityOfLifeOptions.RestoreFairySong;
        DebugHitboxes = QualityOfLifeOptions.DebugHitboxes;
        DebugPrint = QualityOfLifeOptions.DebugPrint || QualityOfLifeOptions.DebugStageSelect;
        DebugStageSelect = QualityOfLifeOptions.DebugStageSelect;
        EasterEggs = QualityOfLifeOptions.EasterEggs;
    }

    //note to eldrich from flaffy, later if possible try using the Pallete class, it has some helper functions to easy this out!
    public static void DebugStageSelectPost(CpuContext c, IMemory m)
    {
        if (!QualityOfLife.DebugStageSelect) return;
        m.WriteU32(0x8003C734, 4);
        m.WriteU32(0x80073060, 0);
        m.WriteU32(0x8006C39C, 0);
        m.WriteU32(0x8006C3A0, 0);
    }

    public static void Apply(CpuContext c, IMemory m)
    {
        // Colorblind Fixes
        if (QualityOfLife.ColorBlind == true)
        {
            UInt32 pomist_clut_addr = 0x800da9d6;
            UInt32 powolf_clut_addr = 0x800da976;
            UInt32 fobat_clut_addr = 0x800da8f6;

            UInt16[] pom_new_pal = [0x8001, 0x8004, 0x8802, 0x9004, 0x9805, 0xa006, 0xac07, 0xb027, 0xc448, 0xfc69, 0xfc89, 0xfcaa, 0xfccb, 0xfd0e, 0xfe3f];
            UInt16[] pow_new_pal = [0x8421, 0x8464, 0x8481, 0x8d21, 0x8da2, 0x99a3, 0xa5e3, 0x9a24, 0x8e66, 0x86e7, 0x8789, 0x8ba8, 0xa38c, 0xb790, 0xe7db];
            UInt16[] fob_new_pal = [0x8045, 0x84cb, 0x9049, 0xa071, 0xa895, 0xb0f8, 0xc13c, 0xad5c, 0x9d9e, 0x8dff, 0x8a5f, 0x8aff, 0xa75f, 0xc39f, 0xebff];

            foreach (UInt16 pal in pom_new_pal)
            {
                m.WriteU16(pomist_clut_addr, pal);
                pomist_clut_addr = pomist_clut_addr + 2;
            }
            foreach (UInt16 pal in pow_new_pal)
            {
                m.WriteU16(powolf_clut_addr, pal);
                powolf_clut_addr = powolf_clut_addr + 2;
            }
            foreach (UInt16 pal in fob_new_pal)
            {
                m.WriteU16(fobat_clut_addr, pal);
                fobat_clut_addr = fobat_clut_addr + 2;
            }

        }

        // clear File application
        if (QualityOfLife.ClearFile == true)
        {
            m.WriteU8(0x8003bde0, 0x02);
        }

        // Anti-Freeze application
        //Console.WriteLine("this runs");
        if (QualityOfLife.AntiFreeze == true)
        {
            //Console.WriteLine("this was true");
            if (m.ReadU8(0x80097420) == 0x03)
            {
                //Console.WriteLine("this was three");
                m.WriteU8(0x80097420, 0x00);
            }
        }

        // Infinite Wing Smash application
        if (QualityOfLife.InfiniteWingSmash == true)
        {
            m.WriteU8(0x80137ffc, 0x00);
        }
   
        if (QualityOfLife.DebugHitboxes)
        {
            m.WriteU16(0x800BD1C0, 1);
            m.WriteU16(0x801362B0, 1);
        }
        if (QualityOfLife.DebugPrint)
        {
            var snap = c.Snapshot();
            c.A0 = 0xFFFFFFFFu;
            SoTN_main.FntFlush(c, m);
            c.Restore(snap);
        }
 }

    public static void EasySpellInput(CpuContext c, IMemory m)
    {
        // Easy Mode application
        // Spells
        if (QualityOfLife.UseEasySpellInput == true)
        {
            // ↑ + L2 makes Soul Steal go
            if (m.ReadU16(0x80097490) == 0x1001)
            {
                m.WriteU16(0x80138fd8, 0x07); // Soul Steal step 7
                m.WriteU16(0x80138fda, 0x10); // Soul Steal Timer = 10 fr
                m.WriteU16(0x80097494, 0x80); // Button Tapped = Sq
            }
        }
        {
            // ↓↓ + L2 makes Tetra Spirit go
            if (m.ReadU16(0x80097490) == 0x4001)
            {
                m.WriteU16(0x80138fd0, 0x07); // Soul Steal step 7
                m.WriteU16(0x80138fd2, 0x10); // Soul Steal Timer = 10 fr
                m.WriteU16(0x80097494, 0x80); // Button Tapped = Sq
            }
        }
        {
            // → | ← + L2 makes Hellfire go
            if (m.ReadU16(0x80097490) == 0x2001 || m.ReadU16(0x80097490) == 0x8001)
            {
                m.WriteU16(0x80138fcc, 0x04); // Soul Steal step 7
                m.WriteU16(0x80138fce, 0x10); // Soul Steal Timer = 10 fr
                m.WriteU16(0x80097494, 0x80); // Button Tapped = Sq
            }
        }
    }
    public static void EasyWingInput(CpuContext c, IMemory m)
    {
        if (QualityOfLife.UseEasySpellInput == true)
        {
            // L2 makes Bat go
            if ((UInt16)(m.ReadU16(0x80097494) & 0x0001) == 0x0001) // mask check for L2
            {
                m.WriteU16(0x80137ff4, 0x07); // Smash step 7
                m.WriteU16(0x80137ff8, 0x10); // Smash Timer = 10 fr
            }
        }
    }
    public static void EasyGravInput(CpuContext c, IMemory m)
    {
        bool EnactJump=false;
        if (QualityOfLife.UseEasySpellInput == true)
        {
            // L2 makes Boots go
            if(Inventory.HasRelic(Relic.GravityBoots)){
                if ((UInt16)(m.ReadU16(0x80097494) & 0x0001) == 0x0001)
                {
                    if (m.ReadU16(0x80073404) < 3)
                    {
                        if ((UInt16)(m.ReadU16(0x80097490) & 0xc000) == 0xc000 || (UInt16)(m.ReadU16(0x80097490) & 0x6000) == 0x6000 || (UInt16)(m.ReadU16(0x80097490) & 0xf000) == 0x0000)
                        {
                            EnactJump = true;
                        }
                    }
                }
                if ((UInt16)(m.ReadU16(0x80097494) & 0x0001) == 0x0001)
                {
                    if (m.ReadU16(0x80073404) == 4 && (UInt16)(m.ReadU16(0x80072f64) & 0x0001) == 1)
                    {
                        EnactJump = true;
                    }
                }
                if (EnactJump == true)
                {
                    c.A0 = 1;
                    SoTN_dra.HandleGravityBootsMP(c, m);
                    if (c.V0 == 0)
                    {
                        SoTN_dra.DoGravityJump(c, m);
                    }
                }
            }
        }
    }

    public static bool EasyIFrames(CpuContext c, IMemory m)
    {
        if (c.A0 == 0x00 || QualityOfLife.IncreaseInvincibilityFrames == false)
        {
            return true;
        }
        c.A1 += 0x04;
        return true;
    }

    public static bool RemoveFlashes(CpuContext c, IMemory m)
    {
        if (QualityOfLife.RemoveFlashing == true)
        {
            return false;
        }
        return true;
    }
}
