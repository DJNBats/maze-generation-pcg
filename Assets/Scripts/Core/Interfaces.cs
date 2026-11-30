using System.Collections.Generic;
using UnityEngine;

namespace MazePCG.Core
{
    /// <summary>Contrato comum a todos os geradores (construtivos e baseados em pesquisa).</summary>
    public interface IMazeGenerator
    {
        string Name { get; }

        /// <summary>"Constructive" ou "Search-based" (usado nas tabelas das experiências).</summary>
        string Family { get; }

        /// <summary>Gera um labirinto determinístico para a mesma seed (necessário para as experiências com 30+ seeds).</summary>
        MazeGrid Generate(int width, int height, int seed);
    }

    /// <summary>Resultado de um algoritmo de resolução, com as métricas pedidas no enunciado (secção 7).</summary>
    public class SolveResult
    {
        public string Solver;
        public bool Success;
        public List<Vector2Int> Path = new List<Vector2Int>();

        /// <summary>Nós expandidos (retirados da fronteira e processados).</summary>
        public int NodesExplored;

        /// <summary>Nós gerados (inseridos na fronteira).</summary>
        public int NodesGenerated;

        /// <summary>Iterações do ciclo principal (inclui entradas obsoletas retiradas da fila de prioridade).</summary>
        public int Iterations;

        /// <summary>Tamanho máximo da fronteira: aproximação do consumo de memória.</summary>
        public int MaxFrontierSize;

        public double ElapsedMs;

        /// <summary>Ordem de expansão dos nós, para animar a exploração no Unity.</summary>
        public List<Vector2Int> VisitOrder = new List<Vector2Int>();

        /// <summary>Número de células do caminho (inclui entrada e saída).</summary>
        public int PathLength => Path.Count;
    }

    /// <summary>Contrato comum aos algoritmos de resolução (BFS, DFS, Dijkstra, A*).</summary>
    public interface IMazeSolver
    {
        string Name { get; }
        SolveResult Solve(MazeGrid maze, Vector2Int start, Vector2Int goal);
    }
}
