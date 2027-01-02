using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GTM
{
    public enum Btn
    {
        RTrigger, LTrigger, RGrip, LGrip, A, B, X, Y, RStick, LStick, Menu, StickUp, StickDown
    }

    // Everything that talks to the headset and the controllers goes through here.
    // Unity 2020 dropped the old InputTracking calls, so poses and buttons come from InputDevices.
    public static class GTMInput
    {
        // shown on the start screen so it is obvious which build is running
        public const string Version = "0.9";

        const int ButtonCount = 13;
        static readonly bool[] now = new bool[ButtonCount];
        static readonly bool[] before = new bool[ButtonCount];
        static int sampledFrame = -1;

        static InputDevice headDevice;
        static InputDevice leftDevice;
        static InputDevice rightDevice;
        static float nextHead, nextLeft, nextRight;

        static readonly List<XRInputSubsystem> inputSystems = new List<XRInputSubsystem>();
        static readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        static float nextOriginCheck;
        static int originTries;
        static float originLift;

        // ------------------------------------------------------------ state

        public static bool VRActive
        {
            get
            {
                if (XRSettings.isDeviceActive)
                {
                    return true;
                }
                SubsystemManager.GetInstances(displays);
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i].running)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public static bool HeadTracked
        {
            get { return Get(ref headDevice, ref nextHead, XRNode.Head).isValid; }
        }

        public static bool HandTracked(bool right)
        {
            Vector3 p;
            Quaternion r;
            return HandPose(right, out p, out r);
        }

        public static string Describe()
        {
            string text = "v" + Version + "   VR " + (VRActive ? "on" : "OFF");
            if (VRActive)
            {
                text += "   head " + (HeadTracked ? "ok" : "none");
                text += "   left hand " + (HandTracked(false) ? "ok" : "none");
                text += "   right hand " + (HandTracked(true) ? "ok" : "none");
            }
            return text;
        }

        // ------------------------------------------------------------ poses (tracking space)

        static InputDevice Get(ref InputDevice cache, ref float nextTry, XRNode node)
        {
            if (!cache.isValid)
            {
                float t = Time.realtimeSinceStartup;
                if (t >= nextTry)
                {
                    cache = InputDevices.GetDeviceAtXRNode(node);
                    nextTry = t + 0.25f;
                }
            }
            return cache;
        }

        // Ask for a floor based origin once; if the device cannot do it, lift everything to eye height
        // so the head does not end up on the ground.
        static void CheckOrigin()
        {
            float t = Time.realtimeSinceStartup;
            if (t < nextOriginCheck)
            {
                return;
            }
            nextOriginCheck = t + 1f;
            SubsystemManager.GetInstances(inputSystems);
            bool floor = false;
            bool any = false;
            for (int i = 0; i < inputSystems.Count; i++)
            {
                XRInputSubsystem s = inputSystems[i];
                if (!s.running)
                {
                    continue;
                }
                any = true;
                if ((s.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) == 0 && originTries < 6)
                {
                    originTries++;
                    s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                }
                if ((s.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) != 0)
                {
                    floor = true;
                }
            }
            if (any)
            {
                originLift = floor ? 0f : 1.6f;
            }
        }

        public static bool HeadPose(out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            InputDevice d = Get(ref headDevice, ref nextHead, XRNode.Head);
            if (!d.isValid)
            {
                return false;
            }
            CheckOrigin();
            bool ok = d.TryGetFeatureValue(CommonUsages.devicePosition, out pos) && d.TryGetFeatureValue(CommonUsages.deviceRotation, out rot);
            if (!ok)
            {
                ok = d.TryGetFeatureValue(CommonUsages.centerEyePosition, out pos) && d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rot);
            }
            if (!ok)
            {
                return false;
            }
            pos.y += originLift;
            return true;
        }

        public static bool HandPose(bool right, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            InputDevice d = right
                ? Get(ref rightDevice, ref nextRight, XRNode.RightHand)
                : Get(ref leftDevice, ref nextLeft, XRNode.LeftHand);
            if (!d.isValid)
            {
                return false;
            }
            bool tracked;
            if (d.TryGetFeatureValue(CommonUsages.isTracked, out tracked) && !tracked)
            {
                return false;
            }
            if (!d.TryGetFeatureValue(CommonUsages.devicePosition, out pos) || !d.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
            {
                return false;
            }
            pos.y += originLift;
            return true;
        }

        // Tells the engine not to move this camera to the headset by itself. Cameras that sit inside a moving
        // tracking space are placed by our own code instead (the same way the XR toolkits do it), so the
        // result does not depend on how the engine would combine the headset pose with the parent.
        public static void DriveExternally(Camera camera)
        {
            if (camera != null && VRActive)
            {
                XRDevice.DisableAutoXRCameraTracking(camera, true);
            }
        }

        // copies the head pose onto a camera that sits inside the tracking space
        public static bool ApplyHead(Transform camera)
        {
            Vector3 p;
            Quaternion r;
            if (!HeadPose(out p, out r))
            {
                return false;
            }
            camera.localPosition = p;
            camera.localRotation = r;
            return true;
        }

        public static void Buzz(bool right, float amplitude, float seconds)
        {
            InputDevice d = right ? rightDevice : leftDevice;
            if (!d.isValid)
            {
                return;
            }
            HapticCapabilities caps;
            if (d.TryGetHapticCapabilities(out caps) && caps.supportsImpulse)
            {
                d.SendHapticImpulse(0u, amplitude, seconds);
            }
        }

        // ------------------------------------------------------------ buttons

        static bool Analog(InputDevice d, InputFeatureUsage<float> usage, bool wasDown)
        {
            float v;
            if (!d.isValid || !d.TryGetFeatureValue(usage, out v))
            {
                return false;
            }
            return wasDown ? v > 0.35f : v > 0.6f;
        }

        static bool Digital(InputDevice d, InputFeatureUsage<bool> usage)
        {
            bool v;
            return d.isValid && d.TryGetFeatureValue(usage, out v) && v;
        }

        static float StickY(InputDevice d)
        {
            Vector2 v;
            if (d.isValid && d.TryGetFeatureValue(CommonUsages.primary2DAxis, out v))
            {
                return v.y;
            }
            return 0f;
        }

        // how far one hand's thumbstick is pushed (x right, y up), for the screens that scroll
        public static Vector2 StickAxis(bool right)
        {
            InputDevice d = right ? Get(ref rightDevice, ref nextRight, XRNode.RightHand) : Get(ref leftDevice, ref nextLeft, XRNode.LeftHand);
            Vector2 v;
            if (d.isValid && d.TryGetFeatureValue(CommonUsages.primary2DAxis, out v))
            {
                return v;
            }
            return Vector2.zero;
        }

        static void Sample()
        {
            if (sampledFrame == Time.frameCount)
            {
                return;
            }
            sampledFrame = Time.frameCount;
            Array.Copy(now, before, ButtonCount);

            InputDevice r = Get(ref rightDevice, ref nextRight, XRNode.RightHand);
            InputDevice l = Get(ref leftDevice, ref nextLeft, XRNode.LeftHand);
            now[(int)Btn.RTrigger] = Analog(r, CommonUsages.trigger, before[(int)Btn.RTrigger]);
            now[(int)Btn.LTrigger] = Analog(l, CommonUsages.trigger, before[(int)Btn.LTrigger]);
            now[(int)Btn.RGrip] = Analog(r, CommonUsages.grip, before[(int)Btn.RGrip]);
            now[(int)Btn.LGrip] = Analog(l, CommonUsages.grip, before[(int)Btn.LGrip]);
            now[(int)Btn.A] = Digital(r, CommonUsages.primaryButton);
            now[(int)Btn.B] = Digital(r, CommonUsages.secondaryButton);
            now[(int)Btn.X] = Digital(l, CommonUsages.primaryButton);
            now[(int)Btn.Y] = Digital(l, CommonUsages.secondaryButton);
            now[(int)Btn.RStick] = Digital(r, CommonUsages.primary2DAxisClick);
            now[(int)Btn.LStick] = Digital(l, CommonUsages.primary2DAxisClick);
            now[(int)Btn.Menu] = Digital(l, CommonUsages.menuButton);

            // the game ignores the buttons again once every one of them has been let go (see Swallow)
            if (swallowing && !now[(int)Btn.RTrigger] && !now[(int)Btn.LTrigger] && !now[(int)Btn.RGrip] && !now[(int)Btn.LGrip]
                && !now[(int)Btn.A] && !now[(int)Btn.B] && !now[(int)Btn.X] && !now[(int)Btn.Y] && !now[(int)Btn.Menu])
            {
                swallowing = false;
            }

            // either thumbstick pushed forward or back, used for the car
            float ry = StickY(r);
            float ly = StickY(l);
            float up = Mathf.Max(ry, ly);
            float down = Mathf.Min(ry, ly);
            now[(int)Btn.StickUp] = before[(int)Btn.StickUp] ? up > 0.4f : up > 0.7f;
            now[(int)Btn.StickDown] = before[(int)Btn.StickDown] ? down < -0.4f : down < -0.7f;
        }

        public static bool Held(Btn b)
        {
            Sample();
            return now[(int)b];
        }

        public static bool Pressed(Btn b)
        {
            Sample();
            return now[(int)b] && !before[(int)b];
        }

        public static bool Released(Btn b)
        {
            Sample();
            return !now[(int)b] && before[(int)b];
        }

        // ------------------------------------------------------------ the fingers

        // How closed each part of one hand is, 0 (open) to 1 (closed). The trigger bends the index finger, the grip
        // bends the other three, and the thumb goes to a different place for each face button: A and X press it
        // down across the palm, B and Y fold it over the fingers, the stick click tucks it in the far side. A thumb
        // that only rests on a button, or on the stick, moves a little.
        public struct Fingers
        {
            public float swing;    // the thumb across the palm
            public float fold;     // the thumb over the fingers
            public float index;
            public float other;
        }

        static int fingersFrame = -1;
        static Fingers leftFingers;
        static Fingers rightFingers;

        public static Fingers FingersOf(bool right)
        {
            if (fingersFrame != Time.frameCount)
            {
                fingersFrame = Time.frameCount;
                leftFingers = ReadFingers(Get(ref leftDevice, ref nextLeft, XRNode.LeftHand));
                rightFingers = ReadFingers(Get(ref rightDevice, ref nextRight, XRNode.RightHand));
            }
            return right ? rightFingers : leftFingers;
        }

        static Fingers ReadFingers(InputDevice d)
        {
            Fingers f = new Fingers();
            if (!d.isValid)
            {
                return f;
            }
            float v;
            if (d.TryGetFeatureValue(CommonUsages.trigger, out v))
            {
                f.index = Mathf.Clamp01(v);
            }
            if (d.TryGetFeatureValue(CommonUsages.grip, out v))
            {
                f.other = Mathf.Clamp01(v);
            }

            if (Digital(d, CommonUsages.primaryButton))                  // A, X
            {
                f.swing = Mathf.Max(f.swing, 0.9f);
                f.fold = Mathf.Max(f.fold, 0.1f);
            }
            if (Digital(d, CommonUsages.secondaryButton))                // B, Y
            {
                f.swing = Mathf.Max(f.swing, 0.5f);
                f.fold = Mathf.Max(f.fold, 1f);
            }
            if (Digital(d, CommonUsages.primary2DAxisClick))             // the stick pushed in
            {
                f.swing = Mathf.Max(f.swing, 1f);
                f.fold = Mathf.Max(f.fold, 0.6f);
            }
            if (f.swing <= 0f && f.fold <= 0f)
            {
                // nothing pressed: a thumb on a button or the stick moves a little
                if (Digital(d, CommonUsages.primaryTouch))
                {
                    f.swing = 0.45f;
                    f.fold = 0.05f;
                }
                else if (Digital(d, CommonUsages.secondaryTouch))
                {
                    f.swing = 0.3f;
                    f.fold = 0.45f;
                }
                else if (Digital(d, CommonUsages.primary2DAxisTouch))
                {
                    Vector2 stick;
                    float push = d.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick) ? Mathf.Clamp01(stick.magnitude) : 0f;
                    f.swing = 0.4f + 0.2f * push;
                    f.fold = 0.25f;
                }
            }
            return f;
        }

        static int dropFrame = -1;

        // lets go of whatever the hand holds this frame, as if the drop button had been pressed
        public static void RequestDrop()
        {
            dropFrame = Time.frameCount;
        }

        // any "select" input, used by the start screen and the hand panel: the trigger, the grip or the top button
        public static bool SelectPressed(bool right)
        {
            return Pressed(right ? Btn.RTrigger : Btn.LTrigger) || Pressed(right ? Btn.RGrip : Btn.LGrip)
                || Pressed(right ? Btn.A : Btn.X);
        }

        // the same, for as long as it stays down (dragging the scroll bar of the terms)
        public static bool SelectHeld(bool right)
        {
            return Held(right ? Btn.RTrigger : Btn.LTrigger) || Held(right ? Btn.RGrip : Btn.LGrip);
        }

        // ------------------------------------------------------------ what the grip is for
        // The grip is the button for everything you do with your hand: pick up, open, fix, start, press, hide.
        // The game decides what a "use" is from what the hand points at. The trouble is a squeeze that has no use in
        // it, next to a bed: that is when it hides you. GTMInteract looks at what the game is offering (the rings that
        // show when the hand points at something usable, the prompts of the fuel, the well, the plank and the
        // trap, the start and drive buttons of the car) and says so here every frame.

        // nothing is offered to the hand: a squeeze hides you (or lets you out again), or presses a button in the air
        public static bool NothingToUse = true;

        // the car has its engine on and waits for forward or reverse: the squeeze drives
        public static bool CarCanDrive;

        static bool Gripped(int mode)
        {
            return Test(mode, Btn.RGrip) || Test(mode, Btn.LGrip);
        }

        // ------------------------------------------------------------ the old game reads keys and the mouse;
        // these let the controllers stand in for them.

        const int Down = 0;
        const int Hold = 1;
        const int Up = 2;

        static bool Test(int mode, Btn b)
        {
            if (mode == Down)
            {
                return Pressed(b);
            }
            if (mode == Up)
            {
                return Released(b);
            }
            return Held(b);
        }

        static bool swallowing;

        // True while the start screen or the pause screen is up, and until the buttons are let go after it closes:
        // clicking RESUME with A must not also "use" whatever the hand happens to point at in the house.
        public static bool Suppressed
        {
            get { return swallowing || GTMCharacterStage.IsOpen || GTMHandPanel.IsShown; }
        }

        // a click on a screen is about to close it: the game does not get that press
        public static void Swallow()
        {
            swallowing = true;
        }

        static bool Mapped(KeyCode key, int mode)
        {
            if (!VRActive || Suppressed)
            {
                return false;
            }
            switch (key)
            {
                // Grip is "use": pick up, open, fix, start the car. The game decides what that means from what the
                // hand is pointing at, so both of its use keys sit on the grips (and A).
                case KeyCode.E:
                case KeyCode.F:
                    return Gripped(mode) || Test(mode, Btn.A);
                // Hiding, sleeping and getting in the car (or out of it) is X or Y, and the grip too when it has
                // nothing else to do: a squeeze that points at something usable uses it and does not hide you.
                case KeyCode.R:
                    return Test(mode, Btn.X) || Test(mode, Btn.Y) || (NothingToUse && Gripped(mode));
                case KeyCode.Space:      // drop what is in the hand (letting go of the grip does it by itself)
                    return Test(mode, Btn.B) || (mode == Down && dropFrame == Time.frameCount);
                case KeyCode.W:          // car forward: the stick, or the grip once the engine runs
                    return Test(mode, Btn.StickUp) || (CarCanDrive && Gripped(mode));
                case KeyCode.S:          // car reverse
                    return Test(mode, Btn.StickDown) || (CarCanDrive && Gripped(mode));
                case KeyCode.Escape:     // skip the intro
                    return Test(mode, Btn.Menu);
                case KeyCode.C:
                    return Test(mode, Btn.LStick);
                default:
                    return false;
            }
        }

        public static bool KeyDown(KeyCode key)
        {
            return Input.GetKeyDown(key) || Mapped(key, Down);
        }

        public static bool Key(KeyCode key)
        {
            return Input.GetKey(key) || Mapped(key, Hold);
        }

        public static bool KeyUp(KeyCode key)
        {
            return Input.GetKeyUp(key) || Mapped(key, Up);
        }

        public static bool MouseDown(int button)
        {
            return Input.GetMouseButtonDown(button) || (button == 0 && VRActive && !Suppressed && (Pressed(Btn.RTrigger) || Pressed(Btn.LTrigger)));
        }
    }
}
