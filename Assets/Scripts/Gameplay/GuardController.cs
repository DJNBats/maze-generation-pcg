using MazePCG.Core;
using MazePCG.Npcs;
using MazePCG.Visualization;
using UnityEngine;

namespace MazePCG.Gameplay
{
    /// <summary>
    /// Representação visual de um <see cref="GuardAgent"/> (R10): cápsula que desliza entre células e muda de cor
    /// conforme o estado (patrulha, perseguição, busca, regresso). A decisão é toda feita pelo agente.
    /// </summary>
    public class GuardController : MonoBehaviour
    {
        public static readonly Color PatrolColor = new Color(0.95f, 0.78f, 0.15f);
        public static readonly Color ChaseColor = new Color(0.92f, 0.12f, 0.12f);
        public static readonly Color SearchColor = new Color(0.98f, 0.48f, 0.10f);
        public static readonly Color ReturnColor = new Color(0.55f, 0.60f, 0.72f);

        public float VisualSpeed = 9f;

        public GuardAgent Agent { get; private set; }

        private MazeGrid maze;
        private MazeView view;
        private Material material;

        public static GuardController Create(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Guard";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(0.5f, 0.35f, 0.5f);
            var controller = go.AddComponent<GuardController>();
            controller.material = go.GetComponent<MeshRenderer>().material;
            return controller;
        }

        public void Init(GuardAgent agent, MazeGrid maze, MazeView view)
        {
            Agent = agent;
            this.maze = maze;
            this.view = view;
            transform.position = Target();
            UpdateColor();
        }

        public void Tick(int playerCell, PassFunc pass)
        {
            Agent.Tick(maze, playerCell, pass);
            UpdateColor();
        }

        public static Color ColorFor(GuardState state)
        {
            switch (state)
            {
                case GuardState.Chase: return ChaseColor;
                case GuardState.Search: return SearchColor;
                case GuardState.Return: return ReturnColor;
                default: return PatrolColor;
            }
        }

        private Vector3 Target() => view.CellToWorld(maze.FromIndex(Agent.Cell), 0.35f);

        private void UpdateColor()
        {
            if (material != null) material.color = ColorFor(Agent.State);
        }

        private void Update()
        {
            if (Agent == null) return;
            transform.position = Vector3.MoveTowards(transform.position, Target(), VisualSpeed * Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
