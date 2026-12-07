# Marine Pollution — Ocean Discovery (VR Ocean Discovery application)

A complete, self-contained module that simulates marine pollution and turns it into a playable
environmental-awareness experience: an underwater dive site ("Coral Cove") where the player identifies, collects,
sorts and removes waste, stops the sources of pollution and watches the reef respond.

Everything lives in `Assets/MarinePollution/` and has its own assembly definitions, scene, input assets and
UI Toolkit assets. Only the VR player reaches outside the folder, and only for what a VR project needs: the XR packages in
`Packages/manifest.json`, the XR Plug-in Management / OpenXR settings (`Assets/XR`, `Assets/XRI` and the XR entry in
`ProjectSettings/EditorBuildSettings.asset`) and the toolkit's *XR Interaction Simulator* sample (`Assets/Samples`). It does **not**
modify the URP asset, `SampleScene` or any other team member's files.

## Play it

1. Open `Assets/MarinePollution/Scenes/MarinePollution_CoralCove.unity`.
2. Press **Play** and choose **Start** (the start screen only has Start, Sound on/off and Quit). You start on the deck of the dive boat: walk to the open stern and jump in.

Unity 6000.6 · URP 17.6 (Forward+) · Input System 1.20 · XR Interaction Toolkit 3.6 · XR Plug-in Management 4.7 · OpenXR 1.18.
The XR packages are already in the project's `Packages/manifest.json`; the module's assemblies reference them, so they must stay
installed even if you only play on the desktop.

### Controls

| Action | Keyboard & mouse | Gamepad |
|---|---|---|
| Swim | `W A S D` | Left stick |
| Look | Mouse | Right stick |
| Rise / dive | `Space` · `E` / `Ctrl` · `C` | `RB` / `LB` |
| Kick harder | `Shift` | Left-stick press |
| Grab / release · use tool | Left mouse | `RT` |
| Scan (hold) | Right mouse | `LT` |
| Choose tool | `1`–`4`, mouse wheel, `[` `]` | D-pad ◀ ▶ |
| Dive torch | `F` | D-pad ▲ |
| Informations · pause | `Tab` · `Esc` | Select · Start |
| Full-screen map (press again to close) | `M` | D-pad ▼ |
| Finish the dive (after chapter 6) | `Enter` | `Y` |
| Third-person / first-person view | `V` | – |

On the boat the movement keys walk (`W A S D`), `Shift` runs and `Space` / `E` (`RB`) jumps; on the stern platform the jump is a
dive leap into the water. In the water the keys are the swimming keys above.

### Play it in VR

The same scene is a real VR/XR experience (not a first-person controller): inside the `Diver` object it has an **XR Origin (VR Rig)** →
**Camera Offset** → **XR Camera** (head tracking), a **Left Controller** and a **Right Controller** that carry two visible black dive
gloves with a glowing blue trim (the fingers close with the grip and the index finger stays out with the trigger, so the hand can point), an
**XR Direct Interactor** (touch and grab with the hand), an **XR Ray Interactor** (a thin line that pulls debris up to 4 m away into the
hand; it starts a hand's length in front of the glove so the diver's own body never blocks it), a **Teleport Interactor** on the right controller (green arc, green landing area), an **XR Interaction Manager** under `Systems` and
the locomotion providers (snap turn, teleportation). Every piece of debris carries an **XR Grab Interactable**; the seabed is a **Teleportation
Area** and the stern of the boat a teleport pad. Nothing of the game was removed: the diver, the tools, the weight rule, the scanning and the bins are
shared, and without a headset the same scene still plays with the keyboard and mouse above.

* **With a headset:** plug it in (anything OpenXR: Meta Quest through Link, SteamVR, Windows Mixed Reality, HTC Vive, Valve Index) and press
  Play. The rig sees the headset and switches to VR by itself.
