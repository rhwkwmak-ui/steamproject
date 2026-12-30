using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Turns what already happened this frame into sound. It runs after Update, reads the events
    // Update drained, and changes nothing in the world.
    public sealed partial class PrototypeBootstrap
    {
        private RealmAudio realmAudio;
        private bool fallenHeard;
        public RealmAudio Audio { get { return realmAudio; } }

        private void LateUpdate()
        {
            if (!Ready || world == null) return;
            float now = Time.unscaledTime;
            if (realmAudio == null) InitializeAudio();

            // Update stops early once the keep has fallen, so its event lists are stale from then on.
            if (world.HasDirector && world.Director.Tribulation.Fallen)
            {
                if (!fallenHeard) { fallenHeard = true; realmAudio.Play("fallen", now); }
                realmAudio.Tick(null, now, Time.unscaledDeltaTime, 1f);
                return;
            }
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Kind == GameEventKind.BuildingPlaced) realmAudio.Play("build_start", now, .8f);
                else if (events[i].Kind == GameEventKind.BuildingCompleted) realmAudio.Play("build_done", now, .8f, .5f);
            }
            if (world.HasDirector)
                for (int i = 0; i < directorEvents.Count; i++) PlayDirectorSound(directorEvents[i].Kind, now);
            realmAudio.Tick(WantedTrack(), now, Time.unscaledDeltaTime, clock.Paused ? .6f : 1f);
        }

        private string WantedTrack()
        {
            if (!world.HasDirector) return "music_day";
            if (world.Director.Tribulation.IsWaveActive) return "music_battle";
            TimeOfDayPhase phase = world.Director.Chemistry.CurrentPhase;
            return phase == TimeOfDayPhase.Night || phase == TimeOfDayPhase.Dusk ? "music_night" : "music_day";
        }

        private void PlayDirectorSound(DirectorEventKind kind, float now)
        {
            switch (kind)
            {
                case DirectorEventKind.TribulationStarted:
                case DirectorEventKind.WarFrontOpened:
                    realmAudio.Play("raid_horn", now, .9f, 3f); break;
                case DirectorEventKind.TribulationCleared:
                case DirectorEventKind.BossDefeated:
                case DirectorEventKind.CampaignVictory:
                    realmAudio.Play("raid_won", now, .9f, 2f); break;
                case DirectorEventKind.HeroSkillCast:
                    realmAudio.Play("spell", now, .7f, .25f); break;
                case DirectorEventKind.HeroSummoned:
                case DirectorEventKind.HeroFused:
                    realmAudio.Play("summon", now, .9f, .5f); break;
                case DirectorEventKind.MilestoneCompleted:
                case DirectorEventKind.BoonOffered:
                case DirectorEventKind.TerritoryExpanded:
                case DirectorEventKind.ZoneCaptured:
                case DirectorEventKind.LandmarkCleared:
                case DirectorEventKind.RaceTechUnlocked:
                    realmAudio.Play("reward", now, .8f, 1f); break;
                case DirectorEventKind.DiplomaticIncidentArrived:
                    realmAudio.Play("envoy", now, .8f, 1f); break;
                case DirectorEventKind.FamineStageChanged:
                case DirectorEventKind.BuildingDamagedByNeglect:
                case DirectorEventKind.SquadAutoRetreated:
                case DirectorEventKind.TribulationLost:
                    realmAudio.Play("alert", now, .6f, 4f); break;
            }
        }

        private void InitializeAudio()
        {
            realmAudio = new RealmAudio(gameObject);
            if (view != null) view.OnCombatFeedback += PlayCombatSound;
            hud.Root.RegisterCallback<ClickEvent>(e =>
            {
                var at = e.target as VisualElement;
                if (at != null && (at is Button || at.GetFirstAncestorOfType<Button>() != null))
                    realmAudio.Play("ui_click", Time.unscaledTime, .5f, .04f);
            }, TrickleDown.TrickleDown);

            VisualElement window = hud.Root.Q("settings-window");
            if (window == null || window.childCount == 0) return;
            // In the title row, so the window grows no taller: at 130% UI scale it already fills 720p.
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            Button music = null, effects = null;
            music = ActionKey("", "sound-music", () => { realmAudio.CycleMusic(); LabelSound(music, effects); });
            effects = ActionKey("", "sound-effects", () => { realmAudio.CycleEffects(); LabelSound(music, effects); });
            foreach (Button b in new[] { music, effects })
            {
                b.style.width = 132;
                b.style.height = 34;
                b.style.fontSize = 13;
                b.style.marginRight = 6;
                row.Add(b);
            }
            window[0].Insert(1, row);
            LabelSound(music, effects);
        }

        private void LabelSound(Button music, Button effects)
        {
            music.text = "배경음: " + RealmAudio.LevelName(realmAudio.MusicLevel);
            effects.text = "효과음: " + RealmAudio.LevelName(realmAudio.EffectsLevel);
        }

        private void PlayCombatSound(Vector3 iso, int amount, bool heavy, bool heal)
        {
            if (IsAnyModalOpen || (atlas != null && atlas.IsOpen) || rig == null) return;
            float width = hud.Root.layout.width;
            float x = rig.WorldToPanel(hud.Root, iso).x / width;
            // Fights outside the picture stay silent; a horn or notice already reports them.
            if (!(x > -.1f && x < 1.1f)) return;
            float pitch = .92f + .16f * Mathf.PerlinNoise(Time.unscaledTime * 7f, .5f);
            realmAudio.Play(heal ? "heal" : heavy ? "hit_heavy" : "hit", Time.unscaledTime,
                heal ? .3f : heavy ? .7f : .45f, heal ? .6f : .09f, (x - .5f) * 1.2f, pitch);
        }
    }
}
