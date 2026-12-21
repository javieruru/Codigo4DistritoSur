using System;
using System.Collections.Generic;

namespace Codigo4.Core
{
    public enum ReviewCamera
    {
        Bodycam,
        Dashcam,
    }

    /// <summary>
    /// La revisión de las grabaciones en la comisaría, sin escena: el cursor de tiempo, pausa, reanudar, adelantar y atrasar,
    /// velocidad y la cámara elegida. Cambiar de bodycam a dashcam NO mueve el cursor: se ve el mismo instante desde la otra
    /// cámara. Si esa cámara estaba apagada en ese instante, el cuadro es «Sin grabación». Lógica pura (se prueba sin Unity en pantalla).
    /// </summary>
    public sealed class ReviewSession
    {
        public const string NoRecordingText = "Sin grabación";

        /// <summary>Segundos mirando una cámara para darla por revisada.</summary>
        public const double SecondsToReview = 3d;

        public const double SmallStep = 5d;
        public const double BigStep = 30d;

        public static readonly float[] Speeds = { 1f, 2f, 4f, 8f };

        private readonly ReplayLog _log;
        private readonly RecordingTimeline _bodycam, _dashcam;
        private readonly double[] _imageSeconds = new double[2];
        private readonly double[] _shownSeconds = new double[2];
        private int _speedIndex;

        public ReviewSession(ReplayLog log, RecordingTimeline bodycam, RecordingTimeline dashcam)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _bodycam = bodycam ?? new RecordingTimeline();
            _dashcam = dashcam ?? new RecordingTimeline();
        }

        public ReplayLog Log => _log;

        /// <summary>Segundos desde el comienzo de la repetición (sin contar los saltos del reloj).</summary>
        public double Axis { get; private set; }

        public double Duration => _log.AxisDuration;
        public bool HasFootage => _log.HasData && Duration > 0d;

        /// <summary>La hora del reloj del juego que se está viendo.</summary>
        public double Clock => _log.FromAxis(Axis);

        public bool Playing { get; private set; }
        public float Speed => Speeds[_speedIndex];
        public ReviewCamera Camera { get; private set; } = ReviewCamera.Bodycam;
        public bool AtEnd => Axis >= Duration - 1e-6;

        public string CameraName => NameOf(Camera);

        public static string NameOf(ReviewCamera camera) => camera == ReviewCamera.Bodycam ? "Bodycam" : "Dashcam";

        public RecordingTimeline Timeline(ReviewCamera camera) => camera == ReviewCamera.Bodycam ? _bodycam : _dashcam;

        /// <summary>La cámara estaba grabando en ese instante.</summary>
        public bool WasRecording(ReviewCamera camera, double clock) => _log.HasData && Timeline(camera).WasRecordingAt(clock);

        /// <summary>La cámara elegida muestra imagen en el instante actual (si no, es «Sin grabación»).</summary>
        public bool ShowsImage => HasFootage && WasRecording(Camera, Clock);

        // ── Reproducción ──

        /// <summary>Hace avanzar la repetición <paramref name="realSeconds"/> de tiempo real (a la velocidad elegida) y cuenta lo que se miró.</summary>
        public void Advance(double realSeconds)
        {
            if (realSeconds <= 0d || double.IsNaN(realSeconds)) return;

            var index = (int)Camera;
            if (HasFootage)
            {
                _shownSeconds[index] += realSeconds;
                if (ShowsImage) _imageSeconds[index] += realSeconds;
            }

            if (!Playing) return;
            Axis += realSeconds * Speed;
            if (Axis >= Duration)
            {
                Axis = Duration;
                Playing = false; // llegó al final: queda en pausa
            }
        }

        public void Play()
        {
            if (!HasFootage) return;
            if (AtEnd) Axis = 0d; // al terminar, reanudar vuelve a empezar
            Playing = true;
        }

        public void Pause() => Playing = false;

        public bool TogglePlay()
        {
            if (Playing) Pause();
            else Play();
            return Playing;
        }

        public void Seek(double axis) => Axis = Math.Max(0d, Math.Min(axis, Duration));

        public void Step(double seconds) => Seek(Axis + seconds);

        /// <summary>Lleva el cursor a una hora del reloj del juego (la más cercana con imagen).</summary>
        public void SeekClock(double clock) => Seek(_log.ToAxis(clock));

