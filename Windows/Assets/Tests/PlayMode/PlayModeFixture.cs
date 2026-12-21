using System;
using System.Collections;
using System.IO;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.Tests
{
    /// <summary>
    /// Base de las pruebas de PlayMode: un teclado y un mouse SIMULADOS (InputTestFixture), preferencias y teclas en una
    /// carpeta temporal (nunca se toca lo del jugador real) y las ayudas comunes para cargar escenas y mover al agente.
    /// </summary>
    public abstract class PlayModeFixture : InputTestFixture
    {
        protected Keyboard _keyboard;
        protected Mouse _mouse;
        private string _tmp;

        public override void Setup()
        {
            base.Setup();
            _tmp = Path.Combine(Path.GetTempPath(), "c4play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);

            // Nunca leer ni pisar las preferencias ni las teclas del jugador real.
            LocalSettingsStore.PathOverride = Path.Combine(_tmp, "settings.json");
            LocalSettingsStore.ReloadFromDisk();
            ControlsStore.PathOverride = Path.Combine(_tmp, "controls.json");
            LocalControls.Reset();
            GameSession.Reset();
            GameClock.Clear();
            Time.timeScale = 1f;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;
            LocalControls.Reset();
            GameSession.Reset();
            GameClock.Clear();
            LocalSettingsStore.PathOverride = null;
            ControlsStore.PathOverride = null;
            base.TearDown();
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        protected static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        protected static IEnumerator LoadScene(string name)
        {
            SceneManager.LoadScene(name);
            yield return null;
            yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
        }

        protected static void Click(string buttonName)
        {
            var go = GameObject.Find(buttonName);
            Assert.IsNotNull(go, $"No hay un botón visible llamado {buttonName}.");
            go.GetComponent<Button>().onClick.Invoke();
        }

        protected IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        protected static PlayerController Player => UnityEngine.Object.FindAnyObjectByType<PlayerController>();

        protected static void Teleport(PlayerController player, Vector3 position, float yaw = 0f) => player.Teleport(position, yaw);
    }
}
