using System;
using System.IO;
using System.Linq;
using Codigo4.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Tests
{
    public class ControlsTests
    {
        // Las teclas iniciales de Windows, tal como las pide el prompt (sección «Controles iniciales de Windows»).
        // Está escrita a mano a propósito: no sale del mismo código que genera el asset.
        private static readonly (string Map, string Action, string Key)[] Spec =
        {
            ("OnFoot", "Interact", "e"), ("OnFoot", "ToggleView", "v"), ("OnFoot", "ToggleBodycam", "b"),
            ("OnFoot", "Map", "m"), ("OnFoot", "Radio", "t"), ("OnFoot", "Objectives", "tab"),
            ("OnFoot", "OrderWheel", "q"), ("OnFoot", "Challenge", "f"), ("OnFoot", "Pause", "escape"),
            ("OnFoot", "Gps", "g"), ("OnFoot", "Reload", "r"), ("OnFoot", "EquipLessLethal", "1"), ("OnFoot", "EquipFirearm", "2"),
            ("Vehicle", "Gps", "g"),
            ("Vehicle", "Pause", "escape"),

            ("Vehicle", "Interact", "e"), ("Vehicle", "EngineToggle", "i"), ("Vehicle", "Handbrake", "space"),
            ("Vehicle", "Lights", "l"), ("Vehicle", "Siren", "k"), ("Vehicle", "ToggleView", "v"),
            ("Vehicle", "ToggleBodycam", "b"), ("Vehicle", "ToggleDashcam", "j"), ("Vehicle", "Map", "m"),
            ("Vehicle", "Radio", "t"), ("Vehicle", "Objectives", "tab"), ("Vehicle", "OrderWheel", "q"),
        };

        private string _tmp;
        private InputActionAsset _asset;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "c4controls-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            _asset = ControlsStore.LoadDefaultAsset();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_asset);
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        private InputAction Action(string map, string action) => _asset.FindActionMap(map, true).FindAction(action, true);

        [Test]
        public void Hay_tres_mapas_separados_para_el_agente_a_pie_el_vehiculo_y_la_interfaz()
        {
            CollectionAssert.AreEquivalent(new[] { "OnFoot", "Vehicle", "UI" }, _asset.actionMaps.Select(m => m.name).ToArray());

            _asset.FindActionMap("OnFoot").Enable();
            Assert.IsTrue(_asset.FindActionMap("OnFoot").enabled);
            Assert.IsFalse(_asset.FindActionMap("Vehicle").enabled, "Habilitar un mapa no debe habilitar los otros.");
            Assert.IsFalse(_asset.FindActionMap("UI").enabled);
            _asset.FindActionMap("OnFoot").Disable();
        }

        [Test]
        public void Cada_tecla_del_prompt_esta_en_la_accion_y_el_mapa_correctos()
        {
            foreach (var (map, action, key) in Spec)
            {
                var path = "<Keyboard>/" + key;
                Assert.IsTrue(Action(map, action).bindings.Any(b => b.effectivePath == path),
                    $"{map}/{action} debería estar en {path}");
            }
        }

        [TestCase("OnFoot")]
        [TestCase("Vehicle")]
        public void WASD_mueve_y_el_mouse_mira(string map)
        {
            var move = Action(map, "Move");
            var parts = move.bindings.Where(b => b.isPartOfComposite).Select(b => b.effectivePath).ToArray();
            CollectionAssert.AreEquivalent(new[] { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" }, parts);
            Assert.AreEqual("Vector2", move.expectedControlType);

            Assert.IsTrue(Action(map, "Look").bindings.Any(b => b.effectivePath == "<Mouse>/delta"));
        }

        [Test]
        public void Balizas_y_sirena_son_acciones_independientes_en_teclas_distintas()
        {
            var lights = Action("Vehicle", "Lights");
            var siren = Action("Vehicle", "Siren");
            Assert.AreNotEqual(lights.id, siren.id);
            Assert.AreNotEqual(lights.bindings[0].effectivePath, siren.bindings[0].effectivePath);
        }

        [Test]
        public void La_interfaz_tiene_las_acciones_que_espera_el_modulo_de_UI()
        {
            foreach (var name in new[] { "Navigate", "Submit", "Cancel", "Point", "Click", "RightClick", "MiddleClick", "ScrollWheel" })
                Assert.IsNotNull(_asset.FindActionMap("UI").FindAction(name), $"Falta UI/{name}");
        }

        [Test]
        public void Ninguna_tecla_se_repite_dentro_de_un_mismo_mapa()
        {
            foreach (var map in _asset.actionMaps)
            {
                var repeated = map.bindings
                    .Where(b => !b.isComposite && !string.IsNullOrEmpty(b.effectivePath))
                    .GroupBy(b => b.effectivePath)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToArray();
                // En la interfaz las flechas y WASD navegan lo mismo a propósito, pero nunca comparten tecla entre sí.
                CollectionAssert.IsEmpty(repeated, $"Teclas repetidas en el mapa {map.name}: {string.Join(", ", repeated)}");
            }
        }

        [Test]
        public void El_esquema_de_control_es_teclado_y_mouse()
        {
            Assert.AreEqual(1, _asset.controlSchemes.Count);
            Assert.AreEqual(ControlNames.SchemeKeyboardMouse, _asset.controlSchemes[0].name);
        }

        // ── Reasignar teclas ──

        [Test]
        public void Una_tecla_reasignada_se_guarda_y_se_recupera_sin_tocar_el_asset_del_proyecto()
        {
            var path = Path.Combine(_tmp, "controls.json");
            var interact = Action("OnFoot", "Interact");
            interact.ApplyBindingOverride("<Keyboard>/g");
            Assert.AreEqual("<Keyboard>/g", interact.bindings[0].effectivePath);
            ControlsStore.Save(_asset, path);

            var other = ControlsStore.LoadDefaultAsset();
            try
            {
                Assert.AreEqual("<Keyboard>/e", other.FindActionMap("OnFoot").FindAction("Interact").bindings[0].effectivePath, "La copia nueva parte de fábrica.");
                Assert.IsTrue(ControlsStore.Load(other, path));
                Assert.AreEqual("<Keyboard>/g", other.FindActionMap("OnFoot").FindAction("Interact").bindings[0].effectivePath);
                Assert.AreEqual("<Keyboard>/e", other.FindActionMap("Vehicle").FindAction("Interact").bindings[0].effectivePath, "Solo cambia la acción reasignada.");

                ControlsStore.ResetToDefaults(other, path);
                Assert.AreEqual("<Keyboard>/e", other.FindActionMap("OnFoot").FindAction("Interact").bindings[0].effectivePath);
                Assert.IsFalse(File.Exists(path));
            }
            finally { UnityEngine.Object.DestroyImmediate(other); }

            var source = Resources.Load<InputActionAsset>(ControlNames.AssetResourcePath);
            Assert.AreEqual("<Keyboard>/e", source.FindActionMap("OnFoot").FindAction("Interact").bindings[0].effectivePath, "El asset del proyecto no se modifica.");
        }

        [Test]
        public void Sin_archivo_o_con_archivo_danado_quedan_las_teclas_de_fabrica()
        {
            Assert.IsFalse(ControlsStore.Load(_asset, Path.Combine(_tmp, "no-existe.json")));

            var bad = Path.Combine(_tmp, "danado.json");
            File.WriteAllText(bad, "{ esto no es json");
            Assert.IsFalse(ControlsStore.Load(_asset, bad)); // avisa por consola (advertencia) y no lanza
            Assert.AreEqual("<Keyboard>/e", Action("OnFoot", "Interact").bindings[0].effectivePath);
        }

        [Test]
        public void Detecta_teclas_repetidas_dentro_del_mismo_mapa_al_reasignar()
        {
            var interact = Action("OnFoot", "Interact");
            Assert.IsEmpty(RebindConflicts.Find(interact, 0));

            interact.ApplyBindingOverride("<Keyboard>/v"); // ya la usa ToggleView
            var conflicts = RebindConflicts.Find(interact, 0);

            Assert.AreEqual(1, conflicts.Count);
            Assert.AreEqual("ToggleView", conflicts[0].Action.name);

            // En el mapa del vehículo, la misma «v» no es un conflicto de a pie.
            Assert.IsEmpty(RebindConflicts.Find(Action("Vehicle", "Interact"), 0));
        }

        [Test]
        public void La_ruta_por_defecto_de_los_controles_guardados_esta_fuera_de_la_instalacion()
        {
            StringAssert.StartsWith(Path.GetFullPath(Application.persistentDataPath), Path.GetFullPath(ControlsStore.DefaultPath));
        }
    }
}
