using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // The other pages of the start screen: the logo and loading bar, the story before the game, and the terms that
    // have to be read to the end the first time (see GTMCharacterStage.cs for the menu itself).
    public partial class GTMCharacterStage
    {
        // ---------------------------------------------------------------- the logo and the loading bar

        // the logo screen stays at least this long the first time the game is opened
        const float SplashSeconds = 3.6f;

        float splashStart;
        bool splashFirstRun;
        float splashProgress;
        float built;          // how much of the other pages is built, 0 to 1
        bool ready;
        bool welcomeBuilt;
        bool termsBuilt;

        Transform artRoot;
        Transform barFill;
        GTMLabel loadingLabel;
        GTMLabel daysLine;             // "You have 5 days." (it says something else in the other game modes)

        // The key art is stored as the bytes of the picture itself: loading it here keeps it as it is (no import
        // settings that could squash or compress it).
        Texture2D LoadArt()
        {
            try
            {
                TextAsset bytes = Resources.Load<TextAsset>("GTM/UI/LoadingArt");
                if (bytes == null)
                {
                    Debug.LogWarning("GTM: the key art is missing, the loading screen shows the name instead");
                    return null;
                }
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!t.LoadImage(bytes.bytes, true))
                {
                    Destroy(t);
                    Debug.LogWarning("GTM: the key art could not be read");
                    return null;
                }
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                return t;
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not load the key art: " + e.Message);
                return null;
            }
        }

        // a bar that runs from mid grey to white, with round ends
        Texture2D BarTexture(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[w * h];
            float r = h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float grey = Mathf.Lerp(0.5f, 0.96f, u);
                Color c = new Color(grey, grey, grey);
                for (int y = 0; y < h; y++)
                {
                    float shine = 1f - 0.22f * Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float cx = Mathf.Clamp(x + 0.5f, r, w - r);
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    Color p = new Color(c.r * shine, c.g * shine, c.b * shine, Mathf.Clamp01(0.5f - d));
                    px[y * w + x] = p;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        void BuildLoadingPage()
        {
            buildRoot = roots[(int)Page.Loading];
            Transform t = Anchor("Loading", 0f, 1.78f);
            artRoot = t;

            Texture2D art = LoadArt();
            float aspect = art != null ? (float)art.width / art.height : 1.33f;
            float h = 1.7f;
            float w = h * aspect;

            Halo("Art glow", t, new Vector3(0f, 0f, 0.02f), new Vector2(w + 1.8f, h + 1.4f), new Color(0.95f, 0.4f, 1f, 0.5f), QPanel - 10);
            Quad("Art frame", t, Vector3.zero, new Vector2(w + 0.12f, h + 0.12f),
                Panel(256, 200, 24, new Color(1f, 0.3f, 0.65f, 1f), new Color(0.25f, 0.85f, 1f, 1f), White), Color.white, QPanel, false);
            if (art != null)
            {
                Quad("Art", t, new Vector3(0f, 0f, -0.004f), new Vector2(w, h), art, Color.white, QPanel + 5, false);
            }
            else
            {
                Quad("Art back", t, new Vector3(0f, 0f, -0.004f), new Vector2(w, h),
                    Panel(256, 200, 20, new Color(0.3f, 0.12f, 0.5f, 1f), new Color(0.1f, 0.05f, 0.25f, 1f), White), Color.white, QPanel + 5, false);
                Label(t, "GRANNY GTM", new Vector3(0f, 0.1f, -0.01f), 0.034f);
            }

            // the bar, under the picture
            float y = -h * 0.5f - 0.2f;
            float barWidth = Mathf.Min(w, 2.4f);
            Quad("Bar track", t, new Vector3(0f, y, -0.004f), new Vector2(barWidth + 0.08f, 0.17f),
                Pill(256, 64, new Color(0.08f, 0.04f, 0.22f, 0.95f), new Color(0.12f, 0.06f, 0.3f, 0.95f), White, 3), Color.white, QPanel + 10, false);
            Transform fillRoot = new GameObject("Bar fill").transform;
            fillRoot.SetParent(t, false);
            fillRoot.localPosition = new Vector3(-barWidth * 0.5f, y, -0.008f);
            Quad("Bar", fillRoot, new Vector3(barWidth * 0.5f, 0f, 0f), new Vector2(barWidth, 0.11f), BarTexture(512, 40), Color.white, QPanel + 15, false);
            fillRoot.localScale = new Vector3(0.001f, 1f, 1f);
            barFill = fillRoot;
            loadingLabel = Label(t, "Loading...", new Vector3(0f, y - 0.19f, 0f), 0.0078f);
        }

        void SetProgress(float progress, string text)
        {
            if (barFill != null)
            {
                Vector3 s = barFill.localScale;
                s.x = Mathf.Max(0.001f, Mathf.Clamp01(progress));
                barFill.localScale = s;
            }
            if (loadingLabel != null && text != null)
            {
                loadingLabel.Text = text;
            }
        }

        // the picture breathes a little while it waits
        void AnimateLoading()
        {
            if (artRoot == null || page != Page.Loading)
            {
                return;
            }
            float s = 1f + Mathf.Sin(Time.unscaledTime * 1.3f) * 0.01f;
            artRoot.localScale = new Vector3(s, s, 1f);
        }

        // The logo screen at the start of the app. The bar follows how much of the other screens is built, but
        // never runs faster than the time it is meant to stay.
        void TickSplash()
        {
            float elapsed = Time.unscaledTime - splashStart;
            float shortest = splashFirstRun ? SplashSeconds : 0.9f;
            float target = Mathf.Min(built, elapsed / shortest);
            splashProgress = Mathf.MoveTowards(splashProgress, target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 0.9f);
            SetProgress(splashProgress, "Loading...  " + Mathf.RoundToInt(splashProgress * 100f) + "%");
            if (ready && splashProgress >= 0.999f)
            {
                EnterFirstPage();
            }
        }

        // ---------------------------------------------------------------- the story

        void BuildWelcome()
        {
            buildRoot = roots[(int)Page.Welcome];
            Transform t = Anchor("Welcome", 0f, 1.5f);
            Halo("Welcome glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(4.4f, 3.6f), new Color(1f, 0.35f, 0.75f, 0.5f), QPanel - 10);
            Quad("Welcome panel", t, Vector3.zero, new Vector2(2.7f, 2.4f),
                Panel(432, 384, 56, new Color(0.4f, 0.2f, 0.95f, 0.97f), new Color(0.96f, 0.3f, 0.56f, 0.97f), new Color(0.55f, 0.95f, 1f, 0.95f)), Color.white, QPanel, false);

            // the words are the game's story, as they were asked for; the line breaks are only to fit the panel
            Label(t, "Welcome to Granny.", new Vector3(0f, 0.9f, 0f), 0.0175f);
            Label(t, "Granny keeps you locked in her house.", new Vector3(0f, 0.55f, 0f), 0.0078f);
            Label(t, "Now you have to try to get out of her house,\nbut be careful and quiet. She hears everything.", new Vector3(0f, 0.31f, 0f), 0.0078f);
            Label(t, "If you drop something on the floor,\nshe hears it and comes running.", new Vector3(0f, -0.01f, 0f), 0.0078f);
            Label(t, "You can hide in wardrobes or under beds.", new Vector3(0f, -0.3f, 0f), 0.0078f);
            daysLine = Label(t, GTMSettings.DaysLine, new Vector3(0f, -0.52f, 0f), 0.0105f);
            Label(t, "Good luck!", new Vector3(0f, -0.75f, 0f), 0.0135f);

            Texture2D go = Pill(512, 104, new Color(0.62f, 1f, 0.42f, 1f), new Color(0.1f, 0.74f, 0.46f, 1f), White, 5);
            GTMStageButton next = Button("Continue", t, new Vector3(0.38f, -1.0f, -0.01f), new Vector2(1.3f, 0.27f), go, null, Continue, false);
            next.hoverScale = 1.07f;
            next.idle = 0.012f;
            Label(t, "CONTINUE", new Vector3(0.38f, -1.0f, 0f), 0.0105f);

            Texture2D back = Pill(256, 80, new Color(0.45f, 0.68f, 1f, 1f), new Color(0.22f, 0.3f, 0.85f, 1f), White, 4);
            GTMStageButton b = Button("Back", t, new Vector3(-0.95f, -1.0f, -0.01f), new Vector2(0.62f, 0.21f), back, null, delegate { ShowPage(Page.Menu); }, false);
            b.hoverScale = 1.08f;
            Label(t, "BACK", new Vector3(-0.95f, -1.0f, 0f), 0.0078f);
            welcomeBuilt = true;
        }

        // ---------------------------------------------------------------- the pause screen

        GTMLabel pauseLeave;
        float leaveArmedUntil;

        void BuildPause()
        {
            buildRoot = roots[(int)Page.Pause];
            Transform t = Anchor("Pause", 0f, 1.5f);
            Halo("Pause glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(4.6f, 3.8f), new Color(0.35f, 0.62f, 1f, 0.5f), QPanel - 10);
            Quad("Pause panel", t, Vector3.zero, new Vector2(2.3f, 1.95f),
                Panel(368, 312, 54, new Color(0.3f, 0.56f, 1f, 0.97f), new Color(0.4f, 0.16f, 0.84f, 0.97f), new Color(1f, 0.86f, 0.35f, 0.95f)), Color.white, QPanel, false);
            Label(t, "PAUSED", new Vector3(0f, 0.72f, 0f), 0.02f);
            Label(t, GTMRig.RunLine(), new Vector3(0f, 0.46f, 0f), 0.0072f);

            Texture2D go = Pill(512, 114, new Color(0.62f, 1f, 0.42f, 1f), new Color(0.1f, 0.74f, 0.46f, 1f), White, 5);
            GTMStageButton resume = Button("Resume", t, new Vector3(0f, 0.06f, -0.01f), new Vector2(1.75f, 0.4f), go, null, Resume, false);
            resume.hoverScale = 1.07f;
            resume.idle = 0.012f;
            Label(t, "RESUME", new Vector3(0f, 0.06f, 0f), 0.016f);

            Texture2D leave = Pill(512, 104, new Color(1f, 0.7f, 0.3f, 1f), new Color(0.9f, 0.25f, 0.34f, 1f), White, 4);
            GTMStageButton menu = Button("Main menu", t, new Vector3(0f, -0.42f, -0.01f), new Vector2(1.75f, 0.32f), leave, null, LeaveClick, false);
            menu.hoverScale = 1.07f;
            pauseLeave = Label(t, "MAIN MENU", new Vector3(0f, -0.42f, 0f), 0.0105f);

            Label(t, "Click the menu button again to resume.", new Vector3(0f, -0.79f, 0f), 0.0048f);
        }

        // MAIN MENU leaves the game, so it asks twice
        void LeaveClick()
        {
            if (Time.unscaledTime < leaveArmedUntil)
            {
                LeaveGame();
                return;
            }
            leaveArmedUntil = Time.unscaledTime + 3f;
            if (pauseLeave != null)
            {
                pauseLeave.Text = "CLICK AGAIN TO LEAVE";
            }
        }

        void TickPause()
        {
            GTMPause.Hold();
            if (leaveArmedUntil > 0f && Time.unscaledTime >= leaveArmedUntil)
            {
                leaveArmedUntil = 0f;
                if (pauseLeave != null)
                {
                    pauseLeave.Text = "MAIN MENU";
                }
            }
        }

        // RESUME, or the menu button again: the house carries on from the same moment
        void Resume()
        {
            if (starting || leaving)
            {
                return;
            }
            GTMInput.Swallow();          // the click must not also "use" something in the house
            holdingPause = false;
            GTMPause.End();
            Close();
        }

        // Leaves the house for the start screen. The start screen is built behind the loading picture while the menu
        // scene loads.
        void LeaveGame()
        {
            if (starting || leaving)
            {
                return;
            }
            leaving = true;
            holdingPause = false;
            GTMPause.Clear();
            GTMNet.Leave();              // a room belongs to the house: the start screen has none
            if (laser != null)
            {
                laser.enabled = false;
            }
            if (dot != null)
            {
                dot.gameObject.SetActive(false);
            }
            SetProgress(0f, "Back to the start screen...");
            ShowPage(Page.Loading);
            StartCoroutine(LeaveRoutine());
        }

        System.Collections.IEnumerator LeaveRoutine()
        {
            // let the loading page reach the screen first
            yield return null;
            yield return null;
            if (!ready)
            {
                StartCoroutine(BuildRest());
            }
            AsyncOperation op = null;
            try
            {
                op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Menu");
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: could not leave the game: " + e.Message);
            }
            if (op == null)
            {
                // stay in the house, still paused
                SetProgress(0f, "Could not leave the game");
                yield return new WaitForSecondsRealtime(2.5f);
                GTMPause.Begin();
                holdingPause = true;
                leaving = false;
                if (!pauseBuilt)
                {
                    Build(BuildPause);
                    pauseBuilt = true;
                }
                ShowPage(Page.Pause);
                yield break;
            }
            float shown = 0f;
            while (!op.isDone)
            {
                float target = Mathf.Clamp01(op.progress / 0.9f);
                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 0.9f);
                SetProgress(shown * 0.85f, "Back to the start screen...  " + Mathf.RoundToInt(shown * 85f) + "%");
                yield return null;
            }
            // the rest of the start screen
            float wait = 0f;
            while (!ready && wait < 10f)
            {
                wait += Time.unscaledDeltaTime;
                SetProgress(0.85f + built * 0.15f, "Almost there...");
                yield return null;
            }
            SetProgress(1f, "");
            yield return null;
            leaving = false;
            ShowPage(Page.Menu);
        }

        // ---------------------------------------------------------------- the terms

        // A line starting with # is a heading. Plain words (ASCII only) so every letter exists in the font.
        static readonly string[] TermsText =
        {
            "#BEFORE YOU PLAY",
            "Please read this. Scroll to the very bottom to continue.",
            "#1. THIS GAME IS SCARY",
            "Granny GTM is a horror game. An old woman hunts you through her house, grabs you and hits you with a bat. It has jump scares, sudden loud noises, dark rooms, blood and bear traps.",
            "If you scare easily, or are sensitive to horror, violence or loud sounds, this game may not be for you. It is not for young children. You can stop at any time by taking the headset off.",
            "#2. FLASHING LIGHTS AND EPILEPSY WARNING",
            "A small number of people can have a seizure, a blackout or other symptoms when they see flashing lights or light patterns, even if they have never had a seizure or epilepsy before. This game can have sudden changes in brightness and fast movement.",
            "If you or anyone in your family has epilepsy or has had seizures, talk to a doctor before you play. Stop right away and take the headset off if you feel dizzy, sick, confused or faint, or get twitching, cramps or any other unusual feeling.",
            "#3. VR COMFORT AND SAFETY",
            "Virtual reality can make some people dizzy or sick. Take a break of ten minutes or more every half hour, and stop if you feel unwell.",
            "You cannot see the room around you in the headset. Play in a clear space, away from stairs, furniture, pets, people and anything breakable, with your boundary on and your controller straps on. You are responsible for your own safety.",
            "The game is meant for players aged 13 and over. Younger players must play with a parent or guardian.",
            "#4. TERMS OF SERVICE",
            "Granny GTM is an unofficial fan project based on the horror game Granny, with movement like Gorilla Tag. Granny, Gorilla Tag and their characters belong to their original creators. This project is not made or endorsed by them, or by Meta.",
            "By pressing I AGREE you confirm that you have read the warnings above, that you are old enough to play (or have a parent or guardian's permission), and that you play at your own risk.",
            "The game is given to you as it is, with no promise that it will work or be free of mistakes. As far as the law allows, the people who made it are not responsible for any injury, damage or loss that comes from playing it. Please do not use it to bully or harass anyone. These terms can change, and you will be asked to agree again if they change in an important way.",
            "#5. PRIVACY POLICY",
            "The game does not ask for your email, phone number, contacts, location or any account. It has no chat, no voice, no ads and no purchases. Your choices (difficulty, height, fur colour, picture quality, your player name, extra lock, and that you agreed to these terms) are saved on your headset only.",
            "Your Meta Quest and the Unity game engine that runs this game may collect technical and usage information, such as the type of headset, how the game performs and crash reports, under their own privacy policies. We do not control that.",
            "The game does not knowingly collect anything from children under 13. If this policy changes in an important way, you will be asked to agree again.",
            "#6. ONLINE ROOMS",
            "Rooms are optional. The game only goes online if you join a room with a code (menu button, ROOM), or save a room code on the computer in the settings room. Then it connects to a free public message server: broker.hivemq.com, broker.emqx.io, test.mosquitto.org or mqtt.eclipseprojects.io. Those servers belong to other companies. They can see your internet address and when you connect, and they have their own policies.",
            "What is sent to your room, about ten times a second: your player name, your fur colour, and where your head and hands are. It is scrambled (encrypted) with a key made from the room code, and nothing else is sent: no voice, no chat, no pictures. The game does not store any of it.",
            "Anybody who knows a room code can join that room and see your name and your movements. The code is the only secret, so a short or easy code can be guessed. Share a code only with people you know, do not use a code you use anywhere else, and pick a player name that is not your real name. Nobody can remove anyone from a room: leave it yourself from the menu button, ROOM, LEAVE.",
            "#THAT IS EVERYTHING",
            "If you agree, press I AGREE to start playing. If you do not, press DECLINE and the game will close."
        };

        static readonly Color[] HeadingColours =
        {
            new Color(0.95f, 0.95f, 0.95f), new Color(0.8f, 0.8f, 0.8f), new Color(0.9f, 0.9f, 0.9f),
            new Color(0.75f, 0.75f, 0.75f), new Color(0.88f, 0.88f, 0.88f), new Color(0.82f, 0.82f, 0.82f)
        };

        class TermsLine
        {
            public TextMesh text;
            public float y;            // how far down the text the middle of the line is
            public Color colour;
            public float alpha = -1f;
            public bool shown;
        }

        const float TermsWindowHeight = 1.5f;
        const float TermsWindowWidth = 2.7f;
        const float TermsTextWidth = 2.5f;
        const float TermsWindowCentre = 0.08f;   // how far above the middle of the panel the window is
        const float TermsFade = 0.16f;          // the text fades out over this much at the top and the bottom
        const float TermsBodySize = 0.082f;     // letter size (metres) of the text and of the headings
        const float TermsHeadSize = 0.1f;

        readonly List<TermsLine> termsLines = new List<TermsLine>();
        Transform termsWindow;
        Transform scrollHandle;
        Material scrollHandleMaterial;
        GTMStageButton agreeButton;
        GTMStageButton upButton;
        GTMStageButton downButton;
        GTMLabel termsHint;
        float termsContent;
        float termsScroll;
        float termsMax;
        float handleHeight;
        bool atBottom;
        bool dragging;
        float dragStartY;
        float dragStartScroll;
        float arrowHold;

        void BuildTerms()
        {
            if (GTMSettings.TermsAccepted)
            {
                return;          // only the first time (and again if the terms change)
            }
            buildRoot = roots[(int)Page.Terms];
            Transform t = Anchor("Terms", 0f, 1.5f);
            Halo("Terms glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(5.2f, 4f), new Color(0.6f, 0.4f, 1f, 0.5f), QPanel - 10);
            Quad("Terms panel", t, Vector3.zero, new Vector2(3.3f, 2.5f),
                Panel(528, 400, 56, new Color(0.42f, 0.2f, 0.92f, 0.98f), new Color(0.13f, 0.1f, 0.5f, 0.98f), new Color(1f, 0.5f, 0.85f, 0.95f)), Color.white, QPanel, false);
            Label(t, "BEFORE YOU PLAY", new Vector3(0f, 1.04f, 0f), 0.0125f);

            float windowY = TermsWindowCentre;
            Quad("Window", t, new Vector3(0f, windowY, -0.004f), new Vector2(TermsWindowWidth + 0.1f, TermsWindowHeight + 0.08f),
                Panel(208, 112, 22, new Color(0.04f, 0.03f, 0.16f, 0.8f), new Color(0.05f, 0.04f, 0.2f, 0.8f), new Color(1f, 1f, 1f, 0.28f)), Color.white, QPanel + 5, false);
            termsWindow = new GameObject("Terms window").transform;
            termsWindow.SetParent(t, false);
            termsWindow.localPosition = new Vector3(0f, windowY, -0.012f);

            LayoutTerms();

            // a scroll bar on the right, with an arrow at each end
            float barX = 1.5f;
            Quad("Scroll track", t, new Vector3(barX, windowY, -0.006f), new Vector2(0.07f, TermsWindowHeight),
                Pill(32, 128, new Color(1f, 1f, 1f, 0.3f), new Color(1f, 1f, 1f, 0.3f), new Color(1f, 1f, 1f, 0.5f), 2), Color.white, QPanel + 6, false);
            float ratio = termsMax > 0f ? TermsWindowHeight / (TermsWindowHeight + termsMax) : 1f;
            handleHeight = Mathf.Clamp(TermsWindowHeight * ratio, 0.22f, TermsWindowHeight);
            GameObject handle = Quad("Scroll handle", t, new Vector3(barX, windowY, -0.01f), new Vector2(0.07f, handleHeight),
                Pill(32, 128, new Color(0.55f, 0.95f, 1f, 1f), new Color(0.25f, 0.6f, 1f, 1f), Color.white, 2), Color.white, QPanel + 8, false);
            scrollHandle = handle.transform;
            scrollHandleMaterial = handle.GetComponent<Renderer>().material;

            Texture2D round = GTMUI.Circle(96, Color.white, new Color(1f, 1f, 1f, 0.6f), 4);
            upButton = Arrow(t, new Vector3(barX, windowY + TermsWindowHeight * 0.5f + 0.17f, -0.012f), round, true);
            downButton = Arrow(t, new Vector3(barX, windowY - TermsWindowHeight * 0.5f - 0.17f, -0.012f), round, false);

            termsHint = Label(t, "Scroll down with a thumbstick, or drag the text.", new Vector3(0f, windowY - TermsWindowHeight * 0.5f - 0.16f, 0f), 0.0058f);

            Texture2D no = Pill(512, 104, new Color(1f, 0.45f, 0.4f, 1f), new Color(0.78f, 0.12f, 0.3f, 1f), White, 4);
            GTMStageButton decline = Button("Decline", t, new Vector3(-0.85f, -1.04f, -0.01f), new Vector2(1.0f, 0.25f), no, null, Decline, false);
            decline.hoverScale = 1.07f;
            Label(t, "DECLINE", new Vector3(-0.85f, -1.04f, 0f), 0.0082f);

            Texture2D yes = Pill(512, 104, new Color(0.62f, 1f, 0.42f, 1f), new Color(0.1f, 0.74f, 0.46f, 1f), White, 5);
            agreeButton = Button("Agree", t, new Vector3(0.5f, -1.04f, -0.01f), new Vector2(1.5f, 0.3f), yes, null, Agree, false);
            agreeButton.hoverScale = 1.06f;
            Label(t, "I AGREE", new Vector3(0.5f, -1.04f, 0f), 0.0105f);

            termsScroll = 0f;
            atBottom = termsMax <= 0.03f;
            RefreshAgree(false);
            ApplyScroll();
            termsBuilt = true;
        }

        GTMStageButton Arrow(Transform parent, Vector3 pos, Texture2D round, bool up)
        {
            GTMStageButton b = Button(up ? "Scroll up" : "Scroll down", parent, pos, new Vector2(0.2f, 0.2f), round, null,
                delegate { termsScroll += up ? -0.7f : 0.7f; }, false);
            b.tint = new Color(0.7f, 0.7f, 0.7f, 1f);
            b.hoverScale = 1.12f;
            Quad("Arrow", b.transform, new Vector3(0f, 0f, -0.001f), new Vector2(0.7f, 0.7f), Triangle(up), Color.white, QLit, false);
            return b;
        }

        Texture2D Triangle(bool up)
        {
            const int n = 64;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    float v = (y + 0.5f) / n;
                    if (!up)
                    {
                        v = 1f - v;
                    }
                    // the point is at the top (v 0.82), the flat side at the bottom (v 0.24)
                    float grow = Mathf.InverseLerp(0.82f, 0.24f, v);
                    float half = Mathf.Lerp(0f, 0.3f, grow);
                    float side = Mathf.Clamp01((half - Mathf.Abs(u - 0.5f)) * n * 0.6f);
                    float ends = Mathf.Clamp01((v - 0.24f) * n * 0.6f) * Mathf.Clamp01((0.82f - v) * n * 0.6f + 0.5f);
                    px[y * n + x] = new Color(1f, 1f, 1f, side * ends);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // the text, broken into lines that fit, and stacked one under the other
        void LayoutTerms()
        {
            float cursor = 0.05f;
            int heading = 0;
            for (int i = 0; i < TermsText.Length; i++)
            {
                bool isHeading = TermsText[i].StartsWith("#");
                string text = isHeading ? TermsText[i].Substring(1) : TermsText[i];
                float em = isHeading ? TermsHeadSize : TermsBodySize;
                int size = GTMFont.SizeFor(em, Ring);
                float character = em / (size * 0.1f);
                float pitch = em * (isHeading ? 1.42f : 1.34f);
                Color colour = isHeading ? HeadingColours[heading++ % HeadingColours.Length] : new Color(0.97f, 0.96f, 1f);
                if (isHeading)
                {
                    cursor += 0.07f;
                }
                List<string> lines = Wrap(text, size, character, TermsTextWidth);
                for (int l = 0; l < lines.Count; l++)
                {
                    TermsLine line = new TermsLine();
                    line.text = MakeLine(lines[l], size, character, colour);
                    line.y = cursor + pitch * 0.5f;
                    line.colour = colour;
                    termsLines.Add(line);
                    cursor += pitch;
                }
                cursor += isHeading ? 0.03f : 0.08f;
            }
            termsContent = cursor + 0.2f;
            termsMax = Mathf.Max(0f, termsContent - TermsWindowHeight);
        }

        TextMesh MakeLine(string text, int size, float character, Color colour)
        {
            GameObject go = new GameObject("Line");
            go.transform.SetParent(termsWindow, false);
            GTMFont.Prepare(text, size);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = GTMFont.Get();
            tm.fontSize = size;
            tm.characterSize = character;
            tm.anchor = TextAnchor.MiddleLeft;
            tm.alignment = TextAlignment.Left;
            tm.color = colour;
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GTMFont.ForQueue(QText + 40);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return tm;
        }

        static float Advance(Font font, char c, int size)
        {
            CharacterInfo info;
            if (font.GetCharacterInfo(c, out info, size, FontStyle.Normal))
            {
                return info.advance;
            }
            return size * 0.55f;
        }

        // Breaks text into lines no wider than maxWidth (metres). Each letter is measured in the font itself, plus a
        // few percent, so a line never runs out of the window.
        List<string> Wrap(string text, int size, float character, float maxWidth)
        {
            List<string> lines = new List<string>();
            Font font = GTMFont.Get();
            font.RequestCharactersInTexture(text + " ", size, FontStyle.Normal);
            float unit = character * 0.1f;          // metres in one pixel of the font
            float space = Advance(font, ' ', size) * unit;
            string[] words = text.Split(' ');
            string line = "";
            float width = 0f;
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0)
                {
                    continue;
                }
                float w = 0f;
                for (int c = 0; c < word.Length; c++)
                {
                    w += Advance(font, word[c], size) * unit;
                }
                w *= 1.07f;
                if (line.Length > 0 && width + space + w > maxWidth)
                {
                    lines.Add(line);
                    line = word;
                    width = w;
                }
                else
                {
                    if (line.Length > 0)
                    {
                        line += " ";
                        width += space;
                    }
                    line += word;
                    width += w;
                }
            }
            if (line.Length > 0)
            {
                lines.Add(line);
            }
            return lines;
        }

        // puts every line where it belongs for the current scroll; lines outside the window are switched off and
        // the ones near the edge fade
        void ApplyScroll()
        {
            float half = TermsWindowHeight * 0.5f;
            for (int i = 0; i < termsLines.Count; i++)
            {
                TermsLine l = termsLines[i];
                float wy = half - (l.y - termsScroll);
                float a = Mathf.Clamp01((half - Mathf.Abs(wy)) / TermsFade);
                bool show = a > 0.02f;
                if (show != l.shown)
                {
                    l.shown = show;
                    l.text.gameObject.SetActive(show);
                }
                if (show)
                {
                    l.text.transform.localPosition = new Vector3(-TermsTextWidth * 0.5f, wy, 0f);
                    if (Mathf.Abs(a - l.alpha) > 0.01f)
                    {
                        l.alpha = a;
                        Color c = l.colour;
                        c.a = a;
                        l.text.color = c;
                    }
                }
            }
            if (scrollHandle != null)
            {
                float fraction = termsMax > 0f ? Mathf.Clamp01(termsScroll / termsMax) : 1f;
                float travel = TermsWindowHeight - handleHeight;
                Vector3 p = scrollHandle.localPosition;
                p.y = TermsWindowCentre + half - handleHeight * 0.5f - fraction * travel;
                scrollHandle.localPosition = p;
            }
        }

        // where a ray meets the text window, in the window's own units (metres up and across from its middle)
        bool WindowPoint(Ray ray, out Vector2 local)
        {
            local = Vector2.zero;
            if (termsWindow == null)
            {
                return false;
            }
            Plane plane = new Plane(termsWindow.forward, termsWindow.position);
            float enter;
            if (!plane.Raycast(ray, out enter))
            {
                return false;
            }
            Vector3 p = termsWindow.InverseTransformPoint(ray.GetPoint(enter));
            local = new Vector2(p.x, p.y);
            return true;
        }

        void TickTerms(Ray ray, bool haveRay)
        {
            if (termsWindow == null)
            {
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // a thumbstick pushed down reads further down the text
            float stick = 0f;
            if (GTMInput.VRActive)
            {
                float r = GTMInput.StickAxis(true).y;
                float l = GTMInput.StickAxis(false).y;
                stick = Mathf.Abs(r) > Mathf.Abs(l) ? r : l;
                if (Mathf.Abs(stick) < 0.2f)
                {
                    stick = 0f;
                }
            }
            termsScroll -= stick * 1.8f * dt;
            termsScroll -= Input.mouseScrollDelta.y * 0.5f;

            bool held = haveRay && PointerHeld();

            // an arrow held down keeps scrolling
            bool onUp = hover != null && hover == upButton;
            bool onDown = hover != null && hover == downButton;
            if (held && (onUp || onDown))
            {
                arrowHold += dt;
                if (arrowHold > 0.3f)
                {
                    termsScroll += (onDown ? 1f : -1f) * 1.4f * dt;
                }
            }
            else
            {
                arrowHold = 0f;
            }

            // grab the text and drag it
            Vector2 at;
            bool onWindow = haveRay && WindowPoint(ray, out at) && Mathf.Abs(at.x) <= TermsWindowWidth * 0.5f && Mathf.Abs(at.y) <= TermsWindowHeight * 0.5f;
            if (!held)
            {
                dragging = false;
            }
            else if (!dragging && onWindow && hover == null)
            {
                Vector2 start;
                WindowPoint(ray, out start);
                dragging = true;
                dragStartY = start.y;
                dragStartScroll = termsScroll;
            }
            if (dragging && held)
            {
                Vector2 now;
                if (WindowPoint(ray, out now))
                {
                    termsScroll = dragStartScroll + (now.y - dragStartY);
                }
            }

            termsScroll = Mathf.Clamp(termsScroll, 0f, termsMax);
            bool bottom = termsScroll >= termsMax - 0.03f;
            if (bottom != atBottom)
            {
                atBottom = bottom;
                RefreshAgree(true);
            }
            ApplyScroll();
        }

        // I AGREE only lights up when the end of the text has been reached
        void RefreshAgree(bool announce)
        {
            if (agreeButton != null)
            {
                agreeButton.tint = atBottom ? Color.white : new Color(0.4f, 0.4f, 0.4f, 1f);
                agreeButton.idle = atBottom ? 0.02f : 0f;
            }
            if (termsHint != null)
            {
                termsHint.Text = atBottom ? "You reached the end. Press I AGREE to play." : "Scroll down with a thumbstick, or drag the text.";
            }
            if (scrollHandleMaterial != null)
            {
                scrollHandleMaterial.color = atBottom ? new Color(0.78f, 0.78f, 0.78f, 1f) : Color.white;
            }
            if (announce && atBottom && pointedWithHand)
            {
                GTMInput.Buzz(pointRight, 0.5f, 0.1f);
            }
        }

        void Agree()
        {
            if (!atBottom)
            {
                if (termsHint != null)
                {
                    termsHint.Text = "Scroll all the way down first.";
                }
                return;
            }
            GTMSettings.AcceptTerms();
            ShowPage(Page.Menu);
        }

        void Decline()
        {
            if (termsHint != null)
            {
                termsHint.Text = "Closing the game...";
            }
            Application.Quit();
        }
    }
}
