using System;
using System.Collections.Generic;
using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Grafo de puntos de paso sobre el plano del suelo: las calles de Puerto Sur para el GPS y los recorridos de adentro de
    /// un local para las personas. Es lógica pura: no sabe nada de la escena (el constructor de la escena lo llena con los
    /// mismos números con que dibuja las calles). Las aristas son de doble mano y se pueden cortar (obra, accidente).
    /// </summary>
    public sealed class WaypointGraph
    {
        public readonly struct Edge
        {
            public Edge(int to, float length, string street)
            {
                To = to;
                Length = length;
                Street = street;
            }

            public int To { get; }
            public float Length { get; }
            public string Street { get; }
        }

        private readonly List<Vector3> _positions = new();
        private readonly List<string> _names = new();
        private readonly List<List<Edge>> _edges = new();
        private readonly HashSet<long> _blocked = new();

        public int Count => _positions.Count;

        public Vector3 Position(int node) => _positions[node];

        public string Name(int node) => _names[node];

        public IReadOnlyList<Edge> EdgesOf(int node) => _edges[node];

        public int AddNode(Vector3 position, string name = null)
        {
            _positions.Add(position);
            _names.Add(name ?? string.Empty);
            _edges.Add(new List<Edge>());
            return _positions.Count - 1;
        }

        /// <summary>Une dos puntos con un tramo de doble mano. <paramref name="street"/> es el nombre de la calle de ese tramo.</summary>
        public void Connect(int a, int b, string street = null)
        {
            if (a == b) throw new ArgumentException("Un tramo no puede unir un punto con sí mismo.");
            var length = Flat(_positions[a], _positions[b]);
            _edges[a].Add(new Edge(b, length, street ?? string.Empty));
            _edges[b].Add(new Edge(a, length, street ?? string.Empty));
        }

        /// <summary>Corta o vuelve a abrir el tramo entre dos puntos (el GPS busca otro camino).</summary>
        public void SetBlocked(int a, int b, bool blocked)
        {
            if (blocked)
            {
                _blocked.Add(Key(a, b));
                _blocked.Add(Key(b, a));
            }
            else
            {
                _blocked.Remove(Key(a, b));
                _blocked.Remove(Key(b, a));
            }
        }

        public bool IsBlocked(int a, int b) => _blocked.Contains(Key(a, b));

        /// <summary>Calle del tramo entre dos puntos unidos (vacío si no están unidos).</summary>
        public string StreetBetween(int a, int b)
        {
            foreach (var edge in _edges[a])
                if (edge.To == b) return edge.Street;
            return string.Empty;
        }

        /// <summary>El punto más cercano en el plano (ignora la altura). −1 si el grafo está vacío.</summary>
        public int Nearest(Vector3 position)
        {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _positions.Count; i++)
            {
                var d = Flat(position, _positions[i]);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// Busca el camino más corto (A*) saltando los tramos cortados. Devuelve false si no hay camino.
        /// <paramref name="forbiddenFirstStep"/> es un punto al que no se puede ir en el primer paso (para no mandar a dar la vuelta en el acto).
        /// </summary>
        public bool TryFindPath(int from, int to, List<int> path, int forbiddenFirstStep = -1)
        {
            path.Clear();
            if (from < 0 || to < 0 || from >= Count || to >= Count) return false;
            if (from == to)
            {
                path.Add(from);
                return true;
            }

            var cost = new float[Count];
            var previous = new int[Count];
            var closed = new bool[Count];
            for (var i = 0; i < Count; i++)
            {
                cost[i] = float.MaxValue;
                previous[i] = -1;
            }
            cost[from] = 0f;

            var open = new List<int> { from };
            while (open.Count > 0)
            {
                var current = open[0];
                var currentScore = cost[current] + Flat(_positions[current], _positions[to]);
                for (var i = 1; i < open.Count; i++)
                {
                    var score = cost[open[i]] + Flat(_positions[open[i]], _positions[to]);
                    if (score < currentScore)
                    {
                        current = open[i];
                        currentScore = score;
                    }
                }
                open.Remove(current);
                if (current == to) break;
                closed[current] = true;

                foreach (var edge in _edges[current])
                {
                    if (closed[edge.To] || IsBlocked(current, edge.To)) continue;
                    if (current == from && edge.To == forbiddenFirstStep) continue;
                    var candidate = cost[current] + edge.Length;
                    if (candidate >= cost[edge.To]) continue;
                    cost[edge.To] = candidate;
                    previous[edge.To] = current;
                    if (!open.Contains(edge.To)) open.Add(edge.To);
                }
            }

            if (previous[to] < 0) return false;
            for (var node = to; node >= 0; node = previous[node]) path.Add(node);
            path.Reverse();
            return true;
        }

        public float PathLength(IReadOnlyList<int> path)
        {
            var total = 0f;
            for (var i = 1; i < path.Count; i++) total += Flat(_positions[path[i - 1]], _positions[path[i]]);
            return total;
        }

        public static float Flat(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static long Key(int a, int b) => ((long)a << 32) | (uint)b;
    }
}
