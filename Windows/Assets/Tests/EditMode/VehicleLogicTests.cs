using System;
using System.Linq;
using Codigo4.Core;
using NUnit.Framework;
using UnityEngine;

namespace Codigo4.Tests
{
    /// <summary>Lógica pura de la armería, el equipo, el manejo y los sonidos del vehículo: sin escena ni física.</summary>
    public class VehicleLogicTests
    {
        private static EquipmentItemDefinition Item(string name, LoadoutSlot slot, int charges = 0, int magazines = 0, int rounds = 0, bool none = false)
        {
            var item = ScriptableObject.CreateInstance<EquipmentItemDefinition>();
            item.id = name.ToLowerInvariant();
            item.displayName = name;
            item.slot = slot;
            item.charges = charges;
            item.magazines = magazines;
            item.roundsPerMagazine = rounds;
            item.isNone = none;
            return item;
        }

        private static EquipmentItemDefinition Taser() => Item("Electrochoque", LoadoutSlot.LessLethal, charges: 2);
        private static EquipmentItemDefinition Baton() => Item("Bastón extensible", LoadoutSlot.LessLethal);
        private static EquipmentItemDefinition Pistol() => Item("Pistola reglamentaria", LoadoutSlot.Firearm, magazines: 2, rounds: 15);
        private static EquipmentItemDefinition NoGun() => Item("Sin arma de fuego", LoadoutSlot.Firearm, none: true);

        // ── Equipo retirado ──

        [Test]
        public void Un_retiro_necesita_las_dos_ranuras_y_en_su_lugar()
        {
            Assert.Throws<ArgumentException>(() => new Loadout(null, Pistol()));
            Assert.Throws<ArgumentException>(() => new Loadout(Taser(), null));
            Assert.Throws<ArgumentException>(() => new Loadout(Pistol(), Pistol()), "Un arma de fuego no entra en la ranura de menos letal.");
            Assert.Throws<ArgumentException>(() => new Loadout(Taser(), Taser()), "Un electrochoque no entra en la ranura del arma de fuego.");
        }

        [Test]
        public void La_municion_total_suma_el_cargador_puesto_y_los_de_repuesto()
        {
            var loadout = new Loadout(Taser(), Pistol());
            Assert.AreEqual(15, loadout.RoundsLoaded);
            Assert.AreEqual(2, loadout.SpareMagazines);
            Assert.AreEqual(45, loadout.TotalRounds);
            Assert.AreEqual(2, loadout.ChargesLeft);
            StringAssert.Contains("45 balas", loadout.Summary);
        }

        [Test]
        public void Salir_sin_arma_de_fuego_es_valido_y_no_lleva_municion()
        {
            var loadout = new Loadout(Baton(), NoGun());
            Assert.AreEqual(0, loadout.TotalRounds);
            Assert.AreEqual(0, loadout.ChargesLeft);
            StringAssert.Contains("sin arma de fuego", loadout.Summary);
        }

        [Test]
        public void El_resumen_de_cada_item_dice_cuanto_trae()
        {
            StringAssert.Contains("2 usos", Taser().Summary);
            StringAssert.Contains("15 balas", Pistol().Summary);
            StringAssert.Contains("2 cargadores", Pistol().Summary);
            Assert.AreEqual("Bastón extensible", Baton().Summary);
            Assert.AreEqual("Sin arma de fuego", NoGun().Summary);
            StringAssert.Contains("1 uso)", Item("Gas", LoadoutSlot.LessLethal, charges: 1).Summary);
        }

        [Test]
        public void El_borrador_solo_se_confirma_con_las_dos_ranuras_elegidas()
        {
            var draft = new LoadoutDraft();
            Assert.IsFalse(draft.CanConfirm);
            draft.Select(Taser());
            Assert.IsFalse(draft.CanConfirm, "Falta el arma.");
            draft.Select(NoGun());
            Assert.IsTrue(draft.CanConfirm);
            Assert.AreEqual("Electrochoque", draft.Build().LessLethal.displayName);
        }

        [Test]
        public void Elegir_otro_item_reemplaza_al_de_su_ranura_y_no_toca_la_otra()
        {
            var draft = new LoadoutDraft();
            var gun = Pistol();
            draft.Select(Taser());
            draft.Select(gun);
            draft.Select(Baton());

            Assert.AreEqual("Bastón extensible", draft.Selected(LoadoutSlot.LessLethal).displayName);
            Assert.AreSame(gun, draft.Selected(LoadoutSlot.Firearm), "El arma sigue elegida.");
            Assert.Throws<ArgumentNullException>(() => draft.Select(null));
        }

