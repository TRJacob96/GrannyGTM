using UnityEngine;

namespace GTM
{
    // One blast from Grandpa's shotgun, flying as a bright cluster you can watch coming.
    //
    // It is slow enough to see (16 m/s) and it is thrown away by whatever you are holding when you swing it into
    // the blast while it passes. That is the parry: the item must be in the blast (half a metre around it) and the
    // hand must be moving fast enough at that moment, so holding something up does nothing and swinging too early
    // or too late misses. A parried blast breaks into sparks that fall to the floor. It is not sent back and it
    // cannot hurt him: Grandpa has no health to lose.
    public class GTMShell : MonoBehaviour
    {
        public const float Speed = 16f;
        const float ParryRadius = 0.5f;      // around the held item
        const float SwingSpeed = 1.1f;       // the hand must be moving at least this fast, metres per second
        const float SwingGrace = 0.12f;      // a swing still counts this long after the hand slows down
        const float HeadRadius = 0.24f;
        const float BodyRadius = 0.3f;
        const float BodyDrop = 0.45f;        // the body is hit this far under the head
        const float Life = 3.5f;

        GTMGrandpa owner;
        Vector3 direction;
        float born;
        float swingUntil;
        Transform[] pellets;

        public static GTMShell Fire(GTMGrandpa owner, Vector3 from, Vector3 direction)
        {
            GameObject go = new GameObject("Grandpa Shot");
            go.transform.position = from;
            GTMShell s = go.AddComponent<GTMShell>();
            s.owner = owner;
            s.direction = direction.normalized;
            s.born = Time.time;
            s.Dress();
            return s;
        }

        // a hot core with a few pellets around it, and a short streak behind
        void Dress()
        {
            Material hot = GTMUI.Flat(GTMUI.Glow(32, new Color(1f, 0.75f, 0.3f, 1f)), new Color(1f, 0.85f, 0.5f, 1f), 3100);
            Material core = GTMUI.Flat(GTMUI.Circle(32, Color.white, Color.white, 0), new Color(1f, 0.95f, 0.8f, 1f), 3101);

            pellets = new Transform[7];
            for (int i = 0; i < pellets.Length; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(transform, false);
                Vector2 around = i == 0 ? Vector2.zero : Random.insideUnitCircle.normalized * 0.16f;
                q.transform.localPosition = new Vector3(around.x, around.y, -Random.Range(0f, 0.25f));
                float size = i == 0 ? 0.3f : 0.1f;
                q.transform.localScale = new Vector3(size, size, 1f);
                Renderer r = q.GetComponent<Renderer>();
                r.sharedMaterial = i == 0 ? hot : core;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pellets[i] = q.transform;
            }

            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0f;
            trail.sharedMaterial = GTMUI.Flat(null, new Color(1f, 0.6f, 0.2f, 0.7f), 3099);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            if (Time.time - born > Life)
            {
                Destroy(gameObject);
                return;
            }

            // the pellets always face the player's eyes
            GTMRig rig = GTMRig.Current;
            Transform look = GTMRig.EyeCamera;
            for (int i = 0; look != null && i < pellets.Length; i++)
            {
                pellets[i].rotation = Quaternion.LookRotation(pellets[i].position - look.position);
            }

            Vector3 a = transform.position;
            Vector3 b = a + direction * Speed * Time.deltaTime;

            if (rig != null && rig.Playing)
            {
                if (TryParry(rig, a, b))
                {
                    return;
                }
                Vector3 head = rig.HeadPosition;
                if (Near(a, b, head) <= HeadRadius || Near(a, b, head + Vector3.down * BodyDrop) <= BodyRadius)
                {
                    Destroy(gameObject);
                    owner.PlayerShot();
                    return;
                }
            }

            if (HitsWorld(rig, a, b))
            {
                GTMSparks.Burst(b, Vector3.up * 0.5f, 10, 2.5f);
                Destroy(gameObject);
                return;
            }
            transform.position = b;
        }

        bool TryParry(GTMRig rig, Vector3 a, Vector3 b)
        {
            Vector3 item;
            float speed;
            bool right;
            if (!rig.Interact.ItemInHand(out item, out speed, out right))
            {
                return false;
            }
            if (speed >= SwingSpeed)
            {
                swingUntil = Time.time + SwingGrace;
            }
            if (Time.time > swingUntil || Near(a, b, item) > ParryRadius)
            {
                return false;
            }

            // thrown aside as sparks, away from the way it came and not back along it
            Vector3 hit = Vector3.Lerp(a, item, 0.5f);
            GTMSparks.Burst(hit, -direction * 0.3f + Vector3.up, 26, 4f);
            Sounds.PlayAt(hit, Sounds.Ping);
            GTMInput.Buzz(right, 1f, 0.12f);
            Destroy(gameObject);
            return true;
        }

        // walls, doors and furniture stop it; the player's own body parts and the model do not
        bool HitsWorld(GTMRig rig, Vector3 a, Vector3 b)
        {
            Vector3 step = b - a;
            float length = step.magnitude;
            if (length < 0.0001f)
            {
                return false;
            }
            RaycastHit[] hits = Physics.SphereCastAll(a, 0.08f, step / length, length, ~((1 << 2) | (1 << 3)), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].collider.transform;
                if (owner != null && t.IsChildOf(owner.transform))
                {
                    continue;
                }
                if (rig != null && rig.PlayerRoot != null && t.IsChildOf(rig.PlayerRoot))
                {
                    continue;
                }
                if (hits[i].distance <= 0f && hits[i].point == Vector3.zero)
                {
                    continue;   // started inside it
                }
                return true;
            }
            return false;
        }

