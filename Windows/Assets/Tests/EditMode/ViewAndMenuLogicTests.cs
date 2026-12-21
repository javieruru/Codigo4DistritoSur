using System;
using System.IO;
using System.Linq;
using Codigo4.Core;
using Codigo4.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Tests
{
    /// <summary>Lógica pura de vistas, modos de juego, preferencias y etiquetas de controles (no necesita escena).</summary>
    public class ViewAndMenuLogicTests
    {
        // ── Vistas (sección 03 del prompt) ──

        [Test]
        public void A_pie_V_recorre_primera_y_tercera_persona_y_la_bodycam_solo_si_se_lleva_puesta()
        {
            CollectionAssert.AreEqual(new[] { CameraView.FirstPerson, CameraView.ThirdPerson },
                ViewRules.Cycle(ViewContext.OnFoot, bodycamWorn: false));
            CollectionAssert.AreEqual(new[] { CameraView.FirstPerson, CameraView.ThirdPerson, CameraView.Bodycam },
                ViewRules.Cycle(ViewContext.OnFoot, bodycamWorn: true));
        }

        [Test]
        public void En_vehiculo_el_orden_es_primera_dashcam_tercera_bodycam_capo()
        {
            CollectionAssert.AreEqual(
                new[] { CameraView.FirstPerson, CameraView.Dashcam, CameraView.ThirdPerson, CameraView.Bodycam, CameraView.Hood },
                ViewRules.Cycle(ViewContext.Vehicle, bodycamWorn: true));
            CollectionAssert.DoesNotContain(ViewRules.Cycle(ViewContext.Vehicle, bodycamWorn: false), CameraView.Bodycam);
        }

        [Test]
        public void La_dashcam_y_el_capo_no_existen_a_pie()
        {
            Assert.IsFalse(ViewRules.IsAvailable(ViewContext.OnFoot, CameraView.Dashcam, true));
            Assert.IsFalse(ViewRules.IsAvailable(ViewContext.OnFoot, CameraView.Hood, true));
        }

        [Test]
        public void V_alterna_y_da_la_vuelta()
        {
            var state = new ViewState();
            Assert.AreEqual(CameraView.FirstPerson, state.Current(ViewContext.OnFoot, false));
            Assert.AreEqual(CameraView.ThirdPerson, state.Next(ViewContext.OnFoot, false));
            Assert.AreEqual(CameraView.FirstPerson, state.Next(ViewContext.OnFoot, false));
        }

        [Test]
        public void La_ultima_vista_a_pie_y_en_vehiculo_se_guardan_por_separado()
        {
            var state = new ViewState();
            state.Next(ViewContext.OnFoot, false);   // a pie: tercera persona
            state.Next(ViewContext.Vehicle, false);  // vehículo: dashcam
            state.Next(ViewContext.Vehicle, false);  // vehículo: tercera persona

            Assert.AreEqual(CameraView.ThirdPerson, state.LastOnFoot);
            Assert.AreEqual(CameraView.ThirdPerson, state.LastVehicle);

            state.Next(ViewContext.Vehicle, false);  // vehículo: da la vuelta a primera persona
            Assert.AreEqual(CameraView.ThirdPerson, state.LastOnFoot, "Cambiar la vista del vehículo no toca la de a pie.");
        }

        [Test]
        public void Si_la_ultima_vista_ya_no_esta_disponible_se_vuelve_a_la_de_por_defecto()
        {
            var state = new ViewState { LastOnFoot = CameraView.Bodycam };
            Assert.AreEqual(CameraView.FirstPerson, state.Current(ViewContext.OnFoot, bodycamWorn: false));
            Assert.AreEqual(CameraView.Bodycam, state.Current(ViewContext.OnFoot, bodycamWorn: true));
        }

        [Test]
        public void Cada_vista_tiene_nombre_en_espanol()
        {
            foreach (CameraView view in Enum.GetValues(typeof(CameraView)))
                Assert.IsFalse(string.IsNullOrWhiteSpace(ViewRules.SpanishName(view)), view.ToString());
            Assert.AreEqual("Primera persona", ViewRules.SpanishName(CameraView.FirstPerson));
            Assert.AreEqual("Tercera persona", ViewRules.SpanishName(CameraView.ThirdPerson));
        }

        // ── Modos de juego ──

        [Test]
        public void Hay_cuatro_modos_y_solo_el_solitario_esta_disponible()
        {
            Assert.AreEqual(4, GameModes.All.Count);
            Assert.AreEqual("Solitario", GameModes.Get(GameMode.Solo).Name);
            CollectionAssert.AreEqual(new[] { GameMode.Solo }, GameModes.All.Where(m => m.Available).Select(m => m.Mode).ToArray());
        }

        [Test]
        public void Los_modos_no_disponibles_explican_por_que_y_dicen_Proximamente()
        {
            foreach (var info in GameModes.All.Where(m => !m.Available))
                StringAssert.StartsWith("Próximamente", info.UnavailableReason, info.Name);
        }

        [Test]
        public void No_se_puede_empezar_una_partida_en_un_modo_no_disponible()
        {
            GameSession.Reset();
            Assert.Throws<InvalidOperationException>(() => GameSession.Begin(GameMode.SoloConBots));
            Assert.IsFalse(GameSession.StartedFromMenu);

            GameSession.Begin(GameMode.Solo);
            Assert.IsTrue(GameSession.StartedFromMenu);
            Assert.AreEqual(GameMode.Solo, GameSession.Mode);
            GameSession.Reset();
        }

        // ── Preferencias del jugador local ──

        private string _tmp;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "c4settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        [Test]
        public void Las_preferencias_se_guardan_y_se_recuperan_incluidas_las_dos_ultimas_vistas()
        {
            var path = Path.Combine(_tmp, "settings.json");
            var settings = new LocalSettings { mouseSensitivity = 1.7f, invertY = true, thirdPersonDistance = 4.5f };
            settings.StoreViewState(new ViewState { LastOnFoot = CameraView.ThirdPerson, LastVehicle = CameraView.Dashcam });
            LocalSettingsStore.Save(path, settings);

            var loaded = LocalSettingsStore.Load(path);
            Assert.AreEqual(1.7f, loaded.mouseSensitivity, 1e-4f);
            Assert.IsTrue(loaded.invertY);
            Assert.AreEqual(4.5f, loaded.thirdPersonDistance, 1e-4f);
            var state = loaded.ToViewState();
            Assert.AreEqual(CameraView.ThirdPerson, state.LastOnFoot);
            Assert.AreEqual(CameraView.Dashcam, state.LastVehicle);
        }

        [Test]
        public void Sin_archivo_o_con_archivo_danado_se_usan_los_valores_de_fabrica()
        {
            var missing = LocalSettingsStore.Load(Path.Combine(_tmp, "no-existe.json"));
            Assert.AreEqual(1f, missing.mouseSensitivity);
            Assert.AreEqual(CameraView.FirstPerson, missing.ToViewState().LastOnFoot);

            var bad = Path.Combine(_tmp, "danado.json");
            File.WriteAllText(bad, "{ esto no es json");
            Assert.AreEqual(1f, LocalSettingsStore.Load(bad).mouseSensitivity);
        }

        [Test]
        public void Los_valores_fuera_de_rango_o_inventados_se_corrigen()
        {
            var path = Path.Combine(_tmp, "settings.json");
            File.WriteAllText(path, "{\"mouseSensitivity\": 99, \"thirdPersonDistance\": -5, \"lastOnFootView\": \"Teletransporte\", \"lastVehicleView\": \"Hood\"}");

            var loaded = LocalSettingsStore.Load(path);
            Assert.AreEqual(LocalSettings.MaxSensitivity, loaded.mouseSensitivity);
            Assert.AreEqual(LocalSettings.MinThirdPersonDistance, loaded.thirdPersonDistance);
            Assert.AreEqual(CameraView.FirstPerson, loaded.ToViewState().LastOnFoot, "Una vista inexistente cae en la de por defecto.");
            Assert.AreEqual(CameraView.Hood, loaded.ToViewState().LastVehicle);
        }

        [Test]
        public void El_archivo_de_preferencias_esta_fuera_de_la_instalacion()
        {
            LocalSettingsStore.PathOverride = null;
            StringAssert.StartsWith(System.IO.Path.GetFullPath(Application.persistentDataPath), System.IO.Path.GetFullPath(LocalSettingsStore.Path));
        }

        // ── Etiquetas de controles ──

        private static string KeysOf(string map, string action)
        {
            var asset = ControlsStore.LoadDefaultAsset();
            try { return ControlLabels.Keys(asset.FindActionMap(map, true).FindAction(action, true)); }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        [Test]
        public void Las_etiquetas_muestran_las_teclas_en_espanol()
        {
            Assert.AreEqual("E", KeysOf("OnFoot", "Interact"));
            Assert.AreEqual("W A S D", KeysOf("OnFoot", "Move"));
            Assert.AreEqual("Mouse", KeysOf("OnFoot", "Look"));
            Assert.AreEqual("Espacio", KeysOf("Vehicle", "Handbrake"));
            Assert.AreEqual("Esc", KeysOf("OnFoot", "Pause"));
            Assert.AreEqual("Tab", KeysOf("OnFoot", "Objectives"));
        }

        [Test]
        public void Una_tecla_reasignada_se_muestra_con_su_nueva_tecla()
        {
            var asset = ControlsStore.LoadDefaultAsset();
            try
            {
                var action = asset.FindActionMap("OnFoot", true).FindAction("Interact", true);
                action.ApplyBindingOverride("<Keyboard>/g");
                Assert.AreEqual("G", ControlLabels.Keys(action));
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        [Test]
        public void Mover_se_llama_Conducir_en_el_vehiculo()
        {
            Assert.AreEqual("Caminar", ControlLabels.ActionName("OnFoot", "Move"));
            Assert.AreEqual("Conducir", ControlLabels.ActionName("Vehicle", "Move"));
        }
    }
}
