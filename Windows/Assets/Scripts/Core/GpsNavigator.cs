using System;
using System.Collections.Generic;
using UnityEngine;

namespace Codigo4.Core
{
    public enum GpsStatus
    {
        /// <summary>No hay un destino marcado.</summary>
        NoDestination,

        /// <summary>El GPS está apagado: el destino se recuerda pero no se guía.</summary>
        Off,

        Following,
        Recalculating,
        NoRoute,
        Arrived,
    }

    public enum Maneuver
    {
        Straight,
        Left,
        Right,
        UTurn,
        Arrive,
    }

    /// <summary>Lo que el GPS le dice al conductor en este momento.</summary>
    public readonly struct GpsGuidance
    {
        public GpsGuidance(GpsStatus status, float distanceRemaining, float distanceToManeuver, Maneuver maneuver, string currentStreet, string nextStreet, string destinationName)
        {
            Status = status;
            DistanceRemaining = distanceRemaining;
            DistanceToManeuver = distanceToManeuver;
            Maneuver = maneuver;
            CurrentStreet = currentStreet ?? string.Empty;
            NextStreet = nextStreet ?? string.Empty;
            DestinationName = destinationName ?? string.Empty;
        }

        public GpsStatus Status { get; }

        /// <summary>Metros que faltan siguiendo la ruta.</summary>
        public float DistanceRemaining { get; }

        /// <summary>Metros hasta la próxima maniobra (o hasta el destino si no hay ninguna).</summary>
        public float DistanceToManeuver { get; }

        public Maneuver Maneuver { get; }
        public string CurrentStreet { get; }
        public string NextStreet { get; }
        public string DestinationName { get; }

        public bool HasRoute => Status == GpsStatus.Following;

        /// <summary>Minutos y segundos estimados a velocidad de patrulla urbana.</summary>
        public float EtaSeconds => DistanceRemaining / GpsNavigator.AverageSpeed;

        /// <summary>La indicación en una frase corta, en español rioplatense.</summary>
        public string Text
        {
            get
            {
                switch (Status)
                {
                    case GpsStatus.NoDestination: return "Sin destino. Aceptá un aviso por radio (T) para marcar la ruta.";
                    case GpsStatus.Off: return "GPS apagado. Apretá la tecla del GPS para volver a verlo.";
                    case GpsStatus.Recalculating: return "Recalculando…";
                    case GpsStatus.NoRoute: return $"No hay un camino hasta {DestinationName}.";
                    case GpsStatus.Arrived: return $"Llegaste: {DestinationName}.";
                }

                var meters = Rounded(DistanceToManeuver);
                switch (Maneuver)
                {
                    case Maneuver.Arrive:
                        return DistanceToManeuver < 40f ? $"El destino está adelante: {DestinationName}." : $"Seguí {StreetPhrase(CurrentStreet)}{meters} m hasta {DestinationName}.";
                    case Maneuver.UTurn:
                        return "Hacé un cambio de sentido apenas puedas.";
                    default:
                        var turn = Maneuver == Maneuver.Left ? "a la izquierda" : "a la derecha";
                        var into = string.IsNullOrEmpty(NextStreet) ? string.Empty : $" en {NextStreet}";
                        if (Maneuver == Maneuver.Straight) return $"Seguí {StreetPhrase(CurrentStreet)}{meters} m.";
                        return DistanceToManeuver < 25f ? $"Girá {turn} ahora{into}." : $"En {meters} m, girá {turn}{into}.";
                }
            }
        }

        private static string StreetPhrase(string street) => string.IsNullOrEmpty(street) ? string.Empty : $"por {street} ";

        private static int Rounded(float meters) => Mathf.Max(10, Mathf.RoundToInt(meters / 10f) * 10);
    }

