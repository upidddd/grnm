<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/grnm-dark.svg">
  <img alt="grnm" src="assets/grnm-light.svg" width="240">
</picture>

```text
grnm is a mod loader for Granny 1.3, on top of MelonLoader. It adds a
Mods button to the main menu, loads mods from one .grnm file or a single
.cs script, reloads them while the game is running and gives them a small
C# API. It comes with no mods: it is what mods are built on.


install

    Needs your own copy of Granny 1.3, MelonLoader 0.7 and the .NET 8
    SDK. Install MelonLoader into the game, start the game once, then in
    the game folder (next to Granny.exe):

    git clone https://github.com/upidddd/grnm.git
    cd grnm
    build.cmd

    The loader goes to Mods\GrannyModLoader.dll. Start the game: the
    main menu has a Mods button.

    To update, run git pull and build.cmd again in the grnm folder.


adding mods

    .grnm files and .cs scripts go into GrannyMods\, next to Granny.exe.
    The Mods menu turns them on and off and reloads them.
    A mod that fails to load says why there. The full log is
    MelonLoader\Latest.log.


writing a mod

    new-mod.cmd MyMod       a project in Mods\MyMod, from Template
    build.cmd MyMod         builds GrannyMods\MyMod.grnm

    Or drop a .cs file into GrannyMods\: it is compiled when the game
    starts. The API is in API.md.


not included

    No game files.


credits

    The human figure is "Man" by Quaternius, CC0. The logo is set in
    Mainzer Fraktur, SIL Open Font License.


bugs

    https://github.com/upidddd/grnm/issues
```
