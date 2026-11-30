using System.Collections.Generic;
using UnityEngine;

namespace MazePCG.Core
{
    /// <summary>Contrato comum a todos os geradores (construtivos e baseados em pesquisa).</summary>
    public interface IMazeGenerator
    {
        string Name { get; }
        /// <summary>Gera um labirinto determinístico para a mesma seed (necessário para as experiências com 30+ seeds).</summary>
        MazeGrid Generate(int width, int height, int seed);
    }

    /// <summary>Resultado de um algoritmo de resolução, com as métricas pedidas no enunciado (secção 7).</summary>
    public class SolveResult
    {
        public bool Success;
        public List<Vector2Int> Path = new List<Vector2Int>();
        public int NodesExplored;
        public int Iterations;
        public int MaxFrontierSize;   // aproximação do consumo de memória
        public double ElapsedMs;
        public List<Vector2Int> VisitOrder = new List<Vector2Int>(); // para animar a exploração no Unity

        public int PathLength => Path.Count;
    }

    /// <summary>Contrato comum aos algoritmos de resolução (BFS, A*, Dijkstra, ...).</summary>
    public interface IMazeSolver
    {
        string Name { get; }
        SolveResult Solve(MazeGrid maze, Vector2Int start, Vector2Int goal);
    }
}
