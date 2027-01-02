using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // The menu that opens when the left menu button is clicked: a small panel that floats over the left hand. The
    // right hand points at it (a small dot shows where) and the trigger, or A, presses. It has five tabs:
    //   GAME      resume, back to the main menu, quit
    //   ROOM      type a code to meet friends in the house (or make a room), and see how the connection is doing
    //   PLAYERS   who is in the room
    //   SETTINGS  the colour of the fur, the picture quality, your name
    //   CREDITS
    // The game stands still while it is open. It is drawn by the HUD camera (layer 5), so a wall can never hide it,
    // and it is built from flat pictures and text with no colliders: nothing on it can touch the player.
    public sealed class GTMHandPanel
    {
        // ---------------------------------------------------------------- numbers (metres on the panel)

        const float W = 0.36f;
        const float H = 0.31f;
        const int Layer = 5;
        const int QBack = 3500;
        const int QPlate = 3505;
        const int QButton = 3510;
        const int QLit = 3520;
        const int QText = 3600;
        const int QDot = 3700;
        const float ViewDistance = 0.5f;           // about how far from the eyes it is read
        const float Reach = 1.6f;                  // the pointing hand can press from this far (metres)

        const float TabY = 0.127f;
        const float StatusY = 0.086f;
        const float FieldY = 0.056f;
        const float ButtonRowY = -0.107f;
        const float MessageY = -0.138f;

        const int TabGame = 0;
        const int TabRoom = 1;
        const int TabPlayers = 2;
        const int TabSettings = 3;
        const int TabCredits = 4;
        static readonly string[] TabNames = { "GAME", "ROOM", "PLAYERS", "SETTINGS", "CREDITS" };

        static readonly Color Light = new Color(0.96f, 0.96f, 0.96f);
        static readonly Color Soft = new Color(0.76f, 0.76f, 0.77f);

        // the rows of the keyboard (| starts a new row, < is the delete key)
        const string KeyRows = "1234567890|QWERTYUIOP|ASDFGHJKL_|ZXCVBNM-<";

        // ---------------------------------------------------------------- state

        public static GTMHandPanel Current { get; private set; }

        // true while it is on screen (the game's own buttons are not used then)
        public static bool IsShown
        {
            get { return Current != null && Current.open; }
        }

        // set by the rig
        public GTMAvatar avatar;
        public Action<bool> onFreeze;              // true: stop the body (the game is paused); false: let it go

        sealed class Key
        {
            public Vector2 centre;
            public Vector2 half;
            public Action click;
            public GTMStageButton view;
        }

        sealed class Txt
        {
            public TextMesh mesh;
            public int size;

            public void Set(string text)
            {
                if (mesh == null || mesh.text == text)
                {
                    return;
                }
                GTMFont.Prepare(text, size);
                mesh.text = text;
            }
        }

        readonly GTMHud hud;
        bool built;
        bool broken;
        bool open;
        bool frozen;
        float openedAt;
        int tab;
        Transform root;
        Transform dot;
        Vector3 placedPos;
        Quaternion placedRot = Quaternion.identity;
        bool placed;

        readonly Transform[] pages = new Transform[5];
        readonly List<Key> tabKeys = new List<Key>();
        readonly List<Key>[] pageKeys = { new List<Key>(), new List<Key>(), new List<Key>(), new List<Key>(), new List<Key>() };
        readonly List<Key> typingKeys = new List<Key>();
        readonly List<Key> nameKeys = new List<Key>();
        readonly List<Key> active = new List<Key>();
        readonly List<GTMStageButton> tabViews = new List<GTMStageButton>();
        Key hovered;

        // the field and the keyboard are shared by the ROOM tab (a code) and the name editor in SETTINGS
        Transform typing;
        Transform nameBar;                         // the heading and the OK / CANCEL buttons of the name editor
        Transform settingsBody;
        Txt field;
        string codeBuffer = "";
        string nameBuffer = "";
        bool editingName;

        Txt gameLine, gameNote, leaveText, quitText;
        Txt roomStatus, roomMessage;
        Txt playersStatus;
        Txt nameValue, qualityNote;
        readonly List<GTMStageButton> swatchViews = new List<GTMStageButton>();
        readonly List<GTMStageButton> qualityViews = new List<GTMStageButton>();
        readonly List<Txt> playerNames = new List<Txt>();
        readonly List<Renderer> playerDots = new List<Renderer>();
        float nextRefresh;
        float leaveArmed;
        float quitArmed;
        float messageUntil;

        static Mesh quadMesh;
        Texture2D texPanel, texTab, texTabLit, texKey, texBtn, texField, texDot;

        public GTMHandPanel(GTMHud hud)
        {
            this.hud = hud;
            Current = this;
        }

        public bool IsOpen { get { return open; } }

        // ---------------------------------------------------------------- opening and closing

        // false when the panel could not be built: the caller falls back to the old pause screen
        public bool Open()
        {
            if (open)
            {
                return true;
            }
            if (!built && !broken)
            {
                try
                {
                    Build();
                    built = true;
                }
                catch (Exception e)
                {
                    broken = true;
                    Debug.LogError("GTM: the hand panel could not be built: " + e);
                    if (root != null)
                    {
                        UnityEngine.Object.Destroy(root.gameObject);
                    }
                }
            }
            if (!built)
            {
                return false;
            }
            open = true;
            openedAt = Time.unscaledTime;
            placed = false;
            leaveArmed = 0f;
            quitArmed = 0f;
            editingName = false;
            codeBuffer = "";
            ResetLabels();

            // the game stands still while the panel is up (and Granny with it)
            frozen = true;
            GTMPause.Begin();
            if (onFreeze != null)
            {
                onFreeze(true);
            }

            root.localScale = Vector3.one * (GTMWorld.Scale * 0.7f);
            root.gameObject.SetActive(true);
            SelectTab(TabGame);
            RefreshSettings();
            hud.Force = true;
            GTMPerformance.Foveation(1);
            return true;
        }

        public void Close()
        {
            if (!open)
            {
                return;
            }
            open = false;
            hud.Force = false;
            if (root != null)
            {
                root.gameObject.SetActive(false);
            }
            // the press that closed it must not also "use" something in the house
            GTMInput.Swallow();
            Unfreeze();
            GTMPerformance.Foveation(GTMQuality.FoveationLevel);
        }

        // the game is leaving (or is about to be replaced): no pause is left behind
        public void Dispose()
        {
            if (open)
            {
                open = false;
                hud.Force = false;
                Unfreeze();
            }
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            if (Current == this)
            {
                Current = null;
            }
        }

        void Unfreeze()
        {
            if (!frozen)
            {
                return;
            }
            frozen = false;
            GTMPause.End();
            if (onFreeze != null)
            {
                onFreeze(false);
            }
        }

        // ---------------------------------------------------------------- every frame

        // The pointing hand (the right one), in the world. Called from the rig's update.
        public void Tick(bool haveRight, Vector3 rightPos, Quaternion rightRot)
        {
            if (!open || root == null)
            {
                return;
            }
            GTMPause.Hold();
            float now = Time.unscaledTime;
            if (now >= nextRefresh)
            {
                nextRefresh = now + 0.4f;
                Refresh();
            }
            if (leaveArmed > 0f && now > leaveArmed)
            {
                leaveArmed = 0f;
                leaveText.Set("MAIN MENU");
            }
            if (quitArmed > 0f && now > quitArmed)
            {
                quitArmed = 0f;
                quitText.Set("QUIT GAME");
            }
            if (messageUntil > 0f && now > messageUntil)
            {
                messageUntil = 0f;
                roomMessage.Set("");
            }

            // where the pointing hand meets the panel
            Key under = null;
            Vector2 local = Vector2.zero;
            bool on = false;
            if (haveRight && placed)
            {
                Vector3 dir = rightRot * Vector3.forward;
                Plane plane = new Plane(-root.forward, root.position);
                float enter;
                if (plane.Raycast(new Ray(rightPos, dir), out enter) && enter < Reach * GTMWorld.Scale)
                {
                    Vector3 l = root.InverseTransformPoint(rightPos + dir * enter);
                    local = new Vector2(l.x, l.y);
                    on = Mathf.Abs(local.x) < W * 0.5f + 0.03f && Mathf.Abs(local.y) < H * 0.5f + 0.03f;
                }
            }
            if (on)
            {
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    Key k = active[i];
                    if (Mathf.Abs(local.x - k.centre.x) <= k.half.x && Mathf.Abs(local.y - k.centre.y) <= k.half.y)
                    {
                        under = k;
                        break;
                    }
                }
            }
            if (under != hovered)
            {
                if (hovered != null && hovered.view != null)
                {
                    hovered.view.hovered = false;
                }
                hovered = under;
                if (hovered != null)
                {
                    if (hovered.view != null)
                    {
                        hovered.view.hovered = true;
                    }
                    GTMInput.Buzz(true, 0.12f, 0.012f);
                }
            }
            dot.gameObject.SetActive(on);
            if (on)
            {
                dot.localPosition = new Vector3(local.x, local.y, -0.004f);
            }

            bool press = GTMInput.SelectPressed(true);          // the trigger, the grip or A
            if (press && under != null && now - openedAt > 0.25f)
            {
                GTMInput.Buzz(true, 0.4f, 0.03f);
                if (under.view != null)
                {
                    under.view.Pulse();
                }
                try
                {
                    if (under.click != null)
                    {
                        under.click();
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("GTM: a button on the hand panel failed: " + e);
                }
            }
        }

        // Puts the panel over the left hand, turned to face the eyes. Called right before drawing.
        public void Follow(Vector3 head, Quaternion headRot, Transform leftHand, float dt)
        {
            if (!open || root == null)
            {
                return;
            }
            float S = GTMWorld.Scale;
            Vector3 hand = leftHand != null ? leftHand.position : head + headRot * (new Vector3(-0.2f, -0.3f, 0.4f) * S);
            Vector3 toHead = head - hand;
            Vector3 anchor = hand + Vector3.up * (0.13f * S);
            if (toHead.sqrMagnitude > 0.0001f)
            {
                anchor += toHead.normalized * (0.05f * S);
            }
            Vector3 away = anchor - head;
            if (away.sqrMagnitude < 0.0001f)
            {
                away = headRot * Vector3.forward;
            }
            Quaternion want = Quaternion.LookRotation(away, headRot * Vector3.up);
            dt = Mathf.Clamp(dt, 0.001f, 0.1f);
            if (!placed)
            {
                placed = true;
                placedPos = anchor;
                placedRot = want;
            }
            else
            {
                placedPos = Vector3.Lerp(placedPos, anchor, 1f - Mathf.Exp(-40f * dt));
                placedRot = Quaternion.Slerp(placedRot, want, 1f - Mathf.Exp(-25f * dt));
            }
            root.SetPositionAndRotation(placedPos, placedRot);
            float grow = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.15f);
            grow = 1f - (1f - grow) * (1f - grow);
            root.localScale = Vector3.one * (S * Mathf.Lerp(0.7f, 1f, grow));
        }

        // ---------------------------------------------------------------- tabs

        void SelectTab(int index)
        {
            tab = index;
            if (tab != TabSettings)
            {
                editingName = false;
            }
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == tab);
                tabViews[i].selected = i == tab;
            }
            ShowTyping();
            Refresh();
        }

        // the field and the keyboard belong to the ROOM tab and to the name editor
        void ShowTyping()
        {
            bool room = tab == TabRoom;
            bool name = tab == TabSettings && editingName;
            typing.gameObject.SetActive(room || name);
            nameBar.gameObject.SetActive(name);
            settingsBody.gameObject.SetActive(!name);

            active.Clear();
            active.AddRange(tabKeys);
            active.AddRange(pageKeys[tab]);
            if (room || name)
            {
                active.AddRange(typingKeys);
            }
            if (name)
            {
                active.AddRange(nameKeys);
            }
            if (hovered != null && !active.Contains(hovered))
            {
                if (hovered.view != null)
                {
                    hovered.view.hovered = false;
                }
                hovered = null;
            }
            RefreshField();
        }

        // the bits of the panel that change by themselves
        void Refresh()
        {
            switch (tab)
            {
                case TabGame:
                    gameLine.Set(GTMRig.RunLine());
                    gameNote.Set(GTMNet.InRoom ? "The game is paused. In room " + GTMNet.Code + "." : "The game is paused.");
                    break;
                case TabRoom:
                    roomStatus.Set(GTMNet.StatusLine());
                    RefreshField();
                    break;
                case TabPlayers:
                    RefreshPlayers();
                    break;
            }
        }

        void RefreshField()
        {
            string shown;
            if (editingName)
            {
                shown = nameBuffer.Length == 0 ? "_" : nameBuffer + "_";
            }
            else if (codeBuffer.Length > 0)
            {
                shown = codeBuffer + "_";
            }
            else
            {
                shown = GTMNet.InRoom ? "IN ROOM " + GTMNet.Code : "TYPE A CODE";
            }
            field.Set(shown);
        }

        void RefreshPlayers()
        {
            playersStatus.Set(GTMNet.StatusLine());
            int row = 0;
            SetPlayer(row++, GTMSettings.PlayerName + "  (YOU)", GTMCharacters.SelectedColor, true);
            foreach (KeyValuePair<ulong, GTMNet.Remote> pair in GTMNet.Remotes)
            {
                if (row >= playerNames.Count)
                {
                    break;
                }
                GTMPoseData d = pair.Value.data;
                if (d != null)
                {
                    SetPlayer(row++, d.name.Length > 0 ? d.name : "PLAYER", d.colour, true);
                }
            }
            for (; row < playerNames.Count; row++)
            {
                SetPlayer(row, "", 0, false);
            }
        }

        void SetPlayer(int row, string name, int colour, bool visible)
        {
            playerNames[row].Set(name);
            playerDots[row].gameObject.SetActive(visible);
            if (visible)
            {
                playerDots[row].sharedMaterial.color = GTMCharacters.Palette[Mathf.Abs(colour) % GTMCharacters.Palette.Length];
            }
        }

        void Say(string text)
        {
            roomMessage.Set(text);
            messageUntil = text.Length == 0 ? 0f : Time.unscaledTime + 6f;
        }

        void ResetLabels()
        {
            leaveText.Set("MAIN MENU");
            quitText.Set("QUIT GAME");
            roomMessage.Set("");
            messageUntil = 0f;
        }

        // ---------------------------------------------------------------- what the buttons do

        void Resume()
        {
            Close();
        }

        // MAIN MENU leaves the game, so it asks twice
        void LeaveToMenu()
        {
            if (leaveArmed <= 0f || Time.unscaledTime > leaveArmed)
            {
                leaveArmed = Time.unscaledTime + 3f;
                leaveText.Set("CLICK AGAIN TO LEAVE");
                return;
            }
            // the stage takes over: it leaves the room, clears the pause once the start screen is there, and shows
            // the loading picture in between
            open = false;
            hud.Force = false;
            root.gameObject.SetActive(false);
            frozen = false;
            GTMInput.Swallow();
            GTMCharacterStage.LeaveToMenu();
        }

        void Quit()
        {
            if (quitArmed <= 0f || Time.unscaledTime > quitArmed)
            {
                quitArmed = Time.unscaledTime + 3f;
                quitText.Set("CLICK AGAIN TO QUIT");
                return;
            }
            Application.Quit();
        }

        void TypeKey(char c)
        {
            string target = editingName ? nameBuffer : codeBuffer;
            int max = editingName ? GTMPoseCodec.MaxName : 12;
            if (c == '<')
            {
                if (target.Length > 0)
                {
                    target = target.Substring(0, target.Length - 1);
                }
            }
            else if (target.Length < max)
            {
                target += c;
            }
            if (editingName)
            {
                nameBuffer = target;
            }
            else
            {
                codeBuffer = target;
            }
            RefreshField();
        }

        void JoinTyped()
        {
            string error;
            if (GTMNet.Join(codeBuffer, out error))
            {
                codeBuffer = "";
                Say("Tell your friends the code: " + GTMNet.Code);
                Refresh();
            }
            else
            {
                Say(error);
            }
        }

        void NewRoom()
        {
            codeBuffer = GTMNet.NewCode();
            JoinTyped();
        }

        void LeaveRoom()
        {
            if (!GTMNet.InRoom)
            {
                Say("You are not in a room.");
                return;
            }
            GTMNet.Leave();
            codeBuffer = "";
            Say("You left the room.");
            Refresh();
        }

        void EditName()
        {
            editingName = true;
            nameBuffer = GTMSettings.PlayerName;
            ShowTyping();
        }

        void NameDone(bool save)
        {
            if (save && GTMPoseCodec.Clean(nameBuffer).Length > 0)
            {
                GTMSettings.PlayerName = nameBuffer;
            }
            editingName = false;
            RefreshSettings();
            ShowTyping();
        }

        void PickColour(int index)
        {
            GTMCharacters.SelectedColor = index;
            if (avatar != null)
            {
                avatar.SetColor(GTMCharacters.SelectedTint);
            }
            RefreshSettings();
        }

        void PickQuality(int level)
        {
            GTMQuality.Level = level;
            RefreshSettings();
        }

        void RefreshSettings()
        {
            int colour = GTMCharacters.SelectedColor;
            for (int i = 0; i < swatchViews.Count; i++)
            {
                swatchViews[i].selected = i == colour;
            }
            int level = GTMQuality.Level;
            for (int i = 0; i < qualityViews.Count; i++)
            {
                qualityViews[i].selected = i == level;
            }
            qualityNote.Set(GTMQuality.Notes[Mathf.Clamp(level, 0, GTMQuality.Notes.Length - 1)]);
            nameValue.Set(GTMSettings.PlayerName + "   (CHANGE)");
        }

        // ---------------------------------------------------------------- building

        void Build()
        {
            MakeTextures();
            GameObject go = new GameObject("GTM Hand Panel");
            go.layer = Layer;
            root = go.transform;
            go.SetActive(false);

            Plate(root, "Panel", Vector2.zero, new Vector2(W, H), texPanel, Color.white, QBack);

            // the tabs
            float step = W / 5f;
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                Key k = Button(root, tabKeys, TabNames[i], new Vector2((i - 2) * step, TabY), new Vector2(step - 0.004f, 0.034f),
                    texTab, texTabLit, Color.white, delegate { SelectTab(index); }, 0.0098f);
                tabViews.Add(k.view);
            }

            for (int i = 0; i < pages.Length; i++)
            {
                GameObject page = new GameObject("Page " + TabNames[i]);
                page.layer = Layer;
                page.transform.SetParent(root, false);
                pages[i] = page.transform;
            }
            BuildGame(pages[TabGame], pageKeys[TabGame]);
            BuildRoom(pages[TabRoom], pageKeys[TabRoom]);
            BuildPlayers(pages[TabPlayers]);
            BuildSettings(pages[TabSettings], pageKeys[TabSettings]);
            BuildCredits(pages[TabCredits]);
            BuildTyping();

            // the pointer: a small dot on the panel where the hand is pointing
            dot = Plate(root, "Pointer", Vector2.zero, new Vector2(0.009f, 0.009f), texDot, new Color(1f, 1f, 1f, 0.95f), QDot).transform;
            dot.gameObject.SetActive(false);
        }

        void MakeTextures()
        {
            texPanel = GTMUI.RoundedRect(288, 248, 30, new Color(0.22f, 0.22f, 0.23f, 0.97f), new Color(0.1f, 0.1f, 0.11f, 0.97f), new Color(0.78f, 0.78f, 0.78f, 0.95f), 3);
            texField = GTMUI.RoundedRect(128, 64, 14, new Color(0.05f, 0.05f, 0.06f, 0.95f), new Color(0.09f, 0.09f, 0.1f, 0.95f), new Color(0.55f, 0.55f, 0.55f, 0.9f), 2);
            texTab = GTMUI.RoundedRect(128, 64, 22, new Color(0.34f, 0.34f, 0.35f, 1f), new Color(0.2f, 0.2f, 0.21f, 1f), new Color(0.6f, 0.6f, 0.6f, 1f), 2);
            texTabLit = GTMUI.RoundedRect(128, 64, 22, new Color(0.74f, 0.74f, 0.75f, 1f), new Color(0.5f, 0.5f, 0.51f, 1f), new Color(1f, 1f, 1f, 1f), 3);
            texKey = GTMUI.RoundedRect(64, 64, 14, new Color(0.38f, 0.38f, 0.39f, 1f), new Color(0.22f, 0.22f, 0.23f, 1f), new Color(0.66f, 0.66f, 0.66f, 1f), 2);
            texBtn = GTMUI.RoundedRect(256, 64, 28, new Color(0.4f, 0.4f, 0.41f, 1f), new Color(0.24f, 0.24f, 0.25f, 1f), new Color(0.74f, 0.74f, 0.74f, 1f), 3);
            texDot = GTMUI.Circle(32, Color.white, Color.white, 0);
        }

        // a quad with no collider (a primitive would bring one, and it would block the hands and the body)
        static Mesh QuadMesh()
        {
            if (quadMesh == null)
            {
                Mesh m = new Mesh();
                m.name = "GTM Panel Quad";
                m.vertices = new Vector3[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
                };
                m.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                m.normals = new Vector3[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
                m.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
                m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.01f));
                quadMesh = m;
            }
            return quadMesh;
        }

        // a flat picture in the panel's own space (metres), facing the viewer, with no collider
        GameObject Plate(Transform parent, string name, Vector2 at, Vector2 size, Texture2D tex, Color tint, int queue)
        {
            GameObject go = new GameObject(name);
            go.layer = Layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(at.x, at.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GTMUI.Flat(tex, tint, queue);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        // letters is how tall the letters are (metres), as for the other menu text
        Txt Text(Transform parent, string text, Vector2 at, float letters, Color colour, TextAnchor anchor)
        {
            int size = GTMFont.SizeFor(letters, ViewDistance);
            float character = letters / (size * 0.1f);
            GTMFont.Prepare(text, size);
            GameObject go = new GameObject("Text " + text);
            go.layer = Layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(at.x, at.y, -0.003f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = GTMFont.Get();
            tm.fontSize = size;
            tm.characterSize = character;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.color = colour;
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GTMFont.ForQueue(QText);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Txt t = new Txt();
            t.mesh = tm;
            t.size = size;
            return t;
        }

        // A button: a picture (and a lighter one over it while it is chosen, if "chosen" is given), its words, and a
        // place to point at. The words do not grow with the button when it is pointed at.
        Key Button(Transform parent, List<Key> into, string label, Vector2 at, Vector2 size, Texture2D normal, Texture2D chosen,
            Color tint, Action click, float letters)
        {
            GameObject go = Plate(parent, "Button " + label, at, size, normal, Color.white, QButton);
            GTMStageButton view = go.AddComponent<GTMStageButton>();
            view.view = go.GetComponent<Renderer>();
            view.tint = tint;
            view.hoverScale = 1.07f;
            view.onClick = click;
            if (chosen != null)
            {
                GameObject lit = Plate(go.transform, "Lit", Vector2.zero, Vector2.one, chosen, new Color(1f, 1f, 1f, 0f), QLit);
                lit.transform.localPosition = new Vector3(0f, 0f, -0.0005f);
                view.lit = lit.GetComponent<Renderer>();
            }
            if (label.Length > 0)
            {
                Text(parent, label, at, letters, Color.white, TextAnchor.MiddleCenter);
            }
            Key k = new Key();
            k.centre = at;
            k.half = size * 0.5f;
            k.click = click;
            k.view = view;
            into.Add(k);
            return k;
        }

        void BuildGame(Transform page, List<Key> keys)
        {
            gameLine = Text(page, "", new Vector2(0f, 0.082f), 0.0115f, Light, TextAnchor.MiddleCenter);
            gameNote = Text(page, "", new Vector2(0f, 0.062f), 0.0088f, Soft, TextAnchor.MiddleCenter);
            Button(page, keys, "RESUME", new Vector2(0f, 0.025f), new Vector2(0.27f, 0.052f), texBtn, null, Color.white, Resume, 0.017f);
            Key leave = Button(page, keys, "", new Vector2(0f, -0.04f), new Vector2(0.27f, 0.038f), texBtn, null, Color.white, LeaveToMenu, 0.0125f);
            leaveText = Text(page, "MAIN MENU", leave.centre, 0.0125f, Color.white, TextAnchor.MiddleCenter);
            Key quit = Button(page, keys, "", new Vector2(0f, -0.09f), new Vector2(0.27f, 0.038f), texBtn, null, Color.white, Quit, 0.0125f);
            quitText = Text(page, "QUIT GAME", quit.centre, 0.0125f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "GRANNY GTM  v" + GTMInput.Version, new Vector2(0f, -0.135f), 0.0078f, Soft, TextAnchor.MiddleCenter);
        }

        void BuildRoom(Transform page, List<Key> keys)
        {
            roomStatus = Text(page, "", new Vector2(0f, StatusY), 0.0088f, Light, TextAnchor.MiddleCenter);
            roomMessage = Text(page, "", new Vector2(0f, MessageY), 0.0078f, Soft, TextAnchor.MiddleCenter);
            Button(page, keys, "JOIN", new Vector2(-0.11f, ButtonRowY), new Vector2(0.105f, 0.028f), texBtn, null, Color.white, JoinTyped, 0.0105f);
            Button(page, keys, "NEW ROOM", new Vector2(0f, ButtonRowY), new Vector2(0.105f, 0.028f), texBtn, null, Color.white, NewRoom, 0.0095f);
            Button(page, keys, "LEAVE", new Vector2(0.11f, ButtonRowY), new Vector2(0.105f, 0.028f), texBtn, null, Color.white, LeaveRoom, 0.0105f);
        }

        // the field and the keyboard, and the name editor's own heading and buttons
        void BuildTyping()
        {
            GameObject t = new GameObject("Typing");
            t.layer = Layer;
            t.transform.SetParent(root, false);
            typing = t.transform;
            Plate(typing, "Field", new Vector2(0f, FieldY), new Vector2(0.27f, 0.03f), texField, Color.white, QPlate);
            field = Text(typing, "TYPE A CODE", new Vector2(0f, FieldY), 0.0135f, Color.white, TextAnchor.MiddleCenter);

            string[] rows = KeyRows.Split('|');
            for (int r = 0; r < rows.Length; r++)
            {
                float y = 0.018f - r * 0.030f;
                float start = -(rows[r].Length - 1) * 0.5f * 0.0335f;
                for (int i = 0; i < rows[r].Length; i++)
                {
                    char c = rows[r][i];
                    Vector2 at = new Vector2(start + i * 0.0335f, y);
                    Button(typing, typingKeys, c == '<' ? "DEL" : c.ToString(), at, new Vector2(0.029f, 0.026f), texKey, null, Color.white,
                        delegate { TypeKey(c); }, c == '<' ? 0.0085f : 0.0125f);
                }
            }

            GameObject bar = new GameObject("Name editor");
            bar.layer = Layer;
            bar.transform.SetParent(root, false);
            nameBar = bar.transform;
            Text(nameBar, "TYPE YOUR NAME", new Vector2(0f, StatusY), 0.0105f, Light, TextAnchor.MiddleCenter);
            Button(nameBar, nameKeys, "OK", new Vector2(-0.06f, ButtonRowY), new Vector2(0.105f, 0.028f), texBtn, null, Color.white, delegate { NameDone(true); }, 0.0115f);
            Button(nameBar, nameKeys, "CANCEL", new Vector2(0.06f, ButtonRowY), new Vector2(0.105f, 0.028f), texBtn, null, Color.white, delegate { NameDone(false); }, 0.0105f);
        }

        void BuildPlayers(Transform page)
        {
            playersStatus = Text(page, "", new Vector2(0f, StatusY), 0.0088f, Light, TextAnchor.MiddleCenter);
            for (int i = 0; i < GTMNet.MaxPlayers; i++)
            {
                float y = 0.055f - i * 0.0235f;
                GameObject dotGo = Plate(page, "Colour", new Vector2(-0.15f, y), new Vector2(0.014f, 0.014f), texDot, Color.white, QButton);
                playerDots.Add(dotGo.GetComponent<Renderer>());
                playerNames.Add(Text(page, "", new Vector2(-0.13f, y), 0.0115f, Color.white, TextAnchor.MiddleLeft));
                dotGo.SetActive(false);
            }
        }

        void BuildSettings(Transform page, List<Key> keys)
        {
            GameObject body = new GameObject("Settings");
            body.layer = Layer;
            body.transform.SetParent(page, false);
            settingsBody = body.transform;

            Text(settingsBody, "FUR COLOUR", new Vector2(-0.165f, 0.095f), 0.0088f, Soft, TextAnchor.MiddleLeft);
            Texture2D ring = GTMUI.Circle(64, Color.white, new Color(1f, 1f, 1f, 0.6f), 3);
            Texture2D ringLit = GTMUI.Circle(64, new Color(1f, 1f, 1f, 0f), Color.white, 8);
            for (int i = 0; i < GTMCharacters.Palette.Length; i++)
            {
                int index = i;
                Key k = Button(settingsBody, keys, "", new Vector2((i - 2.5f) * 0.052f, 0.065f), new Vector2(0.03f, 0.03f), ring, ringLit,
                    GTMCharacters.Palette[i], delegate { PickColour(index); }, 0.01f);
                swatchViews.Add(k.view);
            }

            Text(settingsBody, "PICTURE QUALITY", new Vector2(-0.165f, 0.031f), 0.0088f, Soft, TextAnchor.MiddleLeft);
            for (int i = 0; i < GTMQuality.Names.Length; i++)
            {
                int index = i;
                Key k = Button(settingsBody, keys, GTMQuality.Names[i].ToUpperInvariant(), new Vector2((i - 1.5f) * 0.085f, 0.003f), new Vector2(0.08f, 0.03f),
                    texBtn, texTabLit, Color.white, delegate { PickQuality(index); }, 0.0088f);
                qualityViews.Add(k.view);
            }
            qualityNote = Text(settingsBody, "", new Vector2(0f, -0.026f), 0.0078f, Soft, TextAnchor.MiddleCenter);

            Text(settingsBody, "YOUR NAME", new Vector2(-0.165f, -0.055f), 0.0088f, Soft, TextAnchor.MiddleLeft);
            Key name = Button(settingsBody, keys, "", new Vector2(0f, -0.085f), new Vector2(0.3f, 0.034f), texBtn, null, Color.white, EditName, 0.012f);
            nameValue = Text(settingsBody, "", name.centre, 0.0115f, Color.white, TextAnchor.MiddleCenter);
            Text(settingsBody, "Friends in a room see this name.", new Vector2(0f, -0.125f), 0.0078f, Soft, TextAnchor.MiddleCenter);
        }

        void BuildCredits(Transform page)
        {
            Text(page, "GRANNY GTM", new Vector2(0f, 0.082f), 0.0165f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "MADE BY", new Vector2(0f, 0.057f), 0.0088f, Soft, TextAnchor.MiddleCenter);
            Text(page, "TRJacob (TRAX.bat)", new Vector2(0f, 0.034f), 0.0135f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "DallasJ13", new Vector2(0f, 0.009f), 0.0135f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "SoftballGYM", new Vector2(0f, -0.016f), 0.0135f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "JKD Games", new Vector2(0f, -0.041f), 0.0135f, Color.white, TextAnchor.MiddleCenter);
            Text(page, "Based on Granny by DVloper (decompiled by Bas Heemskerk).", new Vector2(0f, -0.082f), 0.0078f, Soft, TextAnchor.MiddleCenter);
            Text(page, "Gorilla movement: GorillaLocomotion by Another-Axiom (MIT).", new Vector2(0f, -0.1f), 0.0078f, Soft, TextAnchor.MiddleCenter);
            Text(page, "Font: Fredoka One (SIL Open Font Licence).", new Vector2(0f, -0.118f), 0.0078f, Soft, TextAnchor.MiddleCenter);
        }
    }
}
