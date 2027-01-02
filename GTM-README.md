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
| Grab, open, use, fix, press: everything you do with a hand | **Grip** (either hand; A does it too). Point the controller at it. There is no laser or dot on the hands any more: the game's own ring shows on what you can use. |
| Hold to work on something (traps, fuel, the well) | Hold grip |
| Drop what is in your hand | B, or just **let go of the grip** you picked it up with |
| Hide, sleep, get in the car (and out again) | **Grip**, when the hand is not pointing at anything else it could use (see below). X or Y does it too, always. |
| Start the car, drive it | **Grip** starts the engine, then forward or reverse with the same grip. The thumbsticks, forward / back, work too. X or Y gets you out of the car. |
| Press a button in the game or in a menu | **Grip** or trigger on the button |
| Shoot the shotgun or crossbow | Trigger |
| The menu: a small panel over your left hand | **Click** the left menu button (click it again to close it). Point at it with the right hand; trigger, grip or A presses. In the forest walk the button still skips the walk, as before. |

**One button for the hand.** Granny's own code used separate keys for using things (E and
F) and for hiding (R). The grip is both, and it decides from what the game is offering the
hand at that moment (`GTMInteract.UpdateOffers`, `GTMInput`):

- The game shows a ring when the hand points at something it can pick up, open or use, and
  it switches on a prompt while you can fill the fuel tank, turn the well handle, place a
  plank or pull a bear trap open, and the car's start, forward and reverse buttons while
  they can be used. While any of those is there, a squeeze **uses** it and never hides you.
- When there is nothing, a squeeze **hides** you if you stand by a bed, a wardrobe or the
  car (it gets you into the car), and lets you out of a bed or a wardrobe again. Inside
  the car the car's own buttons always come first, so X or Y is the way out of it.