* **Without a headset:** the toolkit's *XR Interaction Simulator* starts by itself in the Editor when you press Play
  (`Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator`). It adds a headset and two controllers you drive from the keyboard:
  **`F` hands the mouse and keyboard over to the other hand** (left, right, left...) and **`B` moves both hands at the same time** (`F` goes back
  to one hand; the simulator's own `[` picks the left controller, `]` the right one and both together both hands, but pressed together a second
  time they switch the simulator to hand tracking: use `B`), `H` the head; the right mouse button turns mouse-look on and off; the mouse pointer
  aims the hand(s) that move; `W A S D Q E` move the player (the camera and the hands together); `G` grip, `T` trigger, `1` A / X, `2` B / Y,
  `3` stick click, `M` menu, `I J K L` the controller's stick; `Tab` takes the camera away from the hand(s) and gives it back (the keys then
  move the hand(s) alone) and `R` resets them. `F` and `B` keep the camera moving with the hands (the simulator drops it whenever a hand key is
  used, so they press `Tab` for you); if you switched the camera off with `Tab` they leave it off. `Left Shift` sends all of the controller
  keys (`G T 1 2 3 M I J K L`) to the left controller instead of the right one.
  A whole dive with the keys: `1` starts the dive; the pointer in the middle of the Game view, hold `3` (green arc) and let go to land on the
  seabed; `Left Shift + I` swims the way you look (`I` alone rises, `K` alone dives, `J` `L` turn, the arrow keys turn the head); the pointer on
  a piece of debris: `Left Shift + T` scans it and a tap on `G` (or one click of the left mouse button) pulls it into the hand.
  **The grip is a switch with the simulator: the hand stays closed after the tap**, so the piece stays in the hand while you swim
  (`Left Shift + I`, any other key); `G` (or a click) once more opens the hand and drops the piece gently where you are, it is never thrown.
  (Real controllers keep the usual "squeeze to hold, let go to drop".)

| Action | VR controller |
|---|---|
| Look | the headset |
| Swim | Left stick (towards where the head looks) |
| Rise / dive | Right stick up / down |
| Turn | Right stick left / right (snap turn, 45°) |
| Teleport | Hold the right stick click (green arc and landing area), release to go: onto the seabed or back onto the boat's stern deck |
| Grab with the hand | Put a glove on a piece of debris and squeeze the grip; let go to drop it or to sort it into a bin |
| Grab from afar | Point the thin ray at debris (up to 4 m) and squeeze the grip: it flies into the hand |
| Use the tool | Right trigger |
| Scan (hold) | Left trigger |
| Next tool | `B` |
| Dive torch | `X` |
| Informations | `Y` |
| Pause | Left menu button |
| Kick harder | Left stick click |
| Start the dive (briefing) · finish the dive | `A` |

Limits: the HUD and the menus are flat UI Toolkit screens drawn over the picture, which a headset does not show (in a headset the briefing
is a floating "Press A" prompt; the HUD, quiz and results appear on the desktop mirror only; turning them into world-space panels is the
next step); no XR Socket Interactors; the leaking drum still cannot be grabbed before it is sealed (a game rule, in VR too); the
automated tests drive simulated controllers, so a real headset is the one thing they cannot check.

### What the player is told

* **Arrows to the debris.** A slim vector arrow touches every free piece of debris in view; the three nearest carry their
  distance, and debris out of view is pointed at from an ellipse around the screen centre (nearest first, never more than
  eight, never two within 34 px, so a cluster reads as one direction). Identified debris takes the colour of its bin,
  unidentified debris is white, debris that is still leaking is amber. While an *identified* item is in hand, a larger bobbing arrow
  named after the bin (`PLASTIC`) hangs over the bin it belongs in; unidentified items get no such hint, so scanning still matters.
  Switch the arrows off in the pause menu (*Show debris markers*, stored in `UserPrefs.ShowMarkers`). They are for the dive, so they
  stay hidden while the diver is on the boat.
* **A yellow arrow for the turtle.** While the turtle is still caught in the net, a yellow arrow hangs over it when it is in view and
  points at it from the edge of the screen when it is not, whichever chapter is on the card; either way it carries the caption
  `TURTLE · 35 m` (beside an edge arrow the caption sits inside the view). It is added after the debris
  arrows, so the cap of eight never hides it, and it goes away once the turtle is free. It follows the same pause-menu switch as the
  debris arrows, but unlike them it is also there on the boat, because the dive starts there.
* **The map.** The corner map (switch it in the pause menu, *Show pollution map*) shows the turtle as a small top-down turtle icon: yellow
  with a pulsing ring while it is trapped, green once it is free (it follows the turtle as it swims off). `M` opens the same map as big
  as the screen (a square as tall as the screen, a 192 x 192 picture, one texel per metre, redrawn every 0.4 s, with the turtle named
  beside its icon); `M` again closes it. While the full-screen map is open the diver holds still and the tools sleep (the game goes on
  and `Esc`, `Tab` and `M` stay live); a pause or Informations closes it.
