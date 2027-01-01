using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Motion.Tests
{
    /// <summary>
    /// The film mixes colors as they are written in a picture (tools/motion/play.py: draw_body), the glass adds up light. What is seen has to be the same, over
    /// every ground that a fight has. Numbers of a color are those of a picture here, 0 to 1.
    /// </summary>
    public sealed class LightTests
    {
        private static readonly string Film = File.ReadAllText(Scene.InRepo("tools/motion/play.py"));

        /// <summary>The numbers in BodyShot are those of the film.</summary>
        [Test]
        public void TheNumbersOfTheFilm()
        {
            CollectionAssert.AreEqual(new[] { BodyShot.GhostLight, BodyShot.GhostRed, BodyShot.GhostGreen, BodyShot.GhostBlue, BodyShot.GhostMix },
                Numbers(@"alpha=([\d.]+)\*\(1-u\),tint=np\.float32\(\[([\d.]+),([\d.]+),([\d.]+)\]\),mix=([\d.]+),add=True"));
            CollectionAssert.AreEqual(new[] { BodyShot.FireRed, BodyShot.FireGreen, BodyShot.FireBlue, BodyShot.FireMix }, Numbers(@"\(np\.float32\(\[([\d.]+),([\d.]+),([\d.]+)\]\),([\d.]+)\) if look=='fire'"));
            CollectionAssert.AreEqual(new[] { BodyShot.ShadowWide / 2, BodyShot.ShadowHigh / 2, BodyShot.ShadowStrong }, Numbers(@"/\(([\d.]+)\*pc\.z\*k\.get\('shade',1\)\),\(yy-[^/]*/\(([\d.]+)\*pc\.z\)\),0,1\)\*([\d.]+)\*"));
        }

        /// <summary>An after-image over the sky, the back and the ground of the field, for dark and bright drawings, next to him and far behind.</summary>
        [Test]
        public void AfterImagesLookAsInTheFilm()
        {
            var worst = 0f;
            // BattleStage.Sky, Far and Ground.
            foreach (var (tint, name, grounds) in new[] { (1f, "red", new[] { .17f, .23f, .29f }), (.42f, "green", new[] { .21f, .27f, .31f }), (.08f, "blue", new[] { .31f, .36f, .34f }) })
                foreach (var art in new[] { 0, .25f, .5f, .75f, 1 })
                    foreach (var ground in grounds)
                        for (var ghost = 1; ghost <= 4; ghost++)
                        {
                            var alpha = .34f * (1 - (ghost / 5f));
                            var film = ground + (((art * .15f) + (tint * .85f)) * alpha);
                            var glow = name == "red" ? BodyShot.GhostRed : name == "green" ? BodyShot.GhostGreen : BodyShot.GhostBlue;
                            var app = Seen(Light(ground) + BodyLight.Added(BodyLight.Mixed(Light(art), glow, BodyShot.GhostMix), alpha));
                            worst = Math.Max(worst, Math.Abs(film - app));
                            Assert.AreEqual(film, app, .045f, $"{name} of number {ghost}, art {art}, over {ground}");
                        }
            TestContext.Out.WriteLine($"at most {worst:0.000} beside the film");
        }

        [Test]
        public void FireLooksAsInTheFilm()
        {
            foreach (var art in new[] { 0, .1f, .25f, .5f, .75f, 1 })
                foreach (var (film, glow) in new[] { (1f, BodyShot.FireRed), (.45f, BodyShot.FireGreen), (.1f, BodyShot.FireBlue) })
                    Assert.AreEqual((art * .7f) + (film * .3f), Seen(BodyLight.Light(BodyLight.Mixed(Light(art), glow, BodyShot.FireMix))), .02f, $"art {art}, tint {film}");
        }

        /// <summary>In the air the shadow is weaker: the renderer lowers all of it at once.</summary>
        [Test]
        public void TheShadowIsAsDarkAsInTheFilm()
        {
            foreach (var ground in new[] { .2f, .35f, .6f, .9f })
                foreach (var up in new[] { 0, .1f, .3f, .5f })
                    foreach (var far in new[] { 0, .2f, .5f, .8f, 1, 1.4f })
                    {
                        var film = ground * (1 - (Math.Max(0, 1 - far) * .6f * (1 - (up / .6f))));
                        var app = Seen(Light(ground) * (1 - (BodyLight.ShadowAt(far) * BodyLight.Shadow(.6f * (1 - (up / .6f))))));
                        Assert.AreEqual(film, app, .03f, $"over {ground}, up {up}, {far} from its middle");
                    }
        }

        /// <summary>The gate hears no less than what the brightest pixel really adds, and not much more. WCAG counts light so.</summary>
        [Test]
        public void TheGateHearsWhatIsAdded()
        {
            for (var ghost = 1; ghost <= 4; ghost++)
            {
                var alpha = .34f * (1 - (ghost / 5f));
                double More(double tint) => Light(.22f + (float)((.15 + (tint * .85)) * alpha)) - Light(.22f);
                Assert.AreEqual((.2126 * More(1)) + (.7152 * More(.42)) + (.0722 * More(.08)), BodyLight.OfGhost(alpha), .002, $"number {ghost}");
            }
        }

        /// <summary>The shader does the same steps, and an after-image covers nothing. What only a phone shows is not proven here.</summary>
        [Test]
        public void TheShaderMixesTheSame()
        {
            string ours = File.ReadAllText(Scene.InRepo("client/Assets/Game/Motion/Logic/Play/BodyLight.cs")), shader = File.ReadAllText(Scene.InRepo("client/Assets/Game/Motion/Play/Resources/MotionBody.shader"));
            foreach (var step in new[] { "Light", "Film", "Mixed", "Added" })
            {
                string Of(string text) => Regex.Replace(Regex.Replace(Regex.Match(text, $@"float3? {step}\([^)]*\) \{{ return ([^;]*);").Groups[1].Value, @"(?<=\d)f\b", ""), @"\s+", "").ToLowerInvariant();
                Assert.AreNotEqual("", Of(ours), step);
                Assert.AreEqual(Of(ours), Of(shader), step);
            }
            Assert.AreEqual(BodyLight.Ground, float.Parse(Regex.Match(shader, @"const float Ground = ([\d.]+);").Groups[1].Value, CultureInfo.InvariantCulture));
            var last = Regex.Replace(shader, @"\s+", " ");
            StringAssert.Contains("Blend One OneMinusSrcAlpha", last);
            StringAssert.Contains("float3 film = Mixed(art.rgb / max(art.a, .0001), _Glow.rgb, _Glow.a);", last);
            StringAssert.Contains("art.rgb = _Adds > 0 ? Added(film, here.color.a) * art.a : covers;", last);
            StringAssert.Contains("float3 covers = (_Glow.a > 0 ? Light(film) * art.a : art.rgb) * here.color.a;", last, "the tint of fire");
            StringAssert.Contains("art.a *= here.color.a * (1 - _Adds);", last);
            StringAssert.Contains("m_ActiveColorSpace: 1", File.ReadAllText(Scene.InRepo("client/ProjectSettings/ProjectSettings.asset")), "1: Linear");
        }

        /// <summary>What BodyShow says comes to the shader: the after-images add, the body covers and has its tint, and both hang behind. Whether it looks so only Unity can show.</summary>
        [Test]
        public void TheLooksTellTheShader()
        {
            var looks = Regex.Replace(File.ReadAllText(Scene.InRepo("client/Assets/Game/Motion/Play/MotionLooks.cs")), @"\s+", " ");
            StringAssert.Contains("var glow = place.IsFire ? FireGlow : Vector4.zero;", looks);
            StringAssert.IsMatch(@"Paint\(_body, sprite, [^;]*, 0, glow, 0, shot\.Opacity\);", looks);
            StringAssert.IsMatch(@"Paint\(_ghosts\[i\], sprite, [^;]*, i \+ 1, GhostGlow, 1, alpha \* shot\.Opacity\);", looks);
            StringAssert.Contains("_block.SetFloat(Sway, place.Sway);", looks);
            StringAssert.Contains("_block.SetVector(Glow, color);", looks);
            StringAssert.Contains("_block.SetFloat(Adds, adds);", looks);
        }

        /// <summary>MotionLooks needs Unity. Where a body, an after-image and a shadow hang says BodyShot, which WayTests compares with the stage, and nothing there counts for itself.</summary>
        [Test]
        public void TheLooksHangEverythingOnTheHolder()
        {
            var looks = Regex.Replace(File.ReadAllText(Scene.InRepo("client/Assets/Game/Motion/Play/MotionLooks.cs")), @"\s+", " ");
            StringAssert.Contains("Paint(_body, sprite, body == null ? (0, 0) : place.FromHolder(place.X, place.Y), 0,", looks);
            StringAssert.Contains("Paint(_ghosts[i], sprite, place.FromHolder(x, y), i + 1,", looks);
            StringAssert.Contains("_shadow.transform.localPosition = Under(body == null ? (0, 0) : place.FromHolder(place.X, place.Ground), 0);", looks);
            StringAssert.DoesNotContain("place.Home", looks);
        }

        private static float[] Numbers(string pattern)
        {
            var found = Regex.Match(Film, pattern);
            Assert.IsTrue(found.Success, "the film says it in another way: " + pattern);
            return found.Groups.Cast<Group>().Skip(1).Select(g => float.Parse(g.Value, CultureInfo.InvariantCulture)).ToArray();
        }

        // sRGB, as the glass does it (IEC 61966-2-1), without the short cuts of the shader.
        private static float Light(float film) => (float)(film <= .04045 ? film / 12.92 : Math.Pow((film + .055) / 1.055, 2.4));
        private static float Seen(float light) => (float)(light <= .0031308 ? light * 12.92 : (1.055 * Math.Pow(light, 1 / 2.4)) - .055);
    }
}