- A squeeze at a button floating in front of you (the intro's SKIP, the endings) presses
  it, when nothing else is on offer.

Whatever you pick up is shown in the hand you picked it up with and stays there until you
drop it. A dropped thing lands with the game's own noise, which Granny comes to look at.
Let go of it while swinging your arm and it flies off with your hand's speed, so you can
throw something to pull her away from you. See "Held things" and "Fingers".

## Moving

This is the locomotion of the Gorilla Locomotion package (see Credits), not an imitation
of it. A hand that touches a surface sticks to it, and while it stays planted your body
moves the opposite way. The speed you had while pushing is kept when the hand lets go, so
you launch and fall back under gravity, and a hand that lands on the floor stops the fall.

- **Your hands are your hands.** The virtual hands are exactly where the controllers are,
  no stretched arms. The gorilla's arms reach from its shoulders to them.
- **Your size.** The house is about 2.2 game units to the metre (Granny is 4.3 units tall,
  the old player was 4.27). The whole player is scaled by that (`GTMWorld.Scale`), so what
  you see and touch is the size of a person in a normal house.
- **You are always tiny.** There is no height choice any more. The floor you stand on is
  70 cm above the real floor (`GTMSettings.FloorLift`, a constant; the smallest of the old
  choices was 62 cm), so a small bend puts a hand on it and your head is that much lower
  in the house: with your eyes 1.6 m above the real floor they are 0.9 m above the virtual
  one, about 2 units up, and Granny's head is at 3.97. Crouch as much as you like: the
  body follows. If it feels too small or too big, that one number is the thing to change.
- **The hand is a ball in the middle of the visible hand**: 12 cm ahead of the controller
  and 7.5 cm across (`GTMWorld.HandReach`, `GTMWorld.HandRadius`). It used to be near the
  wrist, so the fingers went through the floor before anything was touched and the ground
  felt out of reach. The visible wrist is still exactly on the controller, and things you
  carry stay where they were in the hand.
- **Walls grip a little, and are hard to climb.** A surface that leans more than about 57
  degrees from flat (walls, the sides of furniture, doors) still stops a hand, and a push
  straight off it is given in full. A pull along it moves you only half as much sideways
  (`wallGrip` 0.5), a pull that would lift you up it only a tenth (`wallClimb` 0.1) and one
  that lowers you 0.6 (`wallFall`); the hand slides by the rest. You can steady yourself
  on a wall, slide down it and push off it, but climbing one takes a long time, so it is
  no way to get away from Granny. Ceilings and anything that hangs over you are slippery
  (no grip at all). Floors, stairs and the tops of things grip as before.
- **A little slower than the package.** The hands can pull the body 4.2 m/s at most
  (`topSpeed`), a launch is capped at 3.8 m/s and 0.85 of the hand's speed
  (`GTMSettings.CurrentBody`), so Granny can catch you. Her speed is in "Game modes".
  **A hard slam no longer puts your hand through the floor.** Hit the floor hard and the
  real hand goes well into it; the drawn hand stays on top of the floor and your body is
  pulled up over the next few frames (at the speed limit). The part of the pull that the
  limit cuts off is only slid away *along* the surface, never into it: sliding that part
  too is what used to leave the drawn hand, and the spot it stays planted at, under the
  floor after a hard hit. (Checked with a one-dimensional simulation of the tick, not in
  Unity.)
- Trigger volumes (the house is full of them) and Granny's own player object are never
  surfaces. Only solid things are.
- Your body is a capsule under your head that follows you sideways, so you cannot walk or
  lean through a wall, but it stands on a floor that stays put, so you can crouch and
  stand up as you like. Gravity is stronger by the same factor as the scale, so falling
  feels like it does for a person.
- Nothing can divide by a zero frame time, and a controller that drops out of tracking
  for a moment does not fling you.

## Start screen

Opens first, in pages. Point with either controller and pull the trigger (or squeeze the grip, or press A / X).
Text is white with a black outline, in Fredoka One, on panels in a scale of greys, dark
to light (`GTMUI.Menu` turns any colour a screen asks for into the grey of the same
brightness). The only colour left is the art on the loading page and the six fur colours.

1. **Logo and loading bar.** The key art (`Resources/GTM/UI/LoadingArt.bytes` is the picture
   file as it was given, "TRAX powered." badge included) with a bar under it. The first
   time the game is opened it stays for at least 3.6 seconds; after that it is a short flash
   while the other pages are built behind it. The same page is the loading screen after
   CONTINUE, with the real progress of the house loading.
2. **Terms** (first time only, and again if `GTMSettings.TermsVersion` is raised): a scary
   content warning, a flashing lights and epilepsy warning, VR comfort and safety, terms of
   service and a privacy policy. It has to be scrolled to the very bottom (thumbstick, the
   arrows, or drag the text) before I AGREE lights up. DECLINE closes the game. The text is
   in `GTMStagePages.cs`. It is a plain-language starter, **not legal advice**: have it read
   by someone who knows the rules where you publish. It now has a part about online rooms
   (what is sent, to which servers), so `GTMSettings.TermsVersion` is 2 and everybody who
   agreed before is asked again.
3. **The menu**, below.
4. **The story**, after PLAY: "Welcome to Granny. Granny keeps you locked in her house. ..."
   and CONTINUE (BACK goes to the menu). CONTINUE starts the loading.

- **How hard is Granny**: Practice (she is not in the house), Easy, Normal, Hard, Extreme
  (fog, a harder Granny and the extra lock). The choice is written to the game's own saved
  settings (`DiffData`, `fogOnExtreme`) before the house loads, so the game reads it the
  way it would have read its own menu.
- **Extra lock**: one more lock on the way out (`twoLocksOnOff`). Extreme always has it,
  so the switch is locked on there.
- **Fur colour**: six colours for the gorilla (also in the menu panel, SETTINGS). It is the
  Gorilla Tag gorilla only, there are no other models to pick.
- The house is always lit the same way, there is nothing to choose (see Light).
- PLAY shows the story page; CONTINUE loads the game in the background with a loading bar.
- **SETTINGS ROOM** (next to PLAY) is a room to walk around in with more settings, a
  computer and the controls (see Settings room).

The lines under it show the build version, whether the headset and both controllers were
found, and the last problem the game logged (see "If it crashes").

## The menu panel (pause)

**Click the left menu button** (press and let go) in the house or at the ending. A small
panel (36 x 31 cm) opens over your left hand and turns to face you. Point at it with the
right hand: a small dot shows where, and the right trigger, grip or A presses. The game
freezes completely while it is open (`Time.timeScale` 0 and the sound paused: Granny,
doors, the clock); click the button again, or RESUME, and it carries on from the same
moment. Five tabs along the top:

| Tab | What is there |
|---|---|
| **GAME** | the day, **RESUME**, **MAIN MENU** and **QUIT GAME** (each asks for a second click: "CLICK AGAIN TO ...") |
| **ROOM** | type a code with the on-screen keyboard and **JOIN**, **NEW ROOM** (makes a random code), **LEAVE**, and a line saying how the connection is doing (see "Rooms") |
| **PLAYERS** | everybody in your room with their fur colour (up to 8), you first |
| **SETTINGS** | the fur colour (6), the picture quality (Fast, Balanced, Sharp, Sharpest), your player name (keyboard) |
| **CREDITS** | TRJacob (TRAX.bat), DallasJ13, SoftballGYM, JKD Games, and the small print for Granny, GorillaLocomotion and the font |

- It is drawn by the HUD camera (layer 5) so a wall cannot hide it, from flat pictures and
  text with **no colliders**, so it cannot touch the body or the hands. `GTMHandPanel.cs`.
- While it is open the game's own buttons, grabbing and the trigger are switched off
  (`GTMInput.Suppressed`), and the click that closes it is not passed on to the game
  (`GTMInput.Swallow`). The hands start over when it closes so the time spent in the menu
  does not fling you, and a hand speed measured before the pause is thrown away.
- MAIN MENU leaves any room, loads the menu scene behind the loading picture and shows the
  start screen (`GTMCharacterStage.LeaveToMenu`).
- When the panel cannot be carried (the wake up, being caught, a fall that killed you, a
  cutscene camera) or could not be built, the button opens the **old pause screen** (the
  start-screen page with RESUME and MAIN MENU) as before.
- The forest walk keeps the game's own use of the button (skip).

## Game modes and Granny's speed

Chosen in the settings room (saved, used the next time a game starts):

- **Classic**: five days, like the real game.
- **Endless**: there is no last day. When a catch begins on day 5 the game's day counter
  (`startNewDay.daysCounter`) is put back to 1, so the next night is day 2 again instead of
  the game's ending. Day 5 goes back to day 2, not to day 1 (day 1 is the game's opening).