* **Result cards over the bin.** The bin that receives an item answers at once. Right: a green check card (*CORRECT BIN*, what
  was sorted, how many items are in the bin), the bin glows green and lights the water around it. Wrong: a red cross card
  (*WRONG BIN*, which bin refused it, and which bin it belongs in, in that bin's colour), the bin glows red, the item is flung out
  and the score toast shows the penalty. One card at a time, each over the bin concerned.
* **Steps.** Finishing an objective of the current chapter slides in a *STEP COMPLETE* banner that names the next step;
  finishing the chapter's last objective shows *CHAPTER n COMPLETE* with the lesson of the chapter and the bonus toast.
* **No tool bar, no tip line.** The HUD shows no list of tool slots and no "how to" text under the reticle: the chapter text names
  the tool key (*Press 3: seal the leaks.*). The one line left at the bottom of the screen appears only when the site is recovered,
  to say how to finish the dive.

## The experience

Six chapters. Nothing waits for a chapter: all four tools are in hand from the first second (keys `1`-`4` or the mouse wheel), and the
chapters can be done in any order. Every chapter is tracked from the start and finishes (with its lesson and bonus) the moment its
objectives are met; the mission card and the guidance arrow follow the first chapter that is not done yet. The dive ends when all six are done.

1. **Orientation dive** — scan unidentified debris, learn what it is, sort it into the right bin.
2. **Clear the dump site** — remove litter before it fragments into microplastics.
3. **Stop the leak** — seal corroded drums (sealant tool). The source must be stopped before cleaning up.
4. **Contain the oil** — soak the slick off the surface (sorbent skimmer).
5. **Free the turtle** — cut the tight net lines with the line cutter; leftover net must still be sorted.
6. **Reef recovery** — keep cleaning until the Ocean Health index reaches 70, then take a 5-question knowledge check.

Learning loop: **identify → collect → sort → see the consequence.** Scanning unlocks entries in the *Informations* screen (`Tab`; the Codex in the code): 24 kinds of debris
plus 7 topics: leaking drums, oil, ghost nets, microplastics, bleaching, sea turtles, bioaccumulation.
Each row of its list carries a status icon: a green check for what the player has found, a red cross and the words
*Not done yet* for what is still to do (the vector `StatusGlyph`, the same badge as on the bin cards). The right-hand pane
shows the selected entry's information in big white text, for every entry whether found or not (an entry not done yet
shows its description and why it matters, without a lock message); the screen has no green label above its title and no
footer note, and its CLOSE button is red (`btn--danger` in `Base.uss`).
Wrong-bin sorting is explained, not just punished. The results screen lists what the player learned and what they can do on land.

## The dive boat and the third-person diver

The dive starts **on the stern deck of a small dive boat**, seen over the diver's shoulder. Walk to the open stern (`W A S D`, hold
`Shift` to run), stand on the stern platform and press `Space`: the diver leaps, the body tips head-down, and at the surface the
splash throws foam and droplets while a burst of bubbles follows the dive down and the Animator hands the body from the dive pose
over to swimming. Anywhere else on the deck `Space` is an ordinary jump. `V` switches to the classic first-person view (the
briefing uses it too). Scanning, carrying, sorting, sealing, cutting and skimming are all visible on the character.

