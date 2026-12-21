using System;
using System.Linq;
using Codigo4.Core;
using NUnit.Framework;
using UnityEngine;

namespace Codigo4.Tests
{
    /// <summary>Lógica pura de la bodycam: equipo, base de carga, línea de tiempo de grabación, reloj del juego y pitidos.</summary>
    public class BodycamLogicTests
    {
        // ── Equipo y base de carga ──

        [Test]
        public void La_bodycam_no_se_engancha_sin_chaleco_y_la_base_no_pierde_ninguna()
        {
            var agent = new AgentEquipment();
            var dock = new ChargingDock(4);

            Assert.AreEqual(EquipmentOutcome.NeedsVest, agent.HookBodycam(dock));
            Assert.IsFalse(agent.BodycamWorn);
            Assert.AreEqual(4, dock.Available);
        }

        [Test]
        public void Con_chaleco_se_retira_una_sola_bodycam_de_la_base()
        {
            var agent = new AgentEquipment();
            var dock = new ChargingDock(4);

            Assert.AreEqual(EquipmentOutcome.Done, agent.PutOnVest());
            Assert.AreEqual(EquipmentOutcome.AlreadyDone, agent.PutOnVest());
            Assert.AreEqual(EquipmentOutcome.Done, agent.HookBodycam(dock));
            Assert.IsTrue(agent.BodycamWorn);
            Assert.AreEqual(3, dock.Available);

            Assert.AreEqual(EquipmentOutcome.AlreadyDone, agent.HookBodycam(dock), "Una segunda vez no saca otra.");
            Assert.AreEqual(3, dock.Available);
        }

        [Test]
        public void Si_la_base_esta_vacia_no_hay_bodycam_para_nadie_mas()
        {
            var dock = new ChargingDock(1);
            var first = new AgentEquipment();
            var second = new AgentEquipment();
            first.PutOnVest();
            second.PutOnVest();

            Assert.AreEqual(EquipmentOutcome.Done, first.HookBodycam(dock));
            Assert.AreEqual(EquipmentOutcome.DockEmpty, second.HookBodycam(dock));
            Assert.IsFalse(second.BodycamWorn);
        }

        [Test]
        public void Devolver_la_bodycam_la_vuelve_a_la_base_y_corta_la_grabacion_en_ese_instante()
        {
            var agent = new AgentEquipment();
            var dock = new ChargingDock(2);
            agent.PutOnVest();
            agent.HookBodycam(dock);
            agent.ToggleBodycamRecording(100d);

            Assert.AreEqual(EquipmentOutcome.Done, agent.ReturnBodycam(dock, 160d));

            Assert.IsFalse(agent.BodycamWorn);
            Assert.IsFalse(agent.BodycamRecording);
            Assert.AreEqual(2, dock.Available);
            Assert.AreEqual(60d, agent.BodycamTimeline.TotalRecorded(500d), 1e-9, "Grabó de 100 a 160 s y no más.");
        }

        [Test]
        public void No_se_puede_devolver_una_bodycam_que_no_se_lleva_ni_a_una_base_completa()
        {
            var agent = new AgentEquipment();
            var dock = new ChargingDock(1);
            Assert.AreEqual(EquipmentOutcome.NotWorn, agent.ReturnBodycam(dock, 0d));

            agent.PutOnVest();
            agent.HookBodycam(new ChargingDock(1)); // la sacó de otra base
            Assert.AreEqual(EquipmentOutcome.DockFull, agent.ReturnBodycam(dock, 0d));
            Assert.IsTrue(agent.BodycamWorn, "Si no cabe, la sigue llevando.");
        }

        // ── Grabación ──

        [Test]
        public void B_sin_bodycam_no_graba()
        {
            var agent = new AgentEquipment();
            agent.PutOnVest();

            Assert.AreEqual(EquipmentOutcome.NotWorn, agent.ToggleBodycamRecording(10d));
            Assert.IsFalse(agent.BodycamRecording);
            Assert.AreEqual(0, agent.BodycamTimeline.Spans.Count);
        }