    /// <summary>
    /// GPS: traza la ruta más corta por las calles hasta un destino, la sigue mientras el conductor avanza, la recalcula si
    /// se sale de ella (otra ruta elegida a propósito, un tramo cortado) y avisa la próxima maniobra. Se puede apagar y
    /// el destino se recuerda. Es lógica pura sobre un <see cref="WaypointGraph"/>.
    /// </summary>
    public sealed class GpsNavigator
    {
        /// <summary>Metros de la ruta a los que se la da por perdida y se recalcula.</summary>
        public const float OffRouteDistance = 22f;

        /// <summary>Metros de un tramo de calle a los que se considera que el vehículo va por esa calle.</summary>
        public const float OnStreetDistance = 16f;

        /// <summary>Metros al destino a los que se lo da por alcanzado.</summary>
        public const float ArrivalRadius = 30f;

        /// <summary>Un giro menor que estos grados se toma como seguir derecho.</summary>
        public const float TurnAngle = 35f;

        /// <summary>Velocidad promedio (m/s) para estimar el tiempo.</summary>
        public const float AverageSpeed = 11f;

        /// <summary>Metros que «cuesta» dar la vuelta: el GPS prefiere seguir adelante salvo que volver sea mucho más corto.</summary>
        public const float UTurnPenalty = 120f;

        private readonly WaypointGraph _graph;
        private readonly List<int> _path = new();
        private readonly List<int> _scratch = new();
        private readonly List<Vector3> _points = new();
        private readonly List<string> _streets = new(); // calle de cada tramo del polígono, alineada con los tramos
        private bool _routeValid;
        private bool _noRoute;
        private bool _recalculating;
        private Vector3 _heading;

        public GpsNavigator(WaypointGraph graph) => _graph = graph ?? throw new ArgumentNullException(nameof(graph));

        public bool HasDestination { get; private set; }
        public Vector3 Destination { get; private set; }
        public string DestinationName { get; private set; } = string.Empty;

        /// <summary>El GPS está encendido (si no, no guía pero recuerda el destino).</summary>
        public bool Enabled { get; private set; } = true;

        public bool HasArrived { get; private set; }

        /// <summary>Cuántas veces tuvo que trazar la ruta de nuevo (la primera cuenta).</summary>
        public int RouteCount { get; private set; }

        /// <summary>Puntos de la ruta desde donde estaba al trazarla hasta el destino. Vacío si no hay ruta.</summary>
        public IReadOnlyList<Vector3> Route => _routeValid ? _points : Array.Empty<Vector3>();

        public void SetDestination(Vector3 position, string name)
        {
            HasDestination = true;
            Destination = position;
            DestinationName = name ?? string.Empty;
            HasArrived = false;
            _routeValid = false;
            _noRoute = false;
        }

        public void ClearDestination()
        {
            HasDestination = false;
            HasArrived = false;
            _routeValid = false;
            _noRoute = false;
            _points.Clear();
        }

        public void SetEnabled(bool enabled)
        {
            if (Enabled == enabled) return;
            Enabled = enabled;
            _routeValid = false; // al encenderlo se traza desde donde esté el vehículo
        }

        /// <summary>
        /// Se actualiza con la posición del vehículo (o del agente a pie) y, si se sabe, hacia dónde mira (para no mandarlo
        /// de vuelta cuando ya viene por otra calle). Devuelve la indicación actual.
        /// </summary>
        public GpsGuidance Update(Vector3 position, Vector3 heading = default)
        {
            heading.y = 0f;
            _heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.zero;

            if (!HasDestination) return Make(GpsStatus.NoDestination, 0f, 0f, Maneuver.Straight, string.Empty, string.Empty);

            if (WaypointGraph.Flat(position, Destination) <= ArrivalRadius) HasArrived = true;
            if (HasArrived) return Make(GpsStatus.Arrived, WaypointGraph.Flat(position, Destination), 0f, Maneuver.Arrive, string.Empty, string.Empty);
            if (!Enabled) return Make(GpsStatus.Off, 0f, 0f, Maneuver.Straight, string.Empty, string.Empty);

            _recalculating = false;
            if (!_routeValid)
            {
                Trace(position);
            }
            else if (DistanceToRoute(position, out _, out _) > OffRouteDistance)
            {
                _recalculating = true;
                Trace(position);
            }

            if (_noRoute) return Make(GpsStatus.NoRoute, 0f, 0f, Maneuver.Straight, string.Empty, string.Empty);
            return Guide(position);
        }

