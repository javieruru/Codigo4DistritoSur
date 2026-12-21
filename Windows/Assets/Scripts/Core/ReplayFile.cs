using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Codigo4.Core
{
    [Serializable]
    public sealed class ReplayFileData
    {
        public int version = 1;
        public string title = string.Empty;
        public double start, end;
        public ReplayCutData[] cuts = Array.Empty<ReplayCutData>();
        public ReplayEventData[] events = Array.Empty<ReplayEventData>();
        public ReplayTrackData[] tracks = Array.Empty<ReplayTrackData>();
        public ReplaySpanData[] bodycam = Array.Empty<ReplaySpanData>();
        public ReplaySpanData[] dashcam = Array.Empty<ReplaySpanData>();
    }

    [Serializable]
    public struct ReplayCutData
    {
        public double from, to;
    }

    [Serializable]
    public struct ReplayEventData
    {
        public double time;
        public int kind;
        public string speaker, text;
    }

    [Serializable]
    public struct ReplaySpanData
    {
        public double start, end;
    }

    [Serializable]
    public sealed class ReplayTrackData
    {
        public string name = string.Empty;
        public double[] times = Array.Empty<double>();

        /// <summary>Siete números por muestra: posición (x, y, z) y rotación (x, y, z, w).</summary>
        public float[] values = Array.Empty<float>();

        public int[] codes = Array.Empty<int>();
    }

    /// <summary>
    /// La repetición del turno en un archivo local (JSON), para guardarla y volver a abrirla. Va a la carpeta de datos del juego
    /// (<c>Grabaciones</c>), fuera del repositorio. No incluye imagen ni sonido de la cámara ni del micrófono de la computadora:
    /// solo posiciones, estados y eventos de la simulación, más los tramos en que cada cámara grabó.
    /// </summary>
    public static class ReplayFile
    {
        public const string FolderName = "Grabaciones";
        public const string Extension = ".c4replay.json";

        /// <summary>Solo para pruebas: carpeta distinta de la de datos del juego.</summary>
        public static string FolderOverride { get; set; }

        public static string Folder => FolderOverride ?? Path.Combine(Application.persistentDataPath, FolderName);

        public static string FileNameFor(double clock) => $"turno-{GameClock.DateText(clock)}-{GameClock.Format(clock).Substring(0, 5).Replace(":", string.Empty)}{Extension}";

        public static ReplayFileData ToData(string title, ReplayLog log, RecordingTimeline bodycam, RecordingTimeline dashcam)
        {
            var data = new ReplayFileData { title = title ?? string.Empty };
            if (log != null && log.HasData)
            {
                data.start = log.StartTime;
                data.end = log.EndTime;
            }

            var cuts = new List<ReplayCutData>();
            if (log != null)
                foreach (var (from, to) in log.Cuts) cuts.Add(new ReplayCutData { from = from, to = to });
            data.cuts = cuts.ToArray();

            var events = new List<ReplayEventData>();
            if (log != null)
                foreach (var e in log.Events) events.Add(new ReplayEventData { time = e.Time, kind = (int)e.Kind, speaker = e.Speaker, text = e.Text });
            data.events = events.ToArray();

            var tracks = new List<ReplayTrackData>();
            if (log != null)
                foreach (var name in log.TrackNames)
                {
                    var track = log.Track(name);
                    var item = new ReplayTrackData
                    {
                        name = name,
                        times = new double[track.Count],
                        values = new float[track.Count * 7],
                        codes = new int[track.Count],
                    };
                    for (var i = 0; i < track.Count; i++)
                    {
                        var pose = track.PoseAt(i);
                        item.times[i] = track.TimeAt(i);
                        item.values[i * 7 + 0] = pose.Position.x;
                        item.values[i * 7 + 1] = pose.Position.y;
                        item.values[i * 7 + 2] = pose.Position.z;
                        item.values[i * 7 + 3] = pose.Rotation.x;
                        item.values[i * 7 + 4] = pose.Rotation.y;
                        item.values[i * 7 + 5] = pose.Rotation.z;
                        item.values[i * 7 + 6] = pose.Rotation.w;
                        item.codes[i] = pose.Code;
                    }
                    tracks.Add(item);
                }
            data.tracks = tracks.ToArray();

            var end = log != null && log.HasData ? log.EndTime : 0d;
            data.bodycam = SpansOf(bodycam, end);
            data.dashcam = SpansOf(dashcam, end);
            return data;
        }

        private static ReplaySpanData[] SpansOf(RecordingTimeline timeline, double endIfOpen)
        {
            var list = new List<ReplaySpanData>();
            if (timeline != null)
                foreach (var span in timeline.Spans) list.Add(new ReplaySpanData { start = span.Start, end = span.End ?? Math.Max(span.Start, endIfOpen) });
            return list.ToArray();
        }

        /// <summary>Arma de nuevo el registro y las dos líneas de tiempo a partir de un archivo.</summary>
        public static void FromData(ReplayFileData data, out ReplayLog log, out RecordingTimeline bodycam, out RecordingTimeline dashcam)
        {
            log = new ReplayLog();
            foreach (var cut in data.cuts) log.AddCut(cut.from, cut.to);
            foreach (var e in data.events) log.AddEvent(e.time, (ReplayEventKind)e.kind, e.speaker, e.text);
            foreach (var track in data.tracks)
            {
                for (var i = 0; i < track.times.Length; i++)
                {
                    var v = i * 7;
                    var pose = new ReplayPose(
                        new Vector3(track.values[v], track.values[v + 1], track.values[v + 2]),
                        new Quaternion(track.values[v + 3], track.values[v + 4], track.values[v + 5], track.values[v + 6]),
                        track.codes[i]);
                    log.Add(track.name, track.times[i], pose);
                }
            }

            bodycam = TimelineOf(data.bodycam);
            dashcam = TimelineOf(data.dashcam);
        }

        private static RecordingTimeline TimelineOf(ReplaySpanData[] spans)
        {
            var timeline = new RecordingTimeline();
            foreach (var span in spans)
            {
                timeline.Start(span.start);
                timeline.Stop(span.end);
            }
            return timeline;
        }

        /// <summary>Guarda la repetición. Devuelve la ruta del archivo, o null si no se pudo escribir (el turno sigue igual).</summary>
        public static string Save(string title, double clock, ReplayLog log, RecordingTimeline bodycam, RecordingTimeline dashcam)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, FileNameFor(clock));
                File.WriteAllText(path, JsonUtility.ToJson(ToData(title, log, bodycam, dashcam)));
                return path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Debug.LogWarning($"[Código 4] No se pudo guardar la repetición del turno: {e.Message}");
                return null;
            }
        }

        public static bool TryLoad(string path, out ReplayLog log, out RecordingTimeline bodycam, out RecordingTimeline dashcam)
        {
            log = null;
            bodycam = dashcam = null;
            try
            {
                var data = JsonUtility.FromJson<ReplayFileData>(File.ReadAllText(path));
                if (data == null || data.version != 1) return false;
                FromData(data, out log, out bodycam, out dashcam);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return false;
            }
        }
    }
}
