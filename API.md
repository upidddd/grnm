# Granny Modding API

Lets anyone change how Granny plays without touching the game files. A mod is a `.cs` file (script) or a `.grnm` file (built package) in the `GrannyMods` folder. Switch mods on and off in the main menu: **Mods**.

## A mod in one minute (nothing to install)

1. Make a text file `MyMod.cs` in the `GrannyMods` folder (**Mods** > **Open Folder**).
2. Paste the example below, change something and save.
3. Go back to the game: the mod is already running. Save again and it updates. No restart.

The whole mod is one `.cs` file in `GrannyMods`:

```csharp
// name: Call Granny
// author: me
// description: Press G and Granny comes to you.

WhenGameStarts(() => Message("Run!"));

OnKey(KeyCode.G, () => Granny.GoTo(Player.Position));
```

If the file has a mistake, the game shows the line number at the bottom of the screen, and the Mods menu says why the mod did not load. Fix it, save, done.

To share a mod, send the file. Your friend puts it into their own `GrannyMods` folder.

## Short commands

```csharp
OnKey(KeyCode.G, () => { });          // a key
EachFrame(() => { });                 // every frame
Every(5f, () => { });                 // every 5 seconds
After(2f, () => { });                 // once, in 2 seconds

WhenGameStarts(() => { });            WhenDayStarts(day => { });
WhenCaught(() => { });                WhenEscaped(() => { });
WhenPickedUp(item => { });            WhenDropped(item => { });
WhenHid(() => { });                   WhenLeftHiding(() => { });
WhenChaseStarts(() => { });           WhenChaseEnds(() => { });

Message("text", 3f);                  // big text on screen
Show("id", "text", Anchor.TopLeft);   // a line that stays
Hide("id");
Log("to the log");
var speed = Setting("speed", 5f);     // speed.Value is saved
```

## A bigger mod (C# project)

Needs the .NET 8 SDK. Run these in the `grnm` folder (the clone, inside the Granny folder).

```
.\new-mod.cmd MyMod          create a project from the template
(edit Mods\MyMod\Mod.cs)
.\build.cmd MyMod            build GrannyMods\MyMod.grnm
```

The game can stay open: it reloads the new `.grnm` by itself. Set the name, author and description in `mod.json`.

## What is inside a .grnm

A plain zip: `mod.json`, `mod.dll` and everything from `assets/`. Read a packed file with `Ctx.GetResource("assets/picture.jpg")`.

## The mod class

```csharp
public class Mod : GrannyMod
{
    public override void OnEnable()  { }   // switched on
    public override void OnDisable() { }   // switched off: undo what you changed directly
    public override void OnUpdate()  { }   // every frame
    public override void OnSceneLoaded(string scene) { }
}
```

There are also `OnLateUpdate`, `OnFixedUpdate`, `OnGUI` and `OnQuit`.

Scenes: `SplashScreen`, `Menu`, `ForestScene`, `Scene` (the house), `EndScene`.

## Events

| Method | When |
|---|---|
| `OnGameStarted()` | you got out of bed for the first time |
| `OnDayStarted(int day)` | a new day began |
| `OnPlayerCaught()` | Granny got you |
| `OnEscaped()` | you got out of the house |
| `OnItemPickedUp(string item)` / `OnItemDropped(string item)` | you took or dropped an item |
| `OnPlayerHid()` / `OnPlayerLeftHiding()` | you got into or out of a hiding place |
| `OnChaseStarted()` / `OnChaseEnded()` | Granny saw you or lost you |

## Granny

```csharp
Granny.Exists, Granny.Position, Granny.Speed, Granny.CanSeePlayer, Granny.IsFrozen, Granny.DistanceToPlayer
Granny.SetSpeed(this, 8f);   Granny.ResetSpeed(this);
Granny.Freeze(this);         Granny.Unfreeze(this);
Granny.GoTo(point);          // she goes to check the spot, as if she heard something
Granny.Teleport(point);
Granny.Raw                   // the game's own EnemyAIGranny script
```

## Player

```csharp
Player.Position, Player.Feet, Player.Camera, Player.IsAwake, Player.IsCrouching, Player.IsHidden, Player.IsCaught
Player.Teleport(point);
Player.SetSpeed(this, 9f);   Player.ResetSpeed(this);
Player.IsLookingAt(point, 20f);
```

Everything set with `SetSpeed` and `Freeze` is undone by itself when the mod is switched off.

## Items

```csharp
foreach (var item in Items.All())        // everything lying in the house
    Log(item.Name + " " + item.Position);

Items.Find("teddy");
Items.Move(item, point);
Items.Held                               // what you hold, or null
Items.TakeAway();                        // the held item disappears
```

Names in `Items.All()` are the game's tags (`exitkey`, `hammer`, `teddy`, full list in `Granny.ItemTags`). `Items.Held` can differ in letter case (`exitKey`), so compare ignoring case.

## Game

```csharp
Game.InHouse, Game.Scene
Game.Day                  // 1..5, can be set
Game.Difficulty           // the custom difficulty picked in Options, or ""
Game.Restart();           Game.MainMenu();
Game.KillPlayer();        // does nothing while a godmode mod is on
```

## Text on screen

```csharp
Hud.Label(this, "id", "line 1\nline 2", Anchor.TopLeft, 30);
Hud.Remove(this, "id");
Hud.Message("Run!", 3f, Color.red);
```

The font matches the game menu. Sizes are given for 1080p and scale by themselves. Labels are cleared when the scene changes.

## Human figures

```csharp
var man = Spawn("friend", Color.red);        // removed by itself when the mod is switched off
man.Root.transform.position = Player.Feet;      // 4 units tall, like you
man.Play("Walk");                             // Idle, Walk, Run, Jump, Death
EachFrame(() => man.Update());
```

The model is "Man" by Quaternius (CC0, poly.pizza). `Character.Spawn` is the same without the automatic cleanup.

## Your own difficulty

```csharp
public override void OnEnable()  => Difficulty.Register(this, "MY HARDCORE", "EXTREME");
public override void OnDisable() => Difficulty.Unregister("MY HARDCORE");
public override void OnUpdate()
{
    if (!Difficulty.IsActive("MY HARDCORE")) return;
    ...
}
```

It appears in Options > Difficulty. The second argument is the normal difficulty the game runs underneath your rules: `EASY`, `NORMAL`, `HARD`, `EXTREME`.

## Settings and shared flags

```csharp
var volume = Setting("Volume", 1f);
volume.Value = 0.5f;  MelonPreferences.Save();

Granny.SetFlag("godmode", true);     // other mods can see it
Granny.GetFlag("godmode");
```

## Changing the game's own code

`Ctx.Harmony` is a normal Harmony instance. The game's classes are in the `Il2Cpp` namespace (`using Il2Cpp;`).

## What does not work in this game

Parts of Unity were stripped when the game was built. Calling them gives `Method unstripping failed` or crashes:

- `Sprite.Create`: use `RawImage` instead;
- rotating `GUI.matrix`, and `Camera.allCameras`: they crash;
- `Font.CreateDynamicFontFromOSFont`: use `Hud`;
- `Screen.SetResolution`: does nothing.

If you change a material or another shared resource, keep the original and give it back when leaving the house and in `OnDisable`, or the main menu will stay broken.

## Debugging

Log file: `MelonLoader\Latest.log`. Write to it with `Log(...)`. Mod errors show up there, and if a mod failed to load the reason is shown in the Mods menu.

## Starting a project

`new-mod.cmd MyMod` copies `Template` into `Mods\MyMod`; `build.cmd MyMod` builds it into `GrannyMods\MyMod.grnm`.