- **One life**: the first catch ends the game. When a catch begins the counter is put to 5,
  so the game's own count reaches 6 and it runs its own game over.
- **Granny speed**: Slower 0.8, Normal 1, Faster 1.3, Crazy 1.7 times. Her run speed and the
  speed of her run animation (`grannysVarSpeed`, `grannysAnimSpeed`) are multiplied once,
  after her own `Start` has set them for the difficulty. Her slow walk around the house is
  left as the game made it.
- The story page ("You have 5 days.") and the day screen ("of 5", "endless", "one life")
  say which mode it is. `GTMModes.cs`.

## Settings room

**SETTINGS ROOM** on the menu. A room 6.4 m wide that you stand and walk around in with the
same Gorilla Tag movement as the house, at normal size (the house is scaled up, this is
not). Point and pull the trigger (or squeeze the grip) on a board or a key. The walls are solid; if something
puts you outside the room, you are put back in the middle.

| Wall | What is on it |
|---|---|
| In front | **GAME MODE** and **GRANNY SPEED** |
| Left | **HOW TO PLAY** (the grip does everything) |
| Right | **THE COMPUTER**: a keyboard, and codes |
| Behind | the **PLAY** door and the **BACK** door |

The menu button goes back to the menu. The difficulty, the extra lock and the fur colour are
on the menu itself.

The computer takes a code and ENTER. **NIGHT** switches the lights out (the house is much
darker, the same light level as "1" in `GTMLight`; type it again for the normal light) and
**RESET** puts every choice back how it was at the start. **LEAVE** forgets a saved room.
Any other code (3 letters or numbers or more) is a **room code**: it is saved, and the
game joins that room when the house loads (see "Rooms"). The code is in `GTMStageRoom.cs`,
`RunCode`.

## Falling

Falling hurts (`GTMFall.cs`). `GTMGorilla` measures how a fall ends, as the speed the body
was going down when it stopped, in real metres a second (a drop of h metres ends at about
the square root of 2 x 9.81 x h).