        [Test]
        public void Cambiar_el_equipo_parte_de_lo_que_ya_se_retiro()
        {
            var first = new Loadout(Taser(), Pistol());
            var draft = new LoadoutDraft(first);
            Assert.IsTrue(draft.CanConfirm, "Ya había equipo retirado: se puede confirmar tal cual.");
            draft.Select(NoGun());
            Assert.AreEqual(0, draft.Build().TotalRounds);
            Assert.AreEqual(45, first.TotalRounds, "El retiro anterior no cambia.");
        }

        // ── Manejo ──

        [Test]
        public void Sin_motor_encendido_o_sin_conductor_el_vehiculo_queda_frenado()
        {
            var command = DriveModel.Compute(1f, 0f, drivable: false, handbrake: false);
            Assert.AreEqual(0f, command.Motor);
            Assert.AreEqual(1f, command.Brake);
        }

        [Test]
        public void W_acelera_desde_detenido()
        {
            var command = DriveModel.Compute(1f, 0f, true, false);
            Assert.AreEqual(1f, command.Motor);
            Assert.AreEqual(0f, command.Brake);
        }

        [Test]
        public void S_frena_si_avanza_y_pone_marcha_atras_si_esta_detenido()
        {
            var braking = DriveModel.Compute(-1f, 8f, true, false);
            Assert.AreEqual(0f, braking.Motor, "Avanzando, S frena: no da marcha atrás.");
            Assert.AreEqual(1f, braking.Brake);

            var reversing = DriveModel.Compute(-1f, 0f, true, false);
            Assert.Less(reversing.Motor, 0f, "Detenido, S pone marcha atrás.");
            Assert.AreEqual(0f, reversing.Brake);
            Assert.Greater(reversing.Motor, -1f, "La marcha atrás es más suave que la de avance.");
        }

        [Test]
        public void W_con_el_vehiculo_yendo_marcha_atras_primero_frena()
        {
            var command = DriveModel.Compute(1f, -6f, true, false);
            Assert.AreEqual(0f, command.Motor);
            Assert.Greater(command.Brake, 0f);
        }

        [Test]
        public void El_freno_de_mano_frena_a_fondo_aunque_se_acelere()
        {
            var command = DriveModel.Compute(1f, 10f, true, handbrake: true);
            Assert.AreEqual(0f, command.Motor);
            Assert.AreEqual(1f, command.Brake);
        }

        [Test]
        public void Al_llegar_a_la_velocidad_maxima_se_corta_el_motor()
        {
            var command = DriveModel.Compute(1f, 41f, true, false, overSpeedLimit: true);
            Assert.AreEqual(0f, command.Motor);
            Assert.AreEqual(0f, command.Brake, "No frena: solo deja de empujar.");
        }

        [Test]
        public void Sin_tocar_nada_frena_suave_en_marcha_y_se_queda_quieto_casi_parado()
        {
            var rolling = DriveModel.Compute(0f, 15f, true, false);
            Assert.AreEqual(0f, rolling.Motor);
            Assert.That(rolling.Brake, Is.InRange(0.01f, 0.3f));

            var stopped = DriveModel.Compute(0f, 0.1f, true, false);
            Assert.Greater(stopped.Brake, rolling.Brake, "Casi parado, el freno se afirma para que no se vaya solo.");
        }

        [Test]
        public void La_direccion_gira_menos_a_mas_velocidad_y_es_simetrica()
        {
            var slow = DriveModel.SteerAngle(32f, 2f, 1f);
            var fast = DriveModel.SteerAngle(32f, 35f, 1f);
            Assert.Greater(slow, fast);
            Assert.AreEqual(32f * 0.3f, fast, 0.01f, "A 35 m/s gira el 30 % del máximo.");
            Assert.AreEqual(-slow, DriveModel.SteerAngle(32f, 2f, -1f), 0.0001f);
            Assert.AreEqual(DriveModel.SteerAngle(32f, 2f, 1f), DriveModel.SteerAngle(32f, 2f, 5f), 0.0001f, "La entrada se limita a ±1.");
            Assert.AreEqual(0f, DriveModel.SteerAngle(32f, 20f, 0f));
        }

        // ── Estado del vehículo y dashcam ──

