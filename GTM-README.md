# Granny GTM

Granny in VR on Quest, with Gorilla Tag movement: you move by pushing off the floor with
your hands. The thumbsticks do not move or turn you. You look by turning your head. You
are the Gorilla Tag gorilla.

Built with Unity 2020.3 (the Unity cloud build upgrades the 2018.2 project). Quest only.
Android package name: `com.JKDHorrorJacob.GrannyGTMVR`. Uninstall older builds with other
names, this one installs over its own earlier builds.

## Controls

| | |
|---|---|
| Move | Touch the floor or the top of a table with a hand and push or pull. Let go and you keep the speed, so pushes launch you. |
| Look | Turn your head. |
| Grab, open, use, start the car | **Grip** (either hand, or A). Point the controller at it. There is no laser or dot on the hands any more: the game's own ring shows on what you can use. |
| Hold to work on something (traps, fuel, the well) | Hold grip |
| Drop what is in your hand | B |
| Shoot the shotgun or crossbow | Trigger |
| Press a button in a menu | Trigger on the button |
| Hide, sleep, get in the car | X or Y |
| Car forward / reverse | Either thumbstick forward / back |
| Back to the start screen | Hold the left menu button for 1.5 seconds |

Whatever you pick up is shown in the hand you picked it up with and stays there until you
drop it. A dropped thing lands with the game's own noise, which Granny comes to look at.
Let go of it while swinging your arm and it flies off with your hand's speed, so you can
throw something to pull her away from you.

## Moving

This is the locomotion of the Gorilla Locomotion package (see Credits), not an imitation
of it. A hand that touches a surface sticks to it, and while it stays planted your body
moves the opposite way. The speed you had while pushing is kept when the hand lets go, so
you launch and fall back under gravity, and a hand that lands on the floor stops the fall.

- **Your hands are your hands.** The virtual hands are exactly where the controllers are,
  no stretched arms. The gorilla's arms reach from its shoulders to them.
- **Your size.** The house is about 2.2 game units to the metre (Granny is 4.3 units tall,
  the old player was 4.27). The whole player is scaled by that (`GTMWorld.Scale`), so what
  you see and touch is the size of a person in a normal house, and you stand a little
  lower than Granny (your eyes are about 3.0 units up, her head is at 3.97).
- **The floor you stand on is 30 cm above the real floor** (`GTMWorld.FloorLift`). A small
  bend or lean puts a hand on it. Crouch as much as you like: the body follows.
- **Walls are slippery.** A surface that leans more than about 57 degrees from flat
  (walls, ceilings, the sides of furniture, doors) stops a hand and lets it slide along,
  but nothing grips and nothing pushes you, so you cannot climb away from Granny. Floors,
  stairs and the tops of things grip as before.
- Trigger volumes (the house is full of them) and Granny's own player object are never
  surfaces. Only solid things are.
- Your body is a capsule under your head that follows you sideways, so you cannot walk or
  lean through a wall, but it stands on a floor that stays put, so you can crouch and
  stand up as you like. Gravity is stronger by the same factor as the scale, so falling
  feels like it does for a person.
- Nothing can divide by a zero frame time, and a controller that drops out of tracking
  for a moment does not fling you.

## Start screen

Opens first. Point with either controller and pull the trigger (or press A / X). Text is
white with a black outline, in Fredoka One.

- **How hard is Granny**: Practice (she is not in the house), Easy, Normal, Hard, Extreme
  (fog, a harder Granny and the extra lock). The choice is written to the game's own saved
  settings (`DiffData`, `fogOnExtreme`) before the house loads, so the game reads it the
  way it would have read its own menu.
- **Extra lock**: one more lock on the way out (`twoLocksOnOff`). Extreme always has it,
  so the switch is locked on there.
- **Fur colour**: six colours for the gorilla. It is the Gorilla Tag gorilla only, there
  are no other models to pick.
- The house is always at full brightness, there is nothing to choose.
- PLAY loads the game in the background and shows how far it is.

The lines under it show the build version, whether the headset and both controllers were
found, and the last problem the game logged (see "If it crashes").

## When Granny gets you

When she catches you your view is pulled round to her and held on her: you cannot look
away for the first half second, after that only a little, and the world turns you back.
She swings the bat (the game's own "Hit" animation, which it plays itself only on the last
chance; here it is played every time) and the game's own blood, sound, fade to black and
wake up follow. Falling and the spider are not Granny and are left as the game has them.
Your hands stay where your hands are, and the head stays live.

## The day

The game shows "Day N" as a picture on its screen. Those pictures are switched off and
`GTMDayScreen` shows DAY 1 to 5 (and the extra day) in front of your eyes instead, fading
in and out the way the game fades its own picture: at the start of the game and after every
night you lose.

## Bear traps

