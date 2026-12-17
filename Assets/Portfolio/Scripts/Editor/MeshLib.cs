using System.Collections.Generic;
using UnityEngine;

namespace Portfolio.EditorTools
{
    /// <summary>Génération des maillages du décor fabriqué par code (murs, briques, objets absents des paquets de modèles).</summary>
    public static class MeshLib
    {
        /// <summary>
        /// Boîte aux coins vraiment arrondis (rayon « radius »), façon jouet moulé : chaque face est une grille
        /// projetée sur une boîte intérieure, puis repoussée de radius. Normales exactes, sans facettes.
        /// </summary>
        public static Mesh RoundedBox(Vector3 size, float radius)
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Clamp(radius, 0.0005f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
            Vector3 inner = h - Vector3.one * r;
            // Les petits arrondis n'ont pas besoin de beaucoup de pas : un seul suffit sous le centimètre.
            int steps = r < 0.01f ? 1 : r < 0.04f ? 2 : 4;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var coords = new float[3][];
            for (int axis = 0; axis < 3; axis++)
            {
                // Pas réguliers en angle sur l'arrondi (tan de 0 à 45°), une seule bande sur le plat.
                var list = new List<float>();
                for (int k = steps; k >= 0; k--) list.Add(-(inner[axis] + r * Mathf.Tan(Mathf.PI * 0.25f * k / steps)));
                for (int k = 0; k <= steps; k++) list.Add(inner[axis] + r * Mathf.Tan(Mathf.PI * 0.25f * k / steps));
                coords[axis] = list.ToArray();
            }

            for (int a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, w = (a + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    int start = vertices.Count, nu = coords[u].Length, nw = coords[w].Length;
                    for (int i = 0; i < nu; i++)
                    {
                        for (int j = 0; j < nw; j++)
                        {
                            var q = new Vector3();
                            q[a] = s * h[a];
                            q[u] = coords[u][i];
                            q[w] = coords[w][j];
                            var core = new Vector3(Mathf.Clamp(q.x, -inner.x, inner.x), Mathf.Clamp(q.y, -inner.y, inner.y),
                                Mathf.Clamp(q.z, -inner.z, inner.z));
                            Vector3 normal = (q - core).normalized;
                            vertices.Add(core + normal * r);
                            normals.Add(normal);
                        }
                    }
                    for (int i = 0; i < nu - 1; i++)
                    {
                        for (int j = 0; j < nw - 1; j++)
                        {
                            int p00 = start + i * nw + j, p10 = p00 + nw, p01 = p00 + 1, p11 = p10 + 1;
                            AddQuad(triangles, vertices, normals, p00, p10, p11, p01);
                        }
                    }
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        static void AddQuad(List<int> triangles, List<Vector3> v, List<Vector3> n, int a, int b, int c, int d)
        {
            AddTriangle(triangles, v, n, a, b, c);
            AddTriangle(triangles, v, n, a, c, d);
        }

        // Chaque triangle est tourné du côté de sa normale ; un triangle plat (bande vide) est ignoré.
        static void AddTriangle(List<int> triangles, List<Vector3> v, List<Vector3> n, int a, int b, int c)
        {
            Vector3 normal = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (normal.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(normal, n[a] + n[b] + n[c]) < 0f)
            {
                int swap = b;
                b = c;
                c = swap;
            }
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>
        /// Coordonnée v = hauteur relative (0 en bas, 1 en haut) : le shader en tire le léger dégradé vertical
        /// des modèles ithappy, pour que les objets fabriqués par code aient la même lumière peinte.
        /// </summary>
        public static Mesh HeightUV(Mesh mesh)
        {
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            Vector3[] vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            float height = Mathf.Max(bounds.size.y, 0.0001f);
            for (int i = 0; i < vertices.Length; i++) uv[i] = new Vector2(0.5f, (vertices[i].y - bounds.min.y) / height);
            mesh.uv = uv;
            return mesh;
        }

        /// <summary>Cylindre posé sur sa base (y = 0), axe vertical.</summary>
        public static Mesh Cylinder(float radius, float height, int segments)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(radial * radius);
                normals.Add(radial);
                vertices.Add(radial * radius + Vector3.up * height);
                normals.Add(radial);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2, b = ((i + 1) % segments) * 2;
                triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }

            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 0f : height;
                Vector3 normal = cap == 0 ? Vector3.down : Vector3.up;
                int center = vertices.Count;
                vertices.Add(new Vector3(0f, y, 0f));
                normals.Add(normal);
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                    normals.Add(normal);
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = center + 1 + i, b = center + 1 + (i + 1) % segments;
                    if (cap == 0) triangles.AddRange(new[] { center, a, b });
                    else triangles.AddRange(new[] { center, b, a });
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Solide de révolution autour de l'axe vertical : profil donné en (rayon, hauteur), du bas vers le haut.
        /// Sert aux formes rondes et douces (abat-jour, coussins, corbeilles, pieds de lampe).
        /// </summary>
        public static Mesh Lathe(Vector2[] profile, int segments)
        {
            return Lathe(profile, segments, true);
        }

        /// <summary>
        /// Solide de révolution ; sans « caps », les deux bouts du profil restent ouverts (abat-jour, tasse ou corbeille
        /// dont le profil fait l'aller par l'extérieur et le retour par l'intérieur).
        /// </summary>
        public static Mesh Lathe(Vector2[] profile, int segments, bool caps)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            int count = profile.Length, ring = segments + 1;

            for (int i = 0; i < count; i++)
            {
                Vector2 tangent = profile[Mathf.Min(i + 1, count - 1)] - profile[Mathf.Max(i - 1, 0)];
                Vector2 outward = new Vector2(tangent.y, -tangent.x).normalized;
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / segments;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    vertices.Add(new Vector3(profile[i].x * cos, profile[i].y, profile[i].x * sin));
                    normals.Add(new Vector3(outward.x * cos, outward.y, outward.x * sin));
                }
            }
            for (int i = 0; i < count - 1; i++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = i * ring + s, b = a + 1, c = a + ring, d = c + 1;
                    triangles.AddRange(new[] { a, c, d, a, d, b });
                }
            }

            for (int cap = 0; cap < 2 && caps; cap++)
            {
                Vector2 end = cap == 0 ? profile[0] : profile[count - 1];
                if (end.x < 0.0005f) continue;
                Vector3 normal = cap == 0 ? Vector3.down : Vector3.up;
                int center = vertices.Count;
                vertices.Add(new Vector3(0f, end.y, 0f));
                normals.Add(normal);
                for (int s = 0; s < segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * end.x, end.y, Mathf.Sin(angle) * end.x));
                    normals.Add(normal);
                }
                for (int s = 0; s < segments; s++)
                {
                    int a = center + 1 + s, b = center + 1 + (s + 1) % segments;
                    if (cap == 0) triangles.AddRange(new[] { center, a, b });
                    else triangles.AddRange(new[] { center, b, a });
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Sphère de rayon 0,5 (diamètre 1, comme on l'attend d'une échelle) : la sphère intégrée de Unity
        /// fait ici le double, ce qui faussait toutes les tailles.
        /// </summary>
        public static Mesh Sphere(int segments = 32, int rings = 18)
        {
            var profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * i / rings;
                profile[i] = new Vector2(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f);
            }
            profile[0].x = 0f;
            profile[rings].x = 0f;
            return Lathe(profile, segments);
        }

