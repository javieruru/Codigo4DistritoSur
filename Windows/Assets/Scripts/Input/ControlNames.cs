namespace Codigo4.Input
{
    /// <summary>
    /// Nombres de mapas y acciones del Input System. El resto del código usa estas constantes,
    /// nunca cadenas sueltas. Un mapa por contexto: agente a pie, vehículo e interfaz.
    /// </summary>
    public static class ControlNames
    {
        /// <summary>Ruta dentro de Resources del asset de acciones (Assets/Resources/Codigo4Controls.inputactions).</summary>
        public const string AssetResourcePath = "Codigo4Controls";

        public const string SchemeKeyboardMouse = "TecladoMouse";

        public static class Maps
        {
            public const string OnFoot = "OnFoot";
            public const string Vehicle = "Vehicle";
            public const string UI = "UI";
        }

        /// <summary>Agente a pie.</summary>
        public static class OnFoot
        {
            public const string Move = "Move";                   // WASD
            public const string Look = "Look";                   // mouse
            public const string Interact = "Interact";           // E
            public const string ToggleView = "ToggleView";       // V
            public const string ToggleBodycam = "ToggleBodycam"; // B (inicia o detiene la grabación)
            public const string Map = "Map";                     // M
            public const string Radio = "Radio";                 // T (radio y avisos)
            public const string Objectives = "Objectives";       // Tab
            public const string OrderWheel = "OrderWheel";       // Q (órdenes a los compañeros)
            public const string Challenge = "Challenge";         // F (voz de alto)
            public const string Gps = "Gps";                     // G (encender o quitar el GPS)
            public const string Fire = "Fire";                   // clic izquierdo (usar lo que lleva en la mano)
            public const string Reload = "Reload";               // R
            public const string EquipLessLethal = "EquipLessLethal"; // 1 (herramienta menos letal; otra vez la guarda)
            public const string EquipFirearm = "EquipFirearm";   // 2 (arma de fuego; otra vez la guarda)
            public const string Pause = "Pause";                 // Esc (el prompt no fija tecla para pausar: elección provisoria)
        }

        /// <summary>Patrullero y camioneta.</summary>
        public static class Vehicle
        {
            public const string Move = "Move";                   // W/S acelerar y frenar o marcha atrás, A/D dirección
            public const string Look = "Look";                   // mouse (mirar a ambos lados)
            public const string Interact = "Interact";           // E (bajar con el vehículo detenido)
            public const string EngineToggle = "EngineToggle";   // I
            public const string Handbrake = "Handbrake";         // Espacio
            public const string Lights = "Lights";               // L (balizas policiales)
            public const string Siren = "Siren";                 // K (independiente de las balizas)
            public const string Horn = "Horn";                   // H (el prompt pide bocina sin fijar tecla: elección provisoria)
            public const string ToggleView = "ToggleView";       // V
            public const string ToggleBodycam = "ToggleBodycam"; // B
            public const string ToggleDashcam = "ToggleDashcam"; // J
            public const string Map = "Map";                     // M
            public const string Radio = "Radio";                 // T
            public const string Objectives = "Objectives";       // Tab
            public const string OrderWheel = "OrderWheel";       // Q
            public const string Gps = "Gps";                     // G
            public const string Pause = "Pause";                 // Esc
        }

        /// <summary>Interfaz: nombres compatibles con el InputSystemUIInputModule.</summary>
        public static class UI
        {
            public const string Navigate = "Navigate";
            public const string Submit = "Submit";
            public const string Cancel = "Cancel";
            public const string Point = "Point";
            public const string Click = "Click";
            public const string RightClick = "RightClick";
            public const string MiddleClick = "MiddleClick";
            public const string ScrollWheel = "ScrollWheel";
        }
    }
}
