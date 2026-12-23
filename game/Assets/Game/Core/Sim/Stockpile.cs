using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    // The single economy entry point. Other systems never edit resource amounts directly;
    // they request spending, deposits or refunds here, and every change emits an event.
    public sealed class Stockpile
    {
        private readonly Dictionary<string, int> amounts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> capacities = new Dictionary<string, int>();
        private readonly Action<GameEvent> emit;
        internal KingdomLedger History;

        public readonly ReadOnlyCollection<string> ResourceIds;

        internal Stockpile(IEnumerable<ResourceDef> resources, Action<GameEvent> emit)
        {
            if (resources == null) throw new ArgumentNullException("resources");
            if (emit == null) throw new ArgumentNullException("emit");
            this.emit = emit;
            var ids = new List<string>();
            foreach (ResourceDef resource in resources)
            {
                ids.Add(resource.Id);
                amounts[resource.Id] = 0;
                capacities[resource.Id] = 0;
            }
            ResourceIds = ids.AsReadOnly();
        }

        public int Amount(string resourceId)
        { int value; return resourceId != null && amounts.TryGetValue(resourceId, out value) ? value : 0; }

        public int Capacity(string resourceId)
        { int value; return resourceId != null && capacities.TryGetValue(resourceId, out value) ? value : 0; }

        public bool CanAfford(IList<ResourceAmount> cost, out string missingResourceId)
        {
            missingResourceId = null;
            if (cost == null) return true;
            for (int i = 0; i < cost.Count; i++)
            {
                if (!amounts.ContainsKey(cost[i].ResourceId) || Amount(cost[i].ResourceId) < cost[i].Amount)
                {
                    missingResourceId = cost[i].ResourceId;
                    return false;
                }
            }
            return true;
        }

        // Atomic: either every cost entry is paid or nothing changes.
        public bool TrySpend(IList<ResourceAmount> cost, out string missingResourceId)
        {
            if (!CanAfford(cost, out missingResourceId)) return false;
            if (cost == null) return true;
            for (int i = 0; i < cost.Count; i++)
            {
                if (cost[i].Amount == 0) continue;
                amounts[cost[i].ResourceId] -= cost[i].Amount;
                if(History!=null)History.Record(cost[i].ResourceId,cost[i].Amount,false);
                emit(new GameEvent(GameEventKind.ResourceSpent, 0, cost[i].ResourceId, cost[i].Amount));
            }
            return true;
        }

        // Adds up to the free storage space and returns the accepted amount.
        public int Deposit(string resourceId, int amount)
        {
            if (amount <= 0 || resourceId == null || !amounts.ContainsKey(resourceId)) return 0;
            int space = Math.Max(0, capacities[resourceId] - amounts[resourceId]);
            int accepted = Math.Min(space, amount);
            if (accepted > 0)
            {
                amounts[resourceId] += accepted;
                if(History!=null)History.Record(resourceId,accepted,true);
                emit(new GameEvent(GameEventKind.ResourceGained, 0, resourceId, accepted));
            }
            return accepted;
        }

        // Gives a cancelled cost back through Deposit (storage limits still apply, so a refund
        // never creates more than the player could store). Returns the amount that did not fit.
        internal int Refund(IList<ResourceAmount> cost)
        {
            int lost = 0;
            if (cost == null) return 0;
            for (int i = 0; i < cost.Count; i++)
                lost += cost[i].Amount - Deposit(cost[i].ResourceId, cost[i].Amount);
            return lost;
        }

        internal void SetCapacity(string resourceId, int capacity)
        {
            if (!capacities.ContainsKey(resourceId)) return;
            capacities[resourceId] = Math.Max(0, capacity);
        }

        // Starting stock is set once, after capacities are known; it may not exceed storage.
        internal void SetStartingAmount(string resourceId, int amount)
        {
            if (!amounts.ContainsKey(resourceId)) throw new ArgumentException("Unknown start resource " + resourceId);
            amounts[resourceId] = Math.Max(0, Math.Min(amount, capacities[resourceId]));
        }
    }
}
