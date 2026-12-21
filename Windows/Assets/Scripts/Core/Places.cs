using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Nombre del lugar donde está el agente, a partir de su posición. Provisorio: sigue la maqueta actual de la comisaría
    /// (recepción, pasillo, vestuario al norte, armería al sur, garaje al este) y la calle de afuera.
    /// </summary>
    public static class Places
    {
        public const string Reception = "Recepción";
        public const string Corridor = "Pasillo";
        public const string LockerRoom = "Vestuario";
        public const string Armory = "Armería";
        public const string Garage = "Garaje";
        public const string Street = "Calle";
        public const string Store = "Supermercado La Esquina";

        // Cotas de la maqueta (metros). El constructor de la escena usa los mismos números.
        public const float ReceptionHalfX = 8.15f, ReceptionHalfZ = 6.15f;
        public const float CorridorEndX = 15.0f, CorridorHalfZ = 1.4f;
        public const float WingEndX = 14.9f, WingFarZ = 8.65f;
        public const float GarageEndX = 33.65f, GarageHalfZ = 7.15f;
        public const float StoreX0 = 148f, StoreX1 = 182f, StoreZ0 = 17.5f, StoreZ1 = 50f;

        public static string Name(Vector3 position)
        {
            var x = position.x;
            var z = position.z;

            if (x > GarageEndX)
                return x >= StoreX0 && x <= StoreX1 && z >= StoreZ0 && z <= StoreZ1 ? Store : Street;
            if (x >= CorridorEndX) return Mathf.Abs(z) <= GarageHalfZ ? Garage : Street;
            if (x >= ReceptionHalfX)
            {
                if (Mathf.Abs(z) <= CorridorHalfZ) return Corridor;
                if (x <= WingEndX && z > CorridorHalfZ && z <= WingFarZ) return LockerRoom;
                if (x <= WingEndX && z < -CorridorHalfZ && z >= -WingFarZ) return Armory;
                return Street;
            }
            return Mathf.Abs(x) <= ReceptionHalfX && Mathf.Abs(z) <= ReceptionHalfZ ? Reception : Street;
        }
    }
}
