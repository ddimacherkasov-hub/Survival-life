using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Облако конфетти (прыжок Конферансье, лопнувший манекен, подарок): бумажки, кружочки и серпантин выстреливают,
    /// порхают, поблёскивая, ложатся на землю и исчезают. Всё облако — одна сетка: один вызов отрисовки.
    /// </summary>
    public class ConfettiBurst : MonoBehaviour
    {
        private enum Kind
        {
            Sheet,
            Dot,
            Streamer
        }

        private struct Piece
        {
            public Kind Kind;
            public Vector3 Position;
            public Vector3 Velocity;
            public Quaternion Turn;
            public Vector3 SpinAxis;
            public float Spin;
            public float Phase;
            public float Size;
            public float Fall;
            public float LandedAt;
            public Color Color;
            public int FirstVertex;
        }

        private const int Density = 2;         // тонких бумажек нужно больше, чем просили
        private const float Drag = 4.2f;
        private const float LieTime = 0.9f;    // лежит на земле
        private const float ShrinkTime = 0.35f;
        private const float MaxLifetime = 5f;
        private const float GroundSearch = 6f;
        private const int SheetVertices = 6;
        private const int DotVertices = 8;
        private const int StreamerSteps = 14;
        private const float StreamerTurns = 1.75f;
        private const float StreamerRadius = 0.075f;
        private const float StreamerLength = 0.55f;
        private const float StreamerWidth = 0.05f;

        private static readonly Color[] Palette =
        {
            new Color(0.86f, 0.15f, 0.14f), // красный шатра
            new Color(1.00f, 0.76f, 0.13f), // жёлтый
            new Color(0.16f, 0.36f, 0.80f), // синий тумб
            new Color(0.98f, 0.94f, 0.82f), // кремовый
            new Color(0.12f, 0.66f, 0.58f), // бирюзовый
            new Color(0.95f, 0.42f, 0.56f)  // розовый
        };

        private static readonly Vector3 Sun = new Vector3(-0.45f, 0.8f, -0.4f);

        private Piece[] pieces;
        private Vector3[] vertices;
        private Color[] colors;
        private Mesh mesh;
        private float ground;
        private float startTime;

        public static void Spawn(Vector3 position, int count, Material material, float power = 6f)
        {
            var go = new GameObject("Confetti");
            go.transform.position = position;
            go.AddComponent<ConfettiBurst>().Build(count, material, power);
        }

        private void Build(int count, Material material, float power)
        {
            startTime = Time.time;
            ground = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, GroundSearch, NavMesh.AllAreas)
                ? hit.position.y - transform.position.y + 0.05f
                : -1.5f;

            count *= Density;
            pieces = new Piece[count];
            int vertexCount = 0;
            int indexCount = 0;
            for (int i = 0; i < count; i++)
            {
                float roll = Random.value;
                Kind kind = roll < 0.62f ? Kind.Sheet : roll < 0.86f ? Kind.Dot : Kind.Streamer;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 1.1f + 0.45f;
                Vector2 axis = Random.insideUnitCircle.normalized;
                pieces[i] = new Piece
                {
                    Kind = kind,
                    Position = Random.insideUnitSphere * 0.35f,
                    Velocity = dir.normalized * (Random.Range(0.45f, 1.25f) * power * 1.35f),
                    Turn = Random.rotation,
                    SpinAxis = new Vector3(axis.x, Random.Range(-0.3f, 0.3f), axis.y),
                    Spin = Random.Range(260f, 620f) * (kind == Kind.Streamer ? 0.4f : 1f),
                    Phase = Random.value * Mathf.PI * 2f,
                    Size = Random.Range(0.8f, 1.25f),
                    Fall = Random.Range(1.3f, 2.4f),
                    LandedAt = -1f,
                    Color = Palette[Random.Range(0, Palette.Length)],
                    FirstVertex = vertexCount
                };
                vertexCount += VerticesOf(kind);
                indexCount += TrianglesOf(kind) * 3;
            }

            vertices = new Vector3[vertexCount];
            colors = new Color[vertexCount];
            var indices = new int[indexCount];
            int at = 0;
            foreach (Piece p in pieces)
            {
                at = AddTriangles(p, indices, at);
            }

            mesh = new Mesh { name = "Confetti" };
            mesh.MarkDynamic();
            Draw();
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }

        private void Update()
        {
            float now = Time.time;
            float dt = Time.deltaTime;
            bool alive = false;
            float slow = Mathf.Exp(-Drag * dt);
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece p = ref pieces[i];
                if (p.LandedAt >= 0f)
                {
                    // Легла: разворачивается плашмя
                    Vector3 up = p.Turn * Vector3.up;
                    Quaternion flat = Quaternion.FromToRotation(up, up.y < 0f ? Vector3.down : Vector3.up) * p.Turn;
                    p.Turn = p.Kind == Kind.Streamer ? p.Turn : Quaternion.Slerp(p.Turn, flat, dt * 14f);
                    alive |= now < p.LandedAt + LieTime + ShrinkTime;
                    continue;
                }
                alive = true;
                // Быстрый вылет гасится воздухом, дальше бумажка порхает из стороны в сторону
                float age = now - startTime;
                float sway = Mathf.Clamp01(age * 1.6f);
                p.Velocity.x *= slow;
                p.Velocity.z *= slow;
                p.Velocity.y = (p.Velocity.y + p.Fall) * slow - p.Fall;
                Vector3 drift = new Vector3(Mathf.Sin(age * 4.2f + p.Phase), 0.35f * Mathf.Sin(age * 8.4f + p.Phase),
                    Mathf.Cos(age * 3.5f + p.Phase * 1.7f)) * (0.9f * sway);
                p.Position += (p.Velocity + drift) * dt;
                p.Turn = Quaternion.AngleAxis(p.Spin * dt, p.SpinAxis) * p.Turn;
                if (p.Position.y <= ground)
                {
                    p.Position.y = ground + (i % 7) * 0.004f; // внахлёст не мерцают
                    p.LandedAt = now + Random.value * 0.4f;
                }
            }
            if (!alive || now - startTime > MaxLifetime)
            {
                Destroy(gameObject);
                return;
            }
            Draw();
        }

        private void Draw()
        {
            float now = Time.time;
            Vector3 sun = Sun.normalized;
            foreach (Piece p in pieces)
            {
                float size = p.Size;
                if (p.LandedAt >= 0f)
                {
                    size *= 1f - Mathf.Clamp01((now - p.LandedAt - LieTime) / ShrinkTime);
                }
                switch (p.Kind)
                {
                    case Kind.Sheet:
                        DrawSheet(p, size, sun);
                        break;
                    case Kind.Dot:
                        DrawDot(p, size, sun);
                        break;
                    default:
                        DrawStreamer(p, size, sun);
                        break;
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
        }

        /// <summary>Прямоугольная бумажка, чуть выгнутая: половинки блестят по-разному.</summary>
        private void DrawSheet(in Piece p, float size, Vector3 sun)
        {
            for (int c = 0; c < 3; c++)
            {
                float x = (c - 1) * 0.11f;
                float y = c == 1 ? 0.028f : 0f;
                Color shade = Shade(p.Color, p.Turn * new Vector3((c - 1) * 0.3f, 1f, 0f), sun);
                for (int r = 0; r < 2; r++)
                {
                    int v = p.FirstVertex + c * 2 + r;
                    vertices[v] = p.Position + p.Turn * new Vector3(x, y, (r - 0.5f) * 0.12f) * size;
                    colors[v] = shade;
                }
            }
        }

        private void DrawDot(in Piece p, float size, Vector3 sun)
        {
            Color shade = Shade(p.Color, p.Turn * Vector3.up, sun);
            for (int k = 0; k < DotVertices; k++)
            {
                float a = k * Mathf.PI * 2f / DotVertices;
                vertices[p.FirstVertex + k] = p.Position + p.Turn * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.075f * size);
                colors[p.FirstVertex + k] = shade;
            }
        }

        /// <summary>Серпантин: закрученная пружинкой ленточка.</summary>
        private void DrawStreamer(in Piece p, float size, Vector3 sun)
        {
            bool lies = p.LandedAt >= 0f;
            for (int k = 0; k <= StreamerSteps; k++)
            {
                float t = (float)k / StreamerSteps;
                float a = t * StreamerTurns * Mathf.PI * 2f + p.Phase;
                var radial = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                float along = (t - 0.5f) * StreamerLength;
                Color shade = Shade(p.Color, p.Turn * radial, sun);
                for (int r = 0; r < 2; r++)
                {
                    Vector3 offset = p.Turn * (radial * StreamerRadius +
                                               Vector3.right * (along + (r - 0.5f) * StreamerWidth)) * size;
                    if (lies)
                    {
                        offset.y = Mathf.Abs(offset.y) * 0.3f; // осела, в землю не уходит
                    }
                    int v = p.FirstVertex + k * 2 + r;
                    vertices[v] = p.Position + offset;
                    colors[v] = shade;
                }
            }
        }

        /// <summary>Свет на бумажке: ребром к солнцу темнее, плашмя — вспыхивает.</summary>
        private static Color Shade(Color color, Vector3 normal, Vector3 sun)
        {
            float facing = Mathf.Abs(Vector3.Dot(normal.normalized, sun));
            float glint = Mathf.Clamp01((facing - 0.9f) * 10f) * 0.35f;
            Color c = Color.Lerp(color * Mathf.Lerp(0.62f, 1f, facing), Color.white, glint);
            c.a = 1f;
            return c.linear; // цвета вершин Unity сама не переводит
        }

        private static int VerticesOf(Kind kind) => kind == Kind.Sheet ? SheetVertices
            : kind == Kind.Dot ? DotVertices : (StreamerSteps + 1) * 2;

        private static int TrianglesOf(Kind kind) => kind == Kind.Sheet ? 4
            : kind == Kind.Dot ? DotVertices - 2 : StreamerSteps * 2;

        private static int AddTriangles(in Piece p, int[] indices, int at)
        {
            int v = p.FirstVertex;
            if (p.Kind == Kind.Dot)
            {
                for (int k = 1; k < DotVertices - 1; k++)
                {
                    indices[at++] = v;
                    indices[at++] = v + k;
                    indices[at++] = v + k + 1;
                }
                return at;
            }
            int strips = p.Kind == Kind.Sheet ? 2 : StreamerSteps;
            for (int k = 0; k < strips; k++, v += 2)
            {
                indices[at++] = v;
                indices[at++] = v + 1;
                indices[at++] = v + 2;
                indices[at++] = v + 2;
                indices[at++] = v + 1;
                indices[at++] = v + 3;
            }
            return at;
        }
    }
}
