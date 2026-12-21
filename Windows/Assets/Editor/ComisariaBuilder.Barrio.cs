using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Patrol;
using Codigo4.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Codigo4.Editor
{
    /// <summary>
    /// El barrio de Puerto Sur (primer tramo): la avenida Costanera frente al garaje, dos calles que la cruzan y se unen al norte y al sur,
    /// edificios de bloques y el supermercado La Esquina con sus personas, el depósito, la oficina y la cámara de frío. Todo con
    /// geometría provisoria. Los números de las calles son los mismos que se guardan en las redes de puntos de paso del GPS y de las personas.
    /// </summary>
    public static partial class ComisariaBuilder
    {
        // Calles (metros). La avenida va de este a oeste; Ceibo y Jacarandá la cruzan de norte a sur.
        private const float AvenueEndX = 250f, AvenueHalf = 14f, CrossHalf = 7f;
        private const float CeiboX = 110f, JacarandaX = 190f, TalaZ = 90f, OmbuZ = -90f, CrossEnd = 110f;

        // Supermercado La Esquina: lado de la avenida al sur (z = 17,5) y la entrada de 6 m.
        private const float StoreX0 = 148f, StoreX1 = 182f, StoreZ0 = 17.5f, StoreZ1 = 50f, StoreH = 4.4f;
        private const float StoreFloorTop = 0.12f;

        private sealed class StoreRefs
        {
            public Transform SafePoint, Entrance;
            public GameObject Population;
            public Person[] People;
            public EvidenceItem[] Evidence;
            public ColdRoomDoor ColdRoom;
            public StaffSheet Sheet;
        }

        // ── Barrio ──

        private static void BuildNeighborhood(Materials m)
        {
            var root = new GameObject("Barrio_Puerto_Sur").transform;

            Block(root, "Terreno", new Vector3(140f, -0.25f, 0f), new Vector3(440f, 0.4f, 300f), m.Ground);

            // Avenida Costanera (28 m) y las dos calles transversales (14 m).
            Block(root, "Avenida_Costanera", new Vector3((33.5f + AvenueEndX) / 2f, -0.1f, 0f), new Vector3(AvenueEndX - 33.5f, 0.2f, AvenueHalf * 2f), m.Asphalt);
            foreach (var x in new[] { CeiboX, JacarandaX })
            {
                var name = x == CeiboX ? "Calle_Ceibo" : "Calle_Jacaranda";
                Block(root, $"{name}_Norte", new Vector3(x, -0.1f, (AvenueHalf + CrossEnd) / 2f), new Vector3(CrossHalf * 2f, 0.2f, CrossEnd - AvenueHalf), m.Asphalt);
                Block(root, $"{name}_Sur", new Vector3(x, -0.1f, -(AvenueHalf + CrossEnd) / 2f), new Vector3(CrossHalf * 2f, 0.2f, CrossEnd - AvenueHalf), m.Asphalt);
            }
            Block(root, "Calle_Tala", new Vector3((CeiboX + JacarandaX) / 2f, -0.1f, TalaZ), new Vector3(JacarandaX - CeiboX - CrossHalf * 2f, 0.2f, CrossHalf * 2f), m.Asphalt);
            Block(root, "Calle_Ombu", new Vector3((CeiboX + JacarandaX) / 2f, -0.1f, OmbuZ), new Vector3(JacarandaX - CeiboX - CrossHalf * 2f, 0.2f, CrossHalf * 2f), m.Asphalt);

            // Veredas de la avenida, entre las calles transversales.
            foreach (var (from, to) in new[] { (33.5f, CeiboX - CrossHalf), (CeiboX + CrossHalf, JacarandaX - CrossHalf), (JacarandaX + CrossHalf, AvenueEndX) })
            {
                var cx = (from + to) / 2f;
                var length = to - from;
                Block(root, "Vereda_Norte", new Vector3(cx, 0.06f, AvenueHalf + 1.5f), new Vector3(length, 0.12f, 3f), m.Floor);
                Block(root, "Vereda_Sur", new Vector3(cx, 0.06f, -AvenueHalf - 1.5f), new Vector3(length, 0.12f, 3f), m.Floor);
                Block(root, "Linea_Borde_Norte", new Vector3(cx, 0.006f, AvenueHalf - 1.4f), new Vector3(length, 0.012f, 0.15f), m.Marking);
                Block(root, "Linea_Borde_Sur", new Vector3(cx, 0.006f, -AvenueHalf + 1.4f), new Vector3(length, 0.012f, 0.15f), m.Marking);
            }
            for (var x = 38f; x < AvenueEndX - 4f; x += 8f)
            {
                if (Mathf.Abs(x - CeiboX) < 10f || Mathf.Abs(x - JacarandaX) < 10f) continue;
                Block(root, "Linea_Central", new Vector3(x, 0.006f, 0f), new Vector3(4f, 0.012f, 0.2f), m.Marking);
            }

            // Perímetro: un cerco bajo para no salirse del mapa.
            Block(root, "Cerco_Este", new Vector3(AvenueEndX + 3f, 0.8f, 0f), new Vector3(1f, 1.6f, 300f), m.Accent);
            Block(root, "Cerco_Norte", new Vector3(140f, 0.8f, CrossEnd + 4f), new Vector3(440f, 1.6f, 1f), m.Dark);
            Block(root, "Cerco_Sur", new Vector3(140f, 0.8f, -CrossEnd - 4f), new Vector3(440f, 1.6f, 1f), m.Dark);
            Block(root, "Cerco_Oeste", new Vector3(-78f, 0.8f, 0f), new Vector3(1f, 1.6f, 300f), m.Dark);

            BuildBuildings(root, m);
            BuildLamps(root, m);
        }

        private static GameObject Facade(Transform root, Materials m, string name, float x0, float x1, float z0, float z1, float h, Material material, string sign, bool south)
        {
            var building = Block(root, name, new Vector3((x0 + x1) / 2f, h / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, h, z1 - z0), material);
            if (!string.IsNullOrEmpty(sign))
            {
                // El cartel mira a la avenida: hacia el sur desde el lado norte, hacia el norte desde el lado sur.
                var z = south ? z0 - 0.06f : z1 + 0.06f;
                Block(root, $"{name}_Letrero", new Vector3((x0 + x1) / 2f, Mathf.Min(h - 1f, 4.3f), z + (south ? 0.03f : -0.03f)), new Vector3(Mathf.Min(x1 - x0 - 1f, 15f), 1.1f, 0.12f), m.Dark);
                Sign(root, $"{name}_Texto", sign, new Vector3((x0 + x1) / 2f, Mathf.Min(h - 1f, 4.3f), z - (south ? 0.08f : -0.08f)), south ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), 0.38f, Color.white);
            }
            return building;
        }

        private static void BuildBuildings(Transform root, Materials m)
        {
            // Lado norte, de oeste a este.
            Facade(root, m, "Edificio_N1", 40f, 56f, 19f, 31f, 7f, m.BuildingA, null, true);
            Facade(root, m, "Banco", 60f, 92f, 19f, 35f, 10f, m.BuildingB, "BANCO DISTRITO SUR · Próximamente", true);
            Facade(root, m, "Edificio_N2", 95f, 101f, 19f, 26f, 6f, m.BuildingA, null, true);
            Facade(root, m, "La_Parada", 121f, 145f, 19f, 31f, 6f, m.BuildingA, "CHIVITERÍA LA PARADA · Próximamente", true);
            Facade(root, m, "Edificio_N3", 120f, 146f, 33f, 52f, 11f, m.BuildingB, null, true);
            Facade(root, m, "Farmacia", 200f, 222f, 19f, 31f, 6f, m.BuildingB, "FARMACIA · Próximamente", true);
            Facade(root, m, "Cafeteria", 224f, 246f, 19f, 31f, 6.5f, m.BuildingA, "CAFETERÍA · Próximamente", true);
            Facade(root, m, "Edificio_N4", 200f, 246f, 33f, 60f, 14f, m.BuildingB, null, true);

            // Lado sur.
            Facade(root, m, "Edificio_S1", 40f, 62f, -31f, -19f, 9f, m.BuildingB, null, false);
            Facade(root, m, "Edificio_S2", 66f, 88f, -34f, -19f, 15f, m.BuildingA, null, false);
            Facade(root, m, "Almacen", 121f, 140f, -29f, -19f, 5.5f, m.BuildingA, "ALMACÉN · Próximamente", false);
            Facade(root, m, "Edificio_S3", 143f, 180f, -36f, -19f, 12f, m.BuildingB, null, false);
            BuildGasStation(root, m);

            // Manzanas del fondo, para que no se vea vacío. Ninguna pisa una calle ni los edificios de la avenida: un auto que sigue el GPS
            // tiene que poder pasar (lo comprueba una prueba que recorre las calles con un barrido).
            var heights = new[] { 12f, 17f, 9f, 21f, 14f };
            for (var i = 0; i < heights.Length; i++)
            {
                var x = 124f + i * 13f;
                Block(root, $"Fondo_N{i + 1}", new Vector3(x, heights[i] / 2f, 62f), new Vector3(11f, heights[i], 14f), i % 2 == 0 ? m.BuildingA : m.BuildingB);
                Block(root, $"Fondo_S{i + 1}", new Vector3(x, heights[heights.Length - 1 - i] / 2f, -62f), new Vector3(11f, heights[heights.Length - 1 - i], 14f), i % 2 == 0 ? m.BuildingB : m.BuildingA);
            }
            var westZ = new[] { -90f, -62f, 62f, 90f };
            var eastZ = new[] { -90f, -62f, 76f, 100f };
            for (var i = 0; i < 4; i++)
            {
                Block(root, $"Lateral_O{i + 1}", new Vector3(86f, 6f + i * 2f, westZ[i]), new Vector3(14f, 12f + i * 4f, 24f), i % 2 == 0 ? m.BuildingB : m.BuildingA);
                Block(root, $"Lateral_E{i + 1}", new Vector3(214f, 7f + i, eastZ[i]), new Vector3(16f, 14f + i * 2f, 24f), i % 2 == 0 ? m.BuildingA : m.BuildingB);
            }

            BuildStore(root, m);
        }

        private static void BuildGasStation(Transform root, Materials m)
        {
            // Marquesina de 36 × 16 m con cuatro columnas, dos surtidores y un kiosco. Solo se mira: «Próximamente».
            Block(root, "Estacion_Techo", new Vector3(222f, 5.2f, -29f), new Vector3(36f, 0.5f, 16f), m.Accent);
            foreach (var cx in new[] { 206f, 238f })
                foreach (var cz in new[] { -23f, -35f })
                    Block(root, "Estacion_Columna", new Vector3(cx, 2.6f, cz), new Vector3(0.6f, 5.2f, 0.6f), m.Steel);
            foreach (var px in new[] { 214f, 230f })
                Block(root, "Estacion_Surtidor", new Vector3(px, 0.9f, -29f), new Vector3(0.9f, 1.8f, 0.6f), m.Red);
            Block(root, "Estacion_Kiosco", new Vector3(222f, 1.8f, -40f), new Vector3(14f, 3.6f, 6f), m.BuildingB);
            Sign(root, "Estacion_Texto", "ESTACIÓN DE SERVICIO · Próximamente", new Vector3(222f, 5.2f, -20.85f), Quaternion.identity, 0.55f, Color.black);
        }

        private static void BuildLamps(Transform root, Materials m)
        {
            foreach (var x in new[] { 52f, 82f, 128f, 158f, 208f, 238f })
            {
                var pole = Block(root, "Farol_Poste", new Vector3(x, 3f, AvenueHalf + 0.6f), new Vector3(0.18f, 6f, 0.18f), m.Steel);
                Block(root, "Farol_Brazo", new Vector3(x, 6.05f, AvenueHalf - 0.2f), new Vector3(0.14f, 0.14f, 1.7f), m.Steel);
                Block(root, "Farol_Luz", new Vector3(x, 5.95f, AvenueHalf - 1.0f), new Vector3(0.5f, 0.12f, 0.7f), m.Lamp);
                var lightObject = new GameObject("Farol_Luz_Real");
                lightObject.transform.SetParent(root, false);
                lightObject.transform.position = new Vector3(x, 5.6f, AvenueHalf - 1.0f);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.86f, 0.6f);
                light.intensity = 6f;
                light.range = 26f;
                light.shadows = LightShadows.None;
                pole.name = "Farol_Poste";
            }
        }

        // ── Supermercado La Esquina ──

        private static void BuildStore(Transform root, Materials m)
        {
            var store = new GameObject("Supermercado_La_Esquina").transform;
            store.SetParent(root, false);
            var refs = new StoreRefs();
            const float cx = (StoreX0 + StoreX1) / 2f, cz = (StoreZ0 + StoreZ1) / 2f;
            const float w = StoreX1 - StoreX0, d = StoreZ1 - StoreZ0;

            Block(store, "Suelo", new Vector3(cx, 0f, cz), new Vector3(w, 0.24f, d), m.Tile);
            Block(store, "Techo", new Vector3(cx, StoreH + 0.15f, cz), new Vector3(w + 0.3f, 0.3f, d + 0.3f), m.Wall);

            // Paredes. Entrada de 6 m (x de 163 a 169) con vidriera a los costados.
            Block(store, "Pared_Sur_O", new Vector3(155.5f, StoreH / 2, StoreZ0), new Vector3(15f, StoreH, 0.3f), m.Wall);
            Block(store, "Pared_Sur_E", new Vector3(175.5f, StoreH / 2, StoreZ0), new Vector3(13f, StoreH, 0.3f), m.Wall);
            Block(store, "Dintel_Entrada", new Vector3(166f, 3.7f, StoreZ0), new Vector3(6f, 1.4f, 0.3f), m.Wall);
            Block(store, "Pared_Oeste", new Vector3(StoreX0, StoreH / 2, cz), new Vector3(0.3f, StoreH, d), m.Wall);
            Block(store, "Pared_Este", new Vector3(StoreX1, StoreH / 2, cz), new Vector3(0.3f, StoreH, d), m.Wall);
            Block(store, "Pared_Norte", new Vector3(cx, StoreH / 2, StoreZ1), new Vector3(w, StoreH, 0.3f), m.Wall);

            // Cartel de la entrada y letrero grande sobre el techo, que se lee desde la avenida.
            Block(store, "Cartel_Placa", new Vector3(166f, 3.7f, StoreZ0 - 0.2f), new Vector3(10.5f, 1.0f, 0.12f), m.Accent);
            Sign(store, "Cartel_Texto", "SUPERMERCADO LA ESQUINA", new Vector3(166f, 3.7f, StoreZ0 - 0.3f), Quaternion.identity, 0.42f, Color.black);
            Block(store, "Letrero_Techo", new Vector3(166f, 6.6f, StoreZ0 - 0.1f), new Vector3(15f, 2.6f, 0.4f), m.Accent);
            Sign(store, "Letrero_Texto", "LA ESQUINA", new Vector3(166f, 6.6f, StoreZ0 - 0.4f), Quaternion.identity, 1.4f, Color.black);

            // Cajas y góndolas.
            Block(store, "Caja_1", new Vector3(153f, 0.62f, 22.2f), new Vector3(4f, 1.0f, 1.0f), m.Counter);
            Block(store, "Caja_2", new Vector3(159f, 0.62f, 22.2f), new Vector3(4f, 1.0f, 1.0f), m.Counter);
            foreach (var (name, z) in new[] { ("Gondola_1", 27.5f), ("Gondola_2", 31f), ("Gondola_3", 34.5f) })
            {
                Block(store, name, new Vector3(158f, 1.07f, z), new Vector3(16f, 1.9f, 1.0f), m.Shelf);
                for (var i = 0; i < 8; i++)
                    Block(store, $"{name}_Mercaderia_{i + 1}", new Vector3(150.9f + i * 2f, 2.15f, z), new Vector3(1.4f, 0.5f, 0.8f), i % 2 == 0 ? m.Cardboard : m.Orange);
            }
            foreach (var (x, z) in new[] { (172f, 25f), (175.5f, 25f), (172f, 29f), (175.5f, 29f) })
                Block(store, "Mesa_Frutas", new Vector3(x, 0.6f, z), new Vector3(2.6f, 0.9f, 1.6f), m.Counter);
            for (var i = 0; i < 4; i++)
                Block(store, "Heladera", new Vector3(181.2f, 1.1f, 20.5f + i * 2.2f), new Vector3(1.2f, 2.0f, 2.0f), m.Glass);

            // Oficina al noreste: puerta al local en la pared sur (x de 176 a 178).
            Block(store, "Oficina_Pared_O", new Vector3(171.5f, StoreH / 2, 44.5f), new Vector3(0.3f, StoreH, 11f), m.Wall);
            Block(store, "Oficina_Pared_S_O", new Vector3(173.75f, StoreH / 2, 39f), new Vector3(4.5f, StoreH, 0.3f), m.Wall);
            Block(store, "Oficina_Pared_S_E", new Vector3(180f, StoreH / 2, 39f), new Vector3(4f, StoreH, 0.3f), m.Wall);
            Block(store, "Oficina_Dintel", new Vector3(177f, 3.5f, 39f), new Vector3(2f, 1.8f, 0.3f), m.Wall);
            Block(store, "Oficina_Escritorio", new Vector3(178f, 0.5f, 47f), new Vector3(3f, 0.76f, 1.2f), m.Counter);
            Block(store, "Oficina_Caja_Fuerte", new Vector3(181f, 0.62f, 45f), new Vector3(0.8f, 1.0f, 0.8f), m.Steel);
            Block(store, "Oficina_Silla", new Vector3(178f, 0.36f, 45.6f), new Vector3(0.6f, 0.5f, 0.6f), m.Dark);
            Sign(store, "Oficina_Cartel", "OFICINA", new Vector3(177f, 2.9f, 38.84f), Quaternion.identity, 0.22f, Color.black);

            var sheetObject = Block(store, "Planilla_Personal", new Vector3(178f, 0.94f, 47f), new Vector3(0.5f, 0.03f, 0.36f), m.CarWhite);
            refs.Sheet = sheetObject.AddComponent<StaffSheet>();

            // Depósito al noroeste: puerta en la pared sur (x de 158 a 161).
            Block(store, "Deposito_Pared_S_O", new Vector3(153f, StoreH / 2, 42f), new Vector3(10f, StoreH, 0.3f), m.Wall);
            Block(store, "Deposito_Pared_S_E", new Vector3(166.25f, StoreH / 2, 42f), new Vector3(10.5f, StoreH, 0.3f), m.Wall);
            Block(store, "Deposito_Dintel", new Vector3(159.5f, 3.5f, 42f), new Vector3(3f, 1.8f, 0.3f), m.Wall);
            Sign(store, "Deposito_Cartel", "DEPÓSITO", new Vector3(159.5f, 2.95f, 41.84f), Quaternion.identity, 0.22f, Color.black);
            foreach (var (x, z, s) in new[] { (163f, 45.5f, 1.4f), (165.5f, 48f, 1.2f), (168.5f, 44.2f, 1.5f), (166f, 45.8f, 1.0f), (158f, 49.2f, 0.9f) })
                Block(store, "Deposito_Caja", new Vector3(x, s / 2 + 0.12f, z), new Vector3(s, s, s), m.Cardboard);
            Block(store, "Deposito_Estante", new Vector3(163f, 1.1f, 49.5f), new Vector3(9f, 2.0f, 0.7f), m.Shelf);

            // Cámara de frío en la esquina noroeste del depósito: puerta en su pared este (z de 45,2 a 47).
            Block(store, "Frio_Pared_E_S", new Vector3(154f, StoreH / 2, 43.6f), new Vector3(0.3f, StoreH, 3.2f), m.ColdWall);
            Block(store, "Frio_Pared_E_N", new Vector3(154f, StoreH / 2, 48.5f), new Vector3(0.3f, StoreH, 3f), m.ColdWall);
            Block(store, "Frio_Dintel", new Vector3(154f, 3.6f, 46.1f), new Vector3(0.3f, 1.6f, 1.8f), m.ColdWall);
            Sign(store, "Frio_Cartel", "CÁMARA DE FRÍO", new Vector3(155.0f, 3.2f, 46.1f), Quaternion.Euler(0f, 90f, 0f), 0.2f, Color.black); // se lee desde el depósito (lado este)
            var hinge = new GameObject("Frio_Puerta").transform;
            hinge.SetParent(store, false);
            hinge.position = new Vector3(154f, StoreFloorTop, 47f);
            Piece(hinge, "Panel", new Vector3(0f, 1.1f, -0.9f), new Vector3(0.12f, 2.2f, 1.8f), m.Steel);
            Piece(hinge, "Manija", new Vector3(0.1f, 1.1f, -1.6f), new Vector3(0.1f, 0.12f, 0.35f), m.Dark);
            var knock = new GameObject("Frio_Golpes").transform;
            knock.SetParent(store, false);
            knock.position = new Vector3(152.5f, 1.3f, 46.1f);
            refs.ColdRoom = hinge.gameObject.AddComponent<ColdRoomDoor>();
            var doorObject = new SerializedObject(refs.ColdRoom);
            doorObject.FindProperty("panel").objectReferenceValue = hinge;
            doorObject.FindProperty("knockPoint").objectReferenceValue = knock;
            doorObject.ApplyModifiedPropertiesWithoutUndo();

            // Luces de adentro (la lluvia y la noche no dejan pasar nada de afuera).
            foreach (var (x, z) in new[] { (155f, 24f), (170f, 24f), (160f, 33f), (176f, 33f), (160f, 40f), (160f, 46f), (177f, 44f), (151f, 46f) })
            {
                var lamp = new GameObject("Luz_Interior");
                lamp.transform.SetParent(store, false);
                lamp.transform.position = new Vector3(x, 3.7f, z);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.95f, 0.85f);
                light.intensity = 4.5f;
                light.range = 13f;
                light.shadows = LightShadows.None;
                Block(store, "Panel_Luz", new Vector3(x, 4.3f, z), new Vector3(1.6f, 0.06f, 0.6f), m.Lamp);
            }

            // Puntos de referencia: vereda segura y frente del local (destino del GPS).
            refs.SafePoint = new GameObject("Vereda_Segura").transform;
            refs.SafePoint.SetParent(store, false);
            refs.SafePoint.position = new Vector3(158f, StoreFloorTop, 15.4f);
            refs.Entrance = new GameObject("Frente_La_Esquina").transform;
            refs.Entrance.SetParent(store, false);
            refs.Entrance.position = new Vector3(166f, StoreFloorTop, 15.6f);

            BuildPeople(store, m, refs);
            BuildEvidence(root, m, refs);
            _store = refs;
        }

        private static StoreRefs _store;

        private static void BuildPeople(Transform store, Materials m, StoreRefs refs)
        {
            var population = new GameObject("Personas_Del_Caso");
            population.transform.SetParent(store, false);
            refs.Population = population;
            var y = StoreFloorTop;

            var list = new List<Person>
            {
                NewPerson(population.transform, m, CaseIds.Manager, "Roberto", PersonRole.Manager, false, 0f, PersonState.Safe, new Vector3(171.5f, y, 14.9f), 200f, m.ShirtWhite, false),
                NewPerson(population.transform, m, CaseIds.Cashier, "Lucía", PersonRole.Cashier, true, 0f, PersonState.Hidden, new Vector3(150.6f, y, 29.25f), 90f, m.Apron, false),
                NewPerson(population.transform, m, CaseIds.Martin, "Martín", PersonRole.Employee, false, 0f, PersonState.Trapped, new Vector3(150.4f, y, 46.1f), 90f, m.ShirtBlue, false),
                NewPerson(population.transform, m, CaseIds.SuspectA, "Sospechoso A", PersonRole.Suspect, false, 0.65f, PersonState.Unaware, new Vector3(159.6f, y, 25.6f), 135f, m.ClothDark, true),
                NewPerson(population.transform, m, CaseIds.SuspectB, "Sospechoso B", PersonRole.Suspect, false, 0.30f, PersonState.Unaware, new Vector3(177.2f, y, 44.4f), 180f, m.ClothDark, true),
            };
            refs.People = list.ToArray();
            population.SetActive(false);
        }

        private static void BuildEvidence(Transform root, Materials m, StoreRefs refs)
        {
            var evidence = new GameObject("Pruebas").transform;
            evidence.SetParent(root, false);
            var list = new List<EvidenceItem>();
            foreach (var (id, label, owner) in new[] { (CaseIds.WeaponA, "Arma de Sospechoso A", CaseIds.SuspectA), (CaseIds.WeaponB, "Arma de Sospechoso B", CaseIds.SuspectB) })
            {
                var go = Block(evidence, id, new Vector3(0f, 0.16f, 0f), new Vector3(0.34f, 0.1f, 0.16f), m.Dark);
                var item = go.AddComponent<EvidenceItem>();
                var so = new SerializedObject(item);
                so.FindProperty("id").stringValue = id;
                so.FindProperty("label").stringValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
                list.Add(item);

                foreach (var person in refs.People)
                {
                    if (person.Id != owner) continue;
                    var personObject = new SerializedObject(person);
                    personObject.FindProperty("weaponEvidence").objectReferenceValue = item;
                    personObject.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            refs.Evidence = list.ToArray();
        }

        private static Person NewPerson(Transform parent, Materials m, string id, string displayName, PersonRole role, bool feminine, float bias,
            PersonState initial, Vector3 position, float yaw, Material shirt, bool armed)
        {
            var root = new GameObject($"Persona_{displayName}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.32f;
            capsule.height = 1.8f;
            capsule.center = new Vector3(0f, 0.9f, 0f);
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var visual = new GameObject("Cuerpo").transform;
            visual.SetParent(root.transform, false);
            Visual(PrimitiveType.Capsule, "Torso", visual, new Vector3(0f, 0.82f, 0f), new Vector3(0.52f, 0.82f, 0.4f), shirt);
            Visual(PrimitiveType.Sphere, "Cabeza", visual, new Vector3(0f, 1.72f, 0f), new Vector3(0.28f, 0.3f, 0.28f), m.Skin);
            if (armed) Visual(PrimitiveType.Cube, "Pasamontañas", visual, new Vector3(0f, 1.72f, 0.02f), new Vector3(0.3f, 0.32f, 0.3f), m.Dark);

            Transform Arm(string name, float x)
            {
                var pivot = new GameObject(name).transform;
                pivot.SetParent(visual, false);
                pivot.localPosition = new Vector3(x, 1.46f, 0f);
                Visual(PrimitiveType.Cube, "Brazo", pivot, new Vector3(0f, -0.27f, 0f), new Vector3(0.1f, 0.55f, 0.1f), shirt);
                Visual(PrimitiveType.Cube, "Mano", pivot, new Vector3(0f, -0.57f, 0f), new Vector3(0.09f, 0.1f, 0.09f), m.Skin);
                return pivot;
            }
            var armLeft = Arm("Brazo_I", -0.31f);
            var armRight = Arm("Brazo_D", 0.31f);

            GameObject weapon = null;
            if (armed) weapon = Visual(PrimitiveType.Cube, "Arma", armRight, new Vector3(0f, -0.66f, 0f), new Vector3(0.07f, 0.2f, 0.11f), m.Dark);

            var eye = new GameObject("Ojos").transform;
            eye.SetParent(visual, false);
            eye.localPosition = new Vector3(0f, 1.7f, 0.12f);

            // Etiqueta con el nombre y el estado, siempre mirando a la cámara.
            var tagText = Sign(root.transform, "Etiqueta", displayName, new Vector3(0f, 2.15f, 0f), Quaternion.identity, 0.12f, Color.white, local: true);
            var tag = tagText.GetComponentInParent<Canvas>().transform;
            tagText.horizontalOverflow = HorizontalWrapMode.Overflow;

            var person = root.AddComponent<Person>();
            var so = new SerializedObject(person);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("role").enumValueIndex = (int)role;
            so.FindProperty("feminine").boolValue = feminine;
            so.FindProperty("surrenderBias").floatValue = bias;
            so.FindProperty("initialState").enumValueIndex = (int)initial;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("armLeft").objectReferenceValue = armLeft;
            so.FindProperty("armRight").objectReferenceValue = armRight;
            so.FindProperty("weaponVisual").objectReferenceValue = weapon;
            so.FindProperty("eye").objectReferenceValue = eye;
            so.FindProperty("nameTag").objectReferenceValue = tag;
            so.FindProperty("nameTagText").objectReferenceValue = tagText;
            so.FindProperty("body").objectReferenceValue = capsule;
            so.ApplyModifiedPropertiesWithoutUndo();
            return person;
        }

        // ── Luces de la comisaría (de noche) ──

        /// <summary>Focos de techo de la recepción, el pasillo, el vestuario, la armería y el garaje: de noche sin ellos no se ve nada.</summary>
        private static void BuildStationLights()
        {
            var root = new GameObject("Luces_Comisaria").transform;
            foreach (var (name, position, range, intensity) in new (string, Vector3, float, float)[]
            {
                ("Recepcion_1", new Vector3(-3.5f, 3.0f, 0f), 11f, 2.2f),
                ("Recepcion_2", new Vector3(3.5f, 3.0f, 0f), 11f, 2.2f),
                ("Recepcion_3", new Vector3(0f, 3.0f, 4.2f), 9f, 1.6f),
                ("Pasillo_1", new Vector3(11f, 2.9f, 0f), 9f, 2.0f),
                ("Pasillo_2", new Vector3(14f, 2.9f, 0f), 7f, 1.6f),
                ("Vestuario", new Vector3(11.4f, 2.9f, 5f), 10f, 2.4f),
                ("Armeria", new Vector3(11.4f, 2.9f, -5f), 10f, 2.4f),
                ("Garaje_1", new Vector3(20f, 5.5f, -3f), 16f, 2.6f),
                ("Garaje_2", new Vector3(20f, 5.5f, 3f), 16f, 2.6f),
                ("Garaje_3", new Vector3(29f, 5.5f, 0f), 16f, 2.6f),
            })
            {
                var lamp = new GameObject($"Foco_{name}");
                lamp.transform.SetParent(root, false);
                lamp.transform.position = position;
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.96f, 0.88f);
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
            }
        }

        // ── Redes de puntos de paso ──

        private static void BuildNetworks(Transform parent)
        {
            // Calles: el GPS las usa para trazar la ruta; el mapa las dibuja.
            var roads = new GameObject("Red_Calles").AddComponent<WaypointNetwork>();
            roads.transform.SetParent(parent, false);
            var nodes = new List<(string name, Vector3 position)>
            {
                ("Garaje", new Vector3(22f, 0f, 0f)),
                ("Portón", new Vector3(36f, 0f, 0f)),
                ("Costanera y Ceibo", new Vector3(CeiboX, 0f, 0f)),
                ("Frente de La Esquina", new Vector3(166f, 0f, 0f)),
                ("Costanera y Jacarandá", new Vector3(JacarandaX, 0f, 0f)),
                ("Fin de la avenida", new Vector3(AvenueEndX - 2f, 0f, 0f)),
                ("Ceibo y Tala", new Vector3(CeiboX, 0f, TalaZ)),
                ("Jacarandá y Tala", new Vector3(JacarandaX, 0f, TalaZ)),
                ("Ceibo y Ombú", new Vector3(CeiboX, 0f, OmbuZ)),
                ("Jacarandá y Ombú", new Vector3(JacarandaX, 0f, OmbuZ)),
            };
            var edges = new List<(int a, int b, string street, float width)>
            {
                (0, 1, "el garaje", 14f), (1, 2, "Av. Costanera", 28f), (2, 3, "Av. Costanera", 28f), (3, 4, "Av. Costanera", 28f), (4, 5, "Av. Costanera", 28f),
                (2, 6, "Calle Ceibo", 14f), (2, 8, "Calle Ceibo", 14f), (4, 7, "Calle Jacarandá", 14f), (4, 9, "Calle Jacarandá", 14f),
                (6, 7, "Calle Tala", 14f), (8, 9, "Calle Ombú", 14f),
            };
            var markers = new[]
            {
                Marker("Comisaría Distrito Sur", new Vector3(14f, 0f, 0f), MarkerKind.Station, true),
                Marker("La Esquina", new Vector3(166f, 0f, 26f), MarkerKind.Store, true),
                Marker("Banco", new Vector3(76f, 0f, 27f), MarkerKind.Bank, false),
                Marker("La Parada", new Vector3(133f, 0f, 25f), MarkerKind.Food, false),
                Marker("Estación de servicio", new Vector3(222f, 0f, -29f), MarkerKind.Fuel, false),
            };
            FillNetwork(roads, NetworkKind.Roads, nodes, edges, markers);

            // Adentro de La Esquina y la vereda de enfrente: por acá caminan las personas.
            var interior = new GameObject("Red_Local").AddComponent<WaypointNetwork>();
            interior.transform.SetParent(parent, false);
            var inside = new List<(string name, Vector3 position)>
            {
                ("Vereda segura", new Vector3(158f, 0f, 15.4f)),     // 0
                ("Frente", new Vector3(166f, 0f, 15.6f)),            // 1
                ("Puerta", new Vector3(166f, 0f, 19.5f)),            // 2
                ("Hall", new Vector3(166f, 0f, 23.5f)),              // 3
                ("Cajas 2", new Vector3(159f, 0f, 24.6f)),           // 4
                ("Cajas 1", new Vector3(153f, 0f, 24.6f)),           // 5
                ("Oeste 0", new Vector3(149.3f, 0f, 24.6f)),         // 6
                ("Pasillo 1 oeste", new Vector3(149.3f, 0f, 29.25f)),// 7
                ("Pasillo 1 centro", new Vector3(158f, 0f, 29.25f)), // 8
                ("Pasillo 1 este", new Vector3(168f, 0f, 29.25f)),   // 9
                ("Pasillo 2 oeste", new Vector3(149.3f, 0f, 32.75f)),// 10
                ("Pasillo 2 centro", new Vector3(158f, 0f, 32.75f)), // 11
                ("Pasillo 2 este", new Vector3(168f, 0f, 32.75f)),   // 12
                ("Fondo oeste", new Vector3(149.3f, 0f, 38f)),       // 13
                ("Fondo centro", new Vector3(158f, 0f, 38f)),        // 14
                ("Fondo este", new Vector3(168f, 0f, 38f)),          // 15
                ("Frente de la oficina", new Vector3(177f, 0f, 38f)),// 16
                ("Oficina puerta", new Vector3(177f, 0f, 40f)),      // 17
                ("Oficina", new Vector3(177f, 0f, 44.4f)),           // 18
                ("Escritorio", new Vector3(179.5f, 0f, 45.4f)),      // 19
                ("Depósito puerta", new Vector3(159.5f, 0f, 40.4f)), // 20
                ("Depósito", new Vector3(159.5f, 0f, 44f)),          // 21
                ("Depósito fondo", new Vector3(163f, 0f, 47f)),      // 22
                ("Frente a la cámara de frío", new Vector3(156.4f, 0f, 46.1f)), // 23
                ("Cámara de frío", new Vector3(150.4f, 0f, 46.1f)),  // 24
                ("Este 0", new Vector3(168f, 0f, 24.6f)),            // 25
            };
            var inEdges = new List<(int a, int b, string street, float width)>();
            void Link(int a, int b) => inEdges.Add((a, b, string.Empty, 1f));
            Link(0, 1); Link(1, 2); Link(2, 3); Link(3, 4); Link(4, 5); Link(5, 6); Link(3, 25); Link(6, 7);
            Link(7, 8); Link(8, 9); Link(9, 25); Link(7, 10); Link(10, 11); Link(11, 12); Link(8, 11); Link(9, 12);
            Link(10, 13); Link(13, 14); Link(14, 15); Link(11, 14); Link(12, 15); Link(15, 16); Link(16, 17); Link(17, 18); Link(18, 19);
            Link(14, 20); Link(20, 21); Link(21, 22); Link(21, 23); Link(23, 24);
            FillNetwork(interior, NetworkKind.StoreInterior, inside, inEdges, new MapMarker[0]);
        }

        private static MapMarker Marker(string name, Vector3 position, MarkerKind kind, bool open) =>
            new() { name = name, position = position, kind = kind, open = open };

        private static void FillNetwork(WaypointNetwork network, NetworkKind kind, List<(string name, Vector3 position)> nodes,
            List<(int a, int b, string street, float width)> edges, MapMarker[] markers)
        {
            var so = new SerializedObject(network);
            so.FindProperty("kind").enumValueIndex = (int)kind;

            var positions = so.FindProperty("positions");
            var names = so.FindProperty("names");
            positions.arraySize = names.arraySize = nodes.Count;
            for (var i = 0; i < nodes.Count; i++)
            {
                positions.GetArrayElementAtIndex(i).vector3Value = nodes[i].position;
                names.GetArrayElementAtIndex(i).stringValue = nodes[i].name;
            }

            var from = so.FindProperty("edgeFrom");
            var to = so.FindProperty("edgeTo");
            var street = so.FindProperty("edgeStreet");
            var width = so.FindProperty("edgeWidth");
            from.arraySize = to.arraySize = street.arraySize = width.arraySize = edges.Count;
            for (var i = 0; i < edges.Count; i++)
            {
                from.GetArrayElementAtIndex(i).intValue = edges[i].a;
                to.GetArrayElementAtIndex(i).intValue = edges[i].b;
                street.GetArrayElementAtIndex(i).stringValue = edges[i].street;
                width.GetArrayElementAtIndex(i).floatValue = edges[i].width;
            }

            var markerList = so.FindProperty("markers");
            markerList.arraySize = markers.Length;
            for (var i = 0; i < markers.Length; i++)
            {
                var item = markerList.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("name").stringValue = markers[i].name;
                item.FindPropertyRelative("position").vector3Value = markers[i].position;
                item.FindPropertyRelative("kind").enumValueIndex = (int)markers[i].kind;
                item.FindPropertyRelative("open").boolValue = markers[i].open;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── Ruta del GPS, lluvia y director del caso ──

        private static void BuildPatrolSystems(Materials m, GameObject player)
        {
            var root = new GameObject("Patrulla").transform;
            BuildNetworks(root);

            // Ruta del GPS: una línea celeste sobre el asfalto y una baliza en el destino.
            var routeObject = new GameObject("Ruta_GPS");
            routeObject.transform.SetParent(root, false);
            var line = routeObject.AddComponent<LineRenderer>();
            line.sharedMaterial = m.Route;
            line.widthMultiplier = 0.8f;
            line.alignment = LineAlignment.TransformZ;
            routeObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            line.useWorldSpace = true;
            line.numCornerVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.textureMode = LineTextureMode.Stretch;
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "Baliza_Destino";
            beacon.transform.SetParent(routeObject.transform, false);
            beacon.transform.localScale = new Vector3(1.2f, 14f, 1.2f);
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<Renderer>().sharedMaterial = m.BeaconGlow;
            beacon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beacon.SetActive(false);
            var routeScript = routeObject.AddComponent<GpsRouteLine>();
            var routeSo = new SerializedObject(routeScript);
            routeSo.FindProperty("beacon").objectReferenceValue = beacon;
            routeSo.ApplyModifiedPropertiesWithoutUndo();
            // La baliza se queda vertical aunque la línea esté girada: se la saca del padre girado.
            beacon.transform.SetParent(root, true);
            beacon.transform.rotation = Quaternion.identity;
            beacon.transform.localScale = new Vector3(1.2f, 7f, 1.2f);

            // Lluvia.
            var rain = new GameObject("Lluvia");
            rain.transform.SetParent(root, false);
            rain.transform.position = new Vector3(0f, 11f, 0f);
            var particles = rain.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.1f;
            main.startSpeed = 24f;
            main.startSize = 0.012f; // finas: de cerca una gota gruesa se ve como una columna
            main.startColor = new Color(0.78f, 0.86f, 0.98f, 0.6f);
            main.maxParticles = 4000;
            main.gravityModifier = 0f;
            var emission = particles.emission;
            emission.rateOverTime = 1500f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f; // gotas paralelas, cayendo derechas
            shape.radius = 20f;
            shape.radiusThickness = 0.82f; // sin gotas en los 3,6 m alrededor de la cámara
            shape.rotation = new Vector3(90f, 0f, 0f); // las gotas salen hacia abajo
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.4f;
            renderer.velocityScale = 0.06f;
            renderer.sharedMaterial = m.Rain;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rainScript = rain.AddComponent<RainEffect>();
            var rainSo = new SerializedObject(rainScript);
            rainSo.FindProperty("drops").objectReferenceValue = particles;
            rainSo.ApplyModifiedPropertiesWithoutUndo();

            // Director del caso: la central, el GPS, las personas y las pruebas.
            var director = new GameObject("Central_Caso").AddComponent<CaseDirector>();
            director.transform.SetParent(root, false);
            var so = new SerializedObject(director);
            var peopleList = so.FindProperty("people");
            peopleList.arraySize = _store.People.Length;
            for (var i = 0; i < _store.People.Length; i++) peopleList.GetArrayElementAtIndex(i).objectReferenceValue = _store.People[i];
            var evidenceList = so.FindProperty("evidence");
            evidenceList.arraySize = _store.Evidence.Length;
            for (var i = 0; i < _store.Evidence.Length; i++) evidenceList.GetArrayElementAtIndex(i).objectReferenceValue = _store.Evidence[i];
            so.FindProperty("coldRoom").objectReferenceValue = _store.ColdRoom;
            so.FindProperty("staffSheet").objectReferenceValue = _store.Sheet;
            so.FindProperty("safePoint").objectReferenceValue = _store.SafePoint;
            so.FindProperty("entrance").objectReferenceValue = _store.Entrance;
            so.FindProperty("population").objectReferenceValue = _store.Population;
            so.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
            so.FindProperty("gear").objectReferenceValue = player.GetComponent<AgentGear>();
            so.FindProperty("vitals").objectReferenceValue = player.GetComponent<PlayerVitals>();
            so.ApplyModifiedPropertiesWithoutUndo();

            // Cierre del turno: guarda la repetición local y lleva la lista de cierre de la terminal.
            var shift = new GameObject("Turno_Cierre").AddComponent<ShiftDirector>();
            shift.transform.SetParent(root, false);
            var shiftSo = new SerializedObject(shift);
            shiftSo.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
            shiftSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
