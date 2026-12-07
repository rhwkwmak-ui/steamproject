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
            return fresh;
        }
        private void NewSession(int index)
        {
            ReplaceSession(FoundWorld(index),
                new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame));
        }
        private void LoadSession()
        {
            SimClock restoredClock;
            IntegratedWorld restored = IntegratedPersistence.Load(setup, world.Definition, out restoredClock);
            ReplaceSession(restored, restoredClock);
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
