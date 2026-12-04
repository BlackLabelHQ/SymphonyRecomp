# pre-release 1.3.0 (this is a pre-release for 1.0.0)
this is a pre-release, it has a lot of new stuff and wasnt tested as much as a full release, so expect some bugs, please report anything you find!

heads up: if you lowered the interface scale to work around the giant UI on linux with display scaling, set it back to 100%

# Changes
- Improved performance
- Improved widescreen extension tiles
- Fixed the dark fog in the Underground Caverns not covering the widescreen area
- The frozen frame shown during room transitions now covers the whole widescreen area
- Fixed the background destruction in the prologue flickering on the widescreen margins for a frame
- Fixed post richter battle cutscene in the Castle Keep triggering before the battle widescreen
- Fixed the spike room in the Catacombs in widescreen
- Improved room extension color detection
- Added debug options to the quality of life menu (hitboxes, debug print and stage select)
- Added an "Extra" section to the quality of life menu with a toggle for easter eggs (enabled by default), try typing a secret code used by konami on the save selection screen ;)
- Fixed jittering on animated sprites replaced by asset packs (like richter's legs)
- Fixed replaced mirrored sprites being off by one pixel
- Reworked the BIOS font to fix broken glyphs
- Improved controller rebinding and added a controller graphic
- Added a setting to choose the fullscreen monitor (only shows up with more than one monitor)
- Fixed the interface being way too big on linux (wayland) with display scaling enabled (this was not fully tested on other systems)
- Fixed a crash on the memory editor
- Fixed camera getting stuck when going back down stairs in prologue
- Fixed quit option crashing the game
- ModHub now points to thunderstore page while our embended mod hub is not ready
- vram to vram copies when performed on the draw area now uses the high-res viewport instead of the mirror one
- Fixed blackout mod

Just to reinterate, this is a pre-release version, some stuff is not yet fully tested or finished

# Dependencies

You're required to install [dotnet 10 runtime](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0) to run the recomp, otherwise the game will not open, ideally also make sure to install [OpenAL](https://www.openal.org/downloads/), as of the current version no further dependencies are required

you can find instructions downloading dotnet 10 for linux systems that dont have it on their packages [here](https://wiki.archlinux.org/title/.NET), or you can run "run.sh" wich will install dotent if not available and execute sotn for you


U U D D L R L R SELCT START