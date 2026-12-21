using System;
using Codigo4.Core;
using NUnit.Framework;
using UnityEngine;

namespace Codigo4.Tests
{
    public class AgentIdentityTests
    {
        // ── Nombre en el estampado ──

        [TestCase("Beatriz", "Roldán", "B. ROLDÁN")]
        [TestCase("  beatriz  ", "  roldán ", "B. ROLDÁN")]
        [TestCase("ana maría", "pérez gómez", "A. PÉREZ GÓMEZ")]
        [TestCase("Ñandú", "Álvarez", "Ñ. ÁLVAREZ")]
        [TestCase("Jean-Luc", "O'Brien", "J. O'BRIEN")]
        public void El_nombre_se_estampa_como_inicial_y_apellido_en_mayusculas(string first, string last, string expected) =>
            Assert.AreEqual(expected, AgentIdentity.StampName(first, last));

        [TestCase("", "", "AGENTE")]
        [TestCase(null, null, "AGENTE")]
        [TestCase("   ", "   ", "AGENTE")]
        [TestCase("Beatriz", "", "BEATRIZ")]
        [TestCase("", "Roldán", "ROLDÁN")]
        [TestCase("123", "", "AGENTE")]
        public void Con_datos_incompletos_se_muestra_lo_que_hay_o_AGENTE(string first, string last, string expected) =>
            Assert.AreEqual(expected, AgentIdentity.StampName(first, last));

        [Test]
        public void Limpiar_descarta_todo_lo_que_no_es_letra_espacio_guion_o_apostrofe()
        {
            Assert.AreEqual("Ana script", AgentIdentity.Clean("Ana123 <script>"));
            Assert.AreEqual("Ana Maria", AgentIdentity.Clean("Ana\t\n  Maria"), "Los espacios repetidos se juntan en uno.");
            Assert.AreEqual("Ana", AgentIdentity.Clean("Ana\u0000\u200B"), "Ni caracteres de control ni invisibles.");
            Assert.AreEqual(string.Empty, AgentIdentity.Clean(null));
            Assert.AreEqual(string.Empty, AgentIdentity.Clean("1234 ,.;"));
        }

        [Test]
        public void El_largo_tiene_tope_y_no_deja_un_espacio_al_final()
        {
            var cleaned = AgentIdentity.Clean(new string('a', 100));
            Assert.AreEqual(AgentIdentity.MaxNameLength, cleaned.Length);

            var cut = AgentIdentity.Clean("aaaaaaaaaaaaaaaaaaa bbbbbbbb"); // el espacio cae justo en el corte
            Assert.IsFalse(cut.EndsWith(" "), cut);
            Assert.LessOrEqual(cut.Length, AgentIdentity.MaxNameLength);
        }

        [Test]
        public void Las_preferencias_limpian_el_nombre_al_leerlas_y_lo_conservan_al_guardarlas()
        {
            var settings = new LocalSettings { agentFirstName = "  Bea<>triz ", agentLastName = "Roldán\u0007" };
            settings.Sanitize();
            Assert.AreEqual("Beatriz", settings.agentFirstName);
            Assert.AreEqual("Roldán", settings.agentLastName);

            var roundTrip = JsonUtility.FromJson<LocalSettings>(JsonUtility.ToJson(settings));
            Assert.AreEqual("B. ROLDÁN", AgentIdentity.StampName(roundTrip));
        }

        [Test]
        public void Unas_preferencias_viejas_sin_nombre_siguen_leyendose()
        {
            var old = JsonUtility.FromJson<LocalSettings>("{\"version\":1,\"mouseSensitivity\":1.5}");
            old.Sanitize();
            Assert.AreEqual("AGENTE", AgentIdentity.StampName(old));
            Assert.AreEqual("AGENTE", AgentIdentity.StampName((LocalSettings)null));
        }

        [Test]
        public void El_repositorio_no_trae_ningun_nombre_de_agente_de_fabrica()
        {
            var factory = new LocalSettings();
            Assert.AreEqual(string.Empty, factory.agentFirstName);
            Assert.AreEqual(string.Empty, factory.agentLastName);
        }

        // ── Fecha y estampado ──

        [Test]
        public void El_turno_empieza_la_noche_del_14_de_marzo_a_las_2215()
        {
            var clock = new GameClock(GameClock.DefaultStartSeconds);
            Assert.AreEqual("2026-03-14 22:15:00 -0300", CameraStamp.DateTimeLine(clock.TotalSeconds));
        }

        [Test]
        public void Pasada_la_medianoche_la_fecha_avanza_un_dia_y_la_hora_vuelve_a_cero()
        {
            var clock = new GameClock(GameClock.DefaultStartSeconds);
            clock.Advance(1.75d * 3600d); // 00:00
            Assert.AreEqual("2026-03-15 00:00:00 -0300", CameraStamp.DateTimeLine(clock.TotalSeconds));
            clock.Advance(24d * 3600d);
            Assert.AreEqual("2026-03-16 00:00:00 -0300", CameraStamp.DateTimeLine(clock.TotalSeconds));
            Assert.AreEqual("2026-03-14", GameClock.DateText(0d), "Antes del turno, el mismo día.");
            Assert.AreEqual("2026-03-13", GameClock.DateText(-1d), "Un segundo antes de la medianoche del día anterior.");
        }

        [Test]
        public void Las_lineas_del_estampado_llevan_la_marca_ficticia_y_nunca_la_de_un_fabricante_real()
        {
            Assert.AreEqual("B. ROLDÁN   CENTINELA BODY 1 U4-0412", CameraStamp.BodycamLine("B. ROLDÁN"));
            Assert.AreEqual("MÓVIL 4   B. ROLDÁN   CENTINELA DASH 1", CameraStamp.DashcamLine("Móvil 4", "B. ROLDÁN"));

            var all = (CameraStamp.Brand + CameraStamp.BodycamModel + CameraStamp.DashcamModel).ToUpperInvariant();
            StringAssert.DoesNotContain("AXON", all);
            StringAssert.DoesNotContain("TASER", all);
        }
    }
}