- **6 m/s or more (about 2 metres): a sting.** The screen flashes red, both controllers
  buzz, the game's own hit sound plays, a line says "Ouch! That was a long way down.", and
  for a moment the body is knocked down so no hand grips anything. Going over the rail on
  the second floor does this.
- **9.6 m/s or more (about 5 metres): death.** It starts the game's own fall death, the
  same one its holes in the floor use, so the game takes you to the next day. A fall from
  the top floor down to the ground floor or the cellar does this.
- The game marks two drops as deadly by itself (the hole in the attic floor and the pit in
  the yard start a fall timer in its player controller). A real fall that starts in one of
  those kills from 4 m/s, as it always did; the flag is forgotten after 8 seconds.
- A landing while a bear trap holds you, or while the game is hidden or taken over (the
  wake up, a catch, a cutscene), counts for nothing, and nothing is measured while the menu
  panel has the game frozen. One storey is 2.6 to 3.2 metres; the numbers are at the top
  of `GTMFall.cs`.

## Fingers

The hands of the gorilla are bendable (`GTMFingerMath.cs`, `GTMHandPose.cs`). The hand mesh
is bent in code (three joints per finger, a two-joint thumb) and re-shaped only when an
amount has moved, so a hand that rests costs nothing. What bends what, on each hand:

| You press or touch | What the hand does |
|---|---|
| **Trigger** | the index finger curls (as far as you pull) |
| **Grip** | the other three fingers curl |
| **A or X** | the thumb folds across the palm |
| **B or Y** | the thumb goes over the fingers |
| **Thumbstick click** | the thumb curls in against the palm |
| just resting a thumb on a button or the stick | the thumb moves part of the way |

All together they make a fist; a different pose for every button. A hand that holds
something closes around it whatever the buttons say. Other players in a room see your
fingers, too. `GTMInput.FingersOf` reads the buttons.

## Held things

What you pick up is shown in the hand you picked it up with and **fits in it**: its grip
point (30 percent along its longest side) sits in the hollow of the closed hand, and the
whole thing is scaled so its longest side is between half and 0.85 of a house unit (big
things like the shotgun are made smaller, small things like keys larger). `GTMInteract.cs`.

- Pick it up with the grip and **let go of the grip to let go of the thing**. It is dropped
  exactly as the B button drops it (the game's own drop, with its noise, and it flies off
  with the speed of your hand if you throw).
- Picked up with A instead, it stays until B (no grip to let go of).
- While the menu panel is open, letting go does nothing.

## Rooms

Friends who type the same code see each other's gorillas in the house: where the head and
hands are, the fingers, the fur colour and a name tag over the head. That is **all** that is
shared. Everybody still plays their own game: their own Granny, their own doors and things
lying about, their own days. It is "being in the house together", not a shared game.

- **Menu panel, ROOM**: type a code (3 to 12 letters or numbers) and JOIN, or NEW ROOM for
  a random one (six letters and numbers that cannot be mistaken for each other). Tell your
  friends the code. PLAYERS lists who is there. LEAVE goes out again. MAIN MENU also leaves.
- **The computer in the settings room**: any code that is not a secret code is saved, and
  joined when the house loads.
- **How it works**: there is no game server. Each headset talks to one of four free public
  message servers (MQTT on port 1883: `broker.hivemq.com`, `broker.emqx.io`,
  `test.mosquitto.org`, `mqtt.eclipseprojects.io`; the next is tried when one cannot be
  reached) on a topic made from the code, about ten times a second, about 150 bytes each.
  Everything sent is sealed with a key made from the code (PBKDF2 with 10 000 rounds, then
  AES-256-CBC with an HMAC-SHA256 on every message), so the servers carry scrambled bytes.
  A player who is not heard from for 8 seconds is dropped; a goodbye (or the server's
  "will" if the headset vanishes) removes a player at once. `GTMMqtt.cs` is a small MQTT
  3.1.1 client written for this (no package needed), `GTMRoomCrypto.cs`, `GTMPoseCodec.cs`,
  `GTMNet.cs` the room, `GTMRemotePlayers.cs` the other gorillas.
