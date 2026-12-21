using System.IO;
using Codigo4.Core;
using Codigo4.Player;
using Codigo4.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Codigo4.Editor
{
    /// <summary>
    /// Arma lo mínimo para jugar: materiales, el prefab del jugador (cuerpo provisorio, dos cámaras de Cinemachine)
    /// y la escena «Comisaria» con una recepción en bloques simples. Es una maqueta de prueba, NO la comisaría final.
    /// Solo crea lo que falta, para no ensuciar el control de versiones; «Regenerar» lo reescribe todo.
    /// </summary>
    public static class ComisariaBuilder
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
            };

            if (force || !File.Exists(PlayerPrefabPath)) BuildPlayerPrefab(materials);
            if (force || !File.Exists(ScenePath)) BuildScene(materials);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private sealed class Materials { public Material Floor, Wall, Counter, Accent, Uniform, Dark; }

        private static Material Mat(string name, Color color, float smoothness, bool force)
        {
            var path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && !force) return existing;

            var material = existing != null ? existing : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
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

            var rig = root.AddComponent<PlayerCameraRig>();
            var controller = root.AddComponent<PlayerController>();

            var rigObject = new SerializedObject(rig);
            rigObject.FindProperty("firstPersonCamera").objectReferenceValue = first;
            rigObject.FindProperty("thirdPersonCamera").objectReferenceValue = third;
            var renderers = rigObject.FindProperty("bodyRenderers");
            renderers.arraySize = 2;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = capsule.GetComponent<Renderer>();
            renderers.GetArrayElementAtIndex(1).objectReferenceValue = visor.GetComponent<Renderer>();
            rigObject.ApplyModifiedPropertiesWithoutUndo();

            var controllerObject = new SerializedObject(controller);
            controllerObject.FindProperty("head").objectReferenceValue = head;
            controllerObject.FindProperty("cameraRig").objectReferenceValue = rig;
            controllerObject.ApplyModifiedPropertiesWithoutUndo();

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

        private static void BuildScene(Materials m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.52f, 0.58f);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            cameraObject.AddComponent<AudioListener>();
            var brain = cameraObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.25f);

            var sun = new GameObject("Luz").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

            BuildReception(m);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            player.name = "Jugador";
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -4.5f), Quaternion.identity);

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
            Block(root, "Suelo_Pasillo", new Vector3(11.1f, -0.1f, 0f), new Vector3(6.2f, 0.2f, 2.5f), m.Floor);

            const float h = 3.2f;
            Block(root, "Pared_Norte", new Vector3(0f, h / 2, 6.15f), new Vector3(16.6f, h, 0.3f), m.Wall);
            Block(root, "Pared_Sur", new Vector3(0f, h / 2, -6.15f), new Vector3(16.6f, h, 0.3f), m.Wall);
            Block(root, "Pared_Oeste", new Vector3(-8.15f, h / 2, 0f), new Vector3(0.3f, h, 12.6f), m.Wall);
            Block(root, "Pared_Este_Norte", new Vector3(8.15f, h / 2, 3.55f), new Vector3(0.3f, h, 4.9f), m.Wall);
            Block(root, "Pared_Este_Sur", new Vector3(8.15f, h / 2, -3.55f), new Vector3(0.3f, h, 4.9f), m.Wall);
            Block(root, "Dintel_Puerta", new Vector3(8.15f, 2.8f, 0f), new Vector3(0.3f, 0.8f, 2.2f), m.Wall);

            Block(root, "Pasillo_Pared_Norte", new Vector3(11.2f, h / 2, 1.4f), new Vector3(6.3f, h, 0.3f), m.Wall);
            Block(root, "Pasillo_Pared_Sur", new Vector3(11.2f, h / 2, -1.4f), new Vector3(6.3f, h, 0.3f), m.Wall);
            Block(root, "Pasillo_Fondo", new Vector3(14.25f, h / 2, 0f), new Vector3(0.3f, h, 2.5f), m.Accent);

            Block(root, "Mostrador", new Vector3(0f, 0.55f, 3.0f), new Vector3(5f, 1.1f, 0.8f), m.Counter);
            Block(root, "Escritorio", new Vector3(-3.2f, 0.375f, 4.7f), new Vector3(2f, 0.75f, 0.9f), m.Counter);
            Block(root, "Banco", new Vector3(-5.5f, 0.225f, -5.3f), new Vector3(3f, 0.45f, 0.6f), m.Counter);
            Block(root, "Cartel", new Vector3(0f, 2.2f, 5.95f), new Vector3(3.2f, 0.7f, 0.1f), m.Accent);
            Block(root, "Caja_A", new Vector3(5.5f, 0.3f, 4.8f), new Vector3(0.6f, 0.6f, 0.6f), m.Dark);
            Block(root, "Caja_B", new Vector3(6.2f, 0.45f, 4.7f), new Vector3(0.9f, 0.9f, 0.9f), m.Counter);

            Column(root, "Columna_A", new Vector3(-4f, h / 2, -1f), m.Wall);
            Column(root, "Columna_B", new Vector3(4f, h / 2, -1f), m.Wall);
        }

        private static void Block(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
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