        /// <summary>Salta al evento siguiente (+1) o anterior (−1) respecto del instante actual. Devuelve false si no hay.</summary>
        public bool JumpToEvent(int direction)
        {
            double? best = null;
            foreach (var e in _log.Events)
            {
                var at = _log.ToAxis(e.Time);
                if (direction > 0)
                {
                    if (at > Axis + 0.5d) { best = at; break; }
                }
                else if (at < Axis - 0.5d)
                {
                    best = at;
                }
            }
            if (best == null) return false;
            Seek(best.Value);
            return true;
        }

        public void SetSpeed(float speed)
        {
            var best = 0;
            for (var i = 1; i < Speeds.Length; i++)
                if (Math.Abs(Speeds[i] - speed) < Math.Abs(Speeds[best] - speed)) best = i;
            _speedIndex = best;
        }

        /// <summary>Pasa a la velocidad siguiente (o anterior) sin salirse de la lista.</summary>
        public void ChangeSpeed(int direction) => _speedIndex = Math.Max(0, Math.Min(Speeds.Length - 1, _speedIndex + Math.Sign(direction)));

        // ── Cámaras ──

        public void Select(ReviewCamera camera) => Camera = camera;

        /// <summary>Pasa a la otra cámara en el mismo instante.</summary>
        public ReviewCamera Switch()
        {
            Camera = Camera == ReviewCamera.Bodycam ? ReviewCamera.Dashcam : ReviewCamera.Bodycam;
            return Camera;
        }

        /// <summary>Segundos de grabación de esa cámara (en la repetición, sin los saltos del reloj) hasta el final.</summary>
        public double RecordedSeconds(ReviewCamera camera) => RecordedAxisSeconds(_log, Timeline(camera));

        /// <summary>La cámara se dio por revisada: se la miró con imagen el tiempo necesario, o no grabó nada y se vio que estaba vacía.</summary>
        public bool Reviewed(ReviewCamera camera)
        {
            var index = (int)camera;
            if (_imageSeconds[index] >= SecondsToReview) return true;
            return HasFootage && RecordedSeconds(camera) <= 0.5d && _shownSeconds[index] >= SecondsToReview;
        }

        public double ImageSecondsWatched(ReviewCamera camera) => _imageSeconds[(int)camera];

        /// <summary>Lo último que se dijo o pasó hasta este instante (para los subtítulos del cuadro).</summary>
        public List<ReplayEvent> Captions(double windowSeconds = 9d, int max = 4) => _log.EventsUpTo(Clock, windowSeconds, max);

        /// <summary>Tramos de grabación de una cámara, en el eje de la repetición (inicio, fin), listos para dibujar la línea de tiempo.</summary>
        public List<(double start, double end)> SpansOnAxis(ReviewCamera camera)
        {
            var result = new List<(double, double)>();
            if (!_log.HasData) return result;
            foreach (var span in Timeline(camera).Spans)
            {
                var start = Math.Max(span.Start, _log.StartTime);
                var end = Math.Min(span.End ?? _log.EndTime, _log.EndTime);
                if (end <= start) continue;
                var a = _log.ToAxis(start);
                var b = _log.ToAxis(end);
                if (b > a) result.Add((a, b));
            }
            return result;
        }

        /// <summary>Segundos de repetición que cubre una grabación (sin contar los saltos del reloj).</summary>
        public static double RecordedAxisSeconds(ReplayLog log, RecordingTimeline timeline)
        {
            if (log == null || !log.HasData || timeline == null) return 0d;
            var total = 0d;
            foreach (var span in timeline.Spans)
            {
                var start = Math.Max(span.Start, log.StartTime);
                var end = Math.Min(span.End ?? log.EndTime, log.EndTime);
                if (end <= start) continue;
                total += Math.Max(0d, log.ToAxis(end) - log.ToAxis(start));
            }
            return total;
        }

        /// <summary>«14 min 05 s» o «32 s».</summary>
        public static string DurationText(double seconds)
        {
            var whole = (int)Math.Round(Math.Max(0d, seconds));
            return whole >= 60 ? $"{whole / 60} min {whole % 60:00} s" : $"{whole} s";
        }
    }
}
