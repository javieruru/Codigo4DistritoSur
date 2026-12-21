using System;
using System.IO;
using System.Text.RegularExpressions;
using Codigo4.Distribution;
using Codigo4.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Codigo4.Tests
{
    public class InstallInfoTests
    {
        private string _tmp;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "c4unity-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        [Test]
        public void No_deja_marca_si_la_instalacion_no_es_administrada_por_el_iniciador()
        {
            Assert.IsFalse(InstallInfo.ConfirmReachedMenu(_tmp, "1.2.3"));
            Assert.IsFalse(Directory.Exists(Path.Combine(_tmp, ".c4")));
        }

        [Test]
        public void Deja_la_marca_con_el_nombre_que_espera_el_iniciador()
        {
            Directory.CreateDirectory(Path.Combine(_tmp, ".c4"));

            Assert.IsTrue(InstallInfo.ConfirmReachedMenu(_tmp, "1.2.3"));

            // Contrato con Windows/Tools/Updater: InstallStore.ConfirmFlagPath(version) => .c4/confirmed-<version>
            Assert.IsTrue(File.Exists(Path.Combine(_tmp, ".c4", "confirmed-1.2.3")));
        }

        [Test]
        public void La_raiz_de_la_instalacion_es_la_carpeta_del_exe()
        {
            var expected = Path.GetFullPath(@"C:\Juegos\Codigo4");
            Assert.AreEqual(expected, Path.GetFullPath(InstallInfo.RootFromDataPath("C:/Juegos/Codigo4/Codigo4DistritoSur_Data")));
            Assert.AreEqual(expected, Path.GetFullPath(InstallInfo.RootFromDataPath(@"C:\Juegos\Codigo4\Codigo4DistritoSur_Data\")));
        }

        [Test]
        public void En_el_editor_la_carpeta_de_desarrollo_nunca_es_una_instalacion_administrada()
        {
            Assert.IsFalse(InstallInfo.IsManagedInstall);
            Assert.IsFalse(InstallInfo.ConfirmReachedMenu());
        }
    }

    public class ProjectConfigurationTests
    {
        [Test]
        public void La_version_es_SemVer_X_Y_Z()
        {
            StringAssert.IsMatch(@"^\d+\.\d+\.\d+$", PlayerSettings.bundleVersion);
        }

        [Test]
        public void La_escena_inicial_es_Bootstrap_y_esta_en_la_lista_de_compilacion()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ProjectSetup.BootstrapScenePath));
            CollectionAssert.Contains(Array.ConvertAll(EditorBuildSettings.scenes, s => s.path), ProjectSetup.BootstrapScenePath);
        }

        [Test]
        public void La_compilacion_apunta_a_Windows_x86_64()
        {
            Assert.IsTrue(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64));
        }

        [Test]
        public void Los_nombres_del_producto_son_ASCII_porque_forman_la_ruta_de_los_datos_del_jugador()
        {
            Assert.IsFalse(Regex.IsMatch(PlayerSettings.companyName + PlayerSettings.productName, @"[^\u0020-\u007E]"));
        }
    }
}
