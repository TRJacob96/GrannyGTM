using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // The settings room.
    //
    // A room to stand and walk around in (the same Gorilla Tag movement as in the house: push off the floor with your
    // hands), with the settings on its walls, a computer, the controls, and two doors at the back. Everything is
    // pointed at and clicked the same way as on the rest of the start screen.
    //
    //   front wall  the game mode and how fast Granny runs
    //   left wall   how tall you feel (so the floor can be tried out at once) and how to play
    //   right wall  the computer: a keyboard and codes
    //   back wall   the doors: PLAY, and back to the start screen
    //
    // The room is built the first time it is visited. If anything in it fails, the start screen carries on without it.
    public partial class GTMCharacterStage
    {
        const float RoomHalf = 3.2f;           // metres from the middle to each wall
        const float RoomHeight = 3.3f;
        const int QRoom = 1994;                // the walls and the floor are drawn before everything else in the room

        bool roomBuilt;
        bool roomOk;

        readonly List<GTMStageButton> modeButtons = new List<GTMStageButton>();
        readonly List<GTMStageButton> speedButtons = new List<GTMStageButton>();
        GTMLabel modeNote;
        GTMLabel speedNote;
        GTMLabel roomHeightNote;

        // walking around
        GTMGorilla lobby;
        GTMAvatar lobbyAvatar;
        Transform lobbyHeadTarget;
        Transform lobbyLeftTarget;
        Transform lobbyRightTarget;
        bool lobbyActive;
        bool lobbyPlaced;
        Vector3 lobbyHead = new Vector3(0f, 1.6f, 0f);
        Quaternion lobbyRot = Quaternion.identity;
        int lobbyFailures;

        // the computer
        GTMLabel codeDisplay;
        GTMLabel codeMessage;
        string code = "";
        const int CodeLength = 10;
        const string StartMessage = "Type a code and press ENTER.\nSecret codes unlock things. Any other code is a room for friends.";

        // ---------------------------------------------------------------- building

        void EnsureRoom()
        {
            if (roomBuilt)
            {
                return;
            }
            roomBuilt = true;            // a room that failed to build is not tried again and again
            try
            {
                BuildRoom();
                roomOk = true;
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: the settings room could not be built: " + e);
            }
        }

        // a place on a wall, turned to face the middle of the room; "outward" points from the middle to the wall
        Transform OnWall(string name, Vector3 at, Vector3 outward)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(buildRoot, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            return go.transform;
        }

        static Texture2D Gradient(Color top, Color bottom)
        {
            top = GTMUI.Menu(top);
            bottom = GTMUI.Menu(bottom);
            return GTMUI.RoundedRect(4, 64, 0, top, bottom, top, 0);
        }

        // dark grey floor tiles with pale lines, with mip maps so the lines stay steady in the distance
        static Texture2D GridTexture(int size, int cells)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            Color[] px = new Color[size * size];
            Color a = new Color(0.13f, 0.13f, 0.14f, 1f);
            Color b = new Color(0.18f, 0.18f, 0.19f, 1f);
            Color line = new Color(0.62f, 0.62f, 0.64f, 1f);
            int cell = size / cells;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int cx = x % cell;
                    int cy = y % cell;
                    float d = Mathf.Min(Mathf.Min(cx, cell - 1 - cx), Mathf.Min(cy, cell - 1 - cy));
                    float k = Mathf.Clamp01(1.6f - d * 0.8f);
                    Color tile = ((x / cell) + (y / cell)) % 2 == 0 ? a : b;
                    px[y * size + x] = Color.Lerp(tile, line, k);
                }
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        // one single letter or word of plain text (no outline: cheap, for the keys and the lines of the controls)
        TextMesh PlainText(Transform parent, string text, Vector3 pos, float letters, Color colour, TextAnchor anchor)
        {
            // read from close by as well as across the room, so a sharper font than the menu uses
            int size = GTMFont.SizeFor(letters, 1.8f);
            float character = letters / (size * 0.1f);
            GTMFont.Prepare(text, size);
            GameObject go = new GameObject("Text " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = GTMFont.Get();
            tm.fontSize = size;
            tm.characterSize = character;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.color = colour;
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GTMFont.ForQueue(QText + 40);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }

        void BuildRoom()
        {
            buildRoot = roots[(int)Page.Room];
            BuildShell();
            BuildModeBoards();
            BuildHeightBoard();
            BuildControlsBoard();
            BuildComputer();
            BuildDoors();
        }

        // the floor, the four walls, the ceiling, the lights along them, and the solid parts you can push against
        void BuildShell()
        {
            float h = RoomHeight;
            float w = RoomHalf * 2f;

            GameObject floor = Quad("Floor", buildRoot, Vector3.zero, new Vector2(w, w), GridTexture(512, 8), Color.white, QRoom, false);
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject ceiling = Quad("Ceiling", buildRoot, new Vector3(0f, h, 0f), new Vector2(w, w),
                Gradient(new Color(0.1f, 0.06f, 0.26f, 1f), new Color(0.2f, 0.1f, 0.42f, 1f)), Color.white, QRoom, false);
            ceiling.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            GameObject lamp = Quad("Ceiling light", buildRoot, new Vector3(0f, h - 0.02f, 0f), new Vector2(5.5f, 5.5f), glow, new Color(1f, 0.92f, 0.75f, 0.55f), QRoom + 1, false);
            lamp.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            // front, right, back, left
            Vector3[] outward = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            Color[] top = { new Color(0.45f, 0.22f, 0.9f), new Color(0.1f, 0.6f, 0.8f), new Color(0.98f, 0.5f, 0.3f), new Color(0.85f, 0.25f, 0.62f) };
            Color[] bottom = { new Color(0.17f, 0.09f, 0.42f), new Color(0.05f, 0.2f, 0.45f), new Color(0.42f, 0.12f, 0.24f), new Color(0.33f, 0.08f, 0.32f) };
            Color[] neon = { new Color(0.4f, 0.95f, 1f), new Color(1f, 0.85f, 0.3f), new Color(0.5f, 1f, 0.6f), new Color(0.6f, 0.75f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                Transform wall = OnWall("Wall " + i, outward[i] * RoomHalf + Vector3.up * (h * 0.5f), outward[i]);
                Quad("Wall", wall, Vector3.zero, new Vector2(w, h), Gradient(top[i], bottom[i]), Color.white, QRoom + 1, false);
                Quad("Light low", wall, new Vector3(0f, -h * 0.5f + 0.07f, -0.01f), new Vector2(w, 0.09f), Texture2D.whiteTexture, neon[i], QRoom + 2, false);
                Quad("Light high", wall, new Vector3(0f, h * 0.5f - 0.07f, -0.01f), new Vector2(w, 0.09f), Texture2D.whiteTexture, neon[(i + 1) % 4], QRoom + 2, false);
            }

            // big soft colours in the corners
            Halo("Corner pink", buildRoot, new Vector3(-RoomHalf + 0.3f, 1.4f, RoomHalf - 0.3f), new Vector2(7f, 7f), new Color(1f, 0.3f, 0.65f, 0.3f), QRoom + 3);
            Halo("Corner cyan", buildRoot, new Vector3(RoomHalf - 0.3f, 1.4f, RoomHalf - 0.3f), new Vector2(7f, 7f), new Color(0.2f, 0.9f, 1f, 0.3f), QRoom + 3);
            Halo("Corner gold", buildRoot, new Vector3(0f, 1.2f, -RoomHalf + 0.3f), new Vector2(8f, 6f), new Color(1f, 0.7f, 0.2f, 0.28f), QRoom + 3);

            // the solid parts: a floor, a ceiling and four walls, thick so nothing passes through
            GameObject solid = new GameObject("Solid");
            solid.transform.SetParent(buildRoot, false);
            float thick = 0.6f;
            Box(solid.transform, new Vector3(0f, -thick * 0.5f, 0f), new Vector3(w + 2f, thick, w + 2f));
            Box(solid.transform, new Vector3(0f, h + thick * 0.5f, 0f), new Vector3(w + 2f, thick, w + 2f));
            Box(solid.transform, new Vector3(0f, h * 0.5f, RoomHalf + thick * 0.5f), new Vector3(w + 2f, h + 2f, thick));
            Box(solid.transform, new Vector3(0f, h * 0.5f, -RoomHalf - thick * 0.5f), new Vector3(w + 2f, h + 2f, thick));
            Box(solid.transform, new Vector3(RoomHalf + thick * 0.5f, h * 0.5f, 0f), new Vector3(thick, h + 2f, w + 2f));
            Box(solid.transform, new Vector3(-RoomHalf - thick * 0.5f, h * 0.5f, 0f), new Vector3(thick, h + 2f, w + 2f));

            // the sign over the front wall
            Transform sign = OnWall("Sign", new Vector3(0f, 2.98f, RoomHalf - 0.04f), Vector3.forward);
            Halo("Sign glow", sign, new Vector3(0f, 0f, 0.01f), new Vector2(5f, 1.3f), new Color(1f, 0.5f, 0.8f, 0.5f), QPanel - 10);
            Quad("Sign panel", sign, Vector3.zero, new Vector2(3.1f, 0.5f),
                Pill(384, 64, new Color(1f, 0.35f, 0.65f, 0.98f), new Color(1f, 0.65f, 0.2f, 0.98f), White, 4), Color.white, QPanel, false);
            Label(sign, "SETTINGS ROOM", new Vector3(0f, 0f, 0f), 0.0135f);
        }

        static void Box(Transform parent, Vector3 at, Vector3 size)
        {
            GameObject go = new GameObject("Box");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        // a board with a row of choices down it; returns the line of small text at the bottom
        GTMLabel ChoiceBoard(Transform t, string title, Color top, Color bottom, Color glowColour, string[] names, string[] notes,
            Color[] colours, int selected, Action<int> pick, List<GTMStageButton> into)
        {
            Halo(title + " glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(4.2f, 3.6f), glowColour, QPanel - 10);
            Quad(title + " panel", t, Vector3.zero, new Vector2(2.5f, 2.2f), Panel(400, 352, 50, top, bottom, new Color(1f, 1f, 1f, 0.9f)), Color.white, QPanel, false);
            Label(t, title, new Vector3(0f, 0.92f, 0f), 0.0102f);
            int n = names.Length;
            float pitch = n <= 3 ? 0.4f : 0.34f;
            for (int i = 0; i < n; i++)
            {
                int captured = i;
                Color c = colours[i];
                Texture2D normal = Pill(256, 64, Deep(c), Bright(Deep(c), 0.7f), new Color(1f, 1f, 1f, 0.3f), 3);
                Texture2D chosen = Pill(256, 64, c, Bright(c, 0.72f), White, 4);
                Vector3 pos = new Vector3(0f, 0.58f - i * pitch, -0.01f);
                GTMStageButton b = Button(title + " " + names[i], t, pos, new Vector2(2.0f, 0.29f), normal, chosen, delegate { pick(captured); }, i == selected);
                b.hoverScale = 1.06f;
                b.choice = i;
                into.Add(b);
                Label(t, names[i], pos, 0.0085f);
            }
            return Label(t, notes[selected], new Vector3(0f, -0.83f, 0f), 0.0054f);
        }

        void BuildModeBoards()
        {
            Transform left = OnWall("Mode", new Vector3(-1.5f, 1.6f, RoomHalf - 0.04f), Vector3.forward);
            modeNote = ChoiceBoard(left, "GAME MODE", new Color(0.2f, 0.85f, 0.62f, 0.97f), new Color(0.12f, 0.36f, 0.72f, 0.97f), new Color(0.3f, 1f, 0.7f, 0.4f),
                GTMSettings.ModeNames, GTMSettings.ModeNotes,
                new Color[] { new Color(0.38f, 0.9f, 0.42f), new Color(0.3f, 0.78f, 1f), new Color(1f, 0.3f, 0.36f) },
                GTMSettings.Mode, PickMode, modeButtons);

            Transform right = OnWall("Speed", new Vector3(1.5f, 1.6f, RoomHalf - 0.04f), Vector3.forward);
            speedNote = ChoiceBoard(right, "GRANNY SPEED", new Color(1f, 0.6f, 0.25f, 0.97f), new Color(0.78f, 0.15f, 0.5f, 0.97f), new Color(1f, 0.5f, 0.3f, 0.4f),
                GTMSettings.SpeedNames, GTMSettings.SpeedNotes,
                new Color[] { new Color(0.3f, 0.78f, 1f), new Color(0.38f, 0.9f, 0.42f), new Color(1f, 0.66f, 0.2f), new Color(1f, 0.25f, 0.5f) },
                GTMSettings.GrannySpeed, PickSpeed, speedButtons);
        }

        // the same choice as on the start screen, here so the floor can be tried out right away
        void BuildHeightBoard()
        {
            Transform t = OnWall("Height", new Vector3(-RoomHalf + 0.04f, 1.6f, -1.75f), Vector3.left);
            roomHeightNote = ChoiceBoard(t, "HOW TALL DO YOU FEEL?", new Color(1f, 0.84f, 0.25f, 0.97f), new Color(0.98f, 0.45f, 0.16f, 0.97f), new Color(1f, 0.75f, 0.2f, 0.4f),
                GTMSettings.HeightNames, GTMSettings.HeightNotes, HeightColours, GTMSettings.Height, PickHeight, heights);
        }

        void BuildControlsBoard()
        {
            Transform t = OnWall("Controls", new Vector3(-RoomHalf + 0.04f, 1.6f, 1.4f), Vector3.left);
            Halo("Controls glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(4.6f, 3.6f), new Color(0.7f, 0.4f, 1f, 0.4f), QPanel - 10);
            Quad("Controls panel", t, Vector3.zero, new Vector2(3.0f, 2.3f),
                Panel(480, 368, 50, new Color(0.3f, 0.2f, 0.78f, 0.97f), new Color(0.1f, 0.06f, 0.36f, 0.97f), new Color(0.55f, 0.95f, 1f, 0.95f)), Color.white, QPanel, false);
            Label(t, "HOW TO PLAY", new Vector3(0f, 0.97f, 0f), 0.0108f);
            string[,] lines =
            {
                { "MOVE", "Push off the floor with your hands" },
                { "JUMP", "Push down hard, then let go" },
                { "GRAB", "Grip on an item, a door or a drawer" },
                { "USE", "Grip, or the A button" },
                { "DROP", "B  (it makes a noise: Granny hears it!)" },
                { "HIDE", "X or Y next to a bed or a wardrobe" },
                { "SHOOT", "Trigger" },
                { "CAR", "Thumbstick forward or back" },
                { "PAUSE", "Menu button on the left controller" }
            };
            Color keyColour = new Color(0.95f, 0.95f, 0.95f);
            Color textColour = new Color(0.78f, 0.78f, 0.78f);
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                float y = 0.62f - i * 0.158f;
                PlainText(t, lines[i, 0], new Vector3(-1.38f, y, -0.02f), 0.07f, keyColour, TextAnchor.MiddleLeft);
                PlainText(t, lines[i, 1], new Vector3(-0.5f, y, -0.02f), 0.066f, textColour, TextAnchor.MiddleLeft);
            }
            PlainText(t, "Walls and the ceiling are slippery: only floors give you grip.", new Vector3(0f, -0.93f, -0.02f), 0.056f,
                new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);
        }

        void BuildDoors()
        {
            Transform play = OnWall("Door play", new Vector3(1.3f, 1.3f, -RoomHalf + 0.04f), Vector3.back);
            Halo("Play door glow", play, new Vector3(0f, 0f, 0.01f), new Vector2(3.4f, 4f), new Color(0.4f, 1f, 0.5f, 0.42f), QPanel - 10);
            Texture2D green = Panel(200, 300, 40, new Color(0.62f, 1f, 0.42f, 1f), new Color(0.1f, 0.74f, 0.46f, 1f), White);
            GTMStageButton p = Button("Door play", play, new Vector3(0f, 0f, -0.01f), new Vector2(1.7f, 2.5f), green, null, StartGame, false);
            p.hoverScale = 1.04f;
            p.idle = 0.008f;
            Label(play, "PLAY", new Vector3(0f, 0.3f, 0f), 0.02f);
            Label(play, "start the game", new Vector3(0f, -0.08f, 0f), 0.0058f);
            Quad("Knob", play, new Vector3(0.62f, -0.2f, -0.03f), new Vector2(0.14f, 0.14f), GTMUI.Circle(32, new Color(0.85f, 0.85f, 0.85f), Color.white, 2), Color.white, QLit + 2, false);

            Transform back = OnWall("Door back", new Vector3(-1.3f, 1.3f, -RoomHalf + 0.04f), Vector3.back);
            Halo("Back door glow", back, new Vector3(0f, 0f, 0.01f), new Vector2(3.4f, 4f), new Color(0.4f, 0.6f, 1f, 0.42f), QPanel - 10);
            Texture2D blue = Panel(200, 300, 40, new Color(0.5f, 0.8f, 1f, 1f), new Color(0.3f, 0.25f, 0.9f, 1f), White);
            GTMStageButton b = Button("Door back", back, new Vector3(0f, 0f, -0.01f), new Vector2(1.7f, 2.5f), blue, null, delegate { ShowPage(Page.Menu); }, false);
            b.hoverScale = 1.04f;
            Label(back, "BACK", new Vector3(0f, 0.3f, 0f), 0.02f);
            Label(back, "to the start screen", new Vector3(0f, -0.08f, 0f), 0.0058f);
            Quad("Knob", back, new Vector3(0.62f, -0.2f, -0.03f), new Vector2(0.14f, 0.14f), GTMUI.Circle(32, new Color(0.85f, 0.85f, 0.85f), Color.white, 2), Color.white, QLit + 2, false);
        }

        // ---------------------------------------------------------------- the computer

        void BuildComputer()
        {
            Transform t = OnWall("Computer", new Vector3(RoomHalf - 0.04f, 1.55f, 0.2f), Vector3.right);
            Halo("Computer glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(5.4f, 3.9f), new Color(0.2f, 0.9f, 1f, 0.4f), QPanel - 10);
            Quad("Computer panel", t, Vector3.zero, new Vector2(3.5f, 2.5f),
                Panel(448, 320, 44, new Color(0.16f, 0.32f, 0.66f, 0.98f), new Color(0.05f, 0.08f, 0.32f, 0.98f), new Color(0.4f, 0.95f, 1f, 0.95f)), Color.white, QPanel, false);
            Label(t, "THE COMPUTER", new Vector3(0f, 1.08f, 0f), 0.0102f);

            Quad("Screen", t, new Vector3(0f, 0.63f, -0.004f), new Vector2(3.1f, 0.58f),
                Panel(248, 46, 16, new Color(0.02f, 0.05f, 0.13f, 1f), new Color(0.03f, 0.1f, 0.21f, 1f), new Color(0.3f, 0.85f, 1f, 0.85f)), Color.white, QPanel + 5, false);
            codeDisplay = Label(t, "TYPE A CODE", new Vector3(0f, 0.74f, -0.004f), 0.0115f);
            codeMessage = Label(t, StartMessage, new Vector3(0f, 0.5f, -0.004f), 0.0042f);

            Texture2D key = Pill(128, 96, Color.white, new Color(0.78f, 0.82f, 0.98f, 1f), new Color(1f, 1f, 1f, 0.9f), 3);
            string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL<", "ZXCVBNM" };
            float pitch = 0.29f;
            Color navy = new Color(0.12f, 0.12f, 0.13f);
            for (int r = 0; r < rows.Length; r++)
            {
                float y = 0.12f - r * 0.27f;
                for (int i = 0; i < rows[r].Length; i++)
                {
                    char c = rows[r][i];
                    float x = (i - 4.5f) * pitch;
                    Vector3 pos = new Vector3(x, y, -0.01f);
                    GTMStageButton b = Button("Key " + c, t, pos, new Vector2(0.25f, 0.23f), key, null, delegate { TypeKey(c); }, false);
                    b.hoverScale = 1.12f;
                    b.tint = c == '<' ? new Color(0.72f, 0.72f, 0.72f) : char.IsDigit(c) ? new Color(0.82f, 0.82f, 0.82f) : Color.white;
                    PlainText(t, c.ToString(), new Vector3(x, y, -0.03f), 0.1f, navy, TextAnchor.MiddleCenter);
                }
            }
            // ENTER takes the last three places of the bottom row
            float ex = (8f - 4.5f) * pitch;
            GTMStageButton enter = Button("Key ENTER", t, new Vector3(ex, 0.12f - 3 * 0.27f, -0.01f), new Vector2(0.83f, 0.23f), key, null, SubmitCode, false);
            enter.hoverScale = 1.08f;
            enter.tint = new Color(0.9f, 0.9f, 0.9f);
            PlainText(t, "ENTER", new Vector3(ex, 0.12f - 3 * 0.27f, -0.03f), 0.085f, navy, TextAnchor.MiddleCenter);
        }

        void TypeKey(char c)
        {
            if (c == '<')
            {
                if (code.Length > 0)
                {
                    code = code.Substring(0, code.Length - 1);
                }
            }
            else if (code.Length < CodeLength)
            {
                code += c;
            }
            ShowCode();
        }

        void ShowCode()
        {
            if (codeDisplay != null)
            {
                codeDisplay.Text = code.Length == 0 ? "TYPE A CODE" : code + "_";
            }
        }

        void SubmitCode()
        {
            if (code.Length == 0)
            {
                return;
            }
            string message = RunCode(code);
            code = "";
            ShowCode();
            if (codeMessage != null)
            {
                codeMessage.Text = message;
            }
        }

        // a few secret codes that work by themselves; any other code is a room for friends, joined when the house opens
        string RunCode(string entered)
        {
            switch (entered.ToUpperInvariant())
            {
                case "NIGHT":
                    GTMSettings.Night = !GTMSettings.Night;
                    return GTMSettings.Night
                        ? "Lights out is ON: the house is much darker.\nType NIGHT again to turn it off."
                        : "Lights out is OFF: the house is bright again.";
                case "RESET":
                    GTMSettings.ResetChoices();
                    RefreshChoices();
                    return "Everything is back to how it was at the start.";
                case "LEAVE":
                    GTMNet.SetPending("");
                    return "No room is saved now.";
                default:
                    string room = GTMRoomCrypto.Normalize(entered);
                    if (room.Length < 3)
                    {
                        return "Nothing happens. A room code has at least 3 letters or numbers.";
                    }
                    GTMNet.SetPending(room);
                    return "Room " + room + " is saved. You join it when the game starts.\nType LEAVE to forget it. In the house, the menu button opens ROOM.";
            }
        }

        // every button that shows a setting, brought back in step with what is saved
        void RefreshChoices()
        {
            if (difficultyNote != null && difficulty.Count > 0)
            {
                PickDifficulty(GTMSettings.Difficulty);
            }
            if (lockButton != null && lockState != null)
            {
                RefreshLock();
            }
            PickHeight(GTMSettings.Height);
            PickMode(GTMSettings.Mode);
            PickSpeed(GTMSettings.GrannySpeed);
        }

        // ---------------------------------------------------------------- choosing

        void PickMode(int index)
        {
            GTMSettings.Mode = index;
            for (int i = 0; i < modeButtons.Count; i++)
            {
                modeButtons[i].selected = modeButtons[i].choice == index;
            }
            if (modeNote != null)
            {
                modeNote.Text = GTMSettings.ModeNotes[index];
            }
        }

        void PickSpeed(int index)
        {
            GTMSettings.GrannySpeed = index;
            for (int i = 0; i < speedButtons.Count; i++)
            {
                speedButtons[i].selected = speedButtons[i].choice == index;
            }
            if (speedNote != null)
            {
                speedNote.Text = GTMSettings.SpeedNotes[index];
            }
        }

        // the floor moves to the new height while you stand in the room
        void HeightChanged()
        {
            if (lobby != null && lobbyActive && lobbyPlaced)
            {
                lobby.SetFloorLift(GTMSettings.FloorLift, lobbyHead);
            }
        }

        // ---------------------------------------------------------------- walking around

        void EnterRoom()
        {
            // the room stays where it is: it is not turned to face you like the other pages
            content.localPosition = Vector3.zero;
            content.localRotation = Quaternion.identity;
            content.localScale = Vector3.one;
            Physics.SyncTransforms();
            if (!roomOk || !GTMInput.VRActive)
            {
                return;
            }
            try
            {
                StartLobby();
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: could not start walking around in the settings room: " + e);
                LeaveRoom();
            }
        }

        void StartLobby()
        {
            if (lobby == null)
            {
                lobby = new GTMGorilla();
                lobby.worldScale = 1f;               // the room is as big as it looks, not scaled up like the house
                lobby.Create(transform);
                GTMSettings.Body b = GTMSettings.CurrentBody;
                lobby.Configure(b.head, b.radius, b.jumpCap, b.jumpMul, b.topSpeed);
                lobby.onHandHit = delegate(bool right) { GTMInput.Buzz(right, 0.3f, 0.04f); };

                lobbyHeadTarget = new GameObject("Lobby head").transform;
                lobbyLeftTarget = new GameObject("Lobby left hand").transform;
                lobbyRightTarget = new GameObject("Lobby right hand").transform;
                lobbyHeadTarget.SetParent(transform, false);
                lobbyLeftTarget.SetParent(transform, false);
                lobbyRightTarget.SetParent(transform, false);
                lobbyAvatar = GTMAvatar.Create(GTMCharacters.SelectedId, 1f);
                if (lobbyAvatar != null)
                {
                    lobbyAvatar.transform.SetParent(transform, false);
                    lobbyAvatar.headTarget = lobbyHeadTarget;
                    lobbyAvatar.leftTarget = lobbyLeftTarget;
                    lobbyAvatar.rightTarget = lobbyRightTarget;
                    lobbyAvatar.localFingers = true;
                    lobbyAvatar.SetHeadVisible(false);
                }
            }
            lobby.floorLift = GTMSettings.FloorLift;
            lobbyActive = true;
            lobbyPlaced = false;
            if (lobbyAvatar != null)
            {
                lobbyAvatar.SetColor(GTMCharacters.SelectedTint);
                lobbyAvatar.gameObject.SetActive(true);
            }
            // the view rides on the body, so it moves when the body does
            cam.transform.SetParent(lobby.Root, false);
            PlaceInRoom();
        }

        // stands the player in the middle of the room, facing the front wall
        void PlaceInRoom()
        {
            Vector3 hp;
            Quaternion hr;
            if (lobby == null || !GTMInput.HeadPose(out hp, out hr))
            {
                return;                  // the headset is not tracking yet: tried again next frame
            }
            lobbyHead = hp;
            lobbyRot = hr;
            float rest = hp.y - Mathf.Min(lobby.floorLift, hp.y - GTMWorld.MinHead) + 0.03f;
            Vector3 spawn = transform.TransformPoint(new Vector3(0f, rest, -0.4f));
            lobby.PlaceHead(spawn, -GTMRig.Yaw(hr), hp);
            lobby.SetFrozen(false);
            lobbyPlaced = true;
        }

        void LeaveRoom()
        {
            if (lobbyActive)
            {
                lobbyActive = false;
                lobbyPlaced = false;
                if (lobby != null)
                {
                    lobby.SetFrozen(true);
                }
                if (lobbyAvatar != null)
                {
                    lobbyAvatar.gameObject.SetActive(false);
                }
            }
            if (cam != null && cam.transform.parent != transform)
            {
                cam.transform.SetParent(transform, false);
            }
        }

        // every frame in the room (before the pointer is read)
        void RoomStep()
        {
            if (!lobbyActive || lobby == null)
            {
                return;
            }
            try
            {
                Vector3 hp, lp, rp;
                Quaternion hr, lr, rr;
                bool haveHead = GTMInput.HeadPose(out hp, out hr);
                bool haveLeft = GTMInput.HandPose(false, out lp, out lr);
                bool haveRight = GTMInput.HandPose(true, out rp, out rr);
                if (haveHead)
                {
                    lobbyHead = hp;
                    lobbyRot = hr;
                }
                if (!lobbyPlaced)
                {
                    PlaceInRoom();
                    return;
                }
                lobby.SetTracking(lobbyHead, lobbyRot, haveLeft, lp, lr, haveRight, rp, rr);
                lobby.Tick(Time.deltaTime);
                KeepInRoom();
            }
            catch (Exception e)
            {
                if (lobbyFailures++ < 3)
                {
                    Debug.LogError("GTM: the settings room had a problem: " + e);
                }
            }
        }

        // if something goes wrong and the player ends up outside the room, they are put back in it
        void KeepInRoom()
        {
            Vector3 head = lobby.HeadWorld;
            Vector3 local = transform.InverseTransformPoint(head);
            bool bad = float.IsNaN(local.x) || float.IsNaN(local.y) || float.IsNaN(local.z)
                || Mathf.Abs(local.x) > RoomHalf + 0.3f || Mathf.Abs(local.z) > RoomHalf + 0.3f
                || local.y < -1f || local.y > RoomHeight + 1f;
            if (bad)
            {
                PlaceInRoom();
            }
        }

        // the hands and the body you see, placed as late as possible
        void RoomVisuals()
        {
            if (!lobbyActive || !lobbyPlaced || lobby == null || lobbyHeadTarget == null)
            {
                return;
            }
            try
            {
                Vector3 hp;
                Quaternion hr;
                if (GTMInput.HeadPose(out hp, out hr))
                {
                    lobby.SetHead(hp, hr);
                }
                lobbyHeadTarget.SetPositionAndRotation(lobby.HeadWorld, lobby.HeadRotation);
                lobbyLeftTarget.SetPositionAndRotation(lobby.LeftHand, lobby.LeftHandRotation);
                lobbyRightTarget.SetPositionAndRotation(lobby.RightHand, lobby.RightHandRotation);
                if (lobbyAvatar != null)
                {
                    lobbyAvatar.Pose();
                }
            }
            catch (Exception e)
            {
                if (lobbyFailures++ < 3)
                {
                    Debug.LogError("GTM: the body in the settings room had a problem: " + e);
                }
            }
        }
    }
}
