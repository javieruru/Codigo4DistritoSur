using System.Text;

namespace Codigo4.Core
{
    /// <summary>
    /// Cómo se identifica el agente en lo que estampan las cámaras. El nombre y el apellido los escribe el propio jugador en
    /// Configuración y se guardan solo en su <c>settings.json</c> local: no viajan con el juego ni con el repositorio.
    /// </summary>
    public static class AgentIdentity
    {
        public const string Callsign = "Unidad 4";

        /// <summary>Número de placa y de serie de la bodycam del agente. Provisorio: más adelante saldrá del perfil.</summary>
        public const string BadgeId = "U4-0412";

        /// <summary>Lo que se muestra mientras el jugador no cargó su nombre.</summary>
        public const string Fallback = "AGENTE";

        public const int MaxNameLength = 20;

        /// <summary>
        /// Deja solo letras (con tildes y ñ), espacios, guion y apóstrofe; junta los espacios repetidos, saca los de los
        /// bordes y corta en <see cref="MaxNameLength"/>. Nunca devuelve null.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var result = new StringBuilder(text.Length);
            var pendingSpace = false;
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = result.Length > 0;
                    continue;
                }
                if (!char.IsLetter(c) && c != '-' && c != '\'') continue;
                if (result.Length + (pendingSpace ? 2 : 1) > MaxNameLength) break;
                if (pendingSpace) result.Append(' ');
                pendingSpace = false;
                result.Append(c);
            }
            return result.ToString().TrimEnd();
        }

        /// <summary>
        /// «B. ROLDÁN»: la inicial del nombre y el apellido, en mayúsculas. Con un solo dato muestra ese dato completo;
        /// sin ninguno, <see cref="Fallback"/>.
        /// </summary>
        public static string StampName(string firstName, string lastName)
        {
            var first = Clean(firstName);
            var last = Clean(lastName);
            if (last.Length == 0 && first.Length == 0) return Fallback;
            if (last.Length == 0) return first.ToUpperInvariant();
            if (first.Length == 0) return last.ToUpperInvariant();

            var initial = char.IsLetter(first[0]) ? char.ToUpperInvariant(first[0]) : '?';
            return $"{initial}. {last.ToUpperInvariant()}";
        }

        public static string StampName(LocalSettings settings) =>
            settings == null ? Fallback : StampName(settings.agentFirstName, settings.agentLastName);
    }

    /// <summary>
    /// El estampado que las cámaras dibujan sobre la imagen, con el formato de las cámaras corporales reales: fecha, hora y huso
    /// en la primera línea; agente, equipo y número de serie en la segunda. La marca es **ficticia** (no hay logos ni nombres
    /// de fabricantes reales).
    /// </summary>
    public static class CameraStamp
    {
        public const string Brand = "CENTINELA";
        public const string BodycamModel = "BODY 1";
        public const string DashcamModel = "DASH 1";

        /// <summary>Puerto Sur está en el huso de Montevideo (UTC−3).</summary>
        public const string UtcOffset = "-0300";

        /// <summary>«2026-03-14 22:15:00 -0300».</summary>
        public static string DateTimeLine(double totalSeconds) =>
            $"{GameClock.DateText(totalSeconds)} {GameClock.Format(totalSeconds)} {UtcOffset}";

        /// <summary>«B. ROLDÁN   CENTINELA BODY 1 U4-0412».</summary>
        public static string BodycamLine(string agentName) => $"{agentName}   {Brand} {BodycamModel} {AgentIdentity.BadgeId}";

        /// <summary>«MÓVIL 4   B. ROLDÁN   CENTINELA DASH 1».</summary>
        public static string DashcamLine(string callsign, string agentName) =>
            $"{callsign.ToUpperInvariant()}   {agentName}   {Brand} {DashcamModel}";
    }
}
