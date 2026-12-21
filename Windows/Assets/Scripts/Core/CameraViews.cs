using System;
using System.Collections.Generic;
using System.Linq;

namespace Codigo4.Core
{
    public enum ViewContext { OnFoot, Vehicle }

    public enum CameraView { FirstPerson, ThirdPerson, Bodycam, Dashcam, Hood }

    /// <summary>
    /// Qué vistas existen en cada contexto y en qué orden las recorre la tecla V (sección 03 del prompt).
    /// Lógica pura: no toca cámaras de Unity.
    /// </summary>
    public static class ViewRules
    {
        private static readonly CameraView[] OnFootOrder =
            { CameraView.FirstPerson, CameraView.ThirdPerson, CameraView.Bodycam };

        private static readonly CameraView[] VehicleOrder =
            { CameraView.FirstPerson, CameraView.Dashcam, CameraView.ThirdPerson, CameraView.Bodycam, CameraView.Hood };

        public static CameraView Default(ViewContext context) => CameraView.FirstPerson;

        /// <summary>La bodycam solo se ofrece si el agente la lleva puesta.</summary>
        public static bool IsAvailable(ViewContext context, CameraView view, bool bodycamWorn)
        {
            if (view == CameraView.Bodycam && !bodycamWorn) return false;
            return Order(context).Contains(view);
        }

        public static IReadOnlyList<CameraView> Cycle(ViewContext context, bool bodycamWorn) =>
            Order(context).Where(v => IsAvailable(context, v, bodycamWorn)).ToArray();

        private static CameraView[] Order(ViewContext context) => context switch
        {
            ViewContext.OnFoot => OnFootOrder,
            ViewContext.Vehicle => VehicleOrder,
            _ => throw new ArgumentOutOfRangeException(nameof(context), context, null),
        };

        public static string SpanishName(CameraView view) => view switch
        {
            CameraView.FirstPerson => "Primera persona",
            CameraView.ThirdPerson => "Tercera persona",
            CameraView.Bodycam => "Bodycam",
            CameraView.Dashcam => "Dashcam",
            CameraView.Hood => "Capó",
            _ => view.ToString(),
        };
    }

    /// <summary>
    /// Última vista de un jugador a pie y en vehículo, guardadas por separado. Cambiar una no toca la otra.
    /// Si la última vista ya no está disponible (por ejemplo, la bodycam sin llevarla puesta), vuelve a la de por defecto.
    /// </summary>
    public sealed class ViewState
    {
        public CameraView LastOnFoot { get; set; } = ViewRules.Default(ViewContext.OnFoot);
        public CameraView LastVehicle { get; set; } = ViewRules.Default(ViewContext.Vehicle);

        public CameraView Get(ViewContext context) => context == ViewContext.OnFoot ? LastOnFoot : LastVehicle;

        private void Set(ViewContext context, CameraView view)
        {
            if (context == ViewContext.OnFoot) LastOnFoot = view; else LastVehicle = view;
        }

        public CameraView Current(ViewContext context, bool bodycamWorn)
        {
            var last = Get(context);
            return ViewRules.IsAvailable(context, last, bodycamWorn) ? last : ViewRules.Default(context);
        }

        /// <summary>Pasa a la vista siguiente del contexto (tecla V), la recuerda y la devuelve.</summary>
        public CameraView Next(ViewContext context, bool bodycamWorn)
        {
            var cycle = ViewRules.Cycle(context, bodycamWorn);
            var index = -1;
            var current = Current(context, bodycamWorn);
            for (var i = 0; i < cycle.Count; i++)
                if (cycle[i] == current) index = i;

            var next = cycle[(index + 1) % cycle.Count];
            Set(context, next);
            return next;
        }
    }
}
