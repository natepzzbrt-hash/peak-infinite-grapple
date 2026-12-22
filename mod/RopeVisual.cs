using UnityEngine;

namespace InfiniteGrapple
{
    /// <summary>A braided rope and a three-pronged hook.</summary>
    internal sealed class RopeVisual
    {
        private const int Points = 32;

        public Vector3 Target;
        public float Slack;
        private readonly Character who;
        private readonly GameObject root;
        private readonly Transform hook;
        private readonly LineRenderer line;
        private readonly float born = Time.time;
        private readonly float travel;

        public static float TravelTime(float distance) => Mathf.Clamp(distance / 220f, 0.05f, 0.4f);

        public RopeVisual(Character who, Vector3 target)
        {
            this.who = who;
            Target = target;
            travel = TravelTime(Vector3.Distance(who.Center, target));

            root = new GameObject("InfiniteGrappleRope");
            line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = Art.RopeMaterial;
            line.positionCount = Points;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(7f, 1f);
            line.startWidth = line.endWidth = 0.045f;
            line.numCornerVertices = 2;

            hook = new GameObject("Hook").transform;
            hook.SetParent(root.transform, false);
            AddBar(Vector3.back * 0.2f, Quaternion.identity, new Vector3(0.09f, 0.09f, 0.5f));
            for (int i = 0; i < 3; i++)
            {
                Quaternion spin = Quaternion.Euler(0f, 0f, i * 120f);
                AddBar(spin * new Vector3(0f, 0.14f, -0.06f), spin * Quaternion.Euler(50f, 0f, 0f), new Vector3(0.07f, 0.07f, 0.4f));
            }
        }

        private void AddBar(Vector3 position, Quaternion rotation, Vector3 size)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider collider = bar.GetComponent<Collider>();
            collider.enabled = false; // Destroy only takes effect at the end of the frame.
            Object.Destroy(collider);
            bar.GetComponent<Renderer>().sharedMaterial = Art.MetalMaterial;
            bar.transform.SetParent(hook, false);
            bar.transform.localPosition = position;
            bar.transform.localRotation = rotation;
            bar.transform.localScale = size;
        }

        /// <summary>Returns false once the player it belongs to is gone.</summary>
        public bool Draw()
        {
            if (who == null || root == null || !who.gameObject.activeInHierarchy || who.data.dead) return false;
            Vector3 hand = who.GetBodypart(BodypartType.Hand_R).transform.position;
            float t = Mathf.Clamp01((Time.time - born) / travel);
            Vector3 tip = Vector3.Lerp(hand, Target, t);
            Vector3 rope = tip - hand;

            hook.position = tip;
            if (rope.sqrMagnitude > 0.001f) hook.rotation = Quaternion.LookRotation(rope);

            // Loose loops while it flies out, then straight when tight and sagging when slack.
            float wobble = (1f - t) * Mathf.Min(1.2f, rope.magnitude * 0.08f);
            float sag = t * Mathf.Min(Mathf.Sqrt(Slack * rope.magnitude) * 0.35f, 6f);
            Vector3 side = Vector3.Cross(rope, Vector3.up).normalized;
            for (int i = 0; i < Points; i++)
            {
                float f = i / (Points - 1f);
                float wave = Mathf.Sin(f * Mathf.PI * 5f + Time.time * 25f) * Mathf.Sin(f * Mathf.PI) * wobble;
                line.SetPosition(i, hand + rope * f + side * wave + Vector3.down * (4f * f * (1f - f) * sag));
            }
            return true;
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