- **What it is not**: the code is the only secret, so a short code can be guessed and anyone
  who knows it can join. The servers are free and nobody promises them: one may be slow or
  gone for a day. They see your internet address. Nobody can remove anyone from a room.
  The terms page says all of this. Up to 8 players.
- The build forces the INTERNET permission (`PlayerSettings.Android.forceInternetPermission`
  in `GTMQuestBuild.cs`), which a socket in the code would not get by itself.
- Tested here against a local MQTT server (Mosquitto) from a console program: two clients
  joining one code, sealing, opening and refusing wrong codes and changed messages, 20
  messages at 10 per second, the goodbye, the will of a client whose connection is cut,
  falling back past a dead server, and coming back by itself after the server is restarted.
  **Not tested**: the four public servers (this machine cannot reach them), a headset, or
  two real players.

## Picture quality and textures

The textures of the house (`Assets/Texture2D`, 486 of the 489 are used by the scenes) are
imported compressed at up to **2048 pixels** again (they had been cut to 1024, which looked
soft; the eight 4096 ones are halved). Memory, estimated from the size of the picture files
(not measured on a headset), worst case for all of them:

| | cut to 1024 (the last round) | up to 2048 |
|---|---|---|
| ETC2, Unity's default for Android (8 bits a pixel, every picture here has an alpha channel) | about 320 MB | about 810 MB |
| **ASTC 6x6** (3.6 bits a pixel) | about 145 MB | **about 360 MB** |

So the Quest build is switched to **ASTC** (`GTMQuestBuild.UseAstc`: it sets
`EditorUserBuildSettings.androidBuildSubtarget` when the editor loads, before the build
starts). The pictures are as sharp, in less than half the memory. In a cloud build that
means the textures are imported twice, once in the default format and once in ASTC, so the
first build takes a little longer. If the build log has no line `GTM: Android texture
compression is now ASTC.` (or says it could not), the textures stayed ETC2 and the bigger
figure applies; tell me. I did not drop the alpha channel of the pictures that look
opaque: most of the atlases are mostly transparent outside their used parts, and whether a
material reads that alpha cannot be told from the picture.

The choice is also in the menu panel, SETTINGS, **PICTURE QUALITY** (`GTMQuality.cs`, saved):

| | Eye picture | Texture filter | Edges drawn coarser | Texture size |
|---|---|---|---|---|
| Fast | 0.9 | 1x | most | half |
| Balanced | 1.0 | 2x | some | full |
| **Sharp** (default) | 1.2 | 4x | little | full |
| Sharpest | 1.4 | 8x | none | full |

If the system says memory is short, the textures are halved for the rest of the run
(`GTMQuality.MemoryShort`). If the game crashes while loading, choose Fast (or tell me).

## When Granny gets you

When she catches you your view is pulled round to her and held on her: you cannot look
away for the first half second, after that only a little, and the world turns you back.
She swings the bat (the game's own "Hit" animation, which it plays itself only on the last
chance; here it is played every time) and the game's own blood, sound, fade to black and
wake up follow. Falling and the spider are not Granny and are left as the game has them.
Your hands stay where your hands are, and the head stays live.

After that the game puts you to bed for the next day and keeps you there for about a quarter
of a minute. That stretch runs three times faster now (not on the last day, where the game
goes on to its own ending), and you are put back exactly where you first stood, looking the
way you first looked (`GTMRig.Arrive`). If something goes wrong in that moment the body is
still handed back, and the problem is written in the headset for ten seconds (and in the
log). If the catch itself never finishes within 25 seconds, the body is handed back too.

The game has five days: after the fifth catch (or the sixth, without all the puzzle
pieces) it ends and goes back to the start screen. That is the game's own rule, not a
crash.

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
ambient light (it has to be well above 1 because the textures are dark; a touch less than
before: 2.0 instead of 2.3, and the fill light 1.15 instead of 1.3, so the corners are a
little dim again), a soft light from above, and a neutral reflection so shiny things are
not black. The forest and the ending
get the same. The 60 odd realtime shadows are switched off.

## Messages and buttons

