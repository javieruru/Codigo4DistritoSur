using System.IO;
using Codigo4.Core;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.Vehicles;
using Codigo4.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.Editor
{
    /// <summary>
    /// Arma lo mínimo para jugar: materiales, el prefab del jugador (cuerpo provisorio, dos cámaras de Cinemachine)
    /// y la escena «Comisaria» con una recepción en bloques simples. Es una maqueta de prueba, NO la comisaría final.
    /// Solo crea lo que falta, para no ensuciar el control de versiones; «Regenerar» lo reescribe todo.
    /// </summary>
    public static partial class ComisariaBuilder
    {
        public const string ScenePath = "Assets/Scenes/Comisaria.unity";
        public const string PlayerPrefabPath = "Assets/Prefabs/Jugador.prefab";
        private const string MaterialsFolder = "Assets/Materials";

        [MenuItem("Código 4/Generar comisaría y jugador (si faltan)")]
        public static void EnsureAll() => Build(force: false);

        [MenuItem("Código 4/Regenerar comisaría y jugador (pisa los archivos)")]
        public static void Regenerate() => Build(force: true);

        private static void Build(bool force)
        {
            Directory.CreateDirectory(MaterialsFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(PlayerPrefabPath)!);

            var materials = new Materials
            {
                Floor = Mat("Suelo", new Color(0.46f, 0.48f, 0.52f), 0.25f, force),
                Wall = Mat("Pared", new Color(0.80f, 0.82f, 0.85f), 0.05f, force),
                Counter = Mat("Mostrador", new Color(0.30f, 0.20f, 0.12f), 0.3f, force),
                Accent = Mat("Acento", new Color(0.98f, 0.76f, 0.18f), 0.2f, force),
                Uniform = Mat("Uniforme", new Color(0.09f, 0.15f, 0.30f), 0.1f, force),
                Dark = Mat("Oscuro", new Color(0.04f, 0.04f, 0.05f), 0.4f, force),
                Tile = Mat("Baldosa", new Color(0.55f, 0.62f, 0.68f), 0.35f, force),
                Locker = Mat("Casillero", new Color(0.30f, 0.40f, 0.52f), 0.45f, force),
                Vest = Mat("Chaleco", new Color(0.07f, 0.09f, 0.13f), 0.15f, force),
                Skin = Mat("Piel", new Color(0.80f, 0.62f, 0.50f), 0.1f, force),
                LedRec = Mat("LedRec", new Color(0.35f, 0.02f, 0.02f), 0.2f, force, new Color(4.0f, 0.12f, 0.12f)),
                LedStandby = Mat("LedEspera", new Color(0.10f, 0.10f, 0.12f), 0.2f, force),
                LedGreen = Mat("LedVerde", new Color(0.02f, 0.25f, 0.06f), 0.2f, force, new Color(0.15f, 2.4f, 0.4f)),
                Asphalt = Mat("Asfalto", new Color(0.12f, 0.12f, 0.14f), 0.15f, force),
                Marking = Mat("Marca", new Color(0.90f, 0.90f, 0.84f), 0.1f, force),
                Ground = Mat("Terreno", new Color(0.22f, 0.26f, 0.20f), 0.05f, force),
                Glass = Mat("Vidrio", new Color(0.10f, 0.16f, 0.22f), 0.9f, force),
                CarWhite = Mat("PinturaBlanca", new Color(0.92f, 0.93f, 0.95f), 0.6f, force),
                CarBlue = Mat("PinturaAzul", new Color(0.06f, 0.14f, 0.34f), 0.6f, force),
                Steel = Mat("Metal", new Color(0.45f, 0.47f, 0.50f), 0.5f, force),
                Tire = Mat("Cubierta", new Color(0.03f, 0.03f, 0.035f), 0.1f, force),
                BuildingA = Mat("EdificioA", new Color(0.55f, 0.50f, 0.44f), 0.05f, force),
                BuildingB = Mat("EdificioB", new Color(0.36f, 0.42f, 0.50f), 0.05f, force),
                BeaconOff = Mat("BalizaApagada", new Color(0.15f, 0.15f, 0.18f), 0.6f, force),
                BeaconRed = Mat("BalizaRoja", new Color(0.40f, 0.02f, 0.02f), 0.4f, force, new Color(6.0f, 0.2f, 0.2f)),
                BeaconBlue = Mat("BalizaAzul", new Color(0.02f, 0.05f, 0.40f), 0.4f, force, new Color(0.2f, 0.5f, 6.0f)),
                Screen = Mat("PantallaTableta", new Color(0.04f, 0.10f, 0.20f), 0.6f, force, new Color(0.3f, 1.2f, 2.4f)),
                Orange = Mat("Naranja", new Color(0.95f, 0.40f, 0.05f), 0.2f, force),
                Red = Mat("Rojo", new Color(0.75f, 0.08f, 0.08f), 0.3f, force),
                Lamp = Mat("LuzFarol", new Color(0.95f, 0.85f, 0.6f), 0.2f, force, new Color(3.0f, 2.4f, 1.4f)),
                Shelf = Mat("Gondola", new Color(0.62f, 0.64f, 0.68f), 0.3f, force),
                Cardboard = Mat("Carton", new Color(0.55f, 0.40f, 0.24f), 0.05f, force),
                ColdWall = Mat("ParedFrio", new Color(0.72f, 0.82f, 0.88f), 0.4f, force),
                ShirtWhite = Mat("CamisaBlanca", new Color(0.86f, 0.86f, 0.88f), 0.1f, force),
                Apron = Mat("Delantal", new Color(0.78f, 0.12f, 0.14f), 0.1f, force),
                ShirtBlue = Mat("CamisaCeleste", new Color(0.30f, 0.52f, 0.78f), 0.1f, force),
                ClothDark = Mat("RopaOscura", new Color(0.10f, 0.10f, 0.12f), 0.1f, force),
                Route = UnlitMat("RutaGps", new Color(0.15f, 0.85f, 1.0f, 0.6f), force, transparent: true),
                BeaconGlow = UnlitMat("BalizaGps", new Color(0.15f, 0.85f, 1.0f, 0.28f), force, transparent: true),
                Rain = UnlitMat("Lluvia", new Color(0.78f, 0.86f, 0.98f, 0.55f), force, transparent: true, particles: true),
                Tracer = UnlitMat("Trazador", new Color(1.0f, 0.86f, 0.4f, 0.9f), force, transparent: true),
            };
            var data = BuildData(force);

            if (force || !File.Exists(PlayerPrefabPath)) BuildPlayerPrefab(materials);
            if (force || !File.Exists(ScenePath)) BuildScene(materials, data);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private sealed class Materials
        {
            public Material Floor, Wall, Counter, Accent, Uniform, Dark, Tile, Locker, Vest, Skin, LedRec, LedStandby, LedGreen;
            public Material Asphalt, Marking, Ground, Glass, CarWhite, CarBlue, Steel, Tire, BuildingA, BuildingB;
            public Material BeaconOff, BeaconRed, BeaconBlue, Screen, Orange, Red;
            public Material Lamp, Shelf, Cardboard, ColdWall, ShirtWhite, Apron, ShirtBlue, ClothDark;
            public Material Route, BeaconGlow, Rain, Tracer;
        }

        internal static Material Mat(string name, Color color, float smoothness, bool force, Color? emission = null)
        {
            var path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && !force) return existing;

            var material = existing != null ? existing : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (existing == null) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Material sin iluminación (líneas, baliza, lluvia). Con <paramref name="transparent"/> mezcla con lo de atrás.</summary>
        internal static Material UnlitMat(string name, Color color, bool force, bool transparent, bool particles = false)
        {
            var path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && !force) return existing;

            var shader = Shader.Find(particles ? "Universal Render Pipeline/Particles/Unlit" : "Universal Render Pipeline/Unlit");
            var material = existing != null ? existing : new Material(shader);
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (existing == null) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        // ── Jugador ──

        private static void BuildPlayerPrefab(Materials m)
        {
            var root = new GameObject("Jugador") { tag = "Player" };

            var body = root.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.stepOffset = 0.3f;
            body.skinWidth = 0.03f;

            var head = new GameObject("Cabeza").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0f, 1.62f, 0f);

            // Cuerpo provisorio: cápsula + visor oscuro para que se note hacia dónde mira.
            var capsule = Visual(PrimitiveType.Capsule, "Cuerpo", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.9f, 0.6f), m.Uniform);
            var visor = Visual(PrimitiveType.Cube, "Visor", root.transform, new Vector3(0f, 1.62f, 0.27f), new Vector3(0.34f, 0.12f, 0.12f), m.Dark);

            var first = NewVirtualCamera("Vista_PrimeraPersona", head, 75f, 0.05f);
            first.transform.localPosition = new Vector3(0f, 0f, 0.1f);

            var third = NewVirtualCamera("Vista_TerceraPersona", root.transform, 65f, 0.1f);
            third.Follow = head;
            var follow = third.gameObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.ShoulderOffset = new Vector3(0.55f, -0.15f, 0f);
            follow.VerticalArmLength = 0.4f;
            follow.CameraSide = 1f;
            follow.CameraDistance = 3f;
            follow.Damping = new Vector3(0.08f, 0.2f, 0.25f);
            follow.AvoidObstacles = new CinemachineThirdPersonFollow.ObstacleSettings
            {
                Enabled = true,
                CollisionFilter = 1, // capa Default: paredes y mobiliario
                IgnoreTag = "Player", // el propio cuerpo no cuenta como obstáculo
                CameraRadius = 0.25f,
                DampingIntoCollision = 0f,
                DampingFromCollision = 0.4f,
            };

            // Pecho: de acá cuelga la bodycam. Gira con el cuerpo y cabecea poco y suave (imagen estabilizada).
            var chest = new GameObject("Pecho").transform;
            chest.SetParent(root.transform, false);
            chest.localPosition = new Vector3(0f, 1.3f, 0f);

            // Chaleco y bodycam: invisibles hasta que el agente los toma. Provisorios (bloques).
            var vest = Visual(PrimitiveType.Cylinder, "Chaleco", root.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.64f, 0.27f, 0.64f), m.Vest);
            vest.SetActive(false);
            var bodycam = new GameObject("Bodycam_Equipo").transform;
            bodycam.SetParent(chest, false);
            bodycam.localPosition = new Vector3(0f, 0.07f, 0.33f);
            var bodycamBody = Visual(PrimitiveType.Cube, "Bodycam_Cuerpo", bodycam, Vector3.zero, new Vector3(0.09f, 0.06f, 0.035f), m.Dark);
            var recLed = Visual(PrimitiveType.Cube, "Bodycam_REC", bodycam, new Vector3(0.03f, 0.038f, 0.012f), new Vector3(0.014f, 0.014f, 0.012f), m.LedStandby);
            bodycam.gameObject.SetActive(false);

            // Brazos provisorios: se ven en primera persona al mirar hacia abajo y en la bodycam (donde se piden brazos visibles).
            Visual(PrimitiveType.Cube, "Brazo_I", chest, new Vector3(-0.27f, -0.18f, 0.5f), new Vector3(0.09f, 0.09f, 0.55f), m.Uniform).transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            Visual(PrimitiveType.Cube, "Brazo_D", chest, new Vector3(0.27f, -0.18f, 0.5f), new Vector3(0.09f, 0.09f, 0.55f), m.Uniform).transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            Visual(PrimitiveType.Cube, "Mano_I", chest, new Vector3(-0.27f, -0.27f, 0.78f), new Vector3(0.1f, 0.1f, 0.12f), m.Skin);
            Visual(PrimitiveType.Cube, "Mano_D", chest, new Vector3(0.27f, -0.27f, 0.78f), new Vector3(0.1f, 0.1f, 0.12f), m.Skin);

            // Bodycam: cámara física a la altura del pecho, gran angular moderado (88° vertical ≈ 121° horizontal en 16:9).
            var bodycamView = NewVirtualCamera("Vista_Bodycam", chest, 88f, 0.05f);
            bodycamView.transform.localPosition = new Vector3(0f, 0.07f, 0.36f);

            var controller = root.AddComponent<PlayerController>();
            var rig = root.AddComponent<PlayerCameraRig>();
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var beeper = root.AddComponent<BodycamBeeper>();
            var gear = root.AddComponent<AgentGear>();
            var sensor = root.AddComponent<InteractionSensor>();
            root.AddComponent<PlayerVitals>();
            var combat = root.AddComponent<AgentCombat>();

            // Lo que lleva en la mano: la pistola y la pistola de electrochoque (se muestra la que tiene equipada).
            var pistol = new GameObject("Pistola").transform;
            pistol.SetParent(chest, false);
            pistol.localPosition = new Vector3(0.2f, -0.2f, 0.72f);
            Piece(pistol, "Corredera", new Vector3(0f, 0.03f, 0.06f), new Vector3(0.04f, 0.05f, 0.2f), m.Dark);
            Piece(pistol, "Empuñadura", new Vector3(0f, -0.05f, -0.01f), new Vector3(0.04f, 0.11f, 0.05f), m.Dark).transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            pistol.gameObject.SetActive(false);
            var stun = new GameObject("Electrochoque").transform;
            stun.SetParent(chest, false);
            stun.localPosition = new Vector3(0.2f, -0.2f, 0.72f);
            Piece(stun, "Cuerpo", new Vector3(0f, 0.01f, 0.05f), new Vector3(0.05f, 0.07f, 0.16f), m.Orange);
            Piece(stun, "Puntas", new Vector3(0f, 0.03f, 0.16f), new Vector3(0.04f, 0.02f, 0.05f), m.Steel);
            Piece(stun, "Empuñadura", new Vector3(0f, -0.06f, -0.01f), new Vector3(0.04f, 0.1f, 0.05f), m.Dark).transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            stun.gameObject.SetActive(false);
            foreach (var collider in new[] { pistol, stun })
                foreach (var c in collider.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var combatObject = new SerializedObject(combat);
            combatObject.FindProperty("pistolVisual").objectReferenceValue = pistol.gameObject;
            combatObject.FindProperty("stunGunVisual").objectReferenceValue = stun.gameObject;
            combatObject.FindProperty("tracerMaterial").objectReferenceValue = m.Tracer;
            combatObject.ApplyModifiedPropertiesWithoutUndo();

            var rigObject = new SerializedObject(rig);
            rigObject.FindProperty("firstPersonCamera").objectReferenceValue = first;
            rigObject.FindProperty("thirdPersonCamera").objectReferenceValue = third;
            rigObject.FindProperty("bodycamCamera").objectReferenceValue = bodycamView;
            rigObject.FindProperty("chest").objectReferenceValue = chest;
            var bodyParts = new[] { capsule, visor, vest, bodycamBody, recLed };
            var renderers = rigObject.FindProperty("bodyRenderers");
            renderers.arraySize = bodyParts.Length;
            for (var i = 0; i < bodyParts.Length; i++)
                renderers.GetArrayElementAtIndex(i).objectReferenceValue = bodyParts[i].GetComponent<Renderer>();
            rigObject.ApplyModifiedPropertiesWithoutUndo();

            var controllerObject = new SerializedObject(controller);
            controllerObject.FindProperty("head").objectReferenceValue = head;
            controllerObject.FindProperty("cameraRig").objectReferenceValue = rig;
            controllerObject.ApplyModifiedPropertiesWithoutUndo();

            var gearObject = new SerializedObject(gear);
            gearObject.FindProperty("vestVisual").objectReferenceValue = vest;
            gearObject.FindProperty("bodycamVisual").objectReferenceValue = bodycam.gameObject;
            gearObject.FindProperty("recLed").objectReferenceValue = recLed.GetComponent<Renderer>();
            gearObject.FindProperty("ledRecording").objectReferenceValue = m.LedRec;
            gearObject.FindProperty("ledStandby").objectReferenceValue = m.LedStandby;
            gearObject.FindProperty("beeper").objectReferenceValue = beeper;
            gearObject.ApplyModifiedPropertiesWithoutUndo();

            var sensorObject = new SerializedObject(sensor);
            sensorObject.FindProperty("origin").objectReferenceValue = head;
            sensorObject.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
        }

        private static CinemachineCamera NewVirtualCamera(string name, Transform parent, float fieldOfView, float nearClip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<CinemachineCamera>();
            var lens = cam.Lens;
            lens.FieldOfView = fieldOfView;
            lens.NearClipPlane = nearClip;
            lens.FarClipPlane = 300f;
            cam.Lens = lens;
            cam.Priority.Enabled = true;
            cam.Priority.Value = 0;
            return cam;
        }

        private static GameObject Visual(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // el que choca es el CharacterController
            return go;
        }

        // ── Escena ──

        private static void BuildScene(Materials m, GameData data)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.38f, 0.46f); // noche de lluvia: se ve, pero apagado
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.fogColor = new Color(0.10f, 0.12f, 0.17f);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            cameraObject.AddComponent<AudioListener>();
            var brain = cameraObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.25f);

            var sun = new GameObject("Luz").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.55f;
            sun.color = new Color(0.70f, 0.78f, 1.0f); // luz de luna entre las nubes
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

            BuildReception(m);
            BuildArmory(m, data);
            BuildGarage(m);
            BuildNeighborhood(m);
            BuildVehicles(m, data);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            player.name = "Jugador";
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -4.5f), Quaternion.identity);
            BuildPatrolSystems(m, player);
            BuildStationLights();

            var host = new GameObject("Turno").AddComponent<TurnSceneHost>();
            var hostObject = new SerializedObject(host);
            hostObject.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
            hostObject.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Recepción de 16 × 12 m con una puerta al este que da a un pasillo corto. Solo bloques: sirve para probar cámaras y colisiones.</summary>
        private static void BuildReception(Materials m)
        {
            var root = new GameObject("Comisaria_Recepcion").transform;

            Block(root, "Suelo", new Vector3(0f, -0.1f, 0f), new Vector3(16f, 0.2f, 12f), m.Floor);
            Block(root, "Suelo_Pasillo", new Vector3(11.5f, -0.1f, 0f), new Vector3(7.0f, 0.2f, 2.5f), m.Floor);

            const float h = 3.2f;
            Block(root, "Pared_Norte", new Vector3(0f, h / 2, 6.15f), new Vector3(16.6f, h, 0.3f), m.Wall);
            Block(root, "Pared_Sur", new Vector3(0f, h / 2, -6.15f), new Vector3(16.6f, h, 0.3f), m.Wall);
            Block(root, "Pared_Oeste", new Vector3(-8.15f, h / 2, 0f), new Vector3(0.3f, h, 12.6f), m.Wall);
            Block(root, "Pared_Este_Norte", new Vector3(8.15f, h / 2, 3.55f), new Vector3(0.3f, h, 4.9f), m.Wall);
            Block(root, "Pared_Este_Sur", new Vector3(8.15f, h / 2, -3.55f), new Vector3(0.3f, h, 4.9f), m.Wall);
            Block(root, "Dintel_Puerta", new Vector3(8.15f, 2.8f, 0f), new Vector3(0.3f, 0.8f, 2.2f), m.Wall);

            // Pared norte del pasillo, con un hueco de 1,6 m (x de 10,2 a 11,8) que es la puerta del vestuario.
            Block(root, "Pasillo_Pared_Norte_A", new Vector3(9.125f, h / 2, 1.4f), new Vector3(2.15f, h, 0.3f), m.Wall);
            Block(root, "Pasillo_Pared_Norte_B", new Vector3(13.35f, h / 2, 1.4f), new Vector3(3.1f, h, 0.3f), m.Wall);
            Block(root, "Dintel_Vestuario", new Vector3(11.0f, 2.8f, 1.4f), new Vector3(1.6f, 0.8f, 0.3f), m.Wall);
            // Pared sur del pasillo, con el hueco de la armería (x de 10,2 a 11,8). El pasillo sigue hasta la puerta del garaje.
            Block(root, "Pasillo_Pared_Sur_A", new Vector3(9.125f, h / 2, -1.4f), new Vector3(2.15f, h, 0.3f), m.Wall);
            Block(root, "Pasillo_Pared_Sur_B", new Vector3(13.35f, h / 2, -1.4f), new Vector3(3.1f, h, 0.3f), m.Wall);
            Block(root, "Dintel_Armeria", new Vector3(11.0f, 2.8f, -1.4f), new Vector3(1.6f, 0.8f, 0.3f), m.Wall);

            BuildLockerRoom(m);

            // Carteles para orientarse.
            Sign(root, "Cartel_Comisaria", "COMISARÍA · DISTRITO SUR", new Vector3(0f, 2.2f, 5.88f), Quaternion.identity, 0.34f, Color.black);
            Sign(root, "Cartel_Vestuario_Recepcion", "VESTUARIO  >>", new Vector3(7.96f, 2.8f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.26f, Color.black);
            Sign(root, "Cartel_Vestuario_Pasillo", "VESTUARIO", new Vector3(11.0f, 2.8f, 1.24f), Quaternion.identity, 0.26f, Color.black);
            Sign(root, "Cartel_Armeria_Pasillo", "ARMERÍA", new Vector3(11.0f, 2.8f, -1.24f), Quaternion.Euler(0f, 180f, 0f), 0.26f, Color.black);
            Sign(root, "Cartel_Garaje_Pasillo", "GARAJE  >>", new Vector3(14.7f, 2.9f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.26f, Color.black);

            Block(root, "Mostrador", new Vector3(0f, 0.55f, 3.0f), new Vector3(5f, 1.1f, 0.8f), m.Counter);
            Block(root, "Escritorio", new Vector3(-3.2f, 0.375f, 4.7f), new Vector3(2f, 0.75f, 0.9f), m.Counter);
            Block(root, "Banco", new Vector3(-5.5f, 0.225f, -5.3f), new Vector3(3f, 0.45f, 0.6f), m.Counter);
            Block(root, "Cartel", new Vector3(0f, 2.2f, 5.95f), new Vector3(3.2f, 0.7f, 0.1f), m.Accent);
            Block(root, "Caja_A", new Vector3(5.5f, 0.3f, 4.8f), new Vector3(0.6f, 0.6f, 0.6f), m.Dark);
            Block(root, "Caja_B", new Vector3(6.2f, 0.45f, 4.7f), new Vector3(0.9f, 0.9f, 0.9f), m.Counter);

            Column(root, "Columna_A", new Vector3(-4f, h / 2, -1f), m.Wall);
            Column(root, "Columna_B", new Vector3(4f, h / 2, -1f), m.Wall);

            BuildShiftTerminal(root, m);
        }

        /// <summary>
        /// Terminal de grabaciones y cierre de turno, de pie contra la pared sur de la recepción (cerca de donde empieza el turno).
        /// Desde acá se revisan la bodycam y la dashcam y se cierra el turno al volver de patrullar.
        /// </summary>
        private static void BuildShiftTerminal(Transform parent, Materials m)
        {
            var kiosk = new GameObject("Terminal_Grabaciones");
            kiosk.transform.SetParent(parent, false);
            kiosk.transform.SetPositionAndRotation(new Vector3(-2.5f, 0f, -5.68f), Quaternion.Euler(0f, 180f, 0f)); // de frente a la sala
            var box = kiosk.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.95f, 0f);
            box.size = new Vector3(0.9f, 1.9f, 0.5f);
            Piece(kiosk.transform, "Cuerpo", new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 1.9f, 0.5f), m.Dark);
            Piece(kiosk.transform, "Pantalla", new Vector3(0f, 1.42f, -0.26f), new Vector3(0.7f, 0.46f, 0.03f), m.Screen);
            Piece(kiosk.transform, "Teclado", new Vector3(0f, 1.02f, -0.3f), new Vector3(0.62f, 0.05f, 0.2f), m.Steel);
            Sign(kiosk.transform, "Titulo", "GRABACIONES Y CIERRE DE TURNO", new Vector3(0f, 1.75f, -0.27f), Quaternion.identity, 0.055f, Color.white, true);
            kiosk.AddComponent<ShiftTerminal>();
        }

        private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        /// <summary>Bloque con posición local: para piezas que cuelgan de un objeto que se mueve (puertas) o de un objeto interactivo.</summary>
        private static GameObject Piece(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// Texto en el mundo con un lienzo de uGUI en espacio de mundo: respeta la profundidad (una pared o una puerta lo tapan)
        /// y usa la misma fuente que el resto de la interfaz. <paramref name="height"/> es el tamaño aproximado del texto en metros.
        /// El texto se lee desde el lado −Z del objeto: para un cartel en una pared que mira hacia −X hay que girarlo 90° en Y.
        /// </summary>
        private static Text Sign(Transform parent, string name, string text, Vector3 position, Quaternion rotation, float height, Color color, bool local = false)
        {
            const int fontPixels = 100;
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            if (local) go.transform.SetLocalPositionAndRotation(position, rotation);
            else go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * (height / fontPixels);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(2400f, 160f);

            var labelObject = new GameObject("Texto", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(go.transform, false);
            var rect = (RectTransform)labelObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontSize = fontPixels;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        // ── Vestuario ──

        private const float LockerWidth = 0.55f, LockerDepth = 0.5f, LockerHeight = 2f, LockerPitch = 0.62f;
        private const int PlayerLockerIndex = 3; // casillero 04: el de la Unidad 4

        /// <summary>
        /// Vestuario de 6,3 × 6,8 m al norte del pasillo (puerta de 1,6 m): hilera de seis casilleros contra la pared norte
        /// (el 04 es el del jugador y se abre), un banco y la base de carga de bodycams en la pared este.
        /// </summary>
        private static void BuildLockerRoom(Materials m)
        {
            var root = new GameObject("Comisaria_Vestuario").transform;
            const float h = 3.2f;

            Block(root, "Suelo", new Vector3(11.45f, -0.1f, 5.025f), new Vector3(6.9f, 0.2f, 7.25f), m.Tile);
            Block(root, "Pared_Norte", new Vector3(11.45f, h / 2, 8.5f), new Vector3(6.9f, h, 0.3f), m.Wall);
            Block(root, "Pared_Este", new Vector3(14.75f, h / 2, 5.025f), new Vector3(0.3f, h, 7.25f), m.Wall);
            Block(root, "Pared_Oeste", new Vector3(8.15f, h / 2, 7.325f), new Vector3(0.3f, h, 2.65f), m.Wall);

            Block(root, "Banco", new Vector3(11.45f, 0.225f, 5.0f), new Vector3(3.2f, 0.45f, 0.55f), m.Counter);

            for (var i = 0; i < 6; i++)
            {
                var x = 11.45f + (i - 2.5f) * LockerPitch;
                if (i == PlayerLockerIndex) BuildPlayerLocker(root, x, i + 1, m);
                else BuildDecorLocker(root, x, i + 1, m);
            }

            BuildDock(root, m);
        }

        private static void BuildDecorLocker(Transform parent, float x, int number, Materials m)
        {
            var locker = new GameObject($"Casillero_{number:00}").transform;
            locker.SetParent(parent, false);
            locker.position = new Vector3(x, 0f, 8.35f - LockerDepth / 2f);

            Piece(locker, "Cuerpo", new Vector3(0f, LockerHeight / 2f, 0f), new Vector3(LockerWidth, LockerHeight, LockerDepth), m.Locker);
            Piece(locker, "Puerta", new Vector3(0f, LockerHeight / 2f, -LockerDepth / 2f - 0.005f), new Vector3(LockerWidth - 0.04f, LockerHeight - 0.08f, 0.02f), m.Wall);
            Sign(locker, "Numero", $"{number:00}", new Vector3(0f, 1.62f, -LockerDepth / 2f - 0.02f), Quaternion.identity, 0.12f, new Color(0.04f, 0.06f, 0.12f), true);
        }

        /// <summary>Casillero hueco, con la puerta sobre una bisagra y el chaleco colgado adentro.</summary>
        private static void BuildPlayerLocker(Transform parent, float x, int number, Materials m)
        {
            var locker = new GameObject($"Casillero_{number:00}_Unidad4").transform;
            locker.SetParent(parent, false);
            locker.position = new Vector3(x, 0f, 8.35f - LockerDepth / 2f);
            const float t = 0.03f;

            Piece(locker, "Fondo", new Vector3(0f, LockerHeight / 2f, LockerDepth / 2f - t / 2f), new Vector3(LockerWidth, LockerHeight, t), m.Locker);
            Piece(locker, "Lado_I", new Vector3(-LockerWidth / 2f + t / 2f, LockerHeight / 2f, 0f), new Vector3(t, LockerHeight, LockerDepth), m.Locker);
            Piece(locker, "Lado_D", new Vector3(LockerWidth / 2f - t / 2f, LockerHeight / 2f, 0f), new Vector3(t, LockerHeight, LockerDepth), m.Locker);
            Piece(locker, "Techo", new Vector3(0f, LockerHeight - t / 2f, 0f), new Vector3(LockerWidth, t, LockerDepth), m.Locker);
            Piece(locker, "Piso", new Vector3(0f, 0.06f, 0f), new Vector3(LockerWidth, t, LockerDepth), m.Locker);
            Piece(locker, "Estante", new Vector3(0f, 1.62f, 0f), new Vector3(LockerWidth - 2 * t, 0.02f, LockerDepth - t), m.Locker);

            var vest = Piece(locker, "Chaleco_Colgado", new Vector3(0f, 1.3f, 0.06f), new Vector3(0.42f, 0.55f, 0.14f), m.Vest);
            Piece(vest.transform, "Franja", new Vector3(0f, 0.1f, -0.52f), new Vector3(1.0f, 0.12f, 0.1f), m.Accent);

            // La puerta cuelga de una bisagra en el borde izquierdo y se abre hacia la sala.
            var hinge = new GameObject("Puerta_Bisagra").transform;
            hinge.SetParent(locker, false);
            hinge.localPosition = new Vector3(-LockerWidth / 2f, 0f, -LockerDepth / 2f);
            Piece(hinge, "Puerta", new Vector3(LockerWidth / 2f, LockerHeight / 2f, 0f), new Vector3(LockerWidth, LockerHeight - 0.04f, 0.03f), m.Locker);
            Piece(hinge, "Manija", new Vector3(LockerWidth - 0.08f, 1.0f, -0.03f), new Vector3(0.03f, 0.16f, 0.03f), m.Dark);
            Piece(hinge, "Chapa", new Vector3(LockerWidth / 2f, 1.75f, -0.02f), new Vector3(0.40f, 0.32f, 0.01f), m.Accent);
            Sign(hinge, "Numero", $"{number:00}", new Vector3(LockerWidth / 2f, 1.82f, -0.03f), Quaternion.identity, 0.16f, Color.black, true);
            Sign(hinge, "Etiqueta", "UNIDAD 4", new Vector3(LockerWidth / 2f, 1.66f, -0.03f), Quaternion.identity, 0.065f, Color.black, true);

            var interactable = locker.gameObject.AddComponent<LockerInteractable>();
            var so = new SerializedObject(interactable);
            so.FindProperty("door").objectReferenceValue = hinge;
            so.FindProperty("vestInside").objectReferenceValue = vest;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Base de carga en la pared este: cuatro bodycams cargando (luz verde).</summary>
        private static void BuildDock(Transform parent, Materials m)
        {
            var dock = new GameObject("Base_De_Carga_Bodycams").transform;
            dock.SetParent(parent, false);
            dock.position = new Vector3(14.54f, 1.35f, 4.6f);

            Piece(dock, "Panel", Vector3.zero, new Vector3(0.12f, 1.0f, 1.9f), m.Dark);
            Sign(dock, "Titulo", "BASE DE CARGA · BODYCAMS", new Vector3(-0.065f, 0.37f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.07f, Color.white, true);

            var slots = new GameObject[4];
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject($"Ranura_{i + 1}").transform;
                slot.SetParent(dock, false);
                slot.localPosition = new Vector3(-0.085f, -0.05f, -0.66f + i * 0.44f);
                Piece(slot, "Bodycam", Vector3.zero, new Vector3(0.05f, 0.11f, 0.08f), m.Wall);
                Piece(slot, "Lente", new Vector3(-0.03f, 0.02f, 0f), new Vector3(0.015f, 0.03f, 0.03f), m.Uniform);
                Piece(slot, "Luz_Carga", new Vector3(-0.028f, 0.07f, 0f), new Vector3(0.012f, 0.014f, 0.05f), m.LedGreen);
                slots[i] = slot.gameObject;
            }

            var interactable = dock.gameObject.AddComponent<BodycamDock>();
            var so = new SerializedObject(interactable);
            var list = so.FindProperty("slotDevices");
            list.arraySize = slots.Length;
            for (var i = 0; i < slots.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Column(Transform parent, string name, Vector3 position, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.7f, 1.6f, 0.7f); // el cilindro mide 2 de alto: 3,2 m
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
