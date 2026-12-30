using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GTM
{
    // Grandpa with his shotgun.
    //
    // He walks the house on the nav mesh. When he sees you he comes closer, stops, raises the gun and a red line
    // points at you for a moment. The line locks on a little before he fires, so a quick move after that makes
    // him miss. The shot is a slow blast you can see coming (see GTMShell): it hurts if it reaches you and it can
    // be swung away with whatever you are holding.
    //
    // He has no health. Nothing in the game, a parried shot included, can hurt him.
    public class GTMGrandpa : MonoBehaviour
    {
        enum State { Wander, Chase, Aim, Reload, Done }

        const string ModelPath = "GTM/Grandpa/Grandpa";
        const float Height = 1.7f;

        const float WalkSpeed = 1.4f;
        const float ChaseSpeed = 2.6f;
        const float SightRange = 26f;
        const float HearRange = 7f;          // closer than this he notices you whatever you face
        const float StopAt = 9f;             // he stops walking at this distance to take the shot
        const float AimTime = 1.4f;          // from raising the gun to the shot
        const float LockTime = 0.4f;         // the aim stops following you this long before the shot
        const float ReloadTime = 2.6f;
        const float LoseTime = 7f;

        State state = State.Wander;
        NavMeshAgent agent;
        Animation anim;
        Transform model;
        Transform muzzle;
        LineRenderer laser;
        Light flash;
        AudioSource voice;
        EnemyAIGranny granny;

        Vector3 lastSeen;
        bool haveSeen;
        float lastSawAt = -100f;
        float stateStart;
        float pauseUntil;
        float nextLook;
        float nextRepath;
        float lostAimAt = -1f;
        Vector3 lockedAim;
        bool locked;
        string playing = "";

        readonly Dictionary<string, AnimationState> clips = new Dictionary<string, AnimationState>();

        public void Setup(EnemyAIGranny grannyOrNull)
        {
            granny = grannyOrNull;

            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = Height;
            agent.speed = WalkSpeed;
            agent.acceleration = 8f;
            agent.angularSpeed = 240f;
            agent.stoppingDistance = 0.2f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.minDistance = 3f;
            voice.maxDistance = 45f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.playOnAwake = false;

            BuildModel();
            BuildLaser();
            Enter(State.Wander);
        }

        // ------------------------------------------------------------ the model

        void BuildModel()
        {
            GameObject prefab = Resources.Load<GameObject>(ModelPath);
            if (prefab == null)
            {
                Debug.LogError("GTM: Grandpa's model is missing from Resources/" + ModelPath);
                return;
            }
            GameObject go = Instantiate(prefab);
            go.name = "Grandpa Model";
            model = go.transform;
            model.SetParent(transform, false);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;

            // the model is only looked at: nothing on it blocks the player or the game's rays
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }

            Material body = Skin("body");
            Material eyes = Skin("eyes");
            Material gun = Skin("shotgun");
            Material hat = Skin("hat");
            Material glasses = Skin("glasses");
            Material cane = Skin("cane");

            Renderer bodyView = null;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "GrandpaBlind")
                {
                    r.gameObject.SetActive(false);   // the blind version of the same body
                    continue;
                }
                if (n.StartsWith("Shotgun"))
                {
                    r.sharedMaterial = gun;
                }
                else if (n.Contains("RedEyes"))
                {
                    r.sharedMaterial = eyes;
                }
                else if (n.Contains("Hat"))
                {
                    r.sharedMaterial = hat;
                }
                else if (n.Contains("Glasses"))
                {
                    r.sharedMaterial = glasses;
                }
                else if (n.StartsWith("K") && n.EndsWith("pp"))
                {
                    r.sharedMaterial = cane;
                    r.gameObject.SetActive(false);   // his hands are on the gun
                    continue;
                }
                else
                {
                    r.sharedMaterial = body;
                    bodyView = r;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // however the file was scaled, make him as tall as an old man: Granny is 1.75 m
            if (bodyView != null)
            {
                float h = bodyView.bounds.size.y;
                if (h > 0.01f)
                {
                    model.localScale = Vector3.one * (Height / h);
                    // stand on the floor
                    float low = bodyView.bounds.min.y - transform.position.y;
                    model.localPosition = new Vector3(0f, -low, 0f);
                }
            }

            muzzle = FindDeep(model, "ShootPointGP");

            anim = go.GetComponent<Animation>();
            if (anim == null)
            {
                Debug.LogWarning("GTM: Grandpa has no animation clips (is the model set to legacy animation?)");
                return;
            }
            List<string> names = new List<string>();
            foreach (AnimationState s in anim)
            {
                clips[s.name] = s;
                names.Add(s.name);
            }
            Debug.Log("GTM: Grandpa clips: " + string.Join(", ", names.ToArray()));
            SetLoop("idle", true);
            SetLoop("walk", true);
            SetLoop("search", true);
            SetLoop("shootGun", false);
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
        }

        static Material Skin(string texture)
        {
            Shader s = Shader.Find("GTM/Grandpa");
            if (s == null)
            {
                s = Shader.Find("Sprites/Default");
            }
            Material m = new Material(s);
            m.mainTexture = Resources.Load<Texture2D>("GTM/Grandpa/" + texture);
            return m;
        }

        static Transform FindDeep(Transform from, string name)
        {
            if (from.name == name)
            {
                return from;
            }
            for (int i = 0; i < from.childCount; i++)
            {
                Transform t = FindDeep(from.GetChild(i), name);
                if (t != null)
                {
                    return t;
                }
            }
            return null;
        }

        void BuildLaser()
        {
            GameObject line = new GameObject("Grandpa Aim");
            line.transform.SetParent(transform, false);
            laser = line.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.useWorldSpace = true;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.sharedMaterial = GTMUI.Flat(null, Color.white, 3000);
            laser.enabled = false;

            GameObject lamp = new GameObject("Grandpa Flash");
            lamp.transform.SetParent(transform, false);
            flash = lamp.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.7f, 0.35f);
            flash.range = 9f;
            flash.intensity = 4f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
        }

        void SetLoop(string clip, bool loop)
        {
            AnimationState s;
            if (clips.TryGetValue(clip, out s))
            {
                s.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            }
        }

        void Play(string clip, float seconds)
        {
            if (anim == null)
            {
                return;
            }
            AnimationState s;
            if (!clips.TryGetValue(clip, out s))
            {
                return;
            }
            // a clip can be stretched to take a chosen time
            s.speed = seconds > 0f && s.length > 0.01f ? s.length / seconds : 1f;
            if (playing != clip || !anim.IsPlaying(clip))
            {
                anim.CrossFade(clip, 0.2f);
                playing = clip;
                if (s.wrapMode == WrapMode.Once)
                {
                    s.time = 0f;
                }
            }
        }

        // ------------------------------------------------------------ what he does

        void Enter(State next)
        {
            state = next;
            stateStart = Time.time;
            locked = false;
            lostAimAt = -1f;
            laser.enabled = false;

            switch (next)
            {
                case State.Wander:
                    agent.isStopped = false;
                    agent.speed = WalkSpeed;
                    pauseUntil = Time.time + Random.Range(1f, 3f);
                    agent.ResetPath();
                    Play("search", 0f);
                    break;
                case State.Chase:
                    agent.isStopped = false;
                    agent.speed = ChaseSpeed;
                    nextRepath = 0f;
                    break;
                case State.Aim:
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                    Play("shootGun", AimTime + 0.3f);
                    Sounds.Play(voice, Sounds.Click);
                    break;
                case State.Reload:
                    agent.isStopped = true;
                    Play("idle", 0f);
                    break;
                case State.Done:
                    agent.isStopped = true;
                    Play("idle", 0f);
                    break;
            }
        }

        void Update()
        {
            if (agent == null || !agent.isOnNavMesh)
            {
                return;
            }
            GTMRig rig = GTMRig.Current;
            bool inGame = rig != null && rig.Playing;
            if (state == State.Done)
            {
                return;
            }
            if (!inGame)
            {
                // a cut scene, or the player is somewhere the game has taken over: he waits
                if (state == State.Aim)
                {
                    Enter(State.Chase);
                }
                agent.isStopped = true;
                return;
            }

            Vector3 head = rig.HeadPosition;
            bool sees = Time.time >= nextLook;
            bool visible = false;
            if (sees)
            {
                nextLook = Time.time + 0.12f;
                visible = CanSee(rig, head);
                if (visible)
                {
                    lastSeen = head;
                    haveSeen = true;
                    lastSawAt = Time.time;
                }
            }
            bool seenNow = Time.time - lastSawAt < 0.3f;

            switch (state)
            {
                case State.Wander: Wander(seenNow); break;
                case State.Chase: Chase(head, seenNow); break;
                case State.Aim: Aim(head, seenNow); break;
                case State.Reload: Reload(seenNow); break;
            }
            Walking();
        }

        void Wander(bool seenNow)
        {
            if (seenNow)
            {
                Enter(State.Chase);
                return;
            }
            if (Time.time < pauseUntil)
            {
                return;
            }
            if (!agent.hasPath || agent.remainingDistance < 0.6f)
            {
                if (agent.hasPath && Time.time >= pauseUntil)
                {
                    // got there: stand and look around for a while
                    pauseUntil = Time.time + Random.Range(2f, 5f);
                    agent.ResetPath();
                    Play(Random.value < 0.5f ? "search" : "idle", 0f);
                    return;
                }
                Vector3 target;
                if (RandomPlace(out target))
                {
                    agent.SetDestination(target);
                    Play("walk", 0f);
                }
                else
                {
                    pauseUntil = Time.time + 2f;
                }
            }
        }

        void Chase(Vector3 head, bool seenNow)
        {
            Vector3 flat = head - transform.position;
            flat.y = 0f;
            float distance = flat.magnitude;

            if (seenNow && distance <= StopAt && Time.time - stateStart > 0.3f)
            {
                Enter(State.Aim);
                return;
            }
            if (Time.time >= nextRepath)
            {
                nextRepath = Time.time + 0.3f;
                agent.SetDestination(seenNow ? head : lastSeen);
            }
            if (!seenNow && Time.time - lastSawAt > LoseTime)
            {
                Enter(State.Wander);
            }
        }

        void Aim(Vector3 head, bool seenNow)
        {
            float t = Time.time - stateStart;
            Vector3 chest = head + Vector3.down * 0.3f;

            // turn to face you
            Vector3 flat = head - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(flat);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 400f * Time.deltaTime);
            }

            if (!seenNow)
            {
                if (lostAimAt < 0f)
                {
                    lostAimAt = Time.time;
                }
                else if (Time.time - lostAimAt > 0.5f)
                {
                    // you got out of sight
                    Enter(State.Chase);
                    return;
                }
            }
            else
            {
                lostAimAt = -1f;
            }

            Vector3 from = MuzzlePoint();
            if (t < AimTime - LockTime)
            {
                lockedAim = chest;
            }
            else if (!locked)
            {
                locked = true;
                Sounds.Play(voice, Sounds.Click);
            }

            // the line: thin and red while he follows you, thick and bright when it has locked
            laser.enabled = t > 0.35f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 30f);
            Color c = locked ? new Color(1f, 0.95f, 0.8f, 0.95f) : new Color(1f, 0.1f, 0.05f, 0.35f + 0.3f * pulse);
            laser.startColor = c;
            laser.endColor = c;
            laser.startWidth = locked ? 0.016f : 0.007f;
            laser.endWidth = laser.startWidth;
            laser.SetPosition(0, from);
            laser.SetPosition(1, lockedAim);

            if (t >= AimTime)
            {
                Fire(from);
                Enter(State.Reload);
            }
        }

        void Fire(Vector3 from)
        {
            Vector3 dir = (lockedAim - from).normalized;
            GTMShell.Fire(this, from, dir);
            Sounds.Play(voice, Sounds.Boom);
            StartCoroutine(Flash(from));
        }

        System.Collections.IEnumerator Flash(Vector3 at)
        {
            flash.transform.position = at;
            flash.enabled = true;
            yield return new WaitForSeconds(0.07f);
            flash.enabled = false;
        }

        void Reload(bool seenNow)
        {
            if (Time.time - stateStart > ReloadTime)
            {
                Enter(seenNow || Time.time - lastSawAt < LoseTime ? State.Chase : State.Wander);
            }
        }

        // the walk clip only runs while he really moves
        void Walking()
        {
            if (state == State.Aim || state == State.Reload || anim == null)
            {
                return;
            }
            float speed = agent.velocity.magnitude;
            if (speed > 0.15f)
            {
                Play("walk", 0f);
                AnimationState s;
                if (clips.TryGetValue("walk", out s))
                {
                    s.speed = Mathf.Clamp(speed / 1.4f, 0.6f, 1.9f);
                }
            }
            else if (state == State.Chase)
            {
                Play("idle", 0f);
            }
        }

        // ------------------------------------------------------------ senses

        bool CanSee(GTMRig rig, Vector3 head)
        {
            if (Hiding())
            {
                return false;
            }
            Vector3 eye = transform.position + Vector3.up * 1.55f;
            Vector3 to = head - eye;
            float distance = to.magnitude;
            if (distance > SightRange)
            {
                return false;
            }
            if (distance > HearRange)
            {
                // outside the cone he is facing he does not notice you
                Vector3 flat = to;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > 75f)
                {
                    return false;
                }
            }
            RaycastHit[] hits = Physics.RaycastAll(eye, to / distance, distance, ~((1 << 2) | (1 << 3)), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].collider.transform;
                if (t.IsChildOf(transform) || (rig.PlayerRoot != null && t.IsChildOf(rig.PlayerRoot)))
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        // the game's own hiding places (bed, coffin, car) hide you from him too
        bool Hiding()
        {
            if (granny == null)
            {
                return false;
            }
            return granny.playerHiding || granny.hidingUnderBed1 || granny.hidingUnderBed2 || granny.hidingUnderBed3
                || granny.hidingInCoffin4 || granny.hidingInCoffinBY || granny.hidingInCar || granny.playerInHole;
        }

        bool RandomPlace(out Vector3 target)
        {
            NavMeshHit hit;
            for (int i = 0; i < 12; i++)
            {
                Vector3 around = transform.position + Random.insideUnitSphere * 22f;
                if (NavMesh.SamplePosition(around, out hit, 3f, NavMesh.AllAreas))
                {
                    target = hit.position;
                    return true;
                }
            }
            target = transform.position;
            return false;
        }

        Vector3 MuzzlePoint()
        {
            if (muzzle != null)
            {
                return muzzle.position;
            }
            return transform.position + Vector3.up * 1.3f + transform.forward * 0.6f;
        }

        // ------------------------------------------------------------ the player is hit

        public void PlayerShot()
        {
            Enter(State.Done);
            GTMDeath.Begin();
        }
    }
}
