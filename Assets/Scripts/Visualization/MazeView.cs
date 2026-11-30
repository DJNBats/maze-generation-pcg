using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Puzzles;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazePCG.Visualization
{
    /// <summary>
    /// Desenha um <see cref="MazeGrid"/> em 3D:
    ///  - chão = um quad com uma textura de W×H píxeis (1 píxel por célula), usada para colorir células
    ///    (entrada, saída, nós explorados, caminho) sem criar milhares de objetos;
    ///  - paredes = cubos combinados numa única mesh (1 draw call mesmo em 60×60).
    /// A célula (x, y) fica centrada em (x + 0.5, 0, y + 0.5): o eixo y do labirinto é o eixo z do mundo.
    /// </summary>
    public class MazeView : MonoBehaviour
    {
        public float WallHeight = 0.6f;
        public float WallThickness = 0.12f;

        public Color FloorColor = new Color(0.93f, 0.93f, 0.90f);
        public Color WallColor = new Color(0.22f, 0.27f, 0.38f);
        public Color StartColor = new Color(0.20f, 0.75f, 0.30f);
        public Color ExitColor = new Color(0.90f, 0.25f, 0.25f);
        public Color VisitedColor = new Color(0.62f, 0.80f, 0.98f);
        public Color PathColor = new Color(1.00f, 0.80f, 0.20f);
        public Color TrailColor = new Color(0.80f, 0.72f, 0.95f);

        /// <summary>Cor de cada par porta/chave (o índice é o id da chave).</summary>
        public static readonly Color[] LockColors =
        {
            new Color(1.00f, 0.55f, 0.10f), new Color(0.85f, 0.25f, 0.85f), new Color(0.10f, 0.75f, 0.85f),
            new Color(0.45f, 0.85f, 0.15f), new Color(0.60f, 0.38f, 0.20f), new Color(0.20f, 0.35f, 0.90f),
            new Color(0.95f, 0.40f, 0.50f), new Color(0.55f, 0.55f, 0.55f)
        };

        public MazeGrid Maze { get; private set; }

        private readonly List<GameObject> doorObjects = new List<GameObject>();
        private readonly List<GameObject> keyObjects = new List<GameObject>();
        private Material[] lockMaterials;

        private GameObject floor;
        private GameObject walls;
        private Texture2D texture;
        private Color32[] pixels;
        private Material floorMaterial;
        private Material wallMaterial;
        private Mesh wallMesh;
        private bool dirty;

        public void Build(MazeGrid maze)
        {
            Maze = maze;
            EnsureMaterials();
            ClearLocks();
            BuildFloor();
            BuildWalls();
            ClearOverlay();
        }

        public Vector3 CellToWorld(Vector2Int c, float y = 0f) =>
            transform.position + new Vector3(c.x + 0.5f, y, c.y + 0.5f);

        /// <summary>Repõe as cores base (chão, entrada e saída).</summary>
        public void ClearOverlay()
        {
            if (Maze == null) return;
            Color32 floorC = FloorColor;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = floorC;
            PaintEndpoints();
            Apply();
        }

        public void SetCell(Vector2Int c, Color color)
        {
            if (Maze == null || !Maze.InBounds(c)) return;
            pixels[Maze.Index(c)] = color;
            dirty = true;
        }

        public void PaintCells(IEnumerable<Vector2Int> cells, Color color)
        {
            foreach (var c in cells) SetCell(c, color);
            PaintEndpoints();
        }

        public void PaintEndpoints()
        {
            if (Maze == null) return;
            pixels[Maze.Index(Maze.Start)] = StartColor;
            pixels[Maze.Index(Maze.Exit)] = ExitColor;
            dirty = true;
        }

        public void Apply()
        {
            if (texture == null) return;
            texture.SetPixels32(pixels);
            texture.Apply(false);
            dirty = false;
        }

        private void LateUpdate()
        {
            if (dirty) Apply();
            foreach (var k in keyObjects)
                if (k != null && k.activeSelf) k.transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
        }

        // ------------------------------------------------------------------ portas e chaves (R09)

        /// <summary>Cria as portas (blocos coloridos na passagem) e as chaves (losangos a rodar) do layout.</summary>
        public void BuildLocks(LockKeyLayout layout)
        {
            ClearLocks();
            if (layout == null || layout.Count == 0 || Maze == null) return;

            if (lockMaterials == null)
            {
                var shader = FindShader("Standard", "Universal Render Pipeline/Lit", "Unlit/Color");
                lockMaterials = new Material[LockColors.Length];
                for (int i = 0; i < LockColors.Length; i++) lockMaterials[i] = new Material(shader) { color = LockColors[i] };
            }

            foreach (var d in layout.Doors)
            {
                var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
                door.name = $"Door {d.KeyId}";
                Destroy(door.GetComponent<Collider>());
                door.transform.SetParent(transform, false);
                var mid = (CellToWorld(d.A) + CellToWorld(d.B)) * 0.5f - transform.position;
                door.transform.localPosition = new Vector3(mid.x, WallHeight * 0.5f, mid.z);
                bool acrossX = d.A.x != d.B.x;
                door.transform.localScale = acrossX
                    ? new Vector3(WallThickness * 1.6f, WallHeight * 0.95f, 0.92f)
                    : new Vector3(0.92f, WallHeight * 0.95f, WallThickness * 1.6f);
                door.GetComponent<MeshRenderer>().sharedMaterial = lockMaterials[d.KeyId % lockMaterials.Length];
                doorObjects.Add(door);
            }

            foreach (var k in layout.Keys)
            {
                var key = GameObject.CreatePrimitive(PrimitiveType.Cube);
                key.name = $"Key {k.Id}";
                Destroy(key.GetComponent<Collider>());
                key.transform.SetParent(transform, false);
                key.transform.localPosition = CellToWorld(k.Cell, 0.35f) - transform.position;
                key.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                key.transform.localScale = Vector3.one * 0.32f;
                key.GetComponent<MeshRenderer>().sharedMaterial = lockMaterials[k.Id % lockMaterials.Length];
                keyObjects.Add(key);
            }
        }

        public void SetDoorVisible(int keyId, bool visible)
        {
            if (keyId >= 0 && keyId < doorObjects.Count) doorObjects[keyId].SetActive(visible);
        }

        public void SetKeyVisible(int keyId, bool visible)
        {
            if (keyId >= 0 && keyId < keyObjects.Count) keyObjects[keyId].SetActive(visible);
        }

        /// <summary>Volta a mostrar todas as portas e chaves (início de uma tentativa).</summary>
        public void ResetLocks()
        {
            foreach (var d in doorObjects) d.SetActive(true);
            foreach (var k in keyObjects) k.SetActive(true);
        }

        private void ClearLocks()
        {
            foreach (var d in doorObjects) Destroy(d);
            foreach (var k in keyObjects) Destroy(k);
            doorObjects.Clear();
            keyObjects.Clear();
        }

        private void EnsureMaterials()
        {
            if (floorMaterial != null) return;
            floorMaterial = new Material(FindShader("Unlit/Texture", "Universal Render Pipeline/Unlit", "Standard"));
            wallMaterial = new Material(FindShader("Standard", "Universal Render Pipeline/Lit", "Unlit/Color")) { color = WallColor };
        }

        private static Shader FindShader(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return Shader.Find("Hidden/InternalErrorShader");
        }

        private void BuildFloor()
        {
            if (floor == null)
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
                floor.name = "Floor";
                Destroy(floor.GetComponent<Collider>());
                floor.transform.SetParent(transform, false);
                floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMaterial;
            }

            floor.transform.localPosition = new Vector3(Maze.Width * 0.5f, 0f, Maze.Height * 0.5f);
            floor.transform.localScale = new Vector3(Maze.Width, Maze.Height, 1f);

            if (texture == null || texture.width != Maze.Width || texture.height != Maze.Height)
            {
                if (texture != null) Destroy(texture);
                texture = new Texture2D(Maze.Width, Maze.Height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "MazeCells"
                };
                pixels = new Color32[Maze.CellCount];
            }
            floorMaterial.mainTexture = texture;
        }

        private void BuildWalls()
        {
            if (walls == null)
            {
                walls = new GameObject("Walls", typeof(MeshFilter), typeof(MeshRenderer));
                walls.transform.SetParent(transform, false);
                walls.GetComponent<MeshRenderer>().sharedMaterial = wallMaterial;
            }

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);

            var parts = new List<CombineInstance>();
            float h = WallHeight, t = WallThickness;

            void Add(Vector3 center, Vector3 size) =>
                parts.Add(new CombineInstance { mesh = cubeMesh, transform = Matrix4x4.TRS(center, Quaternion.identity, size) });

            for (int y = 0; y < Maze.Height; y++)
            for (int x = 0; x < Maze.Width; x++)
            {
                var c = new Vector2Int(x, y);
                if (Maze.HasWall(c, Wall.North)) Add(new Vector3(x + 0.5f, h * 0.5f, y + 1f), new Vector3(1f + t, h, t));
                if (Maze.HasWall(c, Wall.East)) Add(new Vector3(x + 1f, h * 0.5f, y + 0.5f), new Vector3(t, h, 1f + t));
                if (y == 0 && Maze.HasWall(c, Wall.South)) Add(new Vector3(x + 0.5f, h * 0.5f, y), new Vector3(1f + t, h, t));
                if (x == 0 && Maze.HasWall(c, Wall.West)) Add(new Vector3(x, h * 0.5f, y + 0.5f), new Vector3(t, h, 1f + t));
            }

            if (wallMesh == null)
            {
                wallMesh = new Mesh { name = "MazeWalls", indexFormat = IndexFormat.UInt32 };
                walls.GetComponent<MeshFilter>().sharedMesh = wallMesh;
            }
            wallMesh.Clear();
            wallMesh.CombineMeshes(parts.ToArray(), true, true);
            wallMesh.RecalculateBounds();
        }

        /// <summary>Câmara ortográfica vista de cima, ajustada para o labirinto caber à direita do painel da UI.</summary>
        public void FitCamera(Camera cam, float leftPanelPixels)
        {
            if (cam == null || Maze == null) return;
            const float margin = 1f;
            float usableW = Mathf.Max(100f, Screen.width - leftPanelPixels);
            float sizeForWidth = (Maze.Width + 2 * margin) * Screen.height / (2f * usableW);
            float sizeForHeight = (Maze.Height + 2 * margin) * 0.5f;
            float size = Mathf.Max(sizeForWidth, sizeForHeight);
            float worldPerPixel = 2f * size / Screen.height;

            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var center = transform.position + new Vector3(Maze.Width * 0.5f, 0f, Maze.Height * 0.5f);
            cam.transform.position = center + new Vector3(-leftPanelPixels * 0.5f * worldPerPixel, 50f, 0f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (wallMesh != null) Destroy(wallMesh);
            if (floorMaterial != null) Destroy(floorMaterial);
            if (wallMaterial != null) Destroy(wallMaterial);
            if (lockMaterials != null)
                foreach (var m in lockMaterials) Destroy(m);
        }
    }
}
