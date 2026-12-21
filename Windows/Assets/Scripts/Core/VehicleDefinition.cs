using System;
using System.Linq;
using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Definición de un vehículo como dato (ScriptableObject): nombre, indicativo, carga del baúl y cómo se maneja.
    /// Cada vehículo tiene aceleración, frenos, dirección, suspensión y adherencia propios. No guarda estado de partida.
    /// </summary>
    [CreateAssetMenu(menuName = "Código 4/Vehículo", fileName = "Vehiculo")]
    public sealed class VehicleDefinition : ScriptableObject
    {
        public string id = "patrullero";
        public string displayName = "Patrullero";

        [Tooltip("Cómo lo nombra la central y cómo lo estampa la dashcam.")]
        public string callsign = "Móvil 4";
        public int seats = 4;

        [Tooltip("El nombre es femenino («la camioneta»): cambia el artículo en los avisos.")]
        public bool feminine;

        [Header("Manejo")]
        public float massKg = 1500f;
        [Tooltip("Torque motor total, repartido entre las ruedas traseras (N·m).")]
        public float motorTorque = 1500f;
        [Tooltip("Torque de freno total, repartido entre las cuatro ruedas (N·m).")]
        public float brakeTorque = 4200f;
        public float maxSteerDegrees = 32f;
        public float maxSpeedKmh = 150f;

        [Header("Suspensión y adherencia")]
        public float suspensionSpring = 38000f;
        public float suspensionDamper = 4200f;
        public float suspensionDistance = 0.22f;
        public float forwardStiffness = 1.6f;
        public float sidewaysStiffness = 1.9f;

        [Header("Baúl")]
        public TrunkItem[] trunk = Array.Empty<TrunkItem>();

        /// <summary>«el patrullero» / «la camioneta policial».</summary>
        public string WithArticle => (feminine ? "la " : "el ") + displayName.ToLowerInvariant();

        /// <summary>«al patrullero» / «a la camioneta policial» (para «Subir …»).</summary>
        public string ToPhrase => feminine ? "a " + WithArticle : "al " + displayName.ToLowerInvariant();

        /// <summary>«del patrullero» / «de la camioneta policial» (para «Bajar …»).</summary>
        public string FromPhrase => feminine ? "de " + WithArticle : "del " + displayName.ToLowerInvariant();

        /// <summary>Lo que lleva el baúl, una línea por ítem. Texto que se muestra al revisarlo.</summary>
        public string TrunkText => trunk == null || trunk.Length == 0
            ? "El baúl está vacío."
            : string.Join("\n", trunk.Where(t => t.quantity > 0).Select(t => t.quantity > 1 ? $"{t.quantity} × {t.name}" : t.name));

        /// <summary>Deja los valores dentro de rangos que no rompan la física.</summary>
        public void Sanitize()
        {
            massKg = Mathf.Clamp(massKg, 300f, 12000f);
            motorTorque = Mathf.Clamp(motorTorque, 100f, 20000f);
            brakeTorque = Mathf.Clamp(brakeTorque, 100f, 40000f);
            maxSteerDegrees = Mathf.Clamp(maxSteerDegrees, 5f, 50f);
            maxSpeedKmh = Mathf.Clamp(maxSpeedKmh, 10f, 400f);
            suspensionSpring = Mathf.Clamp(suspensionSpring, 5000f, 200000f);
            suspensionDamper = Mathf.Clamp(suspensionDamper, 500f, 40000f);
            suspensionDistance = Mathf.Clamp(suspensionDistance, 0.05f, 0.6f);
            forwardStiffness = Mathf.Clamp(forwardStiffness, 0.5f, 5f);
            sidewaysStiffness = Mathf.Clamp(sidewaysStiffness, 0.5f, 5f);
            seats = Mathf.Clamp(seats, 1, 8);
        }
    }
}
