using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
#endif

namespace Game.PhoneSignIn.Editor
{
    /// <summary>Stops a build whose settings are broken: the app would only say "not available". Empty ones are fine. For Apple it adds the right to the Xcode project.</summary>
    public sealed class SignInBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            try { Settings(); }
            catch (FormatException e) { throw new BuildFailedException(e.Message); }
        }

        private static SignInSettings Settings() => SignInSettings.Read(File.ReadAllText(Path.Combine(Application.dataPath, "Game/SignIn/Resources/sign-in-settings.json")));

#if UNITY_IOS
        /// <summary>Unity's own example: docs.unity.com, UnityEditor.iOS.Xcode.ProjectCapabilityManager.AddSignInWithApple.</summary>
        [PostProcessBuild]
        private static void AddTheRight(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS || !Settings().AppleIsSetUp) return;
            var path = PBXProject.GetPBXProjectPath(folder);
            var project = new PBXProject();
            project.ReadFromFile(path);
            var rights = new ProjectCapabilityManager(path, "Game.entitlements", targetGuid: project.GetUnityMainTargetGuid());
            rights.AddSignInWithApple();
            rights.WriteToFile();
        }
#endif
    }
}