        /// <summary>
        /// Lo que falta de la ruta desde donde está el vehículo: su posición sobre la ruta y los puntos que siguen. Para dibujar la línea
        /// en el mundo y en el mapa sin mostrar lo que ya se recorrió.
        /// </summary>
        public void GetRemainingRoute(Vector3 position, List<Vector3> result)
        {
            result.Clear();
            if (!_routeValid || _points.Count < 2) return;
            DistanceToRoute(position, out var segment, out var t);
            result.Add(_points[segment] + (_points[segment + 1] - _points[segment]) * t);
            for (var i = segment + 1; i < _points.Count; i++) result.Add(_points[i]);
        }

        private GpsGuidance Make(GpsStatus status, float remaining, float toManeuver, Maneuver maneuver, string street, string next) =>
            new(status, remaining, toManeuver, maneuver, street, next, DestinationName);

        // ── Trazado ──

        private void Trace(Vector3 position)
        {
            RouteCount++;
            _routeValid = false;
            _noRoute = false;
            _points.Clear();
            _streets.Clear();
            _path.Clear();

            var target = _graph.Nearest(Destination);
            var near = _graph.Nearest(position);
            if (near < 0 || target < 0)
            {
                _noRoute = true;
                return;
            }

            // Puede que el vehículo esté entre dos puntos: se prueba desde el más cercano y desde sus vecinos, y se queda
            // con el que da el camino total más corto (así no manda hacia atrás al que ya viene por la calle).
            var bestTotal = float.MaxValue;
            var found = false;
            TryStart(near, position, target, ref bestTotal, ref found);
            foreach (var edge in _graph.EdgesOf(near))
            {
                // Solo cuenta el vecino si el vehículo está de verdad sobre ese tramo (no en otra calle que pasa cerca).
                if (_graph.IsBlocked(near, edge.To)) continue;
                if (DistanceToSegment(position, _graph.Position(near), _graph.Position(edge.To), out _) > OnStreetDistance) continue;
                TryStart(edge.To, position, target, ref bestTotal, ref found);
            }

            if (!found)
            {
                _noRoute = true;
                return;
            }

            _points.Add(position);
            foreach (var node in _path) _points.Add(_graph.Position(node));
            _points.Add(Destination);

            // Calle de cada tramo: el primero (de la posición al primer punto) toma la calle del segundo.
            for (var i = 0; i < _points.Count - 1; i++)
            {
                string street;
                if (i == 0) street = _path.Count >= 2 ? _graph.StreetBetween(_path[0], _path[1]) : string.Empty;
                else if (i - 1 < _path.Count - 1) street = _graph.StreetBetween(_path[i - 1], _path[i]);
                else street = _path.Count >= 2 ? _graph.StreetBetween(_path[_path.Count - 2], _path[_path.Count - 1]) : string.Empty;
                _streets.Add(street);
            }
            _routeValid = true;
        }