        /// <summary>Anneau (tore) couché, centré à l'origine : anneaux d'empilement, bouées, ruban de médaille.</summary>
        public static Mesh Torus(float radius, float thickness, int segments = 32, int sides = 12)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var around = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    Vector3 normal = around * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    vertices.Add(around * radius + normal * thickness);
                    normals.Add(normal);
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int p = i * ring + j, q = p + ring;
                    AddQuad(triangles, vertices, normals, p, p + 1, q + 1, q);
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>Cylindre aux bords arrondis, posé sur sa base (y = 0).</summary>
        public static Mesh Puck(float radius, float height, float round, int segments)
        {
            round = Mathf.Min(round, Mathf.Min(radius, height * 0.5f) * 0.98f);
            const int steps = 5;
            var profile = new List<Vector2>();
            for (int i = 0; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 0.5f / steps;
                profile.Add(new Vector2(radius - round + Mathf.Sin(angle) * round, round - Mathf.Cos(angle) * round));
            }
            for (int i = 0; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 0.5f / steps;
                profile.Add(new Vector2(radius - round + Mathf.Cos(angle) * round, height - round + Mathf.Sin(angle) * round));
            }
            return Lathe(profile.ToArray(), segments);
        }

        /// <summary>Plaque aux coins arrondis vue de dessus (tapis), posée sur sa base (y = 0).</summary>
        public static Mesh RoundedSlab(float width, float depth, float height, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(width, depth) * 0.49f);
            const int steps = 8;
            var outline = new List<Vector3>();
            var outward = new List<Vector3>();
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = (corner == 0 || corner == 3 ? 1f : -1f) * (width * 0.5f - radius);
                float cz = (corner < 2 ? 1f : -1f) * (depth * 0.5f - radius);
                for (int i = 0; i <= steps; i++)
                {
                    float angle = (corner + (float)i / steps) * Mathf.PI * 0.5f;
                    var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    outline.Add(new Vector3(cx, 0f, cz) + radial * radius);
                    outward.Add(radial);
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(outline[i]);
                normals.Add(outward[i]);
                vertices.Add(outline[i] + Vector3.up * height);
                normals.Add(outward[i]);
            }
            for (int i = 0; i < count; i++)
            {
                int a = i * 2, b = ((i + 1) % count) * 2;
                triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }

