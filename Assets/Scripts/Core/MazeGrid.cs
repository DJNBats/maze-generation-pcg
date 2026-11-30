using System;
using System.Collections.Generic;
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

    /// <summary>
    /// Representação do labirinto como grelha de células com paredes.
    /// Independente da visualização: os geradores e solvers só trabalham sobre esta classe.
    /// </summary>
    [Serializable]
    public class MazeGrid
    {
        public readonly int Width;
        public readonly int Height;
        public Vector2Int Start;
        public Vector2Int Exit;

        private readonly Wall[] walls;

        public static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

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

        /// <summary>Coloca todas as paredes (ponto de partida dos algoritmos construtivos).</summary>
        public void Reset()
        {
            for (int i = 0; i < walls.Length; i++) walls[i] = Wall.All;
        }

        public int CellCount => Width * Height;
        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;
        public int Index(Vector2Int c) => c.y * Width + c.x;
        public Vector2Int FromIndex(int i) => new Vector2Int(i % Width, i / Width);

        public Wall GetWalls(Vector2Int c) => walls[Index(c)];
        public bool HasWall(Vector2Int c, Wall w) => (walls[Index(c)] & w) != 0;

        /// <summary>Abre (remove) a parede entre duas células adjacentes.</summary>
        public void Carve(Vector2Int a, Vector2Int b) => SetPassage(a, b, true);

        /// <summary>Fecha (coloca) a parede entre duas células adjacentes.</summary>
        public void Block(Vector2Int a, Vector2Int b) => SetPassage(a, b, false);

        public bool IsOpen(Vector2Int a, Vector2Int b)
        {
            if (!InBounds(a) || !InBounds(b)) return false;
            return !HasWall(a, WallTowards(b - a));
        }

        /// <summary>Vizinhos acessíveis (sem parede entre eles).</summary>
        public IEnumerable<Vector2Int> OpenNeighbours(Vector2Int c)
        {
            foreach (var d in Directions)
            {
                var n = c + d;
                if (InBounds(n) && !HasWall(c, WallTowards(d))) yield return n;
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

        public int OpenCount(Vector2Int c)
        {
            int n = 0;
            foreach (var _ in OpenNeighbours(c)) n++;
            return n;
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

        private void SetPassage(Vector2Int a, Vector2Int b, bool open)
        {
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
