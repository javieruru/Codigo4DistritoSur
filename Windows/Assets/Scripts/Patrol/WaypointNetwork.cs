using System;
using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Patrol
{
    public enum NetworkKind
    {
        /// <summary>Calles de Puerto Sur: las usa el GPS y el mapa.</summary>
        Roads,

        /// <summary>Recorridos de adentro de La Esquina y de la vereda de enfrente: los usan las personas.</summary>
        StoreInterior,
    }

    public enum MarkerKind
    {
        Station,
        Garage,
        Store,
        Bank,
        Food,
        Fuel,
    }

    [Serializable]
    public struct MapMarker
    {
        public string name;
        public Vector3 position;
        public MarkerKind kind;
        [Tooltip("Está abierto para jugar. Si no, el mapa lo marca como «Próximamente».")]
        public bool open;
    }

    /// <summary>
    /// Una red de puntos de paso guardada en la escena: el constructor de la escena la llena con los mismos números con que
    /// coloca las calles y los pasillos. Al arrancar arma el <see cref="WaypointGraph"/> que usan el GPS y las personas.
    /// </summary>
    public sealed class WaypointNetwork : MonoBehaviour
    {
        [SerializeField] private NetworkKind kind;
        [SerializeField] private Vector3[] positions = Array.Empty<Vector3>();
        [SerializeField] private string[] names = Array.Empty<string>();
        [SerializeField] private int[] edgeFrom = Array.Empty<int>();
        [SerializeField] private int[] edgeTo = Array.Empty<int>();
        [SerializeField] private string[] edgeStreet = Array.Empty<string>();
        [SerializeField] private float[] edgeWidth = Array.Empty<float>();
        [SerializeField] private MapMarker[] markers = Array.Empty<MapMarker>();

        private WaypointGraph _graph;

        public static WaypointNetwork Roads { get; private set; }
        public static WaypointNetwork StoreInterior { get; private set; }

        public NetworkKind Kind => kind;
        public int EdgeCount => edgeFrom.Length;
        public MapMarker[] Markers => markers;

        public WaypointGraph Graph => _graph ??= Build();

        public (int from, int to, string street, float width) Edge(int i) => (edgeFrom[i], edgeTo[i], edgeStreet[i], edgeWidth[i]);

        private void Awake()
        {
            if (kind == NetworkKind.Roads) Roads = this;
            else StoreInterior = this;
        }

        private void OnDestroy()
        {
            if (Roads == this) Roads = null;
            if (StoreInterior == this) StoreInterior = null;
        }

        /// <summary>Índice del punto con ese nombre, o −1.</summary>
        public int IndexOf(string name)
        {
            for (var i = 0; i < names.Length; i++)
                if (names[i] == name) return i;
            return -1;
        }

        public Vector3 Position(string name)
        {
            var i = IndexOf(name);
            if (i < 0) throw new ArgumentException($"No hay un punto «{name}» en la red {kind}.");
            return positions[i];
        }

        /// <summary>Límites del plano que cubre la red, con un margen (para dibujar el mapa).</summary>
        public Rect Bounds(float margin)
        {
            if (positions.Length == 0) return new Rect(0, 0, 1, 1);
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var p in positions)
            {
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z);
                maxZ = Mathf.Max(maxZ, p.z);
            }
            return Rect.MinMaxRect(minX - margin, minZ - margin, maxX + margin, maxZ + margin);
        }

        private WaypointGraph Build()
        {
            var graph = new WaypointGraph();
            for (var i = 0; i < positions.Length; i++) graph.AddNode(positions[i], i < names.Length ? names[i] : null);
            for (var i = 0; i < edgeFrom.Length; i++) graph.Connect(edgeFrom[i], edgeTo[i], i < edgeStreet.Length ? edgeStreet[i] : null);
            return graph;
        }
    }
}
