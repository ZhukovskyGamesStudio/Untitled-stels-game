using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Player;
using Stealth.UI;

namespace Stealth.Tests
{
    public class SettingsRulesTests
    {
        static SettingsValues Sample() => new()
        {
            Sensitivity = 0.3f, InvertY = true, CrouchToggle = true, Keys = Controls.Defaults(),
            Fov = 90f, HeadBob = false, Language = Language.En,
            MasterVolume = 0.2f, MusicVolume = 0.1f, VoiceMode = VoiceMode.Off, VoiceSensitivity = 0.9f, VoiceVolume = 1.5f,
            NoiseSuppression = false, VoiceDevice = "Mic",
            Smoothing = Smoothing.Off, TextureSize = TextureSize.Quarter, VSync = false, ShadowCache = false, ShowFps = true,
            LightBudget = LightBudgetLevel.Low, LightReach = LightReach.Near, SeenRoomsOnly = false,
        };

        [Test]
        public void DefaultPutsBackOnlyThePagesOwnChoices()
        {
            var now = Sample();
            var defaults = SettingsStore.Defaults();
            foreach (var tab in SettingsRules.Tabs)
            {
                var reset = SettingsRules.Reset(tab, now, defaults);
                Assert.IsFalse(SettingsRules.Changed(tab, defaults, reset), $"{tab}: Default left some of its choices as they were");
                foreach (var other in SettingsRules.Tabs.Where(t => t != tab))
                    Assert.IsFalse(SettingsRules.Changed(other, now, reset), $"{tab}: Default changed a choice of {other}");
            }
        }

        [Test]
        public void EveryChoiceBelongsToAPage()
        {
            // each choice changed alone is noticed by exactly one page
            var a = Sample();
            var keys = Controls.Defaults();
            keys[0] = KeyBinding.MouseButton(4);
            var changes = new System.Func<SettingsValues, SettingsValues>[]
            {
                v => { v.Sensitivity = 0.1f; return v; }, v => { v.InvertY = false; return v; }, v => { v.CrouchToggle = false; return v; },
                v => { v.Keys = keys; return v; }, v => { v.Fov = 70f; return v; }, v => { v.HeadBob = true; return v; },
                v => { v.Language = Language.Ru; return v; }, v => { v.MasterVolume = 1f; return v; }, v => { v.MusicVolume = 1f; return v; },
                v => { v.VoiceMode = VoiceMode.PushToTalk; return v; }, v => { v.VoiceSensitivity = 0.1f; return v; },
                v => { v.VoiceVolume = 1f; return v; }, v => { v.NoiseSuppression = true; return v; }, v => { v.VoiceDevice = ""; return v; },
                v => { v.Smoothing = Smoothing.Taa; return v; }, v => { v.TextureSize = TextureSize.Full; return v; },
                v => { v.VSync = true; return v; }, v => { v.ShadowCache = true; return v; }, v => { v.ShowFps = false; return v; },
                v => { v.LightBudget = LightBudgetLevel.Unlimited; return v; }, v => { v.LightReach = LightReach.Far; return v; },
                v => { v.SeenRoomsOnly = true; return v; },
            };
            for (int i = 0; i < changes.Length; i++)
            {
                var b = changes[i](a);
                Assert.AreEqual(1, SettingsRules.Tabs.Count(t => SettingsRules.Changed(t, a, b)), $"change {i}: noticed by {SettingsRules.Tabs.Count(t => SettingsRules.Changed(t, a, b))} pages");
            }
        }

        [Test]
        public void NothingChangedMeansNothingToApply()
        {
            var a = Sample();
            var b = a;
            b.Keys = (KeyBinding[])a.Keys.Clone(); // (a copy of the same keys is the same keys)
            foreach (var tab in SettingsRules.Tabs) Assert.IsFalse(SettingsRules.Changed(tab, a, b), tab.ToString());
        }

        [Test]
        public void EveryPageHasATitle()
        {
            foreach (var tab in SettingsRules.Tabs)
                Assert.AreNotEqual(SettingsRules.TitleKey(tab), Loc.T(SettingsRules.TitleKey(tab)), $"{tab}: no title in the tables");
        }
    }
}