        [Test]
        public void La_bodycam_sale_apagada_y_B_inicia_y_detiene_la_grabacion()
        {
            var agent = Equipped();
            Assert.IsFalse(agent.BodycamRecording, "Recién enganchada no graba.");

            agent.ToggleBodycamRecording(100d);
            Assert.IsTrue(agent.BodycamRecording);
            agent.ToggleBodycamRecording(160d);
            Assert.IsFalse(agent.BodycamRecording);
            agent.ToggleBodycamRecording(300d);

            var spans = agent.BodycamTimeline.Spans;
            Assert.AreEqual(2, spans.Count);
            Assert.AreEqual(100d, spans[0].Start);
            Assert.AreEqual(160d, spans[0].End);
            Assert.IsNull(spans[1].End, "El segundo tramo sigue abierto.");
        }

        [Test]
        public void La_linea_de_tiempo_responde_si_habia_imagen_en_un_instante()
        {
            var agent = Equipped();
            agent.ToggleBodycamRecording(100d);
            agent.ToggleBodycamRecording(160d);
            agent.ToggleBodycamRecording(300d);

            var timeline = agent.BodycamTimeline;
            Assert.IsFalse(timeline.WasRecordingAt(50d), "Antes de encender: «Sin grabación».");
            Assert.IsTrue(timeline.WasRecordingAt(100d));
            Assert.IsTrue(timeline.WasRecordingAt(130d));
            Assert.IsTrue(timeline.WasRecordingAt(160d));
            Assert.IsFalse(timeline.WasRecordingAt(200d), "Entre los dos tramos estuvo apagada.");
            Assert.IsTrue(timeline.WasRecordingAt(5000d), "El tramo abierto cubre hasta ahora.");
            Assert.AreEqual(60d + 30d, timeline.TotalRecorded(330d), 1e-9);
        }

        [Test]
        public void Detener_o_iniciar_dos_veces_seguidas_en_la_linea_de_tiempo_no_duplica_tramos()
        {
            var timeline = new RecordingTimeline();
            timeline.Stop(5d); // nada que detener
            timeline.Start(10d);
            timeline.Start(20d); // ya estaba grabando: conserva el inicio
            timeline.Stop(30d);

            Assert.AreEqual(1, timeline.Spans.Count);
            Assert.AreEqual(10d, timeline.Spans[0].Start);
            Assert.AreEqual(30d, timeline.Spans[0].End);
        }

        private static AgentEquipment Equipped()
        {
            var agent = new AgentEquipment();
            agent.PutOnVest();
            agent.HookBodycam(new ChargingDock(4));
            return agent;
        }

        // ── Reloj del juego ──

        [Test]
        public void El_turno_empieza_a_las_2215_y_el_texto_pasa_la_medianoche()
        {
            Assert.AreEqual("22:15:00", GameClock.Format(GameClock.DefaultStartSeconds));
            Assert.AreEqual("23:59:59", GameClock.Format(86399d));
            Assert.AreEqual("00:00:05", GameClock.Format(86400d + 5d));
            Assert.AreEqual("23:59:55", GameClock.Format(-5d));
        }

        [Test]
        public void El_reloj_avanza_con_la_escala_y_descarta_valores_invalidos()
        {
            var clock = new GameClock(GameClock.DefaultStartSeconds);
            clock.Advance(47d);
            Assert.AreEqual("22:15:47", clock.Text);

            clock.TimeScale = 60d;
            clock.Advance(1d);
            Assert.AreEqual("22:16:47", clock.Text);

            var before = clock.TotalSeconds;
            clock.Advance(-3d);
            clock.Advance(double.NaN);
            clock.Advance(double.PositiveInfinity);
            Assert.AreEqual(before, clock.TotalSeconds);
        }

        [Test]
        public void El_reloj_del_turno_se_crea_y_se_borra()
        {
            GameClock.Clear();
            Assert.IsNull(GameClock.Current);
            Assert.AreEqual(0d, GameClock.NowOrZero);

            var clock = GameClock.StartNew();
            Assert.AreSame(clock, GameClock.Current);
            Assert.AreEqual(GameClock.DefaultStartSeconds, GameClock.NowOrZero);
            GameClock.Clear();
        }

        // ── Pitidos ──

        [Test]
        public void El_pitido_de_inicio_son_dos_tonos_cortos_separados_por_un_silencio()
        {
            var data = BeepSynth.Samples(BeepKind.Start);
            var rate = BeepSynth.DefaultSampleRate;

            Assert.AreEqual(0.25f, data.Length / (float)rate, 0.01f);
            Assert.IsTrue(Peak(data, 0.00f, 0.09f) > 0.3f, "Primer tono.");
            Assert.IsTrue(Peak(data, 0.10f, 0.15f) < 1e-6f, "Silencio entre los dos.");
            Assert.IsTrue(Peak(data, 0.17f, 0.24f) > 0.3f, "Segundo tono.");
        }

