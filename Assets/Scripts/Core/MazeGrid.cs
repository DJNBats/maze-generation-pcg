using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MazePCG.Core
{
    /// <summary>Paredes de uma célula, como máscara de bits.</summary>
    [Flags]
    public enum Wall : byte
    {
        None  = 0,
        North = 1,
        East  = 2,
        South = 4,
        West  = 8,
        All   = North | East | South | West
    }

    /// <summary>Ligação (parede interna) entre duas células adjacentes.</summary>
    public readonly struct Edge
    {
        public readonly Vector2Int A;
        public readonly Vector2Int B;

        public Edge(Vector2Int a, Vector2Int b)
        {
            A = a;
            B = b;
        }

        public override string ToString() => $"{A}-{B}";
    }

    /// <summary>
    /// Representação do labirinto como grelha de células com paredes (y cresce para norte).
    /// Independente da visualização: os geradores, solvers e métricas só trabalham sobre esta classe.
    /// As paredes do contorno nunca são removidas.
    /// </summary>
    [Serializable]
    public class MazeGrid
    {
        public readonly int Width;
        public readonly int Height;
        public Vector2Int Start;
        public Vector2Int Exit;

        private readonly Wall[] walls;

        /// <summary>Direções pela ordem Norte, Este, Sul, Oeste (o índice coincide com <see cref="DirectionWalls"/>).</summary>
        public static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        public static readonly Wall[] DirectionWalls = { Wall.North, Wall.East, Wall.South, Wall.West };

        public MazeGrid(int width, int height)
        {
            if (width < 2 || height < 2) throw new ArgumentException("Dimensão mínima 2x2");
            Width = width;
            Height = height;
            walls = new Wall[width * height];
            Reset();
            Start = new Vector2Int(0, 0);
            Exit = new Vector2Int(width - 1, height - 1);
        }

        public int CellCount => Width * Height;

        /// <summary>Número de paredes internas (arestas possíveis do grafo).</summary>
        public int InternalEdgeCount => (Width - 1) * Height + Width * (Height - 1);

        /// <summary>Coloca todas as paredes (ponto de partida dos algoritmos construtivos de "escavação").</summary>
        public void Reset()
        {
            for (int i = 0; i < walls.Length; i++) walls[i] = Wall.All;
        }

        /// <summary>Remove todas as paredes internas (ponto de partida da Recursive Division).</summary>
        public void OpenAllInternal()
        {
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var w = Wall.All;
                if (y < Height - 1) w &= ~Wall.North;
                if (x < Width - 1) w &= ~Wall.East;
                if (y > 0) w &= ~Wall.South;
                if (x > 0) w &= ~Wall.West;
                walls[y * Width + x] = w;
            }
        }

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;
        public int Index(Vector2Int c) => c.y * Width + c.x;
        public Vector2Int FromIndex(int i) => new Vector2Int(i % Width, i / Width);

        public Wall GetWalls(Vector2Int c) => walls[Index(c)];
        public Wall GetWalls(int index) => walls[index];
        public bool HasWall(Vector2Int c, Wall w) => (walls[Index(c)] & w) != 0;
        public bool HasWall(int index, Wall w) => (walls[index] & w) != 0;

        /// <summary>Abre (remove) a parede entre duas células adjacentes.</summary>
        public void Carve(Vector2Int a, Vector2Int b) => SetPassage(a, b, true);

        /// <summary>Fecha (coloca) a parede entre duas células adjacentes.</summary>
        public void Block(Vector2Int a, Vector2Int b) => SetPassage(a, b, false);

        public bool IsOpen(Vector2Int a, Vector2Int b)
        {
            if (!InBounds(a) || !InBounds(b)) return false;
            var d = b - a;
            if (Math.Abs(d.x) + Math.Abs(d.y) != 1) return false;
            return !HasWall(a, WallTowards(d));
        }

        /// <summary>Número de passagens abertas de uma célula (1 = beco sem saída, 2 = corredor, 3+ = interseção).</summary>
        public int Degree(int index)
        {
            int closed = 0;
            int w = (int)walls[index];
            for (int b = 0; b < 4; b++) closed += (w >> b) & 1;
            return 4 - closed;
        }

        public int Degree(Vector2Int c) => Degree(Index(c));

        /// <summary>
        /// Índice do vizinho na direção <paramref name="dir"/> (0=N, 1=E, 2=S, 3=W) se houver passagem; caso contrário -1.
        /// Versão sem alocações usada pelos solvers e pelas métricas.
        /// </summary>
        public int OpenNeighbourIndex(int index, int dir)
        {
            if ((walls[index] & DirectionWalls[dir]) != 0) return -1;
            int x = index % Width, y = index / Width;
            switch (dir)
            {
                case 0: return y + 1 < Height ? index + Width : -1;
                case 1: return x + 1 < Width ? index + 1 : -1;
                case 2: return y > 0 ? index - Width : -1;
                default: return x > 0 ? index - 1 : -1;
            }
        }

        /// <summary>Vizinhos acessíveis (sem parede entre eles).</summary>
        public IEnumerable<Vector2Int> OpenNeighbours(Vector2Int c)
        {
            for (int d = 0; d < 4; d++)
            {
                var n = c + Directions[d];
                if (InBounds(n) && !HasWall(c, DirectionWalls[d])) yield return n;
            }
        }

        /// <summary>Todos os vizinhos dentro da grelha, independentemente das paredes.</summary>
        public IEnumerable<Vector2Int> AllNeighbours(Vector2Int c)
        {
            foreach (var d in Directions)
            {
                var n = c + d;
                if (InBounds(n)) yield return n;
            }
        }

        /// <summary>Todas as paredes internas, por ordem fixa (linha a linha). Usado pelo Kruskal e pelo genoma do GA.</summary>
        public List<Edge> InternalEdges()
        {
            var list = new List<Edge>(InternalEdgeCount);
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var c = new Vector2Int(x, y);
                if (x < Width - 1) list.Add(new Edge(c, new Vector2Int(x + 1, y)));
                if (y < Height - 1) list.Add(new Edge(c, new Vector2Int(x, y + 1)));
            }
            return list;
        }

        /// <summary>Número de passagens internas abertas (arestas do grafo).</summary>
        public int OpenEdgeCount()
        {
            int count = 0;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (x < Width - 1 && (walls[i] & Wall.East) == 0) count++;
                if (y < Height - 1 && (walls[i] & Wall.North) == 0) count++;
            }
            return count;
        }

        /// <summary>Número de paredes internas diferentes entre dois labirintos do mesmo tamanho (distância de Hamming).</summary>
        public int EdgeDifferences(MazeGrid other)
        {
            if (other.Width != Width || other.Height != Height)
                throw new ArgumentException("Os labirintos têm dimensões diferentes");
            int diff = 0;
            for (int i = 0; i < walls.Length; i++)
            {
                var a = walls[i] & (Wall.North | Wall.East);
                var b = other.walls[i] & (Wall.North | Wall.East);
                int x = i % Width, y = i / Width;
                if (x < Width - 1 && (a & Wall.East) != (b & Wall.East)) diff++;
                if (y < Height - 1 && (a & Wall.North) != (b & Wall.North)) diff++;
            }
            return diff;
        }

        public MazeGrid Clone()
        {
            var m = new MazeGrid(Width, Height) { Start = Start, Exit = Exit };
            Array.Copy(walls, m.walls, walls.Length);
            return m;
        }

        public static Wall WallTowards(Vector2Int dir)
        {
            if (dir == Vector2Int.up) return Wall.North;
            if (dir == Vector2Int.right) return Wall.East;
            if (dir == Vector2Int.down) return Wall.South;
            if (dir == Vector2Int.left) return Wall.West;
            throw new ArgumentException($"Células não adjacentes: {dir}");
        }

        /// <summary>Desenho em texto (útil para debug, testes e para o relatório). O norte fica em cima.</summary>
        public string ToAscii(ICollection<Vector2Int> path = null)
        {
            var sb = new StringBuilder();
            for (int y = Height - 1; y >= 0; y--)
            {
                sb.Append('+');
                for (int x = 0; x < Width; x++)
                    sb.Append(HasWall(new Vector2Int(x, y), Wall.North) ? "---+" : "   +");
                sb.AppendLine();

                for (int x = 0; x < Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    sb.Append(HasWall(c, Wall.West) ? '|' : ' ');
                    if (c == Start) sb.Append(" S ");
                    else if (c == Exit) sb.Append(" E ");
                    else if (path != null && path.Contains(c)) sb.Append(" . ");
                    else sb.Append("   ");
                }
                sb.Append(HasWall(new Vector2Int(Width - 1, y), Wall.East) ? '|' : ' ');
                sb.AppendLine();
            }
            sb.Append('+');
            for (int x = 0; x < Width; x++)
                sb.Append(HasWall(new Vector2Int(x, 0), Wall.South) ? "---+" : "   +");
            sb.AppendLine();
            return sb.ToString();
        }

        private void SetPassage(Vector2Int a, Vector2Int b, bool open)
        {
            if (!InBounds(a) || !InBounds(b)) throw new ArgumentOutOfRangeException($"Fora da grelha: {a} / {b}");
            var d = b - a;
            var wa = WallTowards(d);
            var wb = WallTowards(-d);
            if (open)
            {
                walls[Index(a)] &= ~wa;
                walls[Index(b)] &= ~wb;
            }
            else
            {
                walls[Index(a)] |= wa;
                walls[Index(b)] |= wb;
            }
        }
    }
}
