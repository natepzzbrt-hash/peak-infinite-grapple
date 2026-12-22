using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace InfiniteGrapple
{
    /// <summary>Materials, shapes and sounds made in code, so the mod ships no asset files.</summary>
    internal static class Art
    {
        private static Material poop, wet, rope, metal;
        private static AudioClip fart, blast, squelch;
        private static readonly Mesh[] splats = new Mesh[5];

        public static Material PoopMaterial => poop ? poop : poop = Make(Color.white, 0.42f, PoopTexture(new Color(0.23f, 0.12f, 0.05f), new Color(0.38f, 0.22f, 0.10f), true));
        public static Material WetMaterial => wet ? wet : wet = Make(Color.white, 0.36f, PoopTexture(new Color(0.27f, 0.15f, 0.05f), new Color(0.43f, 0.27f, 0.10f), false));
        public static Material RopeMaterial => rope ? rope : rope = Make(Color.white, 0.1f, RopeTexture());
        public static Material MetalMaterial => metal ? metal : metal = Make(new Color(0.28f, 0.31f, 0.35f), 0.6f, null);
        public static AudioClip Fart => fart ? fart : fart = MakeFart("Fart", 0.7f, 95f);
        public static AudioClip Blast => blast ? blast : blast = MakeFart("Blast", 2f, 60f);
        public static AudioClip Squelch => squelch ? squelch : squelch = MakeSquelch();

        private static Material Make(Color color, float smoothness, Texture2D texture)
        {
            Shader shader = null;
            foreach (string name in new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Unlit", "Sprites/Default" })
            {
                shader = Shader.Find(name);
                if (shader != null) break;
            }
            if (shader == null)
            {
                Plugin.Log.LogWarning("No usable shader found; some visuals may look pink.");
                shader = Shader.Find("Hidden/InternalErrorShader");
            }
            Material m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (texture != null)
            {
                m.mainTexture = texture;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            }
            return m;
        }

        private static Texture2D PoopTexture(Color dark, Color light, bool bits)
        {
            const int size = 128;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            System.Random random = new System.Random(3);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.07f, y * 0.07f) * 0.6f + Mathf.PerlinNoise(x * 0.25f + 9f, y * 0.25f) * 0.4f;
                    pixels[y * size + x] = Color.Lerp(dark, light, n) * (0.9f + 0.2f * (float)random.NextDouble());
                }
            for (int i = 0; bits && i < 14; i++)
            {
                // Bits of last night's dinner.
                int cx = random.Next(size), cy = random.Next(size), r = random.Next(1, 4);
                Color bit = i % 3 == 0 ? new Color(0.72f, 0.55f, 0.16f) : dark * 0.6f;
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                        if (x * x + y * y <= r * r) pixels[(cy + y + size) % size * size + (cx + x + size) % size] = bit;
            }
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 1f;
            t.SetPixels(pixels);
            t.Apply();
            return t;
        }

        private static Texture2D RopeTexture()
        {
            const int size = 32;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float strand = Mathf.Abs(Mathf.Sin((x + y) * Mathf.PI / 16f));
                    float round = Mathf.Sin((y + 0.5f) / size * Mathf.PI);
                    Color c = Color.Lerp(new Color(0.20f, 0.12f, 0.06f), new Color(0.62f, 0.44f, 0.24f), strand) * (0.45f + 0.55f * round);
                    c.a = 1f;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        public static GameObject Shape(string name, Mesh mesh, Material material, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>One of three poop styles, picked by the seed so every player sees the same one.</summary>
        public static GameObject MakePoop(Transform parent, int seed)
        {
            GameObject root = new GameObject("PoopModel");
            root.transform.SetParent(parent, false);
            OwnedMeshes owned = root.AddComponent<OwnedMeshes>();
            int style = Mathf.Abs(seed) % 3;
            if (style == 0)
            {
                // Coiled pile with a curled tip.
                owned.Add(Tube(seed, 90, u =>
                {
                    float turn = u * Mathf.PI * 2f * 2.7f;
                    float r = Mathf.Lerp(0.19f, 0f, Mathf.Pow(u, 0.9f));
                    return new Vector3(Mathf.Cos(turn) * r, 0.065f + u * 0.27f + Mathf.Max(0f, u - 0.9f) * 0.3f, Mathf.Sin(turn) * r);
                }, u => Mathf.Lerp(0.085f, 0.05f, u)));
            }
            else
            {
                // One long curved log, or a small stack of them.
                int logs = style == 1 ? 1 : 3;
                for (int i = 0; i < logs; i++)
                {
                    int n = i;
                    float length = logs == 1 ? 0.62f : 0.42f - i * 0.07f;
                    Quaternion turn = Quaternion.Euler(0f, seed * 47f + i * 68f, 0f);
                    owned.Add(Tube(seed + i * 11, 44, u =>
                        turn * new Vector3((u - 0.5f) * length, 0.065f + n * 0.075f, Mathf.Sin(u * 3.3f + n) * 0.07f - 0.035f),
                        u => 0.068f - n * 0.006f));
                }
            }
            return root;
        }

        private static Mesh Tube(int seed, int rings, Func<float, Vector3> path, Func<float, float> radius)
        {
            const int sides = 14;
            Vector3[] vertices = new Vector3[(rings + 1) * (sides + 1)];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[rings * sides * 6];
            float offset = Mathf.Abs(seed % 97) * 3.7f;
            for (int i = 0; i <= rings; i++)
            {
                float u = i / (float)rings;
                Vector3 center = path(u);
                Vector3 forward = (path(Mathf.Min(1f, u + 0.01f)) - path(Mathf.Max(0f, u - 0.01f))).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                right = right.sqrMagnitude < 0.001f ? Vector3.right : right.normalized;
                Vector3 up = Vector3.Cross(forward, right);
                // Blunt at the start, pinched off at the end.
                float ends = Mathf.Sqrt(Mathf.Clamp01(u / 0.05f)) * Mathf.Pow(Mathf.Clamp01((1f - u) / 0.14f), 0.7f);
                // Uneven thickness with creases, like it came out in stages.
                float crease = 1f - 0.16f * Mathf.Pow(Mathf.PerlinNoise(u * 19f + offset, 0.3f), 2f) - 0.10f * Mathf.Pow(Mathf.Abs(Mathf.Sin(u * 21f + offset)), 8f);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float bump = 0.88f + 0.26f * Mathf.PerlinNoise(offset + 5f + Mathf.Cos(a) * 1.6f + u * 12f, offset + 5f + Mathf.Sin(a) * 1.6f);
                    int v = i * (sides + 1) + s;
                    vertices[v] = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius(u) * ends * crease * bump;
                    uv[v] = new Vector2(u * 3f, s / (float)sides);
                }
            }
            int t = 0;
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * (sides + 1) + s, b = a + sides + 1;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = a + 1; triangles[t++] = b + 1;
                }
            Mesh mesh = new Mesh { name = "Poop", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A thin blotch with a ragged edge. Faces +Y and is about one unit across.</summary>
        public static Mesh Splat(int index)
        {
            index = Mathf.Abs(index) % splats.Length;
            if (splats[index] != null) return splats[index];
            const int rings = 6, sides = 48;
            Vector3[] vertices = new Vector3[1 + rings * sides];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[sides * 3 + (rings - 1) * sides * 6];
            vertices[0] = new Vector3(0f, 0.06f, 0f);
            for (int r = 1; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f, f = r / (float)rings;
                    float x = Mathf.Cos(a), z = Mathf.Sin(a);
                    float edge = 0.36f + 0.06f * Mathf.Sin(2f * a + index) + 0.045f * Mathf.Sin(3f * a + index * 2.3f) + 0.025f * Mathf.Sin(5f * a + index * 4.1f);
                    // One or two rounded runs where it dribbled outward.
                    edge += 0.16f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a - index * 1.7f)), 14f) + 0.1f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a - index * 1.7f - 2.4f)), 20f);
                    int v = 1 + (r - 1) * sides + s;
                    float lump = Mathf.PerlinNoise(index * 5f + x * f * 3f + 9f, z * f * 3f + 9f);
                    vertices[v] = new Vector3(x * edge * f, r == rings ? -0.01f : (1f - f * f * f * f) * (0.035f + 0.05f * lump), z * edge * f);
                    uv[v] = new Vector2(vertices[v].x, vertices[v].z);
                }
            int t = 0;
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                triangles[t++] = 0; triangles[t++] = 1 + n; triangles[t++] = 1 + s;
                for (int r = 0; r < rings - 1; r++)
                {
                    int a = 1 + r * sides + s, b = 1 + r * sides + n;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + sides;
                    triangles[t++] = b; triangles[t++] = b + sides; triangles[t++] = a + sides;
                }
            }
            Mesh mesh = new Mesh { name = "Splat", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return splats[index] = mesh;
        }

        public static Transform PlaceSplat(Transform parent, Vector3 point, Vector3 normal, float size, float stretch)
        {
            Transform splat = Shape("Splat", Splat(Random.Range(0, splats.Length)), WetMaterial, null).transform;
            splat.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            splat.localScale = new Vector3(size * stretch, Mathf.Min(size, 0.7f), size);
            if (parent != null) splat.SetParent(parent, true);
            return splat;
        }

        public static AudioSource Play(GameObject on, AudioClip clip, bool loop)
        {
            AudioSource source = on.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.volume = Plugin.Volume.Value;
            source.pitch = Random.Range(0.9f, 1.12f);
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 60f;
            source.Play();
            if (!loop) Object.Destroy(source, clip.length * 1.3f);
            return source;
        }

        /// <summary>A mesh-particle system that isn't emitting yet.</summary>
        public static ParticleSystem Spray(GameObject on, float minSize, float maxSize, float minSpeed, float maxSpeed, float angle, float stretch)
        {
            ParticleSystem system = on.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            // Drops stretch along the way they're flying, so a fast jet reads as liquid.
            main.startSize3D = true;
            main.startSizeX = main.startSizeY = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(minSize * stretch, maxSize * stretch);
            main.gravityModifier = 1.6f;
            main.maxParticles = 1800;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.08f;
            GameObject sample = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = sample.GetComponent<MeshFilter>().sharedMesh;
            sample.SetActive(false);
            Object.Destroy(sample);
            ParticleSystemRenderer renderer = on.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = sphere;
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.sharedMaterial = WetMaterial;
            return system;
        }

        private static AudioClip MakeFart(string name, float seconds, float pitch)
        {
            const int rate = 22050;
            float[] samples = new float[(int)(rate * seconds)];
            System.Random random = new System.Random(7);
            float phase = 0f, smooth = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float hz = pitch * (1f + 0.25f * Mathf.Sin(t * 17f) + 0.12f * Mathf.Sin(t * 41f));
                phase = Mathf.Repeat(phase + hz / rate, 1f);
                smooth += ((float)random.NextDouble() * 2f - 1f - smooth) * 0.2f;
                float flutter = Mathf.Pow(1f - phase, 3f) * 2f - 0.5f;
                float fade = Mathf.Clamp01(Mathf.Min(t, seconds - t) * 30f);
                samples[i] = Mathf.Clamp(flutter * 0.6f + smooth * 0.5f, -1f, 1f) * fade;
            }
            return Clip(name, samples, rate);
        }

        private static AudioClip MakeSquelch()
        {
            const int rate = 22050;
            float[] samples = new float[(int)(rate * 0.32f)];
            System.Random random = new System.Random(11);
            float low = 0f, band = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length;
                float f = 0.08f + 0.22f * Mathf.Abs(Mathf.Sin(t * 13f));
                float high = (float)random.NextDouble() * 2f - 1f - low - 0.25f * band;
                band += f * high;
                low += f * band;
                float pulses = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)), 0.7f) * (1f - t);
                samples[i] = Mathf.Clamp(band * 0.9f, -1f, 1f) * pulses;
            }
            return Clip("Squelch", samples, rate);
        }

        private static AudioClip Clip(string name, float[] samples, int rate)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Unity never frees meshes made in code, so free them with the object that uses them.</summary>
        private sealed class OwnedMeshes : MonoBehaviour
        {
            private readonly System.Collections.Generic.List<Mesh> meshes = new System.Collections.Generic.List<Mesh>();
            public void Add(Mesh mesh)
            {
                meshes.Add(mesh);
                Shape("Piece", mesh, PoopMaterial, transform);
            }
            private void OnDestroy()
            {
                foreach (Mesh mesh in meshes) Destroy(mesh);
            }
        }
    }
}