        [Test]
        public void La_dashcam_empieza_a_grabar_sola_al_arrancar_el_motor()
        {
            var state = new VehicleState();
            Assert.IsFalse(state.DashcamRecording);
            state.StartEngine(100d);
            Assert.IsTrue(state.EngineOn);
            Assert.IsTrue(state.DashcamRecording);
            Assert.IsTrue(state.DashcamTimeline.WasRecordingAt(150d));
            Assert.IsFalse(state.DashcamTimeline.WasRecordingAt(99d), "Antes de arrancar no había grabación.");
        }

        [Test]
        public void Apagar_el_motor_no_corta_la_dashcam_y_J_la_controla_aparte()
        {
            var state = new VehicleState();
            state.StartEngine(10d);
            state.StopEngine();
            Assert.IsFalse(state.EngineOn);
            Assert.IsTrue(state.DashcamRecording, "Sigue registrando la calle aunque el agente esté dentro del edificio.");

            Assert.IsFalse(state.ToggleDashcam(60d), "J la detiene.");
            Assert.IsFalse(state.DashcamTimeline.WasRecordingAt(61d), "Sin grabación después de detenerla.");
            Assert.IsTrue(state.ToggleDashcam(90d), "J la vuelve a encender sin tocar el motor.");
            Assert.IsFalse(state.EngineOn);
            Assert.AreEqual(2, state.DashcamTimeline.Spans.Count);
        }

        [Test]
        public void Arrancar_dos_veces_no_abre_dos_tramos()
        {
            var state = new VehicleState();
            state.StartEngine(5d);
            state.StartEngine(9d);
            Assert.AreEqual(1, state.DashcamTimeline.Spans.Count);
            Assert.AreEqual(5d, state.DashcamTimeline.Spans[0].Start);
        }

        [Test]
        public void Solo_se_puede_bajar_con_el_vehiculo_detenido()
        {
            Assert.IsTrue(VehicleState.CanExit(0f));
            Assert.IsTrue(VehicleState.CanExit(-0.5f));
            Assert.IsFalse(VehicleState.CanExit(5f));
            Assert.IsFalse(VehicleState.CanExit(-8f), "Yendo marcha atrás tampoco.");
        }

        // ── Definición del vehículo ──

        [Test]
        public void La_definicion_deja_los_valores_en_rangos_que_no_rompen_la_fisica()
        {
            var definition = ScriptableObject.CreateInstance<VehicleDefinition>();
            definition.massKg = -5f;
            definition.motorTorque = 1e9f;
            definition.maxSteerDegrees = 170f;
            definition.maxSpeedKmh = 0f;
            definition.suspensionDistance = 0f;
            definition.seats = 99;
            definition.Sanitize();

            Assert.GreaterOrEqual(definition.massKg, 300f);
            Assert.LessOrEqual(definition.motorTorque, 20000f);
            Assert.LessOrEqual(definition.maxSteerDegrees, 50f);
            Assert.GreaterOrEqual(definition.maxSpeedKmh, 10f);
            Assert.GreaterOrEqual(definition.suspensionDistance, 0.05f);
            Assert.LessOrEqual(definition.seats, 8);
        }

        [Test]
        public void Los_avisos_usan_el_articulo_correcto_para_cada_vehiculo()
        {
            var patrol = ScriptableObject.CreateInstance<VehicleDefinition>();
            patrol.displayName = "Patrullero";
            Assert.AreEqual("el patrullero", patrol.WithArticle);
            Assert.AreEqual("al patrullero", patrol.ToPhrase);
            Assert.AreEqual("del patrullero", patrol.FromPhrase);

            var van = ScriptableObject.CreateInstance<VehicleDefinition>();
            van.displayName = "Camioneta policial";
            van.feminine = true;
            Assert.AreEqual("la camioneta policial", van.WithArticle);
            Assert.AreEqual("a la camioneta policial", van.ToPhrase);
            Assert.AreEqual("de la camioneta policial", van.FromPhrase);
        }

        [Test]
        public void El_texto_del_baul_lista_cada_item_con_su_cantidad()
        {
            var definition = ScriptableObject.CreateInstance<VehicleDefinition>();
            definition.trunk = new[]
            {
                new TrunkItem { name = "Esposas", quantity = 4 },
                new TrunkItem { name = "Extintor", quantity = 1 },
                new TrunkItem { name = "Cosa sin stock", quantity = 0 },
            };

            var lines = definition.TrunkText.Split('\n');
            CollectionAssert.AreEqual(new[] { "4 × Esposas", "Extintor" }, lines, "Un ítem solo no lleva «1 ×» y los que no quedan no se muestran.");

            definition.trunk = Array.Empty<TrunkItem>();
            StringAssert.Contains("vacío", definition.TrunkText);
        }

