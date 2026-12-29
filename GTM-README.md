# Granny GTM

Granny in VR on Quest, with Gorilla Tag movement: you move by pushing off the floor and
walls with your hands. The thumbsticks do not move or turn you. You look by turning your
head.

Built with Unity 2020.3 (the Unity cloud build upgrades the 2018.2 project). Quest only.

## Controls

| | |
|---|---|
| Move | Touch a wall, floor or table with a hand and push or pull. Let go and you keep the speed. |
| Look | Turn your head. |
| Use, open, pick up, start the car | Right grip or A |
| Shoot the shotgun or crossbow | Right trigger |
| Hide, sleep, get in the car | X or Y |
| Hold to work on something (traps, fuel, the well) | Left grip or left trigger |
| Drop | B |
| Car forward / reverse | Either thumbstick forward / back |
| Back to the start screen | Hold the left menu button for 1.5 seconds |

Aim with your head: doors, items and traps are found by looking at them, as in the
original game.

## Start screen

Opens first. Point with either controller and pull the trigger (or press A / X).

- Pick one of the three characters and a fur colour.
- Pick the brightness: Dark is the original look, Brighter and Bright raise the light so
  you can see.
- PLAY loads the game.

The line under the title shows the build version and whether the headset and both
controllers were found. If it says `VR OFF`, the build is not running as a VR app.

## What changed in the original game

- `Assets/GTM/Scripts/GTMRig.cs` takes over the player in VR. Granny's own first person
  controller is switched off, the camera follows the headset, and the player object
  becomes a small body under the head so Granny's triggers, doors and hiding spots still
  work.
- `GTMLocomotion.cs` is the hand movement. `GTMInput.cs` reads the headset and
  controllers (Unity 2020 removed the old `InputTracking` calls, which is why the first
  VR build had dead hands).
- `GTMCameras.cs` handles every other camera (waking up, hiding, the car, the endings):
  they stay where the game puts them and your head turning is added on top. The first
  wake up is shown black and skipped past quickly.
- 19 of Granny's scripts now ask `GTM.GTMInput` instead of `Input` for key presses, so
  the controllers can stand in for E, R, F, Space, W, S, Escape and the left mouse button.
  Without a headset they behave exactly as before.

## Build

Unity cloud (cloud.unity.com): Unity 2020.3, Android, Mono, GLES3, min SDK 23. The
`Editor/GTMQuestBuild.cs` script switches on the Oculus loader before every Android
build and stops the build with a clear message if it could not, instead of producing a
flat 2D app.

- Look for lines starting with `GTM:` in the build log.
- On the headset the app runs as a normal Quest app (Unknown Sources in the library).

## Known gaps

- Granny's menus, prompts and the "Day 1" text are screen overlays, which a headset does
  not show. They are not visible in VR yet.
- None of this has been run on a headset by the person who wrote it. The hand movement
  numbers (`GTMLocomotion`: launchScale, maxSpeed, gravity, bodyDrop, bodyRadius) are
  the first things to tune.
- The Gilla body texture inside the supplied GLB is cut off (the PNG stops about 80% down).
  The missing part was filled in from the rest of the image.
- Not built yet: the settings room (only Granny, only Grandpa, both, extra locks, modes)
  and the computer for codes and multiplayer.
- `tools/convert.py` is the converter that made the character files from the GLBs.