            int center = vertices.Count;
            vertices.Add(Vector3.up * height);
            normals.Add(Vector3.up);
            for (int i = 0; i < count; i++)
            {
                vertices.Add(outline[i] + Vector3.up * height);
                normals.Add(Vector3.up);
            }
            for (int i = 0; i < count; i++)
                triangles.AddRange(new[] { center, center + 1 + (i + 1) % count, center + 1 + i });

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Brique de jeu : arêtes à peine adoucies comme une pièce injectée, tenons cylindriques à petit chanfrein
        /// et léger plateau en relief sur leur dessus (sans aucun logo) ; origine au centre de sa base.
        /// </summary>
        public static Mesh Brick(int width, int depth, float height, float stud)
        {
            var parts = new List<CombineInstance>();
            Mesh body = RoundedBox(new Vector3(width * stud - 0.004f, height, depth * stud - 0.004f), Mathf.Min(0.006f, stud * 0.08f));
            parts.Add(new CombineInstance { mesh = body, transform = Matrix4x4.Translate(new Vector3(0f, height * 0.5f, 0f)) });

            // Proportions d'un vrai tenon : diamètre 0,6 pas, hauteur 0,21 pas.
            float r = stud * 0.3f, h = stud * 0.21f, c = stud * 0.028f, rr = r * 0.62f, e = stud * 0.015f;
            Vector2[] studProfile =
            {
                new Vector2(r, -0.001f),
                new Vector2(r, h * 0.5f),
                new Vector2(r, h - c * 1.4f),
                new Vector2(r - c * 0.25f, h - c * 0.45f),
                new Vector2(r - c, h),
                new Vector2(rr + e, h),
                new Vector2(rr + e * 0.2f, h + e * 0.8f),
                new Vector2(rr - e * 0.3f, h + e),
                new Vector2(0f, h + e)
            };
            Mesh knob = Lathe(studProfile, 18);
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    var offset = new Vector3((x + 0.5f - width * 0.5f) * stud, height - 0.001f, (z + 0.5f - depth * 0.5f) * stud);
                    parts.Add(new CombineInstance { mesh = knob, transform = Matrix4x4.Translate(offset) });
                }
            }

