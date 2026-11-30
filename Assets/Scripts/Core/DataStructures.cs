using System;

namespace MazePCG.Core
{
    /// <summary>Union-Find (conjuntos disjuntos) com compressão de caminho e união por rank. Usado pelo Kruskal e pelo GA.</summary>
    public sealed class UnionFind
    {
        private readonly int[] parent;
        private readonly byte[] rank;

        public UnionFind(int size)
        {
            parent = new int[size];
            rank = new byte[size];
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < parent.Length; i++)
            {
                parent[i] = i;
                rank[i] = 0;
            }
        }

        public int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        /// <summary>Une os conjuntos de a e b. Devolve false se já estavam ligados (a aresta criaria um ciclo).</summary>
        public bool Union(int a, int b)
        {
            int ra = Find(a), rb = Find(b);
            if (ra == rb) return false;
            if (rank[ra] < rank[rb]) (ra, rb) = (rb, ra);
            parent[rb] = ra;
            if (rank[ra] == rank[rb]) rank[ra]++;
            return true;
        }
    }

    /// <summary>
    /// Fila de prioridade mínima (heap binário) de índices de células.
    /// Desempate: menor <c>tie</c> e depois ordem de inserção (FIFO), para resultados determinísticos.
    /// </summary>
    public sealed class MinHeap
    {
        private struct Node
        {
            public int Item;
            public float Key;
            public float Tie;
            public int Seq;
        }

        private Node[] data;
        private int count;
        private int seq;

        public MinHeap(int capacity = 16)
        {
            data = new Node[Math.Max(4, capacity)];
        }

        public int Count => count;

        public void Clear()
        {
            count = 0;
            seq = 0;
        }

        public void Push(int item, float key, float tie = 0f)
        {
            if (count == data.Length) Array.Resize(ref data, data.Length * 2);
            data[count] = new Node { Item = item, Key = key, Tie = tie, Seq = seq++ };
            SiftUp(count++);
        }

        public int Pop()
        {
            if (count == 0) throw new InvalidOperationException("Heap vazio");
            int item = data[0].Item;
            data[0] = data[--count];
            if (count > 0) SiftDown(0);
            return item;
        }

        private static bool Less(in Node a, in Node b)
        {
            if (a.Key != b.Key) return a.Key < b.Key;
            if (a.Tie != b.Tie) return a.Tie < b.Tie;
            return a.Seq < b.Seq;
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (!Less(data[i], data[p])) break;
                (data[i], data[p]) = (data[p], data[i]);
                i = p;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < count && Less(data[l], data[m])) m = l;
                if (r < count && Less(data[r], data[m])) m = r;
                if (m == i) return;
                (data[i], data[m]) = (data[m], data[i]);
                i = m;
            }
        }
    }

    /// <summary>Utilitários de aleatoriedade sobre System.Random (determinístico por seed).</summary>
    public static class RandomExtensions
    {
        public static void Shuffle<T>(this Random rng, System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Amostra de uma normal N(0,1) (Box-Muller).</summary>
        public static double NextGaussian(this Random rng)
        {
            double u1 = 1.0 - rng.NextDouble();
            double u2 = rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
