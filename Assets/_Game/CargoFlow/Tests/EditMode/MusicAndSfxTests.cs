using System;
using CargoFlow.Gameplay.Feel;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    public sealed class MusicAndSfxTests
    {
        [Test]
        public void TheMusicLoops_AreThere_AndPlanningAndRunCanPlayInStep()
        {
            AudioClip menu = Resources.Load<AudioClip>(MusicDirector.MenuClip);
            AudioClip plan = Resources.Load<AudioClip>(MusicDirector.PlanClip);
            AudioClip run = Resources.Load<AudioClip>(MusicDirector.RunClip);
            Assert.IsNotNull(menu, "menu loop");
            Assert.IsNotNull(plan, "planning loop");
            Assert.IsNotNull(run, "run loop");
            // the run loop is the planning loop with more layers: same rate, same length to the sample
            Assert.AreEqual(plan.frequency, run.frequency);
            Assert.AreEqual(plan.samples, run.samples, "planning and run must stay in step");
            Assert.AreEqual(plan.samples, menu.samples, "all three are the same 16 bars");
            Assert.Greater(menu.length, 30f, "a loop long enough not to wear thin");
            Assert.AreEqual(2, menu.channels, "stereo, for the room's width");
        }

        [Test]
        public void EverySound_HasAClip_AndTheFrequentOnesHaveSeveralTakes()
        {
            foreach (Sfx sound in Enum.GetValues(typeof(Sfx)))
            {
                AudioClip[] takes = SfxBank.Takes(sound);
                Assert.IsNotEmpty(takes, sound.ToString());
                foreach (AudioClip clip in takes) Assert.IsNotNull(clip, sound.ToString());
            }
            foreach (Sfx frequent in new[] { Sfx.UiTap, Sfx.Place, Sfx.Rotate, Sfx.Select, Sfx.Whoosh, Sfx.Deliver, Sfx.Release })
            {
                Assert.IsTrue(SfxBank.IsRendered(frequent), frequent + " uses the rendered set");
                Assert.GreaterOrEqual(SfxBank.Takes(frequent).Length, 3, frequent + " never repeats the same take");
            }
            StringAssert.Contains("stinger_win", SfxBank.Takes(Sfx.Win)[0].name, "a win plays the jingle");
            Assert.IsTrue(SfxBank.IsStinger(Sfx.Win) && SfxBank.IsStinger(Sfx.Fail) && !SfxBank.IsStinger(Sfx.Place));
        }

        [Test]
        public void Layers_FollowWhereThePlayerIs()
        {
            Assert.AreEqual(new Vector3(1, 0, 0), MusicDirector.Layers(MusicScene.Menu, false));
            Assert.AreEqual(new Vector3(0, 1, 0), MusicDirector.Layers(MusicScene.Level, false), "planning");
            Assert.AreEqual(new Vector3(0, 0, 1), MusicDirector.Layers(MusicScene.Level, true), "the belts run");
            Assert.AreEqual(Vector3.zero, MusicDirector.Layers(MusicScene.None, false));
            Assert.DoesNotThrow(() => MusicDirector.Duck(2f), "safe with no music playing");
        }

        [Test]
        public void MusicVolume_IsKept_AndClamped()
        {
            float before = FeelSettings.MusicVolume;
            try
            {
                FeelSettings.MusicVolume = 0.25f;
                Assert.AreEqual(0.25f, FeelSettings.MusicVolume, 1e-4f);
                FeelSettings.MusicVolume = 3f;
                Assert.AreEqual(1f, FeelSettings.MusicVolume, 1e-4f);
            }
            finally { FeelSettings.MusicVolume = before; }
        }
    }
}
