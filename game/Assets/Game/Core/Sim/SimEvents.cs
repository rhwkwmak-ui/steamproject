namespace LivingNation.Core.Sim
{
    public enum GameEventKind
    {
        ResourceGained,
        ResourceSpent,
        BuildingPlaced,
        BuildingCompleted,
        UnitSpawned,
        UnitRemoved,
        NodeDepleted,
        StorageFull,
        PathBlocked,
        NoWorkNearby,
        NoDropOff,
        // Appended values only: ordinals stay stable for future save files.
        BuildingCancelled,   // Amount = refund lost because storage was full
        TrainingCancelled    // Amount = refund lost because storage was full
    }

    // Result notifications produced during commands and ticks. Presentation drains them
    // once per frame for UI, sound and notices; they never drive simulation order.
    public struct GameEvent
    {
        public readonly GameEventKind Kind;
        public readonly int EntityId;
        public readonly string DefinitionId;
        public readonly int Amount;

        public GameEvent(GameEventKind kind, int entityId, string definitionId, int amount)
        {
            Kind = kind;
            EntityId = entityId;
            DefinitionId = definitionId;
            Amount = amount;
        }
    }

    public enum CommandError
    {
        None,
        NoUnits,
        OutOfBounds,
        TargetBlocked,
        Unreachable,
        NodeMissing,
        UnknownDefinition,
        NotBuildable,
        PlacementOutOfBounds,
        PlacementBlocked,
        PlacementOccupiedByUnit,
        InsufficientResources,
        BuildingMissing,
        AlreadyComplete,
        BuildingNotReady,
        CannotTrain,
        PopulationFull,
        QueueFull,
        // Appended values only.
        PlacementTrapsUnit,
        NothingQueued,
        NoCargo,
        NotDropOff,
        SelfConstruction,
        ProtectedUnit
    }

    public struct CommandResult
    {
        public readonly CommandError Error;
        public readonly string Detail;   // e.g. the missing resource id
        public readonly int Value;       // e.g. new entity id or number of units that accepted

        public CommandResult(CommandError error, string detail, int value)
        {
            Error = error;
            Detail = detail;
            Value = value;
        }

        public bool Success { get { return Error == CommandError.None; } }
        public static CommandResult Ok(int value) { return new CommandResult(CommandError.None, null, value); }
        public static CommandResult Fail(CommandError error, string detail) { return new CommandResult(error, detail, 0); }
    }
}
