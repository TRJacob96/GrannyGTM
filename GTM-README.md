# Granny GTM

Granny in VR on Quest, with Gorilla Tag movement: you move by pushing off the floor and
walls with your hands. The thumbsticks do not move or turn you. You look by turning your
head.

Built with Unity 2020.3 (the Unity cloud build upgrades the 2018.2 project). Quest only.
Android package name: `com.JKDHorrorJacob.GrannyGTMVR`. It is a different name from the
earlier builds (`com.granny.gtm`), so it installs next to them: uninstall the old one.

## Controls

| | |
|---|---|
| Move | Touch the floor, a wall or a table with a hand and push or pull. Let go and you keep the speed, so pushes launch you. |
| Look | Turn your head. |
| Grab, open, use, start the car | **Grip** (either hand, or A). Point the controller at it: the laser shows what you are pointing at. |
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

Changes made so that it works in Granny's house:

- Your virtual hands reach further than your real hands (about 1.6 times as far from the
  head), so a hand hanging at your side reaches the floor. Your body stays the size you
  picked, and the arms of the character you picked stretch to follow.
- Trigger volumes (the house is full of them) and Granny's own player object are never
  surfaces. Only solid things are.
- Your body is a capsule under your head that follows you sideways, so you cannot walk or
  lean through a wall, but it stands on a floor that stays put, so you can crouch and
  stand up as you like.
- Nothing can divide by a zero frame time, and a controller that drops out of tracking
  for a moment does not fling you.

## Grandpa and his shotgun

The start screen has a row "Who chases you": **Granny**, **Grandpa** or **Both** (the default is Both).
With Grandpa only, Granny is switched off and kept off.

He turns up in the house about 25 seconds after you start, a good way from you, and walks around.
When he sees you (he looks in the direction he faces, and notices you at any angle inside 7 m) he comes
closer, stops about 9 m away and raises the shotgun. A red line points at you. It follows you at first,
then turns bright and **locks about 0.4 s before the shot**, so a quick move after that makes him miss.
He reloads for a few seconds and comes again. Hiding in a bed, a coffin or the car hides you from him too.

The blast is a bright cluster that flies at 16 m/s, slow enough to see. If it reaches your head or body
you are shot: red, black, and back to the start screen.

**Parry:** hold something in your hand (the flashlight, a plank, a wrench, anything you can pick up) and
**swing it into the blast** as it passes. The item has to be inside the blast (half a metre around it) and
the hand has to be moving (at least 1.1 m/s, with 0.12 s of grace). Holding the item still does nothing.
A parried blast breaks into sparks. It does not fly back and it cannot hurt him: Grandpa has no health
and nothing in the game hurts him. Numbers to tune are at the top of `GTMShell.cs` (speed, parry radius,
swing speed) and `GTMGrandpa.cs` (aim time, lock time, ranges).

His model, textures and clips (idle, walk, search, shootGun) are in `Assets/GTM/Resources/GTM/Grandpa`.
`Editor/GTMGrandpaImport.cs` sets them up (legacy animation, textures capped at 1024 / 512 px).
The sounds are made in code.

## Start screen

Opens first. Point with either controller and pull the trigger (or press A / X).

- Pick one of the three characters and a fur colour.
- Brightness: Dark is the original look. Bright, Brighter and Full light the whole house
  (the default is Full).
- Body size: Small, Medium or Large. Large is the default and is a little smaller than
  Granny (about 1.4 m to the middle of the head, she is 1.75 m).
- PLAY loads the game in the background and shows how far it is.

The lines under it show the build version, whether the headset and both controllers were
found, and the last problem the game logged (see "If it crashes").

## Light

Granny is pitch black on purpose: no ambient light, dark textures, and a few lamps. In a
headset that is simply unplayable, so `GTMLight` lights the house itself: a strong
ambient light (it has to be well above 1 because the textures are dark), a soft light from
above, a lamp that follows your head, and a neutral reflection so shiny things are not
black. The forest and the ending get the same. The 60 odd realtime shadows are switched
off (they cost a great deal on a headset and are not needed with this much light).

## Messages and buttons

Granny draws its text, hints, black screens and buttons on top of the screen, which a
headset does not have. `GTMHud` turns each of them into a panel in the world in front of
you (drawn by its own camera, so walls cannot hide it). Black screens and blood fill the
view, the crosshair rings sit where your laser lands, and the laser can press the game's
own buttons with the trigger.

## What changed in the original game

- `Assets/GTM/Scripts/GTMRig.cs` takes over the player in VR. Granny's own first person
  controller is switched off, the camera follows the headset, and the player object
  becomes a thin body under the head so Granny's triggers, doors and hiding spots still
  work. It is also made for the forest and the ending.
- `GTMGorilla.cs` is the movement. `GTMInput.cs` reads the headset and controllers.
- `GTMInteract.cs`: every script of the game that looks where the player looks (pick up,
  doors, flashlight, shotgun, crossbow, traps, well, fuel) is pointed at the hand
  instead, and carried things are shown in the hand.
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
- The first build after this change re-imports every texture and takes longer.
- On the headset the app runs as a normal Quest app (Unknown Sources in the library).

## If it crashes

The start screen prints the last error the game logged, and says so when the previous run
did not end normally (and where it was). Tell me that line. The game also tries to free
memory by itself when the system says memory is short.

## Known gaps

- None of this has been run on a headset by the person who wrote it. The numbers that
  decide how it feels are in `GTMSettings.cs` (body sizes, launch strength) and at the top
  of `GTMGorilla.cs` (the package's own values).
- Granny's own touch-screen buttons (the old on-screen pause button and the like) are
  not usable in VR. The pause menu is not reachable.
- The Gilla body texture inside the supplied GLB is cut off (the PNG stops about 80% down).
  The missing part was filled in from the rest of the image.
- Not built yet: the settings room (only Granny, only Grandpa, both, extra locks, modes)
  and the computer for codes and multiplayer.
- `tools/convert.py` is the converter that made the character files from the GLBs.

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
