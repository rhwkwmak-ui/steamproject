using LivingNation.Core.Sim;
using UnityEngine;
namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        public void OpenPolitics(string page) { if (overlay != null) overlay.Open(page); }
        private IntegratedWorld FoundWorld(int index)
        {
            var fresh=new IntegratedWorld(IntegratedPersistence.LoadDefinition(),setup.Definitions,setup.Map,index);
            fresh.StartCouncil(System.Guid.NewGuid().GetHashCode());
            fresh.StartDirector(fresh.Definition.seed + index * 97);
            fresh.Director.Spawners.GlobalAutoSpawnEnabled=true;
            return fresh;
        }
        private void NewSession(int index)
        {
            ReplaceSession(FoundWorld(index),
                new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame));
        }
        private void NewSessionWithOath(int index, LivingNation.ZeldaDirector.CampaignOathKind oath)
        {
            var fresh = FoundWorld(index);
            fresh.SetCampaignOath(oath);
            ReplaceSession(fresh,
                new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame));
        }
        private void LoadSession()
        {
            SimClock restoredClock;
            IntegratedWorld restored = IntegratedPersistence.Load(setup, world.Definition, out restoredClock);
            // Prepare the detached campaign before replacing the current session.
            PrepareCampaign(restored);
            ReplaceSession(restored, restoredClock);
        }
        public static void PrepareCampaign(IntegratedWorld campaign)
        {
            if (!campaign.HasDirector)
            {
                campaign.StartDirector(campaign.Definition.seed + campaign.PlayerIndex * 97);
                campaign.Director.Spawners.GlobalAutoSpawnEnabled = true;
            }
            campaign.Player.City.EnsureLeaderHero();
        }
        private void SaveFromMenu()
        {
            try
            {
                IntegratedPersistence.Save(world, clock);
                hud.ShowNotice("현재 진행을 저장했습니다.", false, Time.unscaledTime);
            }
            catch (System.Exception error)
            {
                hud.ShowNotice("저장 실패 · " + error.Message, true, Time.unscaledTime);
                throw;
            }
        }
        private void ReplaceSession(IntegratedWorld restored, SimClock restoredClock)
        {
            var host = new GameObject("PrototypeSession");
            var replacement = host.AddComponent<PrototypeBootstrap>();
            replacement.world = restored;
            replacement.clock = restoredClock;
            Ready = false;
            Destroy(gameObject);
        }
    }
}
