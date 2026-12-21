using System;
using System.Collections.Generic;
using System.IO;
using Codigo4.Core;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Codigo4.Editor
{
    /// <summary>
    /// Armería, garaje, calle y los dos vehículos (patrullero y camioneta policial), más los datos que usan:
    /// ítems de equipo y definiciones de vehículo como ScriptableObjects. Todo en bloques simples: es una maqueta de prueba.
    /// </summary>
    public static partial class ComisariaBuilder
    {
        public const string PatrolPrefabPath = "Assets/Prefabs/Patrullero.prefab";
        public const string VanPrefabPath = "Assets/Prefabs/Camioneta.prefab";
        private const string EquipmentFolder = "Assets/Data/Equipo";
        private const string VehiclesFolder = "Assets/Data/Vehiculos";

        /// <summary>
        /// Dónde están los datos generados. Se leen del disco cada vez que se piden: al crear una escena nueva Unity descarga
        /// los objetos que ya no usa nada y una referencia guardada antes quedaría vacía en la escena y en los prefabs.
        /// </summary>
        private sealed class GameData
        {
            public string[] ItemPaths;
            public string PatrolPath, VanPath;

            public EquipmentItemDefinition[] Items => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(ItemPaths, path => AssetDatabase.LoadAssetAtPath<EquipmentItemDefinition>(path)));
            public VehicleDefinition Patrol => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(PatrolPath);
            public VehicleDefinition Van => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(VanPath);
        }

        // ── Datos ──

        private static T DataAsset<T>(string path, bool force, Action<T> fill) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null && !force) return existing;
            var asset = existing != null ? existing : ScriptableObject.CreateInstance<T>();
            fill(asset);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(asset, path);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                // Se vuelve a leer del disco: una referencia al objeto recién creado se guarda vacía en la escena y el prefab.
                return AssetDatabase.LoadAssetAtPath<T>(path);
            }
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static EquipmentItemDefinition Item(string id, string name, string description, LoadoutSlot slot, bool force,
            int charges = 0, int magazines = 0, int rounds = 0, bool none = false) =>
            DataAsset<EquipmentItemDefinition>($"{EquipmentFolder}/{id}.asset", force, a =>
            {
                a.id = id;
                a.displayName = name;
                a.description = description;
                a.slot = slot;
                a.charges = charges;
                a.magazines = magazines;
                a.roundsPerMagazine = rounds;
                a.isNone = none;
            });

        private static GameData BuildData(bool force)
        {
            Directory.CreateDirectory(EquipmentFolder);
            Directory.CreateDirectory(VehiclesFolder);

            var items = new[]
                {
                    Item("electrochoque", "Electrochoque", "Reduce a una persona a corta distancia. Dos descargas.", LoadoutSlot.LessLethal, force, charges: 2),
                    Item("gas-pimienta", "Gas pimienta", "Alcance corto. Tres usos.", LoadoutSlot.LessLethal, force, charges: 3),
                    Item("baston", "Bastón extensible", "Sin límite de usos, pero hay que acercarse.", LoadoutSlot.LessLethal, force),
                    Item("pistola", "Pistola reglamentaria", "Arma de fuego de servicio.", LoadoutSlot.Firearm, force, magazines: 2, rounds: 15),
                    Item("sin-arma", "Sin arma de fuego", "Salís solo con la herramienta menos letal.", LoadoutSlot.Firearm, force, none: true),
                };
            var data = new GameData { ItemPaths = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(items, AssetDatabase.GetAssetPath)) };

            var patrol = DataAsset<VehicleDefinition>($"{VehiclesFolder}/Patrullero.asset", force, a =>
            {
                a.id = "patrullero";
                a.displayName = "Patrullero";
                a.callsign = "Móvil 4";
                a.seats = 4;
                a.massKg = 1500f;
                a.motorTorque = 1500f;
                a.brakeTorque = 4200f;
                a.maxSteerDegrees = 32f;
                a.maxSpeedKmh = 150f;
                a.suspensionSpring = 38000f;
                a.suspensionDamper = 4200f;
                a.suspensionDistance = 0.22f;
                a.forwardStiffness = 1.6f;
                a.sidewaysStiffness = 1.9f;
                a.trunk = new[]
                {
                    new TrunkItem { name = "Botiquín de primeros auxilios", quantity = 1 },
                    new TrunkItem { name = "Chaleco antibalas de repuesto", quantity = 2 },
                    new TrunkItem { name = "Escudo antitumulto", quantity = 1 },
                    new TrunkItem { name = "Soporte para arma larga", quantity = 1 },
                    new TrunkItem { name = "Linterna táctica", quantity = 2 },
                    new TrunkItem { name = "Esposas", quantity = 4 },
                    new TrunkItem { name = "Conos de señalización", quantity = 4 },
                    new TrunkItem { name = "Extintor", quantity = 1 },
                    new TrunkItem { name = "Tableta con el plano y los datos de la central", quantity = 1 },
                };
            });

            var van = DataAsset<VehicleDefinition>($"{VehiclesFolder}/Camioneta.asset", force, a =>
            {
                a.id = "camioneta";
                a.displayName = "Camioneta policial";
                a.feminine = true;
                a.callsign = "Móvil 7";
                a.seats = 6;
                a.massKg = 2300f;
                a.motorTorque = 2300f;
                a.brakeTorque = 6200f;
                a.maxSteerDegrees = 28f;
                a.maxSpeedKmh = 125f;
                a.suspensionSpring = 52000f;
                a.suspensionDamper = 6000f;
                a.suspensionDistance = 0.26f;
                a.forwardStiffness = 1.6f;
                a.sidewaysStiffness = 1.8f;
                a.trunk = new[]
                {
                    new TrunkItem { name = "Botiquín de primeros auxilios", quantity = 3 },
                    new TrunkItem { name = "Chaleco antibalas de repuesto", quantity = 6 },
                    new TrunkItem { name = "Escudo antitumulto", quantity = 3 },
                    new TrunkItem { name = "Soporte para arma larga", quantity = 2 },
                    new TrunkItem { name = "Linterna táctica", quantity = 6 },
                    new TrunkItem { name = "Esposas", quantity = 10 },
                    new TrunkItem { name = "Conos de señalización", quantity = 10 },
                    new TrunkItem { name = "Extintor", quantity = 2 },
                    new TrunkItem { name = "Camilla plegable", quantity = 1 },
                    new TrunkItem { name = "Tableta con el plano y los datos de la central", quantity = 1 },
                };
            });

            data.PatrolPath = AssetDatabase.GetAssetPath(patrol);
            data.VanPath = AssetDatabase.GetAssetPath(van);
            AssetDatabase.SaveAssets();
            return data;
        }

        // ── Armería ──

        /// <summary>
        /// Armería de 6,3 × 6,8 m al sur del pasillo (puerta de 1,6 m): una terminal de pie para retirar el equipo,
        /// una pared de armas largas en reposo y cajas de munición. Es la imagen especular del vestuario.
        /// </summary>
        private static void BuildArmory(Materials m, GameData data)
        {
            var root = new GameObject("Comisaria_Armeria").transform;
            const float h = 3.2f;

            Block(root, "Suelo", new Vector3(11.45f, -0.1f, -5.025f), new Vector3(6.9f, 0.2f, 7.25f), m.Tile);
            Block(root, "Pared_Sur", new Vector3(11.45f, h / 2, -8.5f), new Vector3(6.9f, h, 0.3f), m.Wall);
            Block(root, "Pared_Este", new Vector3(14.75f, h / 2, -5.025f), new Vector3(0.3f, h, 7.25f), m.Wall);
            Block(root, "Pared_Oeste", new Vector3(8.15f, h / 2, -7.325f), new Vector3(0.3f, h, 2.65f), m.Wall);

            // Terminal de retiro de equipo, de pie, de frente a quien entra por el pasillo.
            var kiosk = new GameObject("Terminal_Armeria");
            kiosk.transform.SetParent(root, false);
            kiosk.transform.position = new Vector3(11.45f, 0f, -4.9f);
            var box = kiosk.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.95f, 0f);
            box.size = new Vector3(0.9f, 1.9f, 0.5f);
            Piece(kiosk.transform, "Cuerpo", new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 1.9f, 0.5f), m.Dark);
            Piece(kiosk.transform, "Pantalla", new Vector3(0f, 1.42f, 0.26f), new Vector3(0.7f, 0.46f, 0.03f), m.Screen);
            Piece(kiosk.transform, "Teclado", new Vector3(0f, 1.02f, 0.3f), new Vector3(0.62f, 0.05f, 0.2f), m.Steel);
            Sign(kiosk.transform, "Titulo", "RETIRO DE EQUIPO", new Vector3(0f, 1.75f, 0.27f), Quaternion.Euler(0f, 180f, 0f), 0.07f, Color.white, true);
            var terminal = kiosk.AddComponent<ArmoryTerminal>();
            var terminalObject = new SerializedObject(terminal);
            var options = terminalObject.FindProperty("options");
            var available = data.Items;
            options.arraySize = available.Length;
            for (var i = 0; i < available.Length; i++) options.GetArrayElementAtIndex(i).objectReferenceValue = available[i];
            terminalObject.ApplyModifiedPropertiesWithoutUndo();

            // Pared de armas largas en reposo, sobre la pared este (decorado).
            Block(root, "Soporte_Armas", new Vector3(14.55f, 1.5f, -5.0f), new Vector3(0.1f, 1.5f, 4.4f), m.Dark);
            for (var i = 0; i < 7; i++)
                Block(root, $"Arma_Larga_{i + 1}", new Vector3(14.46f, 1.5f, -6.9f + i * 0.6f), new Vector3(0.07f, 1.1f, 0.09f), i % 2 == 0 ? m.Steel : m.Counter);
            Sign(root, "Cartel_Armas", "ARMAS LARGAS · SOLO PERSONAL AUTORIZADO", new Vector3(14.48f, 2.55f, -5.0f), Quaternion.Euler(0f, 90f, 0f), 0.1f, Color.white);

            // Cajas de munición y banco contra las otras paredes (decorado).
            Block(root, "Banco", new Vector3(9.6f, 0.225f, -7.9f), new Vector3(2.4f, 0.45f, 0.5f), m.Counter);
            Block(root, "Caja_Municion_A", new Vector3(12.6f, 0.2f, -7.9f), new Vector3(0.7f, 0.4f, 0.4f), m.Accent);
            Block(root, "Caja_Municion_B", new Vector3(13.4f, 0.2f, -7.9f), new Vector3(0.7f, 0.4f, 0.4f), m.Accent);
            Block(root, "Caja_Municion_C", new Vector3(13.0f, 0.6f, -7.9f), new Vector3(0.7f, 0.4f, 0.4f), m.Accent);
        }

        // ── Garaje ──

        /// <summary>
        /// Garaje de 18 × 14 m a continuación del pasillo (puerta de 2,2 m) con un portón de 9 m al este que da a la calle.
        /// Sin techo, como el resto de la maqueta.
        /// </summary>
        private static void BuildGarage(Materials m)
        {
            var root = new GameObject("Comisaria_Garaje").transform;
            const float h = 4.4f;
            const float cx = (Places.CorridorEndX + Places.GarageEndX) / 2f;

            Block(root, "Suelo", new Vector3(cx, -0.1f, 0f), new Vector3(Places.GarageEndX - Places.CorridorEndX, 0.2f, 14.3f), m.Floor);
            Block(root, "Pared_Norte", new Vector3(cx, h / 2, 7.15f), new Vector3(18.95f, h, 0.3f), m.Wall);
            Block(root, "Pared_Sur", new Vector3(cx, h / 2, -7.15f), new Vector3(18.95f, h, 0.3f), m.Wall);

            // Puerta al pasillo (z de −1,1 a 1,1, 2,6 m de alto).
            Block(root, "Pared_Oeste_N", new Vector3(15.0f, h / 2, 4.2f), new Vector3(0.3f, h, 6.2f), m.Wall);
            Block(root, "Pared_Oeste_S", new Vector3(15.0f, h / 2, -4.2f), new Vector3(0.3f, h, 6.2f), m.Wall);
            Block(root, "Dintel_Oeste", new Vector3(15.0f, 3.5f, 0f), new Vector3(0.3f, 1.8f, 2.2f), m.Wall);

            // Portón abierto al este (z de −4,5 a 4,5, 3,8 m de alto).
            Block(root, "Pared_Este_N", new Vector3(33.5f, h / 2, 5.9f), new Vector3(0.3f, h, 2.8f), m.Wall);
            Block(root, "Pared_Este_S", new Vector3(33.5f, h / 2, -5.9f), new Vector3(0.3f, h, 2.8f), m.Wall);
            Block(root, "Dintel_Este", new Vector3(33.5f, 4.1f, 0f), new Vector3(0.3f, 0.6f, 9.0f), m.Accent);

            Sign(root, "Cartel_Garaje", "GARAJE · UNIDADES MÓVILES", new Vector3(cx, 3.4f, 7.0f), Quaternion.Euler(0f, 180f, 0f), 0.5f, Color.black);
            Sign(root, "Cartel_Salida", "SALIDA A LA CALLE  >>", new Vector3(33.34f, 3.2f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.34f, Color.black); // se lee mirando al este, desde adentro del garaje

            // Líneas de las cocheras.
            var bayLines = new[] { -4.9f, -1.9f, 0.4f, 3.2f };
            for (var i = 0; i < bayLines.Length; i++)
                Block(root, $"Linea_Cochera_{i + 1}", new Vector3(22f, 0.006f, bayLines[i]), new Vector3(6.4f, 0.012f, 0.12f), m.Marking);

            // Banco de trabajo y tambores contra la pared norte (decorado).
            Block(root, "Banco_Taller", new Vector3(19.0f, 0.45f, 6.55f), new Vector3(3.0f, 0.9f, 0.7f), m.Counter);
            Block(root, "Armario_Herramientas", new Vector3(22.5f, 0.9f, 6.6f), new Vector3(1.0f, 1.8f, 0.6f), m.Locker);
            for (var i = 0; i < 3; i++)
            {
                var drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                drum.name = $"Tambor_{i + 1}";
                drum.transform.SetParent(root, false);
                drum.transform.position = new Vector3(29.5f + i * 0.7f, 0.45f, 6.4f);
                drum.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
                drum.GetComponent<Renderer>().sharedMaterial = m.CarBlue;
            }
        }

        // ── Calle ──

        /// <summary>Una avenida recta frente al garaje con edificios a los costados. Sirve para probar el manejo; no es el barrio final.</summary>
        private static void BuildStreet(Materials m)
        {
            var root = new GameObject("Calle_Prueba").transform;

            Block(root, "Terreno", new Vector3(100f, -0.25f, 0f), new Vector3(400f, 0.4f, 400f), m.Ground);
            Block(root, "Avenida", new Vector3(86.8f, -0.1f, 0f), new Vector3(106.7f, 0.2f, 28f), m.Asphalt);
            Block(root, "Vereda_Norte", new Vector3(86.8f, 0.06f, 15.5f), new Vector3(106.7f, 0.12f, 3f), m.Floor);
            Block(root, "Vereda_Sur", new Vector3(86.8f, 0.06f, -15.5f), new Vector3(106.7f, 0.12f, 3f), m.Floor);

            Block(root, "Linea_Borde_Norte", new Vector3(86.8f, 0.006f, 12.6f), new Vector3(106.7f, 0.012f, 0.15f), m.Marking);
            Block(root, "Linea_Borde_Sur", new Vector3(86.8f, 0.006f, -12.6f), new Vector3(106.7f, 0.012f, 0.15f), m.Marking);
            for (var x = 38f; x < 138f; x += 8f)
                Block(root, "Linea_Central", new Vector3(x, 0.006f, 0f), new Vector3(4f, 0.012f, 0.2f), m.Marking);

            // Edificios a ambos lados: dan referencia de velocidad y de distancia.
            var heights = new[] { 14f, 9f, 18f, 11f, 16f, 8f };
            for (var i = 0; i < heights.Length; i++)
            {
                var x = 46f + i * 17f;
                var material = i % 2 == 0 ? m.BuildingA : m.BuildingB;
                Block(root, $"Edificio_N{i + 1}", new Vector3(x, heights[i] / 2f, 24f), new Vector3(13f, heights[i], 12f), material);
                Block(root, $"Edificio_S{i + 1}", new Vector3(x + 5f, heights[heights.Length - 1 - i] / 2f, -24f), new Vector3(13f, heights[heights.Length - 1 - i], 12f), i % 2 == 0 ? m.BuildingB : m.BuildingA);
            }

            Block(root, "Barrera_Final", new Vector3(140.5f, 0.6f, 0f), new Vector3(1f, 1.2f, 28f), m.Accent);
        }

        // ── Vehículos ──

        private sealed class VehicleSpec
        {
            public string Name, SideLabel;
            public VehicleDefinition Definition;
            public float Length, Width, WheelRadius, WheelX, FrontZ, RearZ;
            public float FloorY, RoofY, HoodTopY, CabinFrontZ, CabinRearZ;
            public float SeatX, SeatZ;
            public bool RearDoors; // camioneta: puertas traseras. Patrullero: tapa de baúl.
            public Vector3 DashcamPosition, HoodCamPosition;
        }

        private static void BuildVehicles(Materials m, GameData data)
        {
            var patrol = new VehicleSpec
            {
                Name = "Patrullero", SideLabel = "POLICÍA", Definition = data.Patrol,
                Length = 4.6f, Width = 1.9f, WheelRadius = 0.34f, WheelX = 0.82f, FrontZ = 1.45f, RearZ = -1.35f,
                FloorY = 0.65f, RoofY = 1.62f, HoodTopY = 1.03f, CabinFrontZ = 0.7f, CabinRearZ = -1.25f,
                SeatX = -0.4f, SeatZ = -0.05f, RearDoors = false,
                DashcamPosition = new Vector3(0f, 1.52f, 0.5f), HoodCamPosition = new Vector3(0f, 1.15f, 1.75f),
            };
            var van = new VehicleSpec
            {
                Name = "Camioneta", SideLabel = "POLICÍA · MÓVIL 7", Definition = data.Van,
                Length = 5.3f, Width = 2.05f, WheelRadius = 0.41f, WheelX = 0.9f, FrontZ = 1.7f, RearZ = -1.6f,
                FloorY = 0.8f, RoofY = 2.05f, HoodTopY = 1.2f, CabinFrontZ = 0.85f, CabinRearZ = -2.62f,
                SeatX = -0.45f, SeatZ = -0.1f, RearDoors = true,
                DashcamPosition = new Vector3(0f, 1.95f, 0.62f), HoodCamPosition = new Vector3(0f, 1.4f, 2.0f),
            };

            var patrolPrefab = BuildVehiclePrefab(patrol, m, PatrolPrefabPath);
            var vanPrefab = BuildVehiclePrefab(van, m, VanPrefabPath);

            // Estacionados en el garaje mirando al portón (este). Las puertas del conductor miran hacia el norte (+Z).
            Place(patrolPrefab, "Patrullero", new Vector3(22f, 0.05f, -3.4f));
            Place(vanPrefab, "Camioneta", new Vector3(22f, 0.05f, 1.8f));
        }

        private static void Place(GameObject prefab, string name, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = name;
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 90f, 0f));
        }

        private static GameObject BuildVehiclePrefab(VehicleSpec v, Materials m, string path)
        {
            var root = new GameObject(v.Name);
            var body = root.AddComponent<Rigidbody>();
            body.mass = v.Definition.massKg;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var halfW = v.Width / 2f;
            var halfL = v.Length / 2f;
            var cabinLen = v.CabinFrontZ - v.CabinRearZ;
            var cabinZ = (v.CabinFrontZ + v.CabinRearZ) / 2f;

            // Carrocería.
            Visual(PrimitiveType.Cube, "Chasis", root.transform, new Vector3(0f, (0.35f + v.FloorY) / 2f, 0f), new Vector3(v.Width, v.FloorY - 0.35f, v.Length), m.CarBlue);
            var hoodLen = halfL - v.CabinFrontZ;
            Visual(PrimitiveType.Cube, "Capo", root.transform, new Vector3(0f, (v.FloorY + v.HoodTopY) / 2f, v.CabinFrontZ + hoodLen / 2f), new Vector3(v.Width - 0.02f, v.HoodTopY - v.FloorY, hoodLen), m.CarWhite);
            Visual(PrimitiveType.Cube, "Paragolpes_Delantero", root.transform, new Vector3(0f, 0.5f, halfL - 0.02f), new Vector3(v.Width, 0.2f, 0.12f), m.Dark);
            Visual(PrimitiveType.Cube, "Paragolpes_Trasero", root.transform, new Vector3(0f, 0.5f, -halfL + 0.02f), new Vector3(v.Width, 0.2f, 0.12f), m.Dark);
            Visual(PrimitiveType.Cube, "Faro_I", root.transform, new Vector3(-halfW + 0.3f, v.HoodTopY - 0.12f, halfL - 0.005f), new Vector3(0.3f, 0.12f, 0.03f), m.Marking);
            Visual(PrimitiveType.Cube, "Faro_D", root.transform, new Vector3(halfW - 0.3f, v.HoodTopY - 0.12f, halfL - 0.005f), new Vector3(0.3f, 0.12f, 0.03f), m.Marking);

            // Cabina: vidrio por todos lados (desde adentro se ve a través, como una cabina con ventanillas) y techo blanco.
            Visual(PrimitiveType.Cube, "Cabina_Vidrio", root.transform, new Vector3(0f, (v.FloorY + v.RoofY) / 2f, cabinZ), new Vector3(v.Width - 0.24f, v.RoofY - v.FloorY, cabinLen), m.Glass);
            Visual(PrimitiveType.Cube, "Techo", root.transform, new Vector3(0f, v.RoofY + 0.03f, cabinZ), new Vector3(v.Width - 0.2f, 0.06f, cabinLen + 0.1f), m.CarWhite);
            Visual(PrimitiveType.Cube, "Puerta_Conductor", root.transform, new Vector3(-halfW + 0.005f, v.FloorY + 0.32f, v.SeatZ + 0.05f), new Vector3(0.04f, 0.64f, 1.0f), m.CarWhite);
            Visual(PrimitiveType.Cube, "Manija_Conductor", root.transform, new Vector3(-halfW - 0.02f, v.FloorY + 0.5f, v.SeatZ - 0.3f), new Vector3(0.04f, 0.04f, 0.18f), m.Dark);
            Visual(PrimitiveType.Cube, "Puerta_Acompanante", root.transform, new Vector3(halfW - 0.005f, v.FloorY + 0.32f, v.SeatZ + 0.05f), new Vector3(0.04f, 0.64f, 1.0f), m.CarWhite);

            // Interior: asientos, volante, tablero y consola.
            Visual(PrimitiveType.Cube, "Asiento_Conductor_Base", root.transform, new Vector3(v.SeatX, v.FloorY + 0.1f, v.SeatZ), new Vector3(0.5f, 0.2f, 0.5f), m.Dark);
            Visual(PrimitiveType.Cube, "Asiento_Conductor_Respaldo", root.transform, new Vector3(v.SeatX, v.FloorY + 0.55f, v.SeatZ - 0.28f), new Vector3(0.5f, 0.7f, 0.1f), m.Dark);
            Visual(PrimitiveType.Cube, "Asiento_Acompanante_Base", root.transform, new Vector3(-v.SeatX, v.FloorY + 0.1f, v.SeatZ), new Vector3(0.5f, 0.2f, 0.5f), m.Dark);
            Visual(PrimitiveType.Cube, "Asiento_Acompanante_Respaldo", root.transform, new Vector3(-v.SeatX, v.FloorY + 0.55f, v.SeatZ - 0.28f), new Vector3(0.5f, 0.7f, 0.1f), m.Dark);
            if (!v.RearDoors)
            {
                Visual(PrimitiveType.Cube, "Banco_Trasero_Base", root.transform, new Vector3(0f, v.FloorY + 0.1f, v.SeatZ - 0.95f), new Vector3(1.5f, 0.2f, 0.5f), m.Dark);
                Visual(PrimitiveType.Cube, "Banco_Trasero_Respaldo", root.transform, new Vector3(0f, v.FloorY + 0.5f, v.SeatZ - 1.17f), new Vector3(1.5f, 0.6f, 0.1f), m.Dark);
            }
            var wheel = Visual(PrimitiveType.Cylinder, "Volante", root.transform, new Vector3(v.SeatX, v.FloorY + 0.62f, v.SeatZ + 0.45f), new Vector3(0.36f, 0.012f, 0.36f), m.Dark);
            wheel.transform.localRotation = Quaternion.Euler(-65f, 0f, 0f);
            Visual(PrimitiveType.Cube, "Tablero", root.transform, new Vector3(0f, v.FloorY + 0.32f, v.CabinFrontZ - 0.2f), new Vector3(v.Width - 0.3f, 0.18f, 0.45f), m.Dark);
            Visual(PrimitiveType.Cube, "Consola", root.transform, new Vector3(0f, v.FloorY + 0.12f, v.SeatZ + 0.15f), new Vector3(0.22f, 0.24f, 0.7f), m.Dark);

            // Balizas sobre el techo.
            var barZ = cabinZ + 0.1f;
            Visual(PrimitiveType.Cube, "Barra_Balizas", root.transform, new Vector3(0f, v.RoofY + 0.1f, barZ), new Vector3(1.1f, 0.06f, 0.34f), m.Dark);
            var red1 = Visual(PrimitiveType.Cube, "Baliza_Roja_1", root.transform, new Vector3(-0.38f, v.RoofY + 0.17f, barZ), new Vector3(0.24f, 0.1f, 0.26f), m.BeaconOff);
            var red2 = Visual(PrimitiveType.Cube, "Baliza_Roja_2", root.transform, new Vector3(-0.13f, v.RoofY + 0.17f, barZ), new Vector3(0.24f, 0.1f, 0.26f), m.BeaconOff);
            var blue1 = Visual(PrimitiveType.Cube, "Baliza_Azul_1", root.transform, new Vector3(0.13f, v.RoofY + 0.17f, barZ), new Vector3(0.24f, 0.1f, 0.26f), m.BeaconOff);
            var blue2 = Visual(PrimitiveType.Cube, "Baliza_Azul_2", root.transform, new Vector3(0.38f, v.RoofY + 0.17f, barZ), new Vector3(0.24f, 0.1f, 0.26f), m.BeaconOff);

            // Rótulo en los costados.
            Sign(root.transform, "Rotulo_I", v.SideLabel, new Vector3(-halfW - 0.012f, 0.5f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.16f, Color.white, true);
            Sign(root.transform, "Rotulo_D", v.SideLabel, new Vector3(halfW + 0.012f, 0.5f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.16f, Color.white, true);

            // Baúl (patrullero) o puertas traseras (camioneta), con lo que lleva a la vista.
            var parts = new List<VehicleStorage.Part>();
            if (v.RearDoors) BuildVanRear(root.transform, v, m, parts);
            else BuildPatrolTrunk(root.transform, v, m, parts);

            // Colisiones del cuerpo.
            AddBox(root, "Colision_Carroceria", new Vector3(0f, (0.35f + v.HoodTopY) / 2f, 0f), new Vector3(v.Width, v.HoodTopY - 0.35f, v.Length));
            AddBox(root, "Colision_Cabina", new Vector3(0f, (v.HoodTopY + v.RoofY) / 2f + 0.03f, cabinZ), new Vector3(v.Width - 0.2f, v.RoofY - v.HoodTopY + 0.06f, cabinLen));

            // Ruedas: collider + malla (la malla la mueve el controlador).
            var frontColliders = new[] { Wheel(root.transform, "Rueda_DI", new Vector3(-v.WheelX, 0f, v.FrontZ), v), Wheel(root.transform, "Rueda_DD", new Vector3(v.WheelX, 0f, v.FrontZ), v) };
            var rearColliders = new[] { Wheel(root.transform, "Rueda_TI", new Vector3(-v.WheelX, 0f, v.RearZ), v), Wheel(root.transform, "Rueda_TD", new Vector3(v.WheelX, 0f, v.RearZ), v) };
            var visuals = new List<Transform>();
            foreach (var collider in new[] { frontColliders[0], frontColliders[1], rearColliders[0], rearColliders[1] })
            {
                var pivot = new GameObject($"{collider.name}_Malla").transform;
                pivot.SetParent(root.transform, false);
                pivot.position = collider.transform.position;
                var tire = Visual(PrimitiveType.Cylinder, "Llanta", pivot, Vector3.zero, new Vector3(v.WheelRadius * 2f, 0.11f, v.WheelRadius * 2f), m.Tire);
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Visual(PrimitiveType.Cylinder, "Tapacubos", pivot, new Vector3(Mathf.Sign(collider.transform.localPosition.x) * 0.06f, 0f, 0f), new Vector3(v.WheelRadius * 1.1f, 0.02f, v.WheelRadius * 1.1f), m.Steel).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                visuals.Add(pivot);
            }

            // Asiento, salida, zonas de interacción y componentes.
            var seatPoint = new GameObject("Asiento_Conductor").transform;
            seatPoint.SetParent(root.transform, false);
            seatPoint.localPosition = new Vector3(v.SeatX, v.FloorY, v.SeatZ);
            var exitPoint = new GameObject("Salida_Conductor").transform;
            exitPoint.SetParent(root.transform, false);
            exitPoint.localPosition = new Vector3(-halfW - 0.6f, 0f, v.SeatZ);
            exitPoint.localRotation = Quaternion.Euler(0f, 90f, 0f); // mira hacia el vehículo

            var effects = root.AddComponent<VehicleEffects>();
            var effectsObject = new SerializedObject(effects);
            SetRenderers(effectsObject.FindProperty("redLights"), red1, red2);
            SetRenderers(effectsObject.FindProperty("blueLights"), blue1, blue2);
            effectsObject.FindProperty("lightOff").objectReferenceValue = m.BeaconOff;
            effectsObject.FindProperty("redOn").objectReferenceValue = m.BeaconRed;
            effectsObject.FindProperty("blueOn").objectReferenceValue = m.BeaconBlue;
            effectsObject.ApplyModifiedPropertiesWithoutUndo();

            var controller = root.AddComponent<VehicleController>();
            var controllerObject = new SerializedObject(controller);
            controllerObject.FindProperty("definition").objectReferenceValue = v.Definition;
            SetWheels(controllerObject.FindProperty("frontWheels"), frontColliders);
            SetWheels(controllerObject.FindProperty("rearWheels"), rearColliders);
            var visualList = controllerObject.FindProperty("wheelVisuals");
            visualList.arraySize = visuals.Count;
            for (var i = 0; i < visuals.Count; i++) visualList.GetArrayElementAtIndex(i).objectReferenceValue = visuals[i];
            controllerObject.ApplyModifiedPropertiesWithoutUndo();

            var cameras = root.AddComponent<VehicleCameras>();
            var camerasObject = new SerializedObject(cameras);
            camerasObject.FindProperty("dashcamPosition").vector3Value = v.DashcamPosition;
            camerasObject.FindProperty("hoodPosition").vector3Value = v.HoodCamPosition;
            camerasObject.FindProperty("lookHeight").floatValue = v.RearDoors ? 1.7f : 1.4f;
            camerasObject.ApplyModifiedPropertiesWithoutUndo();

            var seat = root.AddComponent<VehicleSeat>();
            var seatObject = new SerializedObject(seat);
            seatObject.FindProperty("vehicle").objectReferenceValue = controller;
            seatObject.FindProperty("cameras").objectReferenceValue = cameras;
            seatObject.FindProperty("driverSeat").objectReferenceValue = seatPoint;
            seatObject.FindProperty("exitPoint").objectReferenceValue = exitPoint;
            seatObject.ApplyModifiedPropertiesWithoutUndo();

            var doorZone = new GameObject("Zona_Puerta_Conductor");
            doorZone.transform.SetParent(root.transform, false);
            doorZone.transform.localPosition = new Vector3(-halfW, v.FloorY + 0.3f, v.SeatZ + 0.05f);
            var doorBox = doorZone.AddComponent<BoxCollider>();
            doorBox.size = new Vector3(0.14f, 1.1f, 1.3f);
            var door = doorZone.AddComponent<VehicleDoor>();
            var doorObject = new SerializedObject(door);
            doorObject.FindProperty("seat").objectReferenceValue = seat;
            doorObject.ApplyModifiedPropertiesWithoutUndo();

            var storageZone = new GameObject(v.RearDoors ? "Zona_Puertas_Traseras" : "Zona_Baul");
            storageZone.transform.SetParent(root.transform, false);
            storageZone.transform.localPosition = new Vector3(0f, v.RearDoors ? 1.25f : 0.95f, -halfL);
            var storageBox = storageZone.AddComponent<BoxCollider>();
            storageBox.size = v.RearDoors ? new Vector3(v.Width - 0.3f, 1.5f, 0.14f) : new Vector3(1.3f, 1.0f, 0.14f);
            var storage = storageZone.AddComponent<VehicleStorage>();
            var storageObject = new SerializedObject(storage);
            storageObject.FindProperty("vehicle").objectReferenceValue = controller;
            storageObject.FindProperty("label").stringValue = v.RearDoors ? "las puertas traseras" : "el baúl";
            var partList = storageObject.FindProperty("parts");
            partList.arraySize = parts.Count;
            for (var i = 0; i < parts.Count; i++)
            {
                var element = partList.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("hinge").objectReferenceValue = parts[i].hinge;
                element.FindPropertyRelative("axis").vector3Value = parts[i].axis;
                element.FindPropertyRelative("openDegrees").floatValue = parts[i].openDegrees;
            }
            storageObject.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddBox(GameObject root, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static WheelCollider Wheel(Transform parent, string name, Vector3 position, VehicleSpec v)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var def = v.Definition;
            go.transform.localPosition = new Vector3(position.x, v.WheelRadius + def.suspensionDistance * 0.5f, position.z);
            var wheel = go.AddComponent<WheelCollider>();
            wheel.radius = v.WheelRadius;
            wheel.mass = 25f;
            wheel.wheelDampingRate = 0.3f;
            wheel.suspensionDistance = def.suspensionDistance;
            wheel.suspensionSpring = new JointSpring { spring = def.suspensionSpring, damper = def.suspensionDamper, targetPosition = 0.5f };
            return wheel;
        }

        private static void SetWheels(SerializedProperty list, WheelCollider[] wheels)
        {
            list.arraySize = wheels.Length;
            for (var i = 0; i < wheels.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = wheels[i];
        }

        private static void SetRenderers(SerializedProperty list, params GameObject[] objects)
        {
            list.arraySize = objects.Length;
            for (var i = 0; i < objects.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = objects[i].GetComponent<Renderer>();
        }

        /// <summary>Baúl de patrullero: bandeja abierta arriba con una tapa que gira sobre su borde delantero, y el equipo adentro.</summary>
        private static void BuildPatrolTrunk(Transform root, VehicleSpec v, Materials m, List<VehicleStorage.Part> parts)
        {
            var back = -v.Length / 2f;
            var length = v.CabinRearZ - back; // largo de la bandeja
            var midZ = back + length / 2f;
            var floorTop = v.FloorY;
            var wallHeight = v.HoodTopY - v.FloorY;

            Visual(PrimitiveType.Cube, "Baul_Pared_Trasera", root, new Vector3(0f, floorTop + wallHeight / 2f, back + 0.03f), new Vector3(v.Width, wallHeight, 0.06f), m.CarWhite);
            Visual(PrimitiveType.Cube, "Baul_Pared_I", root, new Vector3(-v.Width / 2f + 0.03f, floorTop + wallHeight / 2f, midZ), new Vector3(0.06f, wallHeight, length), m.CarWhite);
            Visual(PrimitiveType.Cube, "Baul_Pared_D", root, new Vector3(v.Width / 2f - 0.03f, floorTop + wallHeight / 2f, midZ), new Vector3(0.06f, wallHeight, length), m.CarWhite);
            Visual(PrimitiveType.Cube, "Baul_Fondo", root, new Vector3(0f, floorTop + 0.01f, midZ), new Vector3(v.Width - 0.1f, 0.02f, length - 0.1f), m.Dark);

            // Lo que lleva (mismos ítems que la definición, en bloques).
            var items = new GameObject("Baul_Contenido").transform;
            items.SetParent(root, false);
            var y = floorTop + 0.02f;
            Visual(PrimitiveType.Cube, "Botiquin", items, new Vector3(-0.55f, y + 0.09f, midZ + 0.3f), new Vector3(0.34f, 0.18f, 0.22f), m.CarWhite);
            Visual(PrimitiveType.Cube, "Botiquin_Cruz", items, new Vector3(-0.55f, y + 0.185f, midZ + 0.3f), new Vector3(0.12f, 0.01f, 0.04f), m.Red);
            Visual(PrimitiveType.Cube, "Chalecos", items, new Vector3(-0.1f, y + 0.07f, midZ + 0.32f), new Vector3(0.4f, 0.14f, 0.3f), m.Uniform);
            Visual(PrimitiveType.Cube, "Escudo", items, new Vector3(0.45f, y + 0.02f, midZ + 0.05f), new Vector3(0.55f, 0.03f, 0.4f), m.Glass);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Poste_1", items, new Vector3(-0.7f, y + 0.18f, midZ - 0.25f), new Vector3(0.04f, 0.36f, 0.04f), m.Steel);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Poste_2", items, new Vector3(-0.2f, y + 0.18f, midZ - 0.25f), new Vector3(0.04f, 0.36f, 0.04f), m.Steel);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Riel", items, new Vector3(-0.45f, y + 0.34f, midZ - 0.25f), new Vector3(0.54f, 0.04f, 0.04f), m.Steel);
            Visual(PrimitiveType.Cylinder, "Linterna_1", items, new Vector3(0.2f, y + 0.03f, midZ + 0.3f), new Vector3(0.05f, 0.14f, 0.05f), m.Dark).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Visual(PrimitiveType.Cylinder, "Linterna_2", items, new Vector3(0.2f, y + 0.03f, midZ + 0.4f), new Vector3(0.05f, 0.14f, 0.05f), m.Dark).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Visual(PrimitiveType.Cube, "Esposas", items, new Vector3(0.62f, y + 0.02f, midZ + 0.3f), new Vector3(0.22f, 0.03f, 0.12f), m.Steel);
            for (var i = 0; i < 3; i++)
                Visual(PrimitiveType.Cylinder, $"Cono_{i + 1}", items, new Vector3(-0.1f + i * 0.2f, y + 0.12f, midZ - 0.35f), new Vector3(0.14f, 0.12f, 0.14f), m.Orange);
            Visual(PrimitiveType.Cylinder, "Extintor", items, new Vector3(0.7f, y + 0.18f, midZ - 0.3f), new Vector3(0.14f, 0.18f, 0.14f), m.Red);
            Visual(PrimitiveType.Cube, "Tableta", items, new Vector3(0.1f, y + 0.015f, midZ + 0.02f), new Vector3(0.3f, 0.02f, 0.2f), m.Screen);

            // Tapa: gira sobre su borde delantero (junto a la luneta) y sube.
            var hinge = new GameObject("Baul_Bisagra").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(0f, v.HoodTopY + 0.02f, v.CabinRearZ);
            Visual(PrimitiveType.Cube, "Baul_Tapa", hinge, new Vector3(0f, 0.0f, -length / 2f), new Vector3(v.Width - 0.02f, 0.05f, length), m.CarWhite);
            parts.Add(new VehicleStorage.Part { hinge = hinge, axis = Vector3.right, openDegrees = 75f });
        }

        /// <summary>Camioneta: caja de carga con soportes y equipo, y dos puertas traseras que se abren hacia los costados.</summary>
        private static void BuildVanRear(Transform root, VehicleSpec v, Materials m, List<VehicleStorage.Part> parts)
        {
            var back = -v.Length / 2f;
            var floor = v.FloorY;

            var items = new GameObject("Carga_Contenido").transform;
            items.SetParent(root, false);
            var z = back + 0.6f;
            Visual(PrimitiveType.Cube, "Estante_I", items, new Vector3(-0.8f, floor + 0.55f, z + 0.3f), new Vector3(0.3f, 0.04f, 1.1f), m.Steel);
            Visual(PrimitiveType.Cube, "Estante_D", items, new Vector3(0.8f, floor + 0.55f, z + 0.3f), new Vector3(0.3f, 0.04f, 1.1f), m.Steel);
            Visual(PrimitiveType.Cube, "Botiquines", items, new Vector3(-0.8f, floor + 0.65f, z + 0.1f), new Vector3(0.3f, 0.18f, 0.4f), m.CarWhite);
            Visual(PrimitiveType.Cube, "Chalecos", items, new Vector3(-0.8f, floor + 0.07f, z + 0.3f), new Vector3(0.4f, 0.14f, 0.7f), m.Uniform);
            Visual(PrimitiveType.Cube, "Escudos", items, new Vector3(0.78f, floor + 0.4f, z + 0.55f), new Vector3(0.06f, 0.75f, 0.5f), m.Glass);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Poste_1", items, new Vector3(0.82f, floor + 0.9f, z - 0.1f), new Vector3(0.04f, 0.5f, 0.04f), m.Steel);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Poste_2", items, new Vector3(0.82f, floor + 0.9f, z + 0.3f), new Vector3(0.04f, 0.5f, 0.04f), m.Steel);
            Visual(PrimitiveType.Cube, "Soporte_Arma_Riel", items, new Vector3(0.82f, floor + 1.12f, z + 0.1f), new Vector3(0.04f, 0.04f, 0.5f), m.Steel);
            Visual(PrimitiveType.Cube, "Camilla", items, new Vector3(0f, floor + 0.05f, z + 0.5f), new Vector3(0.5f, 0.08f, 1.5f), m.Orange);
            for (var i = 0; i < 4; i++)
                Visual(PrimitiveType.Cylinder, $"Cono_{i + 1}", items, new Vector3(-0.3f + i * 0.2f, floor + 0.12f, z - 0.05f), new Vector3(0.14f, 0.12f, 0.14f), m.Orange);
            Visual(PrimitiveType.Cylinder, "Extintor", items, new Vector3(0.7f, floor + 0.2f, z + 1.0f), new Vector3(0.14f, 0.2f, 0.14f), m.Red);
            Visual(PrimitiveType.Cube, "Tableta", items, new Vector3(0f, floor + 0.12f, z + 1.3f), new Vector3(0.3f, 0.02f, 0.2f), m.Screen);

            // Dos puertas: bisagras en los bordes de atrás, a cada lado.
            var halfW = v.Width / 2f;
            var doorHeight = v.RoofY - v.FloorY - 0.08f;
            var doorWidth = halfW - 0.015f;
            var left = new GameObject("Puerta_Trasera_I_Bisagra").transform;
            left.SetParent(root, false);
            left.localPosition = new Vector3(-halfW + 0.02f, v.FloorY + doorHeight / 2f, back);
            Visual(PrimitiveType.Cube, "Puerta_Trasera_I", left, new Vector3(doorWidth / 2f, 0f, 0f), new Vector3(doorWidth, doorHeight, 0.05f), m.CarWhite);
            var right = new GameObject("Puerta_Trasera_D_Bisagra").transform;
            right.SetParent(root, false);
            right.localPosition = new Vector3(halfW - 0.02f, v.FloorY + doorHeight / 2f, back);
            Visual(PrimitiveType.Cube, "Puerta_Trasera_D", right, new Vector3(-doorWidth / 2f, 0f, 0f), new Vector3(doorWidth, doorHeight, 0.05f), m.CarWhite);
            parts.Add(new VehicleStorage.Part { hinge = left, axis = Vector3.up, openDegrees = 105f });
            parts.Add(new VehicleStorage.Part { hinge = right, axis = Vector3.up, openDegrees = -105f });
        }
    }
}