| Part | What it is |
|---|---|
| Boat | `BoatPlatform`: a kinematic hull that rides the same wave function the water surface renders (it bobs, pitches and rolls), reports the velocity of any point of the deck so the diver is carried without sliding, and marks the *dive zone* on the open stern. Built procedurally by `AssetLibrary.Boat.cs`: a 7.4 m launch with a lofted hull, deck, console, benches, tank rack, outboard, stern ladder and an open transom |
| Diver | a humanoid body (Kevin Iglesias' free *Human Character Dummy*) dressed at build time in a wetsuit, fins, mask, regulator, tank with BCD straps, wrist computer, torch and tool props (`AssetLibrary.Diver.cs`). `DiverAvatar` reads the physics diver, drives the Animator, tilts the body along the swim direction and carries the hold point, tool beam, torch and bubbles on the character |
| Camera | `ThirdPersonCamera` hangs off the head, so it turns exactly with the mouse and the reticle in the middle of the screen is still the aim ray (`DiverController.GetAim`: the focus detector, the skimmer and the HUD all use it). Its position is smoothed, pulled in by scenery, widened for the dive and kept under the surface while swimming |
| Splash | `WaterEntryEffects`: foam ring, droplets, bubble burst and a bubble trail at the entry point, plus a synthesised splash sound |

### Animator

`Generated/Animation/DiverAnimator.controller` (rebuilt by `BuildAll`) uses 27 humanoid clips in `Generated/Animation/Diver`:

| Layer | States and blend trees |
|---|---|
| **Base** | `DeckLocomotion` (1-D blend tree on `Speed`: idle, walk, run) · `JumpStart` → `JumpAir` → `Land` · `DiveStart` → `DiveAir` · `WaterEntry` · `Swim`: a 1-D tree on `MoveY` (descend · a 2-D freeform tree on `MoveX` / `MoveZ` with idle, forward, back and both strafes · ascend) · `SwimTurnLeft` / `SwimTurnRight` (turning on the spot) |
| **Actions** (override layer, mask = arms and fingers) | `None` · `Grab` → `Carry` → `Release` · `Scan` · `ReadyTool` → `Seal` / `Cut` · `ReadySkimmer` → `Skim` |

Parameters: floats `Speed MoveX MoveY MoveZ SwimSpeed Turn`; bools `Swimming Grounded Carrying Scanning ToolWorking`; int `Tool`
(0 hands, 1 cutter, 2 sealant, 3 skimmer); triggers `Jump Dive Entry Grab Release`. `DiverAvatar` is the only script that sets them.
Animator IK puts both hands on the sides of a carried item, points the working hand of a tool at its target, closes the left hand
on the skimmer's front grip and turns the head towards the aim.

The clips are **authored in code**: `DiverClipLibrary` describes every pose as bone rotations on a forward-kinematics rig and
`DiverClipFactory` samples it through Unity's `HumanPoseHandler` into humanoid muscle curves, so they play on any Humanoid avatar
and every loop is checked to be seamless. To use motion-capture clips instead, change `BuildDiverClips` in
`AssetLibrary.DiverAnimator.cs` (the controller is generated, so hand edits in the Animator window are overwritten by `BuildAll`).

### Limits

* The clips are stylised keyframed poses, not motion capture: readable and loop-safe, but not hand-animated polish. The project's
  rule of no purchase and no account left no swimming or diving clips to download (the usual free source, Mixamo, needs an Adobe
  login), which is why they are generated.
* The body is a neutral mannequin; another Humanoid model can replace it by changing `AssetLibrary.DiverFbxPath`.
* The view switch (`V`) has no gamepad button.

## What is simulated

| System | Model |
|---|---|
| Water | 3-wave surface (identical maths in C# and HLSL so floating litter rides the rendered waves), tide-modulated depth-dependent currents, eddies, orbital wave motion |
| Litter | Archimedes buoyancy, quadratic drag relative to the current, **waterlogging** (trapped air floods), **biofouling** (adds mass), friction threshold plus a little sediment adhesion so settled debris sleeps instead of skating along the bed. Sealed bottles, cans and tins float until they flood, then sink; light plastics only sink once growth weighs them down; foam never sinks; bags hover like jellyfish. Every type's numbers are in `ContentData.cs` |
| Spread | 64×64 advection–diffusion field for dissolved toxins and surface oil, advected by the current model, fed by leaks and decaying litter, sampled by the ecosystem, the atmosphere and the HUD map. Toxins run on a fast clock (`pollutionTimeScale`: a plume streams away from a leak within seconds); the oil film runs on a slow one (`oilTimeScale`) so a slick drifts and spreads over minutes and is still there for the player to skim |
| Consequences | Water turns murky olive near toxins; an oil slick blocks sunlight and light shafts; corals bleach; kelp/seagrass brown and droop; fish schools shrink and flee polluted water; dead fish appear near the drums; Ocean Health aggregates coral, fish, vegetation and water quality |
| Recovery | Health relaxes towards the equilibrium for the current stress (slow decline, faster recovery) so cleaning is visibly rewarded |

## Architecture

All game C# lives directly in `Assets/MarinePollution/Scripts`, with no sub-folders. The play-mode tests are the one
exception: NUnit tests need their own assembly, so they sit (also flat) in `Assets/MarinePollution/Tests`.
Everything in `Scripts` is one assembly, `OceanDiscovery.Pollution`; the editor-only builders are wrapped in
`#if UNITY_EDITOR`.

```
Scripts/  (one flat folder, grouped here by role)
  Core         PollutionEvents, GameEnums, Interfaces, data assets (WasteType, MissionDefinition, QuizBank, CodexDatabase, AudioBank,
               ExperienceSettings), ExperienceDirector, ScoreSystem, QuizSystem, CodexSystem
  Simulation   OceanWaves, OceanCurrentField, PollutionField, UnderwaterAtmosphere, CausticsAnimator, WaterSurface, FollowViewer
  Waste        BuoyantBody, WasteItem, WasteBin, LeakSource, OilSpill, GhostNet, NetStrand, GuidanceMarker
  Life         EcosystemManager, EcosystemMember, CoralColony, VegetationPatch, FishSchool, DeadFish, SeaTurtle, JellyfishDrifter
  Player       DiverInput, DiverController (swim + boat deck), FocusDetector, HeldItemController, DiverToolbelt + DiverTools (Grabber/Scanner, Cutter, Sealant, Skimmer), DiveTorch
  Avatar       DiverAvatar (Animator parameters, body tilt, hand IK, tool props), ThirdPersonCamera, BoatPlatform, WaterEntryEffects
  VR           XRPlayerRig (XR Origin, head and hand calibration, desktop fallback, floating briefing prompt), XRHandPose (finger curl of the gloves),
               XRDebrisGrab (WasteItem <-> XR Grab Interactable), XRTeleportMode + DiverTeleportProvider (arc, landing on the seabed or the deck),
               XRSimulatorHandSwitch (the letter F switches the simulator from one hand to the other, the letter B moves both hands)
  Missions     MissionManager (chapter runner; progress is read from cumulative stats, so nothing is missed)
  UI           UI Toolkit controllers (Hud, Briefing, Quiz, Codex, Pause, Results, Screen) + custom vector controls in UiElements (RingMeter, MiniMapView, MarkerLayer, StatusGlyph, TrendArrow, PauseIcon)
  Audio        AudioDirector, DiverBubbles, UserPrefs
  Editor       deterministic builders (meshes, textures, audio, materials, prefabs, terrain, scene): AssetLibrary*, AssetUtil, BuildPipeline,
               ContentData, PrefabKit, SceneComposer, SupportBuilders, WorldBuilder, MeshKit, Procedural*; the diver and the boat:
               AssetLibrary.Diver / .DiverAnimator / .Boat, DiverClipLibrary + DiverClips (humanoid clip authoring); the VR rig:
               SceneComposer.XR, AssetLibrary.XR (gloves, line material, landing marker), XRInputBuilder (MarinePollutionXR.inputactions)
Tests/           play-mode tests: scene integrity, full playthrough, physics, pollution, real input devices, the VR rig with simulated XR controllers, screenshots
Shaders/         Organic (sway/swim/flutter + bleaching + biofouling), Translucent, WaterSurface, LightShaft, OilSlick, Outline, Particle
UI/              UXML views, USS design system (Barlow), PanelSettings and theme
ThirdParty/      Poly Haven models and textures, Khronos fish, Barlow fonts, Kevin Iglesias character (see CREDITS.md)
Generated/       everything the builder produces (rewritten in place, GUIDs stay stable)
Data/            ExperienceSettings, WasteTypes, missions, quiz, codex, audio bank
```

Systems communicate through `PollutionEvents` (static, cleared on subsystem registration). Gameplay talks to
`DiverInput`/`DiverController`/`IFocusTarget` only, so the tracked headset and hands (`XRPlayerRig`) replace the desktop camera without
touching the rules: the HMD drives `DiverController.Head`, `DiverInput` reads the XR actions (`MarinePollutionXR.inputactions` and the
`XR` group of `MarinePollution.inputactions`), and the debris is grabbed through the toolkit (`XRDebrisGrab`) while `WasteItem`,
`HeldItemController` and the bins keep deciding what a grab, a carry and a release mean.

### UI

UI Toolkit only (UXML + USS + one `PanelSettings`); no Canvas, no UGUI, no TextMeshPro. Flat, instrument-style design
system in `UI/Styles/Base.uss` (tokens, typography, panels, buttons). The 3D bin labels and station sign are rendered from
the same USS (`Views/Labels.uxml`) by the bake test, so in-world signage and HUD share one typographic system.

## Rebuilding / extending

`Tools ▸ Ocean Discovery ▸ Build Marine Pollution Experience` regenerates every generated asset and the scene
(about 15 s). Batch mode:

```
Unity -batchmode -quit -projectPath <project> -executeMethod OceanDiscovery.Pollution.EditorTools.BuildPipeline.BuildAll
```

* Add litter: add a `WasteType` in `Editor/Build/ContentData.cs`, a visual in `AssetLibrary.Waste.cs`, place it in `SceneComposer.BuildDebris`.
* Rebalance: `Data/ExperienceSettings.asset` (currents, pollution speed, ecosystem rates, scoring).
* Education text lives in `ContentData.cs` (waste types, Codex topics, chapters, quiz).

## Testing

Window ▸ General ▸ Test Runner ▸ PlayMode, or in batch mode
`-runTests -testPlatform PlayMode`. Sixty-one tests:

| Test | What it proves |
|---|---|
| `SmokeTests` | the scene loads and renders frames |
| `FeedbackTests.EveryDebrisItemGetsAnArrow` | every piece of debris in view has an arrow touching it, off-screen debris is pointed at (at most eight arrows), the pause-menu switch hides them |
| `FeedbackTests.CarryingAScannedItemHighlightsItsBin` | an identified item in hand picks out its bin with a named arrow; an unidentified one does not |
| `FeedbackTests.BinTellsThePlayerWhenTheyAreWrongAndWhenTheyAreRight` | a wrong sort shows the red *WRONG BIN* card over that bin, glows red and says where the item goes; a right sort shows the green *CORRECT BIN* card and glows green; cards and glow clear by themselves |
| `FeedbackTests.FinishingAStepShowsTheStepBanner` | the *STEP COMPLETE* banner after the scan objective, *CHAPTER 1 COMPLETE* after the last one |
| `CodexContentTests` (4) | the microplastics note appears only under plastics, in the data and in the open Codex; the seal clamp is hidden in the baked drum pictures until the leak is sealed |
| `GameplayTests.EmptyInformationsShowsTheEntryText` | the empty Informations screen shows an entry's information in its right-hand pane, not a lock message |
| `GameplayTests.StationSignageReadsLeftToRightFromTheFront` | the station sign and bin labels are not mirrored |
| `GameplayTests.StartupDoesNotFloodGpuUploads` | the pollution field texture is not uploaded per prewarm step |
| `GameplayTests.SceneIsComplete` | debris, bins, leaks, oil, reef life, codex, guidance markers all exist; the cove starts unhealthy |
| `GameplayTests.FullPlaythroughCompletesAllChapters` | all six chapters, the quiz and the results screen, through the same code paths the player uses (Ocean Health 37 → 98) |
| `FreeOrderTests.EveryToolIsInHandAndChaptersCountInAnyOrder` | all four tools can be taken in hand at the start; chapters 3 and 5 finish (bonus paid) while chapter 1 is on the card, the card's numbers stay those of chapter 1, and the card then skips the finished chapters (1 → 2 → 4 → 6) |
| `TurtleGuideTests.YellowArrowPointsAtTheTrappedTurtleUntilItIsFree` | a yellow arrow is pinned to the screen edge toward the turtle when it is out of view, hangs over it with its name and distance when it is in view, goes off with the pause-menu switch and is gone once the turtle is free |
| `TurtleGuideTests.MapKeyOpensAFullScreenMapWithTheTurtleIcon` | both maps show the turtle's icon where the turtle is (yellow, green once free); `M` opens a square map as tall as the screen over the whole HUD, the turtle's icon is drawn in yellow in the picture and named, the diver holds still, and `M` or a pause closes it |
| `GameplayTests.BuoyantLitterFloatsSinksAndRests` | floating litter floats, flooded litter sinks, a tyre stays on the bed |
| `GameplayTests.SmallLitterOnTheSeabedIsTargetableWithSloppyAim` | small litter lying on the seabed can be targeted without a pixel-exact reticle |
| `GameplayTests.HealthBaselineHoldsUntilThePlayerActs` | the world does not heal itself and the oil slick does not vanish on its own |
| `GameplayTests.PollutionSpreadsAndRecovers` | a leak pollutes the water; sealing it lets the plume decay |
| `InputTests` | real Input System devices: W swims, mouse looks, Space rises, click grabs and releases, right-click scans, Esc pauses |
| `PerformanceTests` | frame pacing and garbage at 1080p with the HUD on |
| `ThirdPersonTests.BoatStartWalkRunJumpAndDiveIn` | the dive starts on the boat: `W` walks, `Shift` runs (the Animator's `Speed` blends idle, walk, run), `Space` jumps, `Space` at the stern dives; the diver hits the water with speed, the splash plays and the Animator ends in `Swim` |
| `ThirdPersonTests.DiveLeapArcIsAnimated` | the dive leap frame by frame: the dive clips play, the body tips head-down along the arc, the leap clears the open stern and reaches the water |
| `ThirdPersonTests.AnimatorControllerIsComplete` | humanoid avatar, both layers, every parameter and state, and all 27 clips (humanoid, correct loop flags) |
| `ThirdPersonTests.ViewSwitchAndCameraClearance` | `V` toggles third and first person and the reticle ray follows; the third-person camera never sits inside the hull, whichever way the player looks |
| `ThirdPersonActionTests.ScanGrabCarryAndSortAnimations` | scanning, grabbing, carrying (the item rides at the chest) and sorting into a bin play the matching action states and show or hide the scanner |
| `ThirdPersonActionTests.SealCutAndSkimAnimations` | sealant, cutter and skimmer each appear in hand and play their working state while doing their job (leak sealing, strand cutting, oil skimming) |
| `HudBoatMarkersTests.DebrisArrowsAppearOnlyInTheWater` | no debris arrows while the diver is on the boat (only the turtle's yellow arrow is there); the debris arrows come back once the diver is in the water |
| `HudTextTests.ChapterTextHasNoCounterAndEveryBriefIsShort` | no "CHAPTER n OF m" label in the mission card or the banner; the card and the banner show the same brief; every chapter brief is five words at most |
| `HudTextTests.HudHasNoToolBarAndNoTipLine` | no tool bar and no tip line in the HUD; the bottom line stays empty during the dive (and `FullPlaythroughCompletesAllChapters` checks that it still says how to finish once the site is recovered) |
| `InformationsTests.InformationsScreenShowsStatusIconsAndBigWhiteInformationForEveryEntry` | the *Informations* list has a check or a cross on every row (no dots), unfound rows read *Not done yet* with a red cross, a scanned item turns its row into a green check with its name; no green label above the title and no footer note, the CLOSE button is red; every one of the 32 entries, found or not, shows its information in big white text that fits the panel; the word "Codex" or "Undiscovered" appears on no screen |
| `MainMenuTests.StartScreenIsOneCentredMenuWithStartSoundAndQuit` | the start screen is one line, *Click START to play* (no line under it), and three buttons (Start, Sound, Quit), centred on the screen; Sound switches the master volume off and back on; Start begins the dive and hides the menu |
| `UiDefaultsTests.OnlyTheStartScreenIsVisibleUntilAControllerShowsAnother` | before Play only the start screen is visible (the Editor's Game view shows one screen, not every screen stacked): the HUD, Codex, pause, quiz and results views are hidden until their controller shows them |
| `ScreenTextTests.EveryInformationsTextIsOneShortLine` | every debris and topic text of the Informations pane is one short line (a few words, none longer than 50 characters), the persistence note included |
| `ScreenTextTests.InformationsPaneHasNoGreenLineAndEveryTextIsOneLine` | in every entry: no green kicker line, no dots, the texts never wrap, none is green and the values are white |
| `ScreenTextTests.WaterQualityShowsAnArrowInsteadOfADot` | the HUD's water quality is a green up arrow in good water and a down arrow beside a leaking drum, never a dot |
| `PauseMenuTests.PauseMenuTitleIsAWhitePausedWithAnIcon` | the pause menu opens with the word PAUSED in big white text and a white pause icon (a ring around two bars, checked in the rendered picture) in front of it, centred above the buttons; the old "DIVE PAUSED" line and "Take a breath" heading are gone |
| `SealRegressionTests` | holding the sealant on a leaking drum seals it (the reticle reports the drum as debris, so the tool finds the leak on the same object) |
| `XRPlayerTests.TheVrRigAppearsAndFollowsTheHeadsetAndControllers` | with a simulated headset and two simulated controllers the XR Origin (VR Rig), the XR Camera and both gloved hands appear, the camera follows the head and each hand follows its controller |
| `XRPlayerTests.TheBriefingShowsAFloatingPromptAndTheAButtonStartsTheDive` | in a headset the briefing is a floating "Press A" prompt (picture), and the `A` button starts the dive |
| `XRPlayerTests.HeadTurnsTheView` | turning the headset turns the camera and the aim |
| `XRPlayerTests.FingersCloseWithGripAndTriggerAndTheHandCanPoint` | the glove's fingers close with the grip, the index finger stays out with the trigger so the hand points (pictures: open, fist, pointing) |
| `XRPlayerTests.TheDirectInteractorGrabsDebrisWithTheGripAndLetsGo` | a glove on a bottle and the grip: the XR Direct Interactor grabs the XR Grab Interactable, the game counts the item as carried, the bottle follows the hand, the fingers close on it, and letting go drops it (picture) |
| `XRPlayerTests.TheRayInteractorPullsDistantDebrisToTheHand` | the ray line is drawn from the hand to a bottle 2 m away (picture), and the grip pulls the bottle into the hand (picture) |
| `XRPlayerTests.ALeakingDrumRefusesToBeGrabbed` | the glove touches a leaking drum but cannot take it (game rule, in VR too) |
| `XRPlayerTests.SnapTurnRotatesTheRigAroundTheHead` | the right stick sideways turns the rig 45° around the head, the head does not move |
| `XRPlayerTests.TheLeftStickSwimsTheDiverTheWayTheHeadLooks` | the left stick swims the diver towards where the head faces |
| `XRPlayerTests.TeleportOntoTheSeabedAndOntoTheBoatDeck` | a teleport request onto the seabed puts the head there 1.25 m above the sand; one onto the deck pad puts the diver standing on the boat |
| `XRPlayerTests.HoldingTheTeleportButtonShowsTheArcAndReleasingTeleports` | holding the right stick click draws the green arc down to the sand (picture), releasing it teleports the head to the green landing area |
| `XRPlayerTests.ACarriedPieceCanBeScannedAndSortedIntoTheBinByLettingGo` | the rules still hold with hands: a carried piece is scanned, and letting go over the right bin sorts it |
| `XRHandSwitchTests.TheLetterFSwitchesTheSimulatorFromOneHandToTheOther` | with the real XR Interaction Simulator running, the letter `F` hands the keyboard and mouse from one hand to the other and back, and the simulator's own `[` and `]` keys still work |
| `XRHandSwitchTests.TheLetterBMovesBothHandsAtTheSameTime` | the letter `B` moves both hands at once, a second `B` does not switch the simulator to hand tracking, and `F` goes back to one hand |
| `XRHandSwitchTests.TheCameraKeepsMovingWithTheHandsAfterFAndB` | after `F` (either hand) and after `B` the simulator still has the camera on, and `W` still moves the headset together with the hand(s) |
| `XRHandSwitchTests.ACameraThePlayerSwitchedOffWithTabStaysOffAfterFAndB` | with the camera switched off by `Tab`, `W` moves only the hand, `F` and `B` leave the camera off, and `Tab` brings it back with both hands |
| `XRSimulatorKeysTests.WithTheSimulatorKeysYouStartTheDiveGetIntoTheWaterAndSwim` | the real simulator and only its keys: `1` starts the dive, `3` held and released teleports into the water, `Left Shift + I` swims, `I` rises, the arrow keys turn the view and swimming still works after `F` |
| `XRSimulatorKeysTests.WithTheSimulatorKeysYouScanGrabCarryAndSortAPieceOfDebris` | the real simulator and only its keys: the pointer on a piece and `Left Shift + T` scan it, one tap on `G` takes it and the hand keeps it (through `Left Shift` and a swim with `Left Shift + I`, the piece stays at the hand and counts as carried), a second tap on `G` lets go and the piece is dropped, not thrown (slower than the diver who let it go) |
| `XRSimulatorKeysTests.WithTheSimulatorMouseAClickTakesAPieceAndAnotherClickLetsGo` | the real simulator and only the mouse: one quick click on a piece takes it, the hand keeps it while swimming with `Left Shift + I`, a second click lets go |
| `ShowcaseTests.CaptureTour` | writes reference screenshots of every major view (set `MP_SHOTS` to choose the folder) |
| `BakeTests.BakeStationSignage` | bakes the bin labels and station sign from `Labels.uxml` (UI Toolkit) into textures |

## Credits

See `CREDITS.md`.