        private void TryStart(int start, Vector3 position, int target, ref float bestTotal, ref bool found)
        {
            var penalty = 0f;
            var forbidden = -1;
            var startPosition = _graph.Position(start);
            if (_heading != Vector3.zero)
            {
                var toStart = Flat(startPosition - position);
                var behind = toStart.sqrMagnitude > 25f && Vector3.Dot(toStart.normalized, _heading) < -0.2f;
                if (behind)
                {
                    penalty = UTurnPenalty; // un punto que quedó atrás obliga a dar la vuelta
                }
                else
                {
                    // El punto está adelante: desde ahí no se manda de vuelta por la calle de donde viene el vehículo.
                    foreach (var edge in _graph.EdgesOf(start))
                    {
                        var other = _graph.Position(edge.To);
                        if (DistanceToSegment(position, startPosition, other, out _) > OnStreetDistance) continue;
                        if (Vector3.Dot(Flat(other - position), _heading) < 0f) forbidden = edge.To;
                    }
                }
            }

            if (!_graph.TryFindPath(start, target, _scratch, forbidden)) return;
            var total = WaypointGraph.Flat(position, startPosition) + _graph.PathLength(_scratch) + penalty;
            if (total >= bestTotal) return;
            bestTotal = total;
            found = true;
            _path.Clear();
            _path.AddRange(_scratch);
        }

        // ── Guía ──

        private GpsGuidance Guide(Vector3 position)
        {
            DistanceToRoute(position, out var segment, out var t);

            var remaining = SegmentLength(segment) * (1f - t);
            for (var i = segment + 1; i < _points.Count - 1; i++) remaining += SegmentLength(i);

            var currentStreet = _streets[Mathf.Clamp(segment, 0, _streets.Count - 1)];

            // Si el primer tramo sale hacia atrás de donde mira el vehículo, lo primero es dar la vuelta.
            if (segment == 0 && _heading != Vector3.zero)
            {
                var first = Flat(_points[1] - _points[0]);
                if (first.magnitude > 12f && Vector3.Angle(_heading, first) > 120f)
                    return Make(_recalculating ? GpsStatus.Recalculating : GpsStatus.Following, remaining, 0f, Maneuver.UTurn, currentStreet, currentStreet);
            }

            // Próxima maniobra: el primer punto de la ruta, por delante, donde cambia la dirección.
            var toManeuver = SegmentLength(segment) * (1f - t);
            for (var j = segment + 1; j < _points.Count - 1; j++)
            {
                var incoming = Flat(_points[j] - _points[j - 1]);
                var outgoing = Flat(_points[j + 1] - _points[j]);
                if (incoming.sqrMagnitude > 1f && outgoing.sqrMagnitude > 1f)
                {
                    var angle = Vector3.SignedAngle(incoming, outgoing, Vector3.up); // positivo: gira a la derecha
                    if (Mathf.Abs(angle) >= TurnAngle)
                    {
                        var maneuver = Mathf.Abs(angle) >= 150f ? Maneuver.UTurn : angle > 0f ? Maneuver.Right : Maneuver.Left;
                        var next = _streets[Mathf.Clamp(j, 0, _streets.Count - 1)];
                        return Make(_recalculating ? GpsStatus.Recalculating : GpsStatus.Following, remaining, toManeuver, maneuver, currentStreet, next);
                    }
                }
                toManeuver += SegmentLength(j);
            }

            return Make(_recalculating ? GpsStatus.Recalculating : GpsStatus.Following, remaining, remaining, Maneuver.Arrive, currentStreet, string.Empty);
        }

        private float SegmentLength(int i) => WaypointGraph.Flat(_points[i], _points[i + 1]);

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>Distancia (en el plano) de un punto a la ruta, con el tramo más cercano y qué fracción de ese tramo ya recorrió.</summary>
        private float DistanceToRoute(Vector3 position, out int segment, out float t)
        {
            segment = 0;
            t = 0f;
            var best = float.MaxValue;
            for (var i = 0; i < _points.Count - 1; i++)
            {
                var d = DistanceToSegment(position, _points[i], _points[i + 1], out var along);
                if (d >= best) continue;
                best = d;
                segment = i;
                t = along;
            }
            return best;
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b, out float t)
        {
            var ab = Flat(b - a);
            var length2 = ab.sqrMagnitude;
            t = length2 < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(Flat(p - a), ab) / length2);
            var closest = a + (b - a) * t;
            return WaypointGraph.Flat(p, closest);
        }
    }
}
