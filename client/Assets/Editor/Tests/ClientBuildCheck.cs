using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Game.Editor.Tests
{
    /// <summary>Needs Unity: edit mode.</summary>
    public sealed class ClientBuildCheck
    {
        [Test]
        public void Compiles()
        {
            Assert.AreEqual("6000.3.31f1", Application.unityVersion);
            Assert.IsFalse(EditorUtility.scriptCompilationFailed);
            var names = CompilationPipeline.GetAssemblies().Select(a => a.name).ToArray();
            foreach (var name in new[] { "Game.App", "Game.Sim", "Game.Contracts", "Game.Strings" })
                CollectionAssert.Contains(names, name);
        }

        [Test]
        public void PortraitOnlyOnTheRightPhones()
        {
            Assert.AreEqual(UIOrientation.Portrait, PlayerSettings.defaultInterfaceOrientation);
            Assert.AreEqual("16.0", PlayerSettings.iOS.targetOSVersionString);
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel29, PlayerSettings.Android.minSdkVersion);
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel36, PlayerSettings.Android.targetSdkVersion);
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.AreEqual(SerializationMode.ForceText, EditorSettings.serializationMode);
        }
    }
}