        [Test]
        public void El_pitido_de_parada_es_uno_solo_mas_largo_y_distinto()
        {
            var start = BeepSynth.Samples(BeepKind.Start);
            var stop = BeepSynth.Samples(BeepKind.Stop);

            Assert.Greater(stop.Length, start.Length);
            Assert.IsTrue(Peak(stop, 0.02f, 0.36f) > 0.3f);
            // Sin silencio en el medio: es un único tono.
            Assert.IsTrue(Enumerable.Range(0, 10).All(i => Peak(stop, 0.02f + i * 0.03f, 0.05f + i * 0.03f) > 0.2f));
        }

        [Test]
        [TestCase(BeepKind.Start)]
        [TestCase(BeepKind.Stop)]
        public void Los_pitidos_son_audibles_pero_no_saturan_y_empiezan_y_terminan_sin_chasquido(BeepKind kind)
        {
            var data = BeepSynth.Samples(kind);

            Assert.IsTrue(data.All(v => !float.IsNaN(v) && !float.IsInfinity(v)));
            var peak = data.Max(v => Mathf.Abs(v));
            Assert.That(peak, Is.InRange(0.3f, 0.5f), "Volumen razonable, lejos de saturar.");
            Assert.Less(Mathf.Abs(data[0]), 0.05f, "Entra suave.");
            Assert.Less(Mathf.Abs(data[^1]), 0.05f, "Sale suave.");
        }

        [Test]
        public void Un_tipo_de_pitido_desconocido_se_rechaza()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BeepSynth.Samples((BeepKind)99));
        }

        private static float Peak(float[] data, float fromSeconds, float toSeconds)
        {
            var rate = BeepSynth.DefaultSampleRate;
            var from = Mathf.Clamp((int)(fromSeconds * rate), 0, data.Length - 1);
            var to = Mathf.Clamp((int)(toSeconds * rate), from, data.Length - 1);
            var peak = 0f;
            for (var i = from; i <= to; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            return peak;
        }

        // ── Preferencias ──

        [Test]
        public void El_efecto_de_lente_de_la_bodycam_viene_activado_y_se_guarda_apagado()
        {
            var settings = new LocalSettings();
            Assert.IsTrue(settings.bodycamLensEffects);

            settings.bodycamLensEffects = false;
            var back = JsonUtility.FromJson<LocalSettings>(JsonUtility.ToJson(settings));
            Assert.IsFalse(back.bodycamLensEffects);
        }

        [Test]
        public void Un_archivo_de_preferencias_viejo_sin_el_campo_nuevo_sigue_funcionando()
        {
            var old = JsonUtility.FromJson<LocalSettings>("{\"version\":1,\"lastOnFootView\":\"ThirdPerson\",\"mouseSensitivity\":1.5}");
            old.Sanitize();

            Assert.AreEqual(CameraView.ThirdPerson, old.ToViewState().LastOnFoot);
            Assert.IsTrue(old.bodycamLensEffects, "Sin el campo, queda el valor de fábrica.");
        }

        // ── Vistas con la bodycam puesta ──

        [Test]
        public void Con_la_bodycam_puesta_V_recorre_primera_tercera_y_bodycam()
        {
            var state = new ViewState();
            Assert.AreEqual(CameraView.ThirdPerson, state.Next(ViewContext.OnFoot, true));
            Assert.AreEqual(CameraView.Bodycam, state.Next(ViewContext.OnFoot, true));
            Assert.AreEqual(CameraView.FirstPerson, state.Next(ViewContext.OnFoot, true));
        }

        [Test]
        public void Sin_la_bodycam_puesta_la_ultima_vista_bodycam_cae_en_primera_persona_y_V_sigue_andando()
        {
            var state = new ViewState { LastOnFoot = CameraView.Bodycam };

            Assert.AreEqual(CameraView.FirstPerson, state.Current(ViewContext.OnFoot, false));
            Assert.AreEqual(CameraView.ThirdPerson, state.Next(ViewContext.OnFoot, false));
        }
    }
}