        // distance from a point to the stretch from a to b
        static float Near(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len = ab.sqrMagnitude;
            float t = len > 0.000001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len) : 0f;
            return (a + ab * t - p).magnitude;
        }
    }

    // a handful of little lights that fly out and fall
    public class GTMSparks : MonoBehaviour
    {
        struct Spark
        {
            public Transform t;
            public Vector3 velocity;
        }

        Spark[] sparks;
        float born;
        float life = 0.8f;

        public static void Burst(Vector3 at, Vector3 bias, int count, float speed)
        {
            GameObject go = new GameObject("Sparks");
            go.transform.position = at;
            GTMSparks s = go.AddComponent<GTMSparks>();
            Material m = GTMUI.Flat(GTMUI.Circle(16, Color.white, Color.white, 0), new Color(1f, 0.8f, 0.4f, 1f), 3100);
            s.sparks = new Spark[count];
            s.born = Time.time;
            for (int i = 0; i < count; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(go.transform, false);
                q.transform.localScale = Vector3.one * Random.Range(0.025f, 0.05f);
                Renderer r = q.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.sparks[i].t = q.transform;
                s.sparks[i].velocity = (Random.onUnitSphere + bias) * Random.Range(0.4f, 1f) * speed;
            }
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > life)
            {
                Destroy(gameObject);
                return;
            }
            Transform look = GTMRig.EyeCamera;
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i].velocity += Vector3.down * 9f * Time.deltaTime;
                sparks[i].t.position += sparks[i].velocity * Time.deltaTime;
                if (look != null)
                {
                    sparks[i].t.rotation = Quaternion.LookRotation(sparks[i].t.position - look.position);
                }
                sparks[i].t.localScale *= 1f - 1.2f * Time.deltaTime;
            }
        }
    }

    // sounds made in code, so that no audio file has to go with it
    public static class Sounds
    {
        static AudioClip boom, click, ping;

        public static AudioClip Boom { get { return boom != null ? boom : (boom = MakeBoom()); } }
        public static AudioClip Click { get { return click != null ? click : (click = MakeClick()); } }
        public static AudioClip Ping { get { return ping != null ? ping : (ping = MakePing()); } }

        public static void Play(AudioSource source, AudioClip clip)
        {
            if (source != null && clip != null)
            {
                source.PlayOneShot(clip, 1f);
            }
        }

        public static void PlayAt(Vector3 at, AudioClip clip)
        {
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, at, 1f);
            }
        }

        const int Rate = 22050;

        static AudioClip Make(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip MakeBoom()
        {
            float[] d = new float[(int)(Rate * 1.1f)];
            System.Random rng = new System.Random(11);
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.22f;
                float thump = Mathf.Sin(2f * Mathf.PI * (85f - 40f * t) * t);
                d[i] = Mathf.Clamp((low * 1.2f + thump * 0.9f) * Mathf.Exp(-t * 6f), -1f, 1f);
            }
            return Make("grandpa boom", d);
        }

        static AudioClip MakeClick()
        {
            float[] d = new float[(int)(Rate * 0.08f)];
            System.Random rng = new System.Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 70f) * 0.7f;
            }
            return Make("grandpa click", d);
        }

        static AudioClip MakePing()
        {
            float[] d = new float[(int)(Rate * 0.5f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float tone = Mathf.Sin(2f * Mathf.PI * 1250f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1900f * t);
                d[i] = tone * 0.35f * Mathf.Exp(-t * 9f);
            }
            return Make("grandpa ping", d);
        }
    }

    // what happens when a blast reaches you: a red flash, then black, and back to the start screen
    public class GTMDeath : MonoBehaviour
    {
        static bool running;
        Material veil;
        float born;

        public static void Begin()
        {
            if (running)
            {
                return;
            }
            GTMRig rig = GTMRig.Current;
            if (rig == null)
            {
                return;
            }
            running = true;
            GTMInput.Buzz(true, 1f, 0.4f);
            GTMInput.Buzz(false, 1f, 0.4f);
            Sounds.PlayAt(rig.HeadPosition, Sounds.Boom);

            Transform cam = GTMRig.EyeCamera;
            if (cam == null)
            {
                GTMCharacterStage.Open();
                running = false;
                return;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "GTM Shot Veil";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            go.transform.localScale = new Vector3(2.5f, 2.5f, 1f);
            GTMDeath d = go.AddComponent<GTMDeath>();
            d.veil = GTMUI.Flat(Texture2D.whiteTexture, new Color(0.85f, 0f, 0f, 0.8f), 4002);
            go.GetComponent<Renderer>().sharedMaterial = d.veil;
            d.born = Time.unscaledTime;
        }

        void Update()
        {
            float t = Time.unscaledTime - born;
            Color c;
            if (t < 0.15f)
            {
                c = new Color(0.85f, 0f, 0f, 0.8f);
            }
            else
            {
                float k = Mathf.Clamp01((t - 0.15f) / 1.2f);
                c = Color.Lerp(new Color(0.85f, 0f, 0f, 0.8f), new Color(0f, 0f, 0f, 1f), k);
            }
            veil.color = c;

            if (t > 3.5f)
            {
                running = false;
                Destroy(gameObject);
                GTMCharacterStage.Open();
            }
        }

        void OnDestroy()
        {
            running = false;
        }
    }
}