            var mesh = new Mesh();
            mesh.CombineMeshes(parts.ToArray(), true, true);
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(knob);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Mur d'un seul tenant (x0..x1, 0..height, épaisseur centrée sur z = 0) percé d'une fenêtre :
        /// pas de joints entre panneaux, et le dégradé vertical court sur toute la hauteur du mur.
        /// </summary>
        public static Mesh WallWithWindow(float x0, float x1, float height, float thickness,
            float hx0, float hx1, float hy0, float hy1)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            float z = thickness * 0.5f;

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int k = 0; k < 4; k++) normals.Add(normal);
                AddQuad(triangles, vertices, normals, i, i + 1, i + 2, i + 3);
            }

            // Faces avant et arrière : quatre bandes autour de la fenêtre.
            foreach (float side in new[] { -z, z })
            {
                Vector3 n = side < 0f ? Vector3.back : Vector3.forward;
                Face(new Vector3(x0, 0f, side), new Vector3(hx0, 0f, side), new Vector3(hx0, height, side), new Vector3(x0, height, side), n);
                Face(new Vector3(hx1, 0f, side), new Vector3(x1, 0f, side), new Vector3(x1, height, side), new Vector3(hx1, height, side), n);
                Face(new Vector3(hx0, 0f, side), new Vector3(hx1, 0f, side), new Vector3(hx1, hy0, side), new Vector3(hx0, hy0, side), n);
                Face(new Vector3(hx0, hy1, side), new Vector3(hx1, hy1, side), new Vector3(hx1, height, side), new Vector3(hx0, height, side), n);
            }

            // Tranches extérieures.
            Face(new Vector3(x0, 0f, -z), new Vector3(x0, 0f, z), new Vector3(x0, height, z), new Vector3(x0, height, -z), Vector3.left);
            Face(new Vector3(x1, 0f, -z), new Vector3(x1, 0f, z), new Vector3(x1, height, z), new Vector3(x1, height, -z), Vector3.right);
            Face(new Vector3(x0, height, -z), new Vector3(x1, height, -z), new Vector3(x1, height, z), new Vector3(x0, height, z), Vector3.up);
            Face(new Vector3(x0, 0f, -z), new Vector3(x1, 0f, -z), new Vector3(x1, 0f, z), new Vector3(x0, 0f, z), Vector3.down);

            // Tableau de la fenêtre (normales tournées vers l'ouverture).
            Face(new Vector3(hx0, hy0, -z), new Vector3(hx0, hy0, z), new Vector3(hx0, hy1, z), new Vector3(hx0, hy1, -z), Vector3.right);
            Face(new Vector3(hx1, hy0, -z), new Vector3(hx1, hy0, z), new Vector3(hx1, hy1, z), new Vector3(hx1, hy1, -z), Vector3.left);
            Face(new Vector3(hx0, hy0, -z), new Vector3(hx1, hy0, -z), new Vector3(hx1, hy0, z), new Vector3(hx0, hy0, z), Vector3.up);
            Face(new Vector3(hx0, hy1, -z), new Vector3(hx1, hy1, -z), new Vector3(hx1, hy1, z), new Vector3(hx0, hy1, z), Vector3.down);

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Rideau à plis ronds retenu par une embrasse, posé sur son ourlet (y = 0) et suspendu à y = height.
        /// En haut, il couvre toute sa largeur ; à hauteur de l'embrasse (tieHeight, fraction de la hauteur), il se
        /// resserre à « gather » de sa largeur du côté « side » (-1 vers -x, 1 vers +x), puis s'évase jusqu'à l'ourlet.
        /// Les plis gagnent en profondeur là où l'étoffe est resserrée, comme un vrai tissu.
        /// </summary>
        public static Mesh Curtain(float width, float height, int folds, float depth, float thickness,
            float tieHeight, float gather, int side)
        {
            const int columns = 72, rows = 38, cap = 6;
            int ring = 2 * columns + 2 * cap;
            float r = thickness * 0.5f, yTie = tieHeight * height;
            // Ourlet : une bande plus épaisse au bas du rideau, avec une petite marche au-dessus.
            float hem = Mathf.Min(0.07f, height * 0.05f);
            float RowY(int j) => j == 0 ? 0f : j == 1 ? hem * 0.85f
                : hem * 1.2f + (height - hem * 1.2f) * (j - 2) / (rows - 2);
            float RowR(int j) => j <= 1 ? r * 1.7f : r;
            // Plis irréguliers : largeur et profondeur varient d'un pli à l'autre, et dérivent un peu avec la hauteur,
            // comme une étoffe qui retombe sous son propre poids. Valeur dans [-1, 1].
            float Wave(float u, float v)
            {
                float phase = 2f * Mathf.PI * folds * u + 0.55f * Mathf.Sin(2f * Mathf.PI * u * 1.7f + 0.8f * side)
                    + 0.3f * v * Mathf.Sin(2f * Mathf.PI * u * 2.3f + 0.4f);
                float swell = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * u * 2.6f + 1.9f + side);
                return swell * Mathf.Sin(phase);
            }

            float Smooth(float a) => a * a * (3f - 2f * a);
            float Width(float y) => y >= yTie
                ? Mathf.Lerp(width * gather, width, Smooth((y - yTie) / (height - yTie)))
                : Mathf.Lerp(width * gather, width * gather * 1.45f, Smooth((yTie - y) / yTie));

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Une section fermée par rangée : face avant (+z), bout arrondi droit, face arrière, bout arrondi gauche.
            for (int j = 0; j <= rows; j++)
            {
                float y = RowY(j), w = Width(y), center = side * (width - w) * 0.5f, rj = RowR(j);
                float amplitude = depth * Mathf.Pow(width / w, 0.6f);
                float v = y / height;
                Vector3 Mid(int i, out float slope)
                {
                    const float du = 0.002f;
                    float u = (float)i / columns;
                    slope = amplitude * (Wave(u + du, v) - Wave(u - du, v)) / (2f * du * w);
                    return new Vector3(center + (u - 0.5f) * w, y, amplitude * Wave(u, v));
                }
                for (int i = 0; i <= columns; i++)
                {
                    Vector3 m = Mid(i, out float slope);
                    vertices.Add(m + new Vector3(0f, 0f, rj));
                    normals.Add(new Vector3(-slope, 0f, 1f).normalized);
                    uvs.Add(new Vector2((float)i / columns, v));
                }
                Vector3 right = Mid(columns, out _);
                for (int k = 1; k < cap; k++)
                {
                    float a = Mathf.PI * k / cap;
                    var n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    vertices.Add(right + n * rj);
                    normals.Add(n);
                    uvs.Add(new Vector2(1f, v));
                }
                for (int i = columns; i >= 0; i--)
                {
                    Vector3 m = Mid(i, out float slope);
                    vertices.Add(m - new Vector3(0f, 0f, rj));
                    normals.Add(new Vector3(slope, 0f, -1f).normalized);
                    uvs.Add(new Vector2((float)i / columns, v));
                }
                Vector3 left = Mid(0, out _);
                for (int k = 1; k < cap; k++)
                {
                    float a = Mathf.PI * k / cap;
                    var n = new Vector3(-Mathf.Sin(a), 0f, -Mathf.Cos(a));
                    vertices.Add(left + n * rj);
                    normals.Add(n);
                    uvs.Add(new Vector2(0f, v));
                }
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < ring; i++)
                {
                    int a = j * ring + i, b = j * ring + (i + 1) % ring;
                    AddQuad(triangles, vertices, normals, a, b, b + ring, a + ring);
                }

            // Ourlet et haut : bande entre les faces avant et arrière, éventails sur les bouts arrondis.
            foreach (int j in new[] { 0, rows })
            {
                Vector3 n = j == 0 ? Vector3.down : Vector3.up;
                int start = vertices.Count;
                for (int i = 0; i < ring; i++)
                {
                    vertices.Add(vertices[j * ring + i]);
                    normals.Add(n);
                    uvs.Add(uvs[j * ring + i]);
                }
                int Back(int i) => start + columns + cap + (columns - i);
                for (int i = 0; i < columns; i++)
                    AddQuad(triangles, vertices, normals, start + i, start + i + 1, Back(i + 1), Back(i));
                foreach (int end in new[] { columns, 0 })
                {
                    int hub = vertices.Count;
                    vertices.Add((vertices[start + end] + vertices[Back(end)]) * 0.5f);
                    normals.Add(n);
                    uvs.Add(uvs[start + end]);
                    // Bout droit : avant, arrondi, arrière ; bout gauche : arrière, arrondi, avant (fin de section).
                    int first = end == columns ? start + columns : Back(0);
                    for (int k = 0; k < cap; k++)
                    {
                        int p = first + k, q = k == cap - 1 && end == 0 ? start : first + k + 1;
                        AddTriangle(triangles, vertices, normals, hub, p, q);
                    }
                }
            }

            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Pavé à facettes franches (normales par face) ajouté à un maillage en cours de construction.</summary>
        static void AddBox(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            for (int a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, w = (a + 2) % 3;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 normal = Vector3.zero;
                    normal[a] = sign;
                    int start = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = Vector3.zero;
                        p[a] = sign * h[a];
                        p[u] = (k == 1 || k == 2 ? 1f : -1f) * h[u];
                        p[w] = (k >= 2 ? 1f : -1f) * h[w];
                        v.Add(center + p);
                        n.Add(normal);
                    }
                    AddQuad(t, v, n, start, start + 1, start + 2, start + 3);
                }
            }
        }

        /// <summary>
        /// Grille de fines barres croisées dans le plan XY (épaisseur selon z, centrée sur l'origine) : cordage de
        /// raquette, grille d'enceinte. Les barres verticales sont devant (+z), les horizontales derrière ; avec
        /// « ellipse », chaque barre s'arrête sur l'ellipse de demi-axes rx, ry, sinon sur le rectangle.
        /// </summary>
        public static Mesh BarGrid(float rx, float ry, float pitch, float bar, bool ellipse)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int dir = 0; dir < 2; dir++)
            {
                float span = dir == 0 ? rx : ry, reach = dir == 0 ? ry : rx;
                int count = Mathf.FloorToInt(span / pitch);
                for (int i = -count; i <= count; i++)
                {
                    float offset = i * pitch, half = reach;
                    if (ellipse)
                    {
                        float k = 1f - (offset / span) * (offset / span);
                        if (k <= 0.01f) continue;
                        half *= Mathf.Sqrt(k);
                    }
                    if (dir == 0) AddBox(vertices, normals, triangles, new Vector3(offset, 0f, bar * 0.5f), new Vector3(bar, half * 2f, bar));
                    else AddBox(vertices, normals, triangles, new Vector3(0f, offset, -bar * 0.5f), new Vector3(half * 2f, bar, bar));
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Cadre rectangulaire (baguette de largeur « rail ») dans le plan XY, épaisseur « depth » selon z, centré :
        /// moulure de cadre photo, rebord en relief des cubes de jeu.
        /// </summary>
        public static Mesh Frame(float width, float height, float rail, float depth, float radius)
        {
            rail = Mathf.Min(rail, Mathf.Min(width, height) * 0.45f);
            Mesh across = RoundedBox(new Vector3(width, rail, depth), radius);
            Mesh upright = RoundedBox(new Vector3(rail, Mathf.Max(height - rail * 2f + 0.004f, 0.002f), depth), radius);
            float y = (height - rail) * 0.5f, x = (width - rail) * 0.5f;
            var parts = new[]
            {
                new CombineInstance { mesh = across, transform = Matrix4x4.Translate(new Vector3(0f, y, 0f)) },
                new CombineInstance { mesh = across, transform = Matrix4x4.Translate(new Vector3(0f, -y, 0f)) },
                new CombineInstance { mesh = upright, transform = Matrix4x4.Translate(new Vector3(x, 0f, 0f)) },
                new CombineInstance { mesh = upright, transform = Matrix4x4.Translate(new Vector3(-x, 0f, 0f)) }
            };
            var mesh = new Mesh();
            mesh.CombineMeshes(parts, true, true);
            Object.DestroyImmediate(across);
            Object.DestroyImmediate(upright);
            return HeightUV(mesh);
        }

        /// <summary>
        /// Dalle de tapis en mousse à bords emboîtables, posée sur y = 0 : chaque bord porte « teeth » dents
        /// trapézoïdales, alternativement en saillie et en creux, de profondeur « tooth ». Deux bords opposés ont le
        /// même tracé, si bien que des dalles identiques s'emboîtent. Bits de « straight » : 1 bord -x, 2 bord +x,
        /// 4 bord -z, 8 bord +z restent droits (bordure du tapis). « gap » : joint entre deux dalles.
        /// </summary>
        public static Mesh PuzzleTile(float size, float height, int teeth, float tooth, float gap, int straight)
        {
            float half = size * 0.5f, cell = size / teeth;
            List<Vector2> Edge(bool flat)
            {
                // Points (abscisse le long du bord, décalage perpendiculaire), de -half à +half.
                var e = new List<Vector2> { new Vector2(-half, 0f) };
                if (!flat)
                    for (int i = 0; i < teeth; i++)
                    {
                        float c0 = -half + i * cell, o = (i % 2 == 0 ? 1f : -1f) * tooth;
                        e.Add(new Vector2(c0 + cell * 0.3f, 0f));
                        e.Add(new Vector2(c0 + cell * 0.38f, o));
                        e.Add(new Vector2(c0 + cell * 0.62f, o));
                        e.Add(new Vector2(c0 + cell * 0.7f, 0f));
                    }
                e.Add(new Vector2(half, 0f));
                return e;
            }

            List<Vector2> bottom = Edge((straight & 4) != 0), right = Edge((straight & 2) != 0),
                top = Edge((straight & 8) != 0), left = Edge((straight & 1) != 0);
            // Contour dans le plan (x, z), sens trigonométrique : bas, droite, haut, gauche.
            var outline = new List<Vector2>();
            for (int i = 0; i < bottom.Count - 1; i++) outline.Add(new Vector2(bottom[i].x, -half + bottom[i].y));
            for (int i = 0; i < right.Count - 1; i++) outline.Add(new Vector2(half + right[i].y, right[i].x));
            for (int i = top.Count - 1; i > 0; i--) outline.Add(new Vector2(top[i].x, half + top[i].y));
            for (int i = left.Count - 1; i > 0; i--) outline.Add(new Vector2(-half + left[i].y, left[i].x));
            float shrink = (size - gap) / size;
            for (int i = 0; i < outline.Count; i++) outline[i] *= shrink;
            return Extrude(outline, height);
        }

        /// <summary>Prisme droit de hauteur « height » sur un contour simple du plan (x, z) ; dessus plein, sans fond.</summary>
        public static Mesh Extrude(List<Vector2> outline, float height)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            int count = outline.Count;
            float area = 0f;
            for (int i = 0; i < count; i++) area += Cross2(outline[i], outline[(i + 1) % count]);

            foreach (Vector2 p in outline)
            {
                vertices.Add(new Vector3(p.x, height, p.y));
                normals.Add(Vector3.up);
            }
            List<int> top = Triangulate(outline);
            for (int i = 0; i + 2 < top.Count; i += 3) AddTriangle(triangles, vertices, normals, top[i], top[i + 1], top[i + 2]);

            for (int i = 0; i < count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % count], e = b - a;
                Vector3 normal = (area > 0f ? new Vector3(e.y, 0f, -e.x) : new Vector3(-e.y, 0f, e.x)).normalized;
                int start = vertices.Count;
                vertices.Add(new Vector3(a.x, 0f, a.y));
                vertices.Add(new Vector3(b.x, 0f, b.y));
                vertices.Add(new Vector3(b.x, height, b.y));
                vertices.Add(new Vector3(a.x, height, a.y));
                for (int k = 0; k < 4; k++) normals.Add(normal);
                AddQuad(triangles, vertices, normals, start, start + 1, start + 2, start + 3);
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return HeightUV(mesh);
        }

        static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Triangulation d'un polygone simple par découpe d'oreilles ; renvoie des triplets d'indices du contour.</summary>
        static List<int> Triangulate(List<Vector2> polygon)
        {
            var result = new List<int>();
            var index = new List<int>();
            float area = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                index.Add(i);
                area += Cross2(polygon[i], polygon[(i + 1) % polygon.Count]);
            }
            if (area < 0f) index.Reverse();

            int guard = polygon.Count * polygon.Count + 16;
            while (index.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < index.Count; i++)
                {
                    int ia = index[(i + index.Count - 1) % index.Count], ib = index[i], ic = index[(i + 1) % index.Count];
                    Vector2 a = polygon[ia], b = polygon[ib], c = polygon[ic];
                    float turn = Cross2(b - a, c - b);
                    // Point aligné avec ses voisins : retiré sans triangle.
                    if (Mathf.Abs(turn) < 1e-7f)
                    {
                        index.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                    if (turn < 0f) continue;
                    bool blocked = false;
                    foreach (int k in index)
                    {
                        if (k == ia || k == ib || k == ic) continue;
                        Vector2 p = polygon[k];
                        if (Cross2(b - a, p - a) > 1e-9f && Cross2(c - b, p - b) > 1e-9f && Cross2(a - c, p - c) > 1e-9f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;
                    result.Add(ia);
                    result.Add(ib);
                    result.Add(ic);
                    index.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (index.Count == 3)
            {
                result.Add(index[0]);
                result.Add(index[1]);
                result.Add(index[2]);
            }
            return result;
        }

        /// <summary>Plan vertical tourné vers -Z, avec coordonnées de texture (écrans, ciel).</summary>
        public static Mesh Quad(float width, float height)
        {
            float x = width * 0.5f, y = height * 0.5f;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(x, y, 0f), new Vector3(-x, y, 0f) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                triangles = new[] { 0, 3, 2, 0, 2, 1 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Nappes de lumière qui partent d'une fenêtre et suivent la direction du soleil jusqu'au sol.</summary>
        public static Mesh LightShafts(float xMin, float xMax, float yMin, float yMax, float z, Vector3 direction, int sheets)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            direction.Normalize();

            for (int i = 0; i < sheets; i++)
            {
                float y = Mathf.Lerp(yMin, yMax, (i + 0.5f) / sheets);
                float travel = y / Mathf.Max(-direction.y, 0.05f);
                Vector3 drop = direction * travel;
                int start = vertices.Count;
                vertices.Add(new Vector3(xMin, y, z));
                vertices.Add(new Vector3(xMax, y, z));
                vertices.Add(new Vector3(xMax, y, z) + drop);
                vertices.Add(new Vector3(xMin, y, z) + drop);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
