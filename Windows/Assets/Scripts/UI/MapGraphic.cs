using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// El plano del mapa (tecla M) dibujado con la geometría de uGUI: calles como bandas, la ruta del GPS, los puntos de interés y la
    /// flecha del agente. No usa una cámara extra ni una textura: se recalcula del mismo grafo de calles que usa el GPS.
    /// El norte (+Z del mundo) queda arriba.
    /// </summary>
    public sealed class MapGraphic : MaskableGraphic
    {
        private readonly struct Segment
        {
            public Segment(Vector3 from, Vector3 to, float width, Color color)
            {
                From = from;
                To = to;
                Width = width;
                Color = color;
            }

            public readonly Vector3 From, To;
            public readonly float Width;
            public readonly Color Color;
        }

        private readonly struct Mark
        {
            public Mark(Vector3 position, float radius, Color color)
            {
                Position = position;
                Radius = radius;
                Color = color;
            }

            public readonly Vector3 Position;
            public readonly float Radius;
            public readonly Color Color;
        }

        private readonly List<Segment> _roads = new();
        private readonly List<Mark> _marks = new();
        private readonly List<Vector3> _route = new();
        private Rect _world = new(0, 0, 1, 1);
        private bool _hasPlayer;
        private Vector3 _player;
        private float _yaw;
        private Color _routeColor = new(0.15f, 0.85f, 1f, 1f);

        public int RoadCount => _roads.Count;
        public int MarkCount => _marks.Count;
        public int RoutePointCount => _route.Count;
        public bool HasPlayer => _hasPlayer;

        public void SetWorld(Rect world)
        {
            _world = world;
            SetVerticesDirty();
        }

        public void ClearRoads()
        {
            _roads.Clear();
            _marks.Clear();
            SetVerticesDirty();
        }

        /// <summary>Un tramo de calle. <paramref name="width"/> en metros del mundo (se dibuja con un mínimo legible).</summary>
        public void AddRoad(Vector3 from, Vector3 to, float width, Color color)
        {
            _roads.Add(new Segment(from, to, width, color));
            SetVerticesDirty();
        }

        public void AddMark(Vector3 position, float radiusPixels, Color color)
        {
            _marks.Add(new Mark(position, radiusPixels, color));
            SetVerticesDirty();
        }

        public void SetRoute(IReadOnlyList<Vector3> points)
        {
            _route.Clear();
            if (points != null) _route.AddRange(points);
            SetVerticesDirty();
        }

        public void SetPlayer(bool visible, Vector3 position, Vector3 forward)
        {
            _hasPlayer = visible;
            _player = position;
            _yaw = Mathf.Atan2(forward.x, forward.z);
            SetVerticesDirty();
        }

        /// <summary>Posición del mundo sobre el mapa, en coordenadas locales (el centro del plano es el origen).</summary>
        public Vector2 ToLocal(Vector3 world)
        {
            var rect = GetPixelAdjustedRect();
            var scale = Scale(rect);
            return new Vector2(rect.center.x + (world.x - _world.center.x) * scale, rect.center.y + (world.z - _world.center.y) * scale);
        }

        private float Scale(Rect rect) => Mathf.Min(rect.width / Mathf.Max(_world.width, 0.01f), rect.height / Mathf.Max(_world.height, 0.01f));

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            var scale = Scale(rect);

            foreach (var road in _roads)
                Line(vh, ToLocal(road.From), ToLocal(road.To), Mathf.Max(7f, road.Width * scale * 0.4f), road.Color);

            if (_route.Count >= 2)
                for (var i = 0; i + 1 < _route.Count; i++)
                    Line(vh, ToLocal(_route[i]), ToLocal(_route[i + 1]), 7f, _routeColor);

            foreach (var mark in _marks)
                Diamond(vh, ToLocal(mark.Position), mark.Radius, mark.Color);

            if (_hasPlayer)
            {
                var center = ToLocal(_player);
                var forward = new Vector2(Mathf.Sin(_yaw), Mathf.Cos(_yaw));
                var side = new Vector2(forward.y, -forward.x);
                var tip = center + forward * 16f;
                var left = center - forward * 9f + side * 9f;
                var right = center - forward * 9f - side * 9f;
                Triangle(vh, tip, left, right, new Color(0.98f, 0.76f, 0.18f, 1f));
            }
        }

        private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var direction = b - a;
            if (direction.sqrMagnitude < 0.0001f) return;
            direction.Normalize();
            var normal = new Vector2(-direction.y, direction.x) * (width / 2f);
            var index = vh.currentVertCount;
            vh.AddVert(a - normal, color, Vector2.zero);
            vh.AddVert(a + normal, color, Vector2.zero);
            vh.AddVert(b + normal, color, Vector2.zero);
            vh.AddVert(b - normal, color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index, index + 2, index + 3);
        }

        private static void Diamond(VertexHelper vh, Vector2 center, float radius, Color color)
        {
            var index = vh.currentVertCount;
            vh.AddVert(center + new Vector2(0f, radius), color, Vector2.zero);
            vh.AddVert(center + new Vector2(radius, 0f), color, Vector2.zero);
            vh.AddVert(center + new Vector2(0f, -radius), color, Vector2.zero);
            vh.AddVert(center + new Vector2(-radius, 0f), color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index, index + 2, index + 3);
        }

        private static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            var index = vh.currentVertCount;
            vh.AddVert(a, color, Vector2.zero);
            vh.AddVert(b, color, Vector2.zero);
            vh.AddVert(c, color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
        }
    }
}
