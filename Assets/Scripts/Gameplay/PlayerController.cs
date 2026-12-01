using System;
using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Metrics;
using MazePCG.Puzzles;
using MazePCG.Visualization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MazePCG.Gameplay
{
    /// <summary>
    /// Jogador que se move célula a célula (setas ou WASD; manter premido repete o movimento).
    /// Regista as métricas de navegação pedidas na secção 9 do enunciado: tempo, movimentos, entradas em becos
    /// sem saída, recuos e células visitadas.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public float RepeatDelay = 0.22f;
        public float RepeatInterval = 0.09f;
        public float VisualSpeed = 14f;

        public PlayerRunStats Stats { get; private set; }
        public Vector2Int Cell { get; private set; }
        public bool Running { get; private set; }

        /// <summary>Chamado quando o jogador chega à saída.</summary>
        public event Action<PlayerRunStats> Finished;

        private MazeGrid maze;
        private MazeView view;
        private LockKeyLayout locks;
        private int keyMask;
        private Vector2Int previous;
        private readonly HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        private float startTime = -1f;
        private Vector2Int heldDir;
        private float nextRepeat;

        public void Begin(MazeGrid maze, MazeView view, PlayerRunStats stats, LockKeyLayout locks = null)
        {
            this.maze = maze;
            this.view = view;
            this.locks = locks;
            keyMask = 0;
            stats.Doors = locks?.Count ?? 0;
            view.ResetLocks();
            Stats = stats;
            Cell = maze.Start;
            previous = new Vector2Int(-1, -1);
            visited.Clear();
            visited.Add(Cell);
            Stats.UniqueCellsVisited = 1;
            startTime = -1f;
            Running = true;
            transform.position = view.CellToWorld(Cell, 0.3f);
        }

        /// <summary>Termina a tentativa sem chegar à saída (desistência).</summary>
        public void GiveUp()
        {
            if (!Running) return;
            Running = false;
            Stats.Completed = false;
            Stats.TimeSeconds = Elapsed;
            Finished?.Invoke(Stats);
        }

        /// <summary>Termina a tentativa porque um guarda apanhou o jogador (R10).</summary>
        public void Caught()
        {
            if (!Running) return;
            Running = false;
            Stats.Completed = false;
            Stats.CaughtByGuard = true;
            Stats.TimeSeconds = Elapsed;
            Finished?.Invoke(Stats);
        }

        /// <summary>Termina a tentativa porque foi atingido o limite de tempo da sessão de teste (R12).</summary>
        public void TimeOut()
        {
            if (!Running) return;
            Running = false;
            Stats.Completed = false;
            Stats.TimedOut = true;
            Stats.TimeSeconds = Elapsed;
            Finished?.Invoke(Stats);
        }

        /// <summary>O jogador já apanhou a chave com este id (a porta correspondente está aberta).</summary>
        public bool HasKey(int id) => id >= 0 && id < 31 && (keyMask & (1 << id)) != 0;

        public float Elapsed => startTime < 0f ? 0f : Time.time - startTime;

        private void Update()
        {
            if (maze == null) return;

            var target = view.CellToWorld(Cell, 0.3f);
            transform.position = Vector3.MoveTowards(transform.position, target, VisualSpeed * Time.deltaTime);

            if (!Running) return;
            Stats.TimeSeconds = Elapsed;

            var dir = ReadDirection();
            if (dir == Vector2Int.zero)
            {
                heldDir = Vector2Int.zero;
                return;
            }

            if (dir != heldDir)
            {
                heldDir = dir;
                nextRepeat = Time.time + RepeatDelay;
                TryMove(dir);
            }
            else if (Time.time >= nextRepeat)
            {
                nextRepeat = Time.time + RepeatInterval;
                TryMove(dir);
            }
        }

        private static Vector2Int ReadDirection()
        {
            var k = Keyboard.current;
            if (k == null) return Vector2Int.zero;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) return Vector2Int.up;
            if (k.downArrowKey.isPressed || k.sKey.isPressed) return Vector2Int.down;
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) return Vector2Int.left;
            if (k.rightArrowKey.isPressed || k.dKey.isPressed) return Vector2Int.right;
            return Vector2Int.zero;
        }

        private void TryMove(Vector2Int dir)
        {
            var next = Cell + dir;
            if (!maze.IsOpen(Cell, next)) return;

            int door = locks != null && locks.Count > 0 ? locks.DoorBetween(maze, maze.Index(Cell), maze.Index(next)) : -1;
            if (door >= 0 && (keyMask & (1 << door)) == 0)
            {
                Stats.LockedDoorBumps++; // porta trancada: falta a chave
                return;
            }

            if (startTime < 0f) startTime = Time.time;
            Stats.Moves++;
            if (next == previous) Stats.Backtracks++;
            if (next != maze.Exit && maze.Degree(next) == 1) Stats.DeadEndEntries++;
            if (visited.Add(next)) Stats.UniqueCellsVisited++;

            view.SetCell(Cell, view.TrailColor);
            view.PaintEndpoints();
            previous = Cell;
            Cell = next;

            int key = locks != null && locks.Count > 0 ? locks.KeyAt(maze, maze.Index(Cell)) : -1;
            if (key >= 0 && (keyMask & (1 << key)) == 0)
            {
                keyMask |= 1 << key;
                Stats.KeysCollected++;
                view.SetKeyVisible(key, false);
                view.SetDoorVisible(key, false); // a porta correspondente abre-se
            }

            if (Cell == maze.Exit)
            {
                Running = false;
                Stats.Completed = true;
                Stats.TimeSeconds = Elapsed;
                Finished?.Invoke(Stats);
            }
        }
    }
}
