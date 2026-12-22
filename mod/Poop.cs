using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteGrapple
{
    /// <summary>A poop on the ground. Only the player who made it can pick it up.</summary>
    internal sealed class Poop : MonoBehaviour, IInteractible
    {
        private const int MaxPerPlayer = 30;
        internal static readonly List<Poop> All = new List<Poop>();

        public int Id;
        private Character maker;
        private Action<Poop, Character> onPickUp;
        private Vector3 from, to;
        private float born, fall;

        public static void Spawn(Character maker, int id, Vector3 from, Vector3 to, Action<Poop, Character> onPickUp, bool fresh)
        {
            List<Poop> mine = All.FindAll(p => p.maker == maker);
            if (mine.Count >= MaxPerPlayer) Destroy(mine[0].gameObject);

            // Layer 0 (Default) is one the game's "press E" check looks at.
            GameObject go = new GameObject("Poop") { layer = 0 };
            go.transform.SetPositionAndRotation(from, Quaternion.Euler(0f, id * 73f, 0f));
            Poop poop = go.AddComponent<Poop>();
            poop.Id = id;
            poop.maker = maker;
            poop.from = from;
            poop.to = to + Vector3.down * 0.05f; // Settle into the ground a touch.
            poop.onPickUp = onPickUp;
            poop.born = Time.time;
            poop.fall = Mathf.Sqrt(2f * Mathf.Max(0.01f, from.y - to.y) / 20f);

            SphereCollider trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * 0.15f;
            trigger.radius = 0.3f;

            Art.MakePoop(go.transform, id);
            if (fresh) Art.Play(go, Art.Fart, false);
        }

        public static bool Remove(Character maker, int id)
        {
            Poop poop = All.Find(p => p.maker == maker && p.Id == id);
            if (poop == null) return false;
            Destroy(poop.gameObject);
            return true;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - born) / fall);
            transform.position = Vector3.Lerp(from, to, t * t);
            float since = Time.time - born - fall;
            float squash = since > 0f && since < 0.3f ? Mathf.Sin(since / 0.3f * Mathf.PI) * 0.3f : 0f;
            transform.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash);
        }

        public bool IsInteractible(Character interactor) => onPickUp != null && interactor == maker && HeldPoop.On(interactor) == null;
        public void Interact(Character interactor)
        {
            if (IsInteractible(interactor)) onPickUp(this, interactor);
        }
        public void HoverEnter() { }
        public void HoverExit() { }
        public Vector3 Center() => transform.position + Vector3.up * 0.15f;
        public Transform GetTransform() => transform;
        public string GetInteractionText() => "pick up";
        public string GetName() => "Your poop";
    }

    /// <summary>Smears on a player's face and hands. They build up and wear off after a while.</summary>
    internal sealed class Smears : MonoBehaviour
    {
        private const int MaxFace = 12, MaxPerHand = 8;
        private const float LastsSeconds = 180f;
        private Character who;
        internal Transform Face, Left, Right;
        private float last;

        private static Smears For(Character who)
        {
            if (!who.TryGetComponent(out Smears smears))
            {
                smears = who.gameObject.AddComponent<Smears>();
                smears.who = who;
            }
            smears.last = Time.time;
            return smears;
        }

        private static Transform Holder(Transform parent)
        {
            Transform holder = new GameObject("PoopSmear").transform;
            holder.SetParent(parent, false);
            return holder;
        }

        public static void AddToFace(Character who)
        {
            Smears s = For(who);
            Transform head = who.GetBodypart(BodypartType.Head).transform;
            if (s.Face == null) s.Face = Holder(head);
            Renderer mouth = who.refs.animatedMouth != null ? who.refs.animatedMouth.mouthRenderer : null;
            Vector3 center = mouth != null ? mouth.bounds.center : head.TransformPoint(new Vector3(0f, 0.3f, 0.5f));
            for (int i = 0; i < 4 && s.Face.childCount < MaxFace; i++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f), spread = UnityEngine.Random.Range(0.7f, 1.2f);
                Vector3 aim = center + head.right * (Mathf.Cos(angle) * 0.2f * spread) + head.up * (Mathf.Sin(angle) * 0.09f * spread - 0.03f);
                OnSurface(who, BodypartType.Head, s.Face, aim + head.forward * 1.5f, -head.forward, aim, UnityEngine.Random.Range(0.07f, 0.14f));
            }
        }

        public static void AddToHands(Character who)
        {
            Smears s = For(who);
            foreach (BodypartType type in new[] { BodypartType.Hand_L, BodypartType.Hand_R })
            {
                Transform hand = who.GetBodypart(type).transform;
                Transform holder = type == BodypartType.Hand_L ? (s.Left ? s.Left : s.Left = Holder(hand)) : (s.Right ? s.Right : s.Right = Holder(hand));
                Collider shape = hand.GetComponentInChildren<Collider>();
                Vector3 middle = shape != null ? shape.bounds.center : hand.position;
                for (int i = 0; i < 4 && holder.childCount < MaxPerHand; i++)
                {
                    Vector3 way = UnityEngine.Random.onUnitSphere;
                    OnSurface(who, type, holder, middle + way * 1.5f, -way, middle + way * 0.08f, UnityEngine.Random.Range(0.08f, 0.17f));
                }
            }
        }

        // Finds the skin by tracing toward the body part, so smears sit on it rather than float or sink.
        private static void OnSurface(Character who, BodypartType type, Transform holder, Vector3 from, Vector3 way, Vector3 fallback, float size)
        {
            Vector3 point = fallback, normal = -way;
            float best = float.MaxValue;
            foreach (Collider c in who.GetBodypart(type).GetComponentsInChildren<Collider>())
                if (!c.isTrigger && c.Raycast(new Ray(from, way), out RaycastHit hit, 3f) && hit.distance < best)
                {
                    best = hit.distance;
                    point = hit.point;
                    normal = hit.normal;
                }
            // The visible mouth sits a little in front of the head collider.
            if (type == BodypartType.Head && Vector3.Dot(point - fallback, -way) < 0f) point = fallback;
            Art.PlaceSplat(holder, point, normal, size, UnityEngine.Random.Range(1f, 1.8f));
        }

        private void LateUpdate()
        {
            if (Time.time - last > LastsSeconds)
            {
                foreach (Transform t in new[] { Face, Left, Right })
                    if (t != null) Destroy(t.gameObject);
                Destroy(this);
                return;
            }
            // In first person your own face is hidden, so hide its smears too or they'd block your view.
            if (Face == null) return;
            bool visible = who.refs.hideTheBody == null || who.refs.hideTheBody.isShowing;
            if (Face.gameObject.activeSelf != visible) Face.gameObject.SetActive(visible);
        }
    }

    /// <summary>The brown jet under a rocketing player, and the mess it leaves on the ground.</summary>
    internal sealed class RocketVisual : MonoBehaviour
    {
        private const int MaxSplats = 160;
        private static readonly Queue<GameObject> ground = new Queue<GameObject>();
        private readonly List<(float when, RaycastHit hit, float size)> landing = new List<(float, RaycastHit, float)>();
        private Character who;
        private ParticleSystem jet;
        private AudioSource sound;
        private bool finished;
        private float nextSplat;

        public static int SplatCount => ground.Count;

        public static RocketVisual Attach(Character who)
        {
            GameObject go = new GameObject("DiarrheaRocket");
            RocketVisual rocket = go.AddComponent<RocketVisual>();
            rocket.who = who;
            rocket.sound = Art.Play(go, Art.Blast, true);
            rocket.jet = Art.Spray(go, 0.04f, 0.2f, 8f, 20f, 9f, 4f);
            ParticleSystem.EmissionModule emission = rocket.jet.emission;
            emission.rateOverTime = 1000f;
            rocket.Follow();
            rocket.jet.Play();
            return rocket;
        }

        private void Follow()
        {
            Transform hip = who.GetBodypart(BodypartType.Hip).transform;
            // Mostly downward, swinging about with the limp body.
            Vector3 way = (Vector3.down * 1.6f - hip.up).normalized;
            transform.SetPositionAndRotation(who.HipPos() + way * 0.3f, Quaternion.LookRotation(way == Vector3.zero ? Vector3.down : way));
        }

        private void LateUpdate()
        {
            for (int i = landing.Count - 1; i >= 0; i--)
            {
                if (Time.time < landing[i].when) continue;
                RaycastHit hit = landing[i].hit;
                if (hit.collider != null)
                {
                    ground.Enqueue(Art.PlaceSplat(null, hit.point, hit.normal, landing[i].size, UnityEngine.Random.Range(1f, 1.7f)).gameObject);
                    while (ground.Count > MaxSplats)
                    {
                        GameObject old = ground.Dequeue();
                        if (old != null) Destroy(old);
                    }
                }
                landing.RemoveAt(i);
            }
            if (finished) return;
            if (who == null || !who.gameObject.activeInHierarchy) { Finish(); return; }
            Follow();
            if (Time.time < nextSplat) return;
            nextSplat = Time.time + 0.04f;
            Vector3 spread = Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 32f), UnityEngine.Random.onUnitSphere) * transform.forward;
            if (spread.y < -0.1f && Physics.Raycast(transform.position, spread, out RaycastHit found, 150f,
                    HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore))
                landing.Add((Time.time + found.distance / 22f, found, UnityEngine.Random.Range(0.5f, 1.8f)));
        }

        public void Finish()
        {
            if (finished) return;
            finished = true;
            sound.Stop();
            jet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, 8f); // Long enough for the last drops to land.
        }
    }
}