When a trap closes on you your head is held inside a small circle around it (35 cm) and
nothing launches you, but you can look around and use your hands. Hold grip for two
seconds to take it off (the game's own rule). While you are caught the hand you last used
is pointed at the trap for you. If the trap's own trigger does not fire because of the
shape of the player's body, it is told when you stand over it.

## Light

Granny is pitch black on purpose: no ambient light, dark textures, and a few lamps. In a
headset that is simply unplayable, so `GTMLight` lights the house itself: a strong
ambient light (it has to be well above 1 because the textures are dark), a soft light from
above, and a neutral reflection so shiny things are not black. The forest and the ending
get the same. The 60 odd realtime shadows are switched off.

## Messages and buttons

Granny draws its text, hints, black screens and buttons on top of the screen, which a
headset does not have. `GTMHud` turns each of them into a panel in the world in front of
you (drawn by its own camera, so walls cannot hide it). Black screens and blood fill the
view, the ring that shows what you can use sits on it, and the trigger presses the game's
own buttons. The always-on dot in the middle of the screen is switched off.

## Speed

The headset draws everything twice, so: no shadows, one pixel light for each object, 4x
hardware anti-aliasing (`ProjectSettings/QualitySettings.asset`, the level Android uses),
no HDR buffers, any full-screen image effect on a camera is switched off, fixed foveated
rendering (the edges drawn coarser, less on the start screen so the text is sharp), the
gorilla is nine draw calls (one pass, no fur shells), the text is asked from the font at
the size it is read at, and nothing in the per-frame code allocates.

## What changed in the original game

- `Assets/GTM/Scripts/GTMRig.cs` takes over the player in VR. Granny's own first person
  controller is switched off, the camera follows the headset, and the player object
  becomes a thin body under the head so Granny's triggers, doors and hiding spots still
  work. It is also made for the forest and the ending.
- `GTMGorilla.cs` is the movement. `GTMInput.cs` reads the headset and controllers.
  `GTMWorld.cs` holds the scale and the floor lift.
- `GTMDeath.cs`: the catch (view held on Granny), the day screen, the bear trap hold.
- `GTMInteract.cs`: every script of the game that looks where the player looks (pick up,
  doors, flashlight, shotgun, crossbow, traps, well, fuel) is pointed at the hand
  instead, and carried things are shown in the hand.
- `GTMCharacterStage.cs` is the start screen, `GTMLabel.cs` the outlined text,
  `GTMSettings.cs` the difficulty and lock, `GTMPerformance.cs` the speed settings.
- `GTMLight.cs`, `GTMHud.cs`, `GTMCameras.cs` (every other camera: waking up, hiding, the
  car, the endings; they stay where the game puts them and your head turning is added on
  top).
- 19 of Granny's scripts ask `GTM.GTMInput` instead of `Input` for key presses, so the
  controllers stand in for E, F, R, Space, W, S, Escape and the left mouse button.
  Without a headset they behave exactly as before.
- All textures in `Assets/Texture2D` were imported uncompressed at up to 2048 pixels,
  about 3 GB of memory for the house, more than a headset app can have. Their import
  settings now say compressed and at most 1024 pixels (about 200-400 MB). That, loading
  the house in the background and switching off shadows are the fix for the crashes.

## Build

Unity cloud (cloud.unity.com): Unity 2020.3, Android, Mono, GLES3, min SDK 23. The
`Editor/GTMQuestBuild.cs` script switches on the Oculus loader and sets the package name
before every Android build and stops the build with a clear message if it could not,
instead of producing a flat 2D app.

- Look for lines starting with `GTM:` in the build log.
- On the headset the app runs as a normal Quest app (Unknown Sources in the library).

## If it crashes

The start screen prints the last error the game logged, and says so when the previous run
did not end normally (and where it was). Tell me that line. The game also tries to free
memory by itself when the system says memory is short.

## Known gaps

- None of this has been run on a headset by the person who wrote it, or in Unity at all:
  it has been compiled against the Unity API, not played. The numbers that decide how it
  feels are in `GTMWorld.cs` (scale, floor lift), `GTMSettings.cs` (body size, launch
  strength) and at the top of `GTMGorilla.cs` (the package's own values, the wall angle).
- Assumptions that need a look on the headset: that a headset takes the eye distance from
  the scale above the camera (it is used to make the player the size of the house); that
  Granny's "Hit" animation plays on her when it is asked for; that the bear trap's own
  trigger fires for the player's body.
- Granny's own touch-screen buttons (the old on-screen pause button and the like) are
  not usable in VR. The pause menu is not reachable.
- The cameras the game uses for hiding places and the endings keep the game's own scale,
  so the world looks a little bigger there.
- Not built yet: the settings room (only Granny, only Grandpa, both, more modes) and the
  computer for codes and multiplayer.
- `tools-gtm/convert.py` is the converter that made the character files from the GLBs.

## Credits and licence

The movement is based on GorillaLocomotion by Another-Axiom
(https://github.com/Another-Axiom/GorillaLocomotion), used under the MIT licence:

```
MIT License

Copyright (c) 2021 Another-Axiom

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

The game is Granny, decompiled by Bas Heemskerk (https://github.com/BasHeemskerk/Granny-Decompiled).

The text in the menus is set in Fredoka One by Milena Brandao, used under the SIL Open Font
Licence 1.1 (the font file and the licence are in `Assets/GTM/Resources/GTM/Fonts/`).

The gorilla is the Gorilla Tag model supplied with the project.
