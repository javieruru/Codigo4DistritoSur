using System.Collections.Generic;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>
    /// La ruta del GPS dibujada sobre las calles (una línea celeste apoyada en el asfalto) y una baliza vertical en el destino.
    /// Solo se ve con el GPS encendido, con un destino marcado y sin haber llegado; muestra lo que falta, no lo ya recorrido.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class GpsRouteLine : MonoBehaviour
    {
        private const float Height = 0.35f;
        private const float RefreshSeconds = 0.2f;

        [SerializeField] private GameObject beacon;

        private readonly List<Vector3> _points = new();
        private LineRenderer _line;
        private float _next;

        public bool LineVisible => _line != null && _line.enabled;
        public bool BeaconVisible => beacon != null && beacon.activeSelf;
        public int PointCount => _line != null ? _line.positionCount : 0;

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.enabled = false;
            if (beacon != null) beacon.SetActive(false);
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshSeconds;

            var director = CaseDirector.Current;
            var gps = director != null ? director.Gps : null;
            var show = gps != null && gps.HasDestination && gps.Enabled && !gps.HasArrived;
            if (beacon != null)
            {
                if (beacon.activeSelf != show) beacon.SetActive(show);
                if (show) beacon.transform.position = gps.Destination;
            }

            if (!show)
            {
                if (_line.enabled) _line.enabled = false;
                return;
            }

            gps.GetRemainingRoute(director.AgentPosition, _points);
            if (_points.Count < 2)
            {
                _line.enabled = false;
                return;
            }
            _line.enabled = true;
            _line.positionCount = _points.Count;
            for (var i = 0; i < _points.Count; i++)
            {
                var p = _points[i];
                p.y = Height;
                _line.SetPosition(i, p);
            }
        }
    }
}
