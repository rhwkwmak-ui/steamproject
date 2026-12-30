using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using LivingNation.Core.Sim;
using LivingNation.Presentation;

// Lets the Core-only runner load the shipped map and rules (game/Assets/Game/Resources) through the real
// GameDataLoader. Only the two Unity calls that loader uses are stood in for here.
namespace UnityEngine
{
    public sealed class TextAsset { public string text; }
    public static class Resources
    {
        public static string Root;
        public static T Load<T>(string name) where T : class
        {
            string path = Path.Combine(Root, name + ".json");
            return File.Exists(path) ? new TextAsset { text = File.ReadAllText(path) } as T : null;
        }
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(json); }
    }
}

internal static class RealMapFixture
{
    private static GameSetup setup;

    internal static void Open(string resources) { UnityEngine.Resources.Root = resources; setup = GameDataLoader.LoadFromResources(); }

    private static T Read<T>(string name) { return UnityEngine.JsonUtility.FromJson<T>(UnityEngine.Resources.Load<UnityEngine.TextAsset>(name).text); }

    // Same start as a live campaign: automatic sorties on, nobody at the controls.
    internal static IntegratedWorld Found(int seat, int seed)
    {
        var definition = Read<WorldDefinition>("IntegratedWorld");
        definition.diplomacy = Read<DiplomacyRules>("Diplomacy");
        var districts = Read<PrototypeConfig>("Districts").buildings;
        foreach (var race in definition.races)
        {
            var ids = new List<string>(race.buildable);
            foreach (var site in districts) ids.Add(site.id);
            race.buildable = ids.ToArray();
        }
        var world = new IntegratedWorld(definition, setup.Definitions, setup.Map, seat);
        world.Player.City.EnsureLeaderHero();
        world.StartCouncil(seed);
        world.StartDirector(seed);
        world.Director.Spawners.GlobalAutoSpawnEnabled = true;
        return world;
    }
}
