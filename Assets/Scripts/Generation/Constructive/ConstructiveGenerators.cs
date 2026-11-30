using System.Collections.Generic;
using MazePCG.Core;
using UnityEngine;
using Random = System.Random;

namespace MazePCG.Generation
{
    /// <summary>
    /// Base dos geradores construtivos: uma única passagem, sem avaliação nem retrocesso sobre o resultado.
    /// Todos produzem labirintos "perfeitos" (árvores de cobertura): existe exatamente um caminho entre
    /// quaisquer duas células, o que garante R03 por construção.
    /// </summary>
    public abstract class ConstructiveGenerator : IMazeGenerator
    {
        public abstract string Name { get; }
        public string Family => "Constructive";

        public MazeGrid Generate(int width, int height, int seed)
        {
            var maze = new MazeGrid(width, height);
            Carve(maze, new Random(seed));
            return maze;
        }

        protected abstract void Carve(MazeGrid maze, Random rng);
    }

    /// <summary>
    /// Recursive Backtracker (DFS aleatório). Implementado de forma iterativa com uma pilha explícita para não
    /// rebentar a pilha de chamadas em labirintos grandes.
    /// Característica: corredores longos e sinuosos, poucos ramos e poucos becos sem saída ("river factor" alto).
    /// </summary>
    public sealed class RecursiveBacktrackerGenerator : ConstructiveGenerator
    {
        public override string Name => "Recursive Backtracker";

        protected override void Carve(MazeGrid maze, Random rng)
        {
            var visited = new bool[maze.CellCount];
            var stack = new Stack<Vector2Int>();
            var options = new List<Vector2Int>(4);

            var start = new Vector2Int(rng.Next(maze.Width), rng.Next(maze.Height));
            visited[maze.Index(start)] = true;
            stack.Push(start);

            while (stack.Count > 0)
            {
                var current = stack.Peek();
                options.Clear();
                foreach (var d in MazeGrid.Directions)
                {
                    var n = current + d;
                    if (maze.InBounds(n) && !visited[maze.Index(n)]) options.Add(n);
                }

                if (options.Count == 0)
                {
                    stack.Pop(); // beco: retrocede (backtrack)
                    continue;
                }

                var next = options[rng.Next(options.Count)];
                maze.Carve(current, next);
                visited[maze.Index(next)] = true;
                stack.Push(next);
            }
        }
    }

    /// <summary>
    /// Prim aleatório (versão com "células de fronteira"): o labirinto cresce a partir de uma célula, escolhendo
    /// em cada passo uma célula aleatória da fronteira e ligando-a a um vizinho já pertencente ao labirinto.
    /// Característica: muitos ramos curtos e muitos becos sem saída; caminhos de solução relativamente curtos.
    /// </summary>
    public sealed class PrimGenerator : ConstructiveGenerator
    {
        public override string Name => "Randomized Prim";

        protected override void Carve(MazeGrid maze, Random rng)
        {
            var inMaze = new bool[maze.CellCount];
            var inFrontier = new bool[maze.CellCount];
            var frontier = new List<Vector2Int>();
            var options = new List<Vector2Int>(4);

            void Mark(Vector2Int c)
            {
                inMaze[maze.Index(c)] = true;
                foreach (var d in MazeGrid.Directions)
                {
                    var n = c + d;
                    if (!maze.InBounds(n)) continue;
                    int i = maze.Index(n);
                    if (inMaze[i] || inFrontier[i]) continue;
                    inFrontier[i] = true;
                    frontier.Add(n);
                }
            }

            Mark(new Vector2Int(rng.Next(maze.Width), rng.Next(maze.Height)));

            while (frontier.Count > 0)
            {
                int k = rng.Next(frontier.Count);
                var cell = frontier[k];
                frontier[k] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);

                options.Clear();
                foreach (var d in MazeGrid.Directions)
                {
                    var n = cell + d;
                    if (maze.InBounds(n) && inMaze[maze.Index(n)]) options.Add(n);
                }

                maze.Carve(cell, options[rng.Next(options.Count)]);
                Mark(cell);
            }
        }
    }

    /// <summary>
    /// Kruskal aleatório: percorre todas as paredes internas por ordem aleatória e remove cada uma que ligue dois
    /// conjuntos ainda não ligados (Union-Find). Característica: textura semelhante ao Prim, muitos becos curtos.
    /// </summary>
    public sealed class KruskalGenerator : ConstructiveGenerator
    {
        public override string Name => "Randomized Kruskal";

        protected override void Carve(MazeGrid maze, Random rng)
        {
            var edges = maze.InternalEdges();
            rng.Shuffle(edges);
            var sets = new UnionFind(maze.CellCount);
            foreach (var e in edges)
                if (sets.Union(maze.Index(e.A), maze.Index(e.B)))
                    maze.Carve(e.A, e.B);
        }
    }

    /// <summary>
    /// Recursive Division ("adicionar paredes"): parte de uma sala vazia e divide-a recursivamente com uma parede
    /// com uma única abertura. Característica: corredores longos e retos e estrutura hierárquica em "caixas".
    /// Implementado com pilha explícita.
    /// </summary>
    public sealed class RecursiveDivisionGenerator : ConstructiveGenerator
    {
        public override string Name => "Recursive Division";

        private struct Region
        {
            public int X, Y, W, H;
        }

        protected override void Carve(MazeGrid maze, Random rng)
        {
            maze.OpenAllInternal();
            var stack = new Stack<Region>();
            stack.Push(new Region { X = 0, Y = 0, W = maze.Width, H = maze.Height });

            while (stack.Count > 0)
            {
                var r = stack.Pop();
                if (r.W < 2 || r.H < 2) continue;

                bool horizontal = r.W < r.H || (r.W == r.H && rng.Next(2) == 0);
                if (horizontal)
                {
                    // parede entre as linhas y0+wy e y0+wy+1, com uma passagem na coluna px
                    int wy = rng.Next(r.H - 1);
                    int px = r.X + rng.Next(r.W);
                    for (int x = r.X; x < r.X + r.W; x++)
                        if (x != px) maze.Block(new Vector2Int(x, r.Y + wy), new Vector2Int(x, r.Y + wy + 1));
                    stack.Push(new Region { X = r.X, Y = r.Y, W = r.W, H = wy + 1 });
                    stack.Push(new Region { X = r.X, Y = r.Y + wy + 1, W = r.W, H = r.H - wy - 1 });
                }
                else
                {
                    int wx = rng.Next(r.W - 1);
                    int py = r.Y + rng.Next(r.H);
                    for (int y = r.Y; y < r.Y + r.H; y++)
                        if (y != py) maze.Block(new Vector2Int(r.X + wx, y), new Vector2Int(r.X + wx + 1, y));
                    stack.Push(new Region { X = r.X, Y = r.Y, W = wx + 1, H = r.H });
                    stack.Push(new Region { X = r.X + wx + 1, Y = r.Y, W = r.W - wx - 1, H = r.H });
                }
            }
        }
    }
}
