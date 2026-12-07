using System;

namespace LivingNation.Core.Sim
{
    public sealed partial class GameSimulation
    {
        // A separate actor, never a worker promoted by camera selection. Prototype movement only:
        // progression/combat remain separate systems. Uses the existing stable-id/path/save contract.
        public const string LeaderHeroDefinitionId = "leader-hero";
        public static UnitDef CreateLeaderHeroDefinition()
        {
            return new UnitDef(LeaderHeroDefinitionId, "주인공", 2.5, 0, 0, 0, 0, 1, null);
        }

        public Unit LeaderHero
        {
            get { for (int i = 0; i < units.Count; i++) if (units[i].Def.IsLeaderHero) return units[i]; return null; }
        }

        // Only the player city's composition root calls this. Old saves without an actor can
        // receive one without changing resources or identities of any saved unit.
        public Unit EnsureLeaderHero()
        {
            Unit existing = LeaderHero;
            if (existing != null) return existing;
            UnitDef def = Definitions.FindUnit(LeaderHeroDefinitionId);
            if (def == null) return null;
            if (buildings.Count > 0)
            {
                Building seat = buildings[0];
                Map.CollectRing(seat.Origin, seat.Def.Size, ScratchCells);
                for (int i = 0; i < ScratchCells.Count; i++)
                    if (HeroSpawnIsFree(ScratchCells[i])) return SpawnUnit(def, ScratchCells[i]);
            }
            for (int y = 0; y < Map.Height; y++)
                for (int x = 0; x < Map.Width; x++)
                    if (HeroSpawnIsFree(new Cell(x, y))) return SpawnUnit(def, new Cell(x, y));
            return null;
        }

        private bool HeroSpawnIsFree(Cell cell)
        {
            if (!Map.IsPassable(cell)) return false;
            for (int i = 0; i < units.Count; i++) if (units[i].Cell.Equals(cell)) return false;
            return true;
        }
    }
}