Granny draws its text, hints, black screens and buttons on top of the screen, which a
headset does not have. `GTMHud` turns each of them into a panel in the world in front of
you (drawn by its own camera, so walls cannot hide it). Black screens and blood fill the
view, the ring that shows what you can use sits on it, and the trigger (or the grip, when it
has nothing else to use) presses the game's own buttons. The always-on dot in the middle of the screen is switched off.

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
- `GTMCharacterStage.cs` is the start screen (the menu and the pointing), `GTMStagePages.cs`
  its other pages (logo and loading bar, story, terms, the pause page), `GTMStageRoom.cs`
  the settings room, `GTMLabel.cs` the outlined text, `GTMSettings.cs` the difficulty, lock,
  mode and speed, `GTMPerformance.cs` the speed settings.
- `GTMPause.cs` freezes the game; `GTMModes.cs` carries out the game mode and Granny's speed.
- `GTMHandPanel.cs` the menu in the hand, `GTMNet.cs`, `GTMMqtt.cs`, `GTMRoomCrypto.cs`,
  `GTMPoseCodec.cs`, `GTMRemotePlayers.cs` the rooms, `GTMFall.cs` falling,
  `GTMFingerMath.cs` and `GTMHandPose.cs` the fingers, `GTMQuality.cs` the picture quality.
- `GTMLight.cs`, `GTMHud.cs`, `GTMCameras.cs` (every other camera: waking up, hiding, the
  car, the endings; they stay where the game puts them and your head turning is added on
  top).
- 19 of Granny's scripts ask `GTM.GTMInput` instead of `Input` for key presses, so the
  controllers stand in for E, F, R, Space, W, S, Escape and the left mouse button.
  Without a headset they behave exactly as before.
- All textures in `Assets/Texture2D` were imported uncompressed at up to 2048 pixels,
  about 3 GB of memory for the house, more than a headset app can have. Their import
  settings now say compressed (never go back to uncompressed) at up to 2048 pixels, with
  a PICTURE QUALITY choice that can halve them. That, loading the house in the background
  and switching off shadows are the fix for the crashes.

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
  feels are in `GTMWorld.cs` (scale, hand size), `GTMSettings.cs` (the floor lift, which is
  your size, body size, launch strength) and at the top of `GTMGorilla.cs` (the package's own values,
  the wall angle).
- I could not find what made dying end in a kick or a stuck wake-up by reading the code.
  What is there now is a guess at the likely causes (a frozen body after an error, the long
  wait in bed, a leftover day picture) plus guards and an on-screen message; if it still
  happens, the message in the headset says where.
- Unity Analytics is switched on in the project settings (`ProjectSettings/UnityConnectSettings.asset`),
  which is why the privacy text says Unity and Meta may collect technical data.
- Assumptions that need a look on the headset: that a headset takes the eye distance from
  the scale above the camera (it is used to make the player the size of the house); that
  Granny's "Hit" animation plays on her when it is asked for; that the bear trap's own
  trigger fires for the player's body.
- Granny's own touch-screen buttons (the old on-screen pause button and the like) are
  not usable in VR. Use the left menu button for the menu panel.
- The settings room and the modes have only been compiled, not run. The things most likely
  to need a look: walking around the settings room (the body and the view ride on the same
  movement as in the house, at scale 1), Granny's speed after the multiplier, and the day
  counter tricks of Endless and One life.
- The cameras the game uses for hiding places and the endings keep the game's own scale,
  so the world looks a little bigger there.
- Not built: Grandpa (he is out of the Quest build on purpose; his code is on the
  `grandpa-mobile` branch), and a real shared game. Rooms only show your friends' gorillas
  (see "Rooms"): their Granny, doors and things are their own.
- The things of the last two rounds (menu panel, rooms, falls, fingers, held things, wall
  grip, the speed, the grey menu, the 2048 textures, the grip that does everything, the
  fixed tiny size, the hard-slam fix) have only been compiled against the Unity API, never
  run. What is most likely to need a look on the headset: where the panel floats over the
  hand and how easy the small keys are to hit, the fingers against the real hand model,
  whether held things sit in the hand, the numbers of the falls, how the walls feel,
  memory at 2048 pixels, a room with two headsets, whether a squeeze hides you when you
  meant to pick something up next to a bed (the game's ring is what tells the two apart),
  and whether you are the right size.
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
