using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>What the picture pipeline does for nothing is off (T-243). Whoever needs one of these turns it on, takes it out of here and says what it costs.</summary>
    public sealed class PictureCostsTests
    {
        private static readonly string[] Off =
        {
            "m_RequireDepthTexture", "m_RequireOpaqueTexture", "m_SupportsTerrainHoles", "m_EnableLODCrossFade", "m_MainLightRenderingMode", "m_MainLightShadowsSupported",
            "m_AdditionalLightsRenderingMode", "m_AdditionalLightShadowsSupported", "m_SoftShadowsSupported", "m_MixedLightingSupported", "m_SupportsLightCookies", "m_SupportsLightLayers",
            "m_SupportDataDrivenLensFlare", "m_SupportScreenSpaceLensFlare",
        };

        [Test]
        public void WhatNobodyUsesIsOff()
        {
            var pipeline = ClientFolder.Read("Assets/Settings/Pipeline.asset");
            foreach (var name in Off) StringAssert.Contains($"\n  {name}: 0\n", pipeline);
            // Not this one: without it the lights of Impact and of the painted fire are cut off at white one by one, and the ring on the ground of a great ability turns from orange to
            // yellow-green (review of T-243). Whoever wants it off shows both pictures out of Unity first.
            StringAssert.Contains("\n  m_SupportsHDR: 1\n", pipeline);
            StringAssert.Contains("\n  m_MSAA: 1\n", pipeline, "one sample for each pixel");
        }

        /// <summary>The reason: no light, no shadow and no effect after the picture.</summary>
        [Test]
        public void NobodyUsesThem()
        {
            var assets = Path.Combine(ClientFolder.Path, "Assets");
            var words = new Regex(@"\b(Light2D|LensFlareComponentSRP|Bloom|Tonemapping|renderPostProcessing|AddComponent<Light>|LODGroup)\b|AddComponent<Light>");
            var files = Directory.GetFiles(assets, "*.cs", SearchOption.AllDirectories).Concat(Directory.GetFiles(assets, "*.unity", SearchOption.AllDirectories)).Where(f => !f.Contains("/Plugins/")).ToArray();
            Assert.Greater(files.Length, 300);
            Assert.IsEmpty(files.Where(f => words.IsMatch(File.ReadAllText(f))));
            foreach (var scene in files.Where(f => f.EndsWith(".unity"))) StringAssert.DoesNotContain("\nLight:", File.ReadAllText(scene), scene);
        }
    }
}
