using System.Collections;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class RealmAudioPlayTests
    {
        private static readonly string[] Names = { "ui_click", "build_start", "build_done", "hit", "hit_heavy", "heal", "spell",
            "raid_horn", "raid_won", "reward", "summon", "alert", "envoy", "fallen", "music_day", "music_night", "music_battle" };

        private static void Press(Button b)
        {
            Assert.That(b, Is.Not.Null); b.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = b; b.SendEvent(submit); }
        }

        [UnityTest] public IEnumerator EverySoundLoadsMusicStartsAndSettingsCycle()
        {
            bool hadMusic = PlayerPrefs.HasKey("LN_MusicLevel"), hadEffects = PlayerPrefs.HasKey("LN_EffectsLevel");
            int oldMusic = PlayerPrefs.GetInt("LN_MusicLevel", 2), oldEffects = PlayerPrefs.GetInt("LN_EffectsLevel", 2);
            PlayerPrefs.SetInt("LN_MusicLevel", 2); PlayerPrefs.SetInt("LN_EffectsLevel", 2);
            var host = new GameObject("Audio test");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null; yield return null; yield return null;
                Assert.IsTrue(game.Ready);
                Assert.AreEqual(1, host.GetComponentsInChildren<AudioListener>().Length);
                var audio = game.Audio;
                Assert.That(audio, Is.Not.Null);
                foreach (var name in Names) Assert.That(audio.Clip(name), Is.Not.Null, name);
                StringAssert.StartsWith("music_", audio.CurrentTrack);

                Assert.IsTrue(audio.Play("hit", 1000f));
                Assert.IsFalse(audio.Play("hit", 1000.01f), "the same effect must not stack within its gap");
                Assert.IsTrue(audio.Play("hit", 1001f));

                var root = host.GetComponent<UIDocument>().rootVisualElement;
                Press(root.Q<Button>("settings-button")); yield return null;
                var effects = root.Q<Button>("sound-effects");
                Assert.AreEqual("효과음: 보통", effects.text);
                Press(effects); Press(effects); yield return null;
                Assert.AreEqual("효과음: 꺼짐", effects.text);
                Assert.IsFalse(audio.Play("hit", 1002f), "muted effects must not play");

                // A quick change of mind keeps the current music; a lasting one switches it.
                audio.Tick(null, 1999f, .1f, 1f);
                audio.Tick("music_day", 2000f, .1f, 1f);
                audio.Tick("music_battle", 2001f, .1f, 1f);
                Assert.AreEqual("music_day", audio.CurrentTrack);
                audio.Tick("music_battle", 2010f, .1f, 1f);
                Assert.AreEqual("music_battle", audio.CurrentTrack);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.Destroy(host);
                if (hadMusic) PlayerPrefs.SetInt("LN_MusicLevel", oldMusic); else PlayerPrefs.DeleteKey("LN_MusicLevel");
                if (hadEffects) PlayerPrefs.SetInt("LN_EffectsLevel", oldEffects); else PlayerPrefs.DeleteKey("LN_EffectsLevel");
                PlayerPrefs.Save();
            }
            yield return null;
        }
    }
}
