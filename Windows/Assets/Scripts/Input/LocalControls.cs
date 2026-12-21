using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Input
{
    public enum InputContext { None, OnFoot, Vehicle, UI }

    /// <summary>
    /// Los controles del jugador local: una copia del asset de acciones con sus teclas guardadas, y un único
    /// contexto activo a la vez (a pie, vehículo o interfaz). Cambiar de contexto también decide si el cursor
    /// queda libre (menús) o capturado (mirar con el mouse).
    /// </summary>
    public static class LocalControls
    {
        private static InputActionAsset _asset;

        public static InputContext Context { get; private set; } = InputContext.None;

        public static InputActionAsset Asset
        {
            get
            {
                if (_asset == null)
                {
                    _asset = ControlsStore.LoadDefaultAsset();
                    ControlsStore.Load(_asset, ControlsStore.DefaultPath);
                }
                return _asset;
            }
        }

        public static InputActionMap Map(string name) => Asset.FindActionMap(name, true);

        public static void SetContext(InputContext context)
        {
            foreach (var map in Asset.actionMaps) map.Disable();

            switch (context)
            {
                case InputContext.OnFoot: Map(ControlNames.Maps.OnFoot).Enable(); break;
                case InputContext.Vehicle: Map(ControlNames.Maps.Vehicle).Enable(); break;
                case InputContext.UI: Map(ControlNames.Maps.UI).Enable(); break;
            }

            Context = context;
            var gameplay = context is InputContext.OnFoot or InputContext.Vehicle;
            Cursor.lockState = gameplay ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !gameplay;
        }

        /// <summary>Descarta la copia actual (se vuelve a cargar con las teclas guardadas al próximo uso). También para pruebas.</summary>
        public static void Reset()
        {
            if (_asset != null)
            {
                foreach (var map in _asset.actionMaps) map.Disable();
                Object.Destroy(_asset);
            }
            _asset = null;
            Context = InputContext.None;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _asset = null;
            Context = InputContext.None;
        }
    }
}
