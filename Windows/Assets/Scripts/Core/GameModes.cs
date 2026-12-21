using System;
using System.Collections.Generic;

namespace Codigo4.Core
{
    /// <summary>Los cuatro modos del prompt. Solo el solitario está disponible en esta entrega.</summary>
    public enum GameMode
    {
        Solo,
        SoloConBots,
        CooperativoOnline,
        CooperativoOnlineConBots,
    }

    public sealed class GameModeInfo
    {
        public GameModeInfo(GameMode mode, string name, string description, bool available, string unavailableReason = null)
        {
            Mode = mode;
            Name = name;
            Description = description;
            Available = available;
            UnavailableReason = unavailableReason;
        }

        public GameMode Mode { get; }
        public string Name { get; }
        public string Description { get; }
        public bool Available { get; }

        /// <summary>Texto para el jugador cuando el modo todavía no se puede elegir. Nulo si está disponible.</summary>
        public string UnavailableReason { get; }
    }

    public static class GameModes
    {
        public static IReadOnlyList<GameModeInfo> All { get; } = new[]
        {
            new GameModeInfo(GameMode.Solo, "Solitario",
                "Un jugador, sin compañeros. Todos los objetivos se pueden completar individualmente. Funciona sin conexión.",
                available: true),
            new GameModeInfo(GameMode.SoloConBots, "Solitario con bots",
                "Un jugador y de uno a tres policías controlados por la IA. Funciona sin conexión.",
                available: false, "Próximamente: todavía no hay compañeros controlados por la IA."),
            new GameModeInfo(GameMode.CooperativoOnline, "Cooperativo online",
                "De dos a cuatro jugadores humanos, sin compañeros automáticos. También por red local (LAN).",
                available: false, "Próximamente: el modo cooperativo se arma después del primer turno jugable."),
            new GameModeInfo(GameMode.CooperativoOnlineConBots, "Cooperativo online con bots",
                "De dos a tres jugadores humanos y bots hasta completar cuatro agentes.",
                available: false, "Próximamente: el modo cooperativo se arma después del primer turno jugable."),
        };

        public static GameModeInfo Get(GameMode mode)
        {
            foreach (var info in All)
                if (info.Mode == mode) return info;
            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    /// <summary>Lo que el menú le entrega a la escena del turno. Una sola partida local a la vez.</summary>
    public static class GameSession
    {
        public static GameMode Mode { get; private set; } = GameMode.Solo;

        /// <summary>Falso si la partida se abrió directamente desde el editor, sin pasar por el menú.</summary>
        public static bool StartedFromMenu { get; private set; }

        public static void Begin(GameMode mode)
        {
            if (!GameModes.Get(mode).Available)
                throw new InvalidOperationException($"El modo {mode} todavía no está disponible.");
            Mode = mode;
            StartedFromMenu = true;
        }

        public static void Reset()
        {
            Mode = GameMode.Solo;
            StartedFromMenu = false;
        }
    }

    public static class SceneNames
    {
        public const string Bootstrap = "Bootstrap";
        public const string Comisaria = "Comisaria";
    }
}