        // ── Sonidos ──

        [TestCase(VehicleSoundKind.Engine)]
        [TestCase(VehicleSoundKind.Siren)]
        [TestCase(VehicleSoundKind.Horn)]
        public void Cada_sonido_del_vehiculo_es_audio_real_y_sin_saturar(VehicleSoundKind kind)
        {
            var samples = VehicleSynth.Samples(kind);
            Assert.AreEqual((int)(VehicleSynth.DurationSeconds(kind) * VehicleSynth.SampleRate), samples.Length);
            var peak = samples.Max(v => Mathf.Abs(v));
            Assert.That(peak, Is.InRange(0.15f, 0.95f), "Se oye y no satura.");
            Assert.IsTrue(samples.All(v => !float.IsNaN(v) && !float.IsInfinity(v)));
        }

        [TestCase(VehicleSoundKind.Engine)]
        [TestCase(VehicleSoundKind.Siren)]
        [TestCase(VehicleSoundKind.Horn)]
        public void Los_sonidos_cierran_su_bucle_sin_salto_audible(VehicleSoundKind kind)
        {
            var samples = VehicleSynth.Samples(kind);
            var jump = Mathf.Abs(samples[samples.Length - 1] - samples[0]);
            var typical = Enumerable.Range(1, 200).Average(i => Mathf.Abs(samples[i] - samples[i - 1]));
            Assert.Less(jump, Mathf.Max(0.12f, typical * 4f), "El empalme del bucle no debe hacer «clic».");
        }

        [Test]
        public void La_sirena_dura_tres_segundos_y_el_motor_medio()
        {
            Assert.AreEqual(3f, VehicleSynth.DurationSeconds(VehicleSoundKind.Siren));
            Assert.AreEqual(0.5f, VehicleSynth.DurationSeconds(VehicleSoundKind.Engine));
        }

        // ── Lugares ──

        [TestCase(0f, 0f, "Recepción")]
        [TestCase(11f, 0f, "Pasillo")]
        [TestCase(14.8f, 0f, "Pasillo")]
        [TestCase(11.45f, 5f, "Vestuario")]
        [TestCase(11.45f, -5f, "Armería")]
        [TestCase(15.5f, 0f, "Garaje")]
        [TestCase(22f, -3.4f, "Garaje")]
        [TestCase(33f, 4f, "Garaje")]
        [TestCase(60f, 0f, "Calle")]
        [TestCase(-20f, 0f, "Calle")]
        public void El_lugar_sale_de_la_posicion(float x, float z, string expected)
        {
            Assert.AreEqual(expected, Places.Name(new Vector3(x, 0f, z)));
        }

        // ── Vistas del vehículo ──

        [Test]
        public void Dentro_del_vehiculo_la_tecla_V_recorre_primera_dashcam_externa_bodycam_y_capo()
        {
            var withBodycam = ViewRules.Cycle(ViewContext.Vehicle, true);
            CollectionAssert.AreEqual(new[] { CameraView.FirstPerson, CameraView.Dashcam, CameraView.ThirdPerson, CameraView.Bodycam, CameraView.Hood }, withBodycam);

            var without = ViewRules.Cycle(ViewContext.Vehicle, false);
            CollectionAssert.DoesNotContain(without, CameraView.Bodycam, "La bodycam solo se ofrece si se la lleva puesta.");
            Assert.AreEqual(4, without.Count);
        }

        [Test]
        public void La_ultima_vista_a_pie_y_la_del_vehiculo_se_recuerdan_por_separado()
        {
            var state = new ViewState();
            state.Next(ViewContext.OnFoot, false); // tercera persona
            state.Next(ViewContext.Vehicle, false); // dashcam
            state.Next(ViewContext.Vehicle, false); // externa

            Assert.AreEqual(CameraView.ThirdPerson, state.Get(ViewContext.OnFoot));
            Assert.AreEqual(CameraView.ThirdPerson, state.Get(ViewContext.Vehicle));
            state.Next(ViewContext.Vehicle, false); // capó (sin bodycam)
            Assert.AreEqual(CameraView.Hood, state.Get(ViewContext.Vehicle));
            Assert.AreEqual(CameraView.ThirdPerson, state.Get(ViewContext.OnFoot), "Cambiar la vista del vehículo no toca la de a pie.");
        }
    }
}
