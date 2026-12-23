using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    [Serializable] public sealed class ClockSnapshot { public double accumulator;public int speed;public bool paused; }
    // schema 2: world v1 (player relations only), hash of PrototypeConfig+IntegratedWorld. Loaded by migration.
    // schema 3: world v2 (full diplomacy), hash also covers Diplomacy.json.
    [Serializable] public sealed class IntegratedSave
    { public int schema=IntegratedPersistence.Schema;public long[] preciseNumbers;public string contentHash;public ClockSnapshot clock;public WorldSnapshot world; }
    public static class IntegratedPersistence
    {
        public const int Schema=4;
        public static WorldDefinition LoadDefinition()
        {
            var asset=Resources.Load<TextAsset>("IntegratedWorld");if(asset==null)throw new InvalidOperationException("IntegratedWorld.json missing.");
            var diplomacy=Resources.Load<TextAsset>("Diplomacy");if(diplomacy==null)throw new InvalidOperationException("Diplomacy.json missing.");
            var definition=JsonUtility.FromJson<WorldDefinition>(asset.text);
            definition.diplomacy=JsonUtility.FromJson<DiplomacyRules>(diplomacy.text);
            var districts = GameDataLoader.LoadDistricts();
            foreach (var race in definition.races)
            {
                var ids = new System.Collections.Generic.List<string>(race.buildable);
                foreach (var site in districts) ids.Add(site.id);
                race.buildable = ids.ToArray();
            }
            return definition;
        }
        public static string ContentHash(){return ContentHash(Schema);}
        public static string ContentHash(int schema) { return ContentHash(schema, schema >= 4); }
        private static string ContentHash(int schema, bool districts)
        {
            var a=Resources.Load<TextAsset>("PrototypeConfig");var b=Resources.Load<TextAsset>("IntegratedWorld");
            string text=a.text+"\n"+b.text;
            if(schema>=4)text+="\n"+Resources.Load<TextAsset>("HighlandMap").text;
            if(schema>=3)text+="\n"+Resources.Load<TextAsset>("Diplomacy").text;
            if (districts) text+="\n"+Resources.Load<TextAsset>("Districts").text;
            using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
        }
        public static string SavePath
        {
            get
            {
                string root = Application.isEditor
                    ? Path.GetFullPath(Path.Combine(Application.dataPath, "../.."))
                    : Application.persistentDataPath;
                return Path.Combine(root, "saves", "integrated-v1.json");
            }
        }
        public static string Encode(IntegratedWorld world,SimClock clock)
        {
            var save=new IntegratedSave{contentHash=ContentHash(),world=world.Capture(),clock=new ClockSnapshot{accumulator=clock.PendingSeconds,speed=clock.Speed,paused=clock.Paused}};
            PreserveNumbers(save,false);
            return JsonUtility.ToJson(save,true);
        }
        public static IntegratedWorld Decode(string json,GameSetup setup,WorldDefinition definition,out SimClock clock)
        {
            if(string.IsNullOrEmpty(json)||json.Length>16000000)throw new InvalidDataException("저장 파일이 비어 있거나 크기 한도를 넘었습니다.");
            IntegratedSave save;
            try{save=JsonUtility.FromJson<IntegratedSave>(json);}catch(Exception e){throw new InvalidDataException("저장 파일 형식을 읽을 수 없습니다.",e);}
            if(save==null||(save.schema<2||save.schema>Schema)||(save.contentHash!=ContentHash(save.schema) && !(save.schema==4 && save.contentHash==ContentHash(4,false)))||save.clock==null||save.world==null)throw new InvalidDataException("지원하지 않는 저장 버전 또는 콘텐츠입니다. 현재 진행은 유지됩니다.");
            // Schema 2 holds a version-1 world: IntegratedWorld.Restore migrates it (diplomacy starts from the rules).
            if(save.world.version!=save.schema-1)throw new InvalidDataException("저장 스키마와 세계 버전이 맞지 않습니다. 현재 진행은 유지됩니다.");
            PreserveNumbers(save,true);
            clock=new SimClock(setup.Definitions.Rules.TicksPerSecond,setup.Config.rules.maxTicksPerFrame);
            clock.RestoreState(save.clock.accumulator,save.clock.speed,save.clock.paused);
            return IntegratedWorld.Restore(definition,setup.Definitions,setup.Map,save.world);
        }
        // Unity JSON's decimal-to-double path can shift the last bit. Schema 2 therefore
        // preserves every progressing double as an exact IEEE-754 Int64 alongside readable JSON.
        // This explicit order is part of schema 2: extend/migrate it when adding numeric state.
        private static double Number(double value,bool restore,long[] bits,List<long> output,ref int index)
        {
            if(!restore){output.Add(BitConverter.DoubleToInt64Bits(value));return value;}
            if(bits==null||index>=bits.Length)throw new InvalidDataException("저장 수치가 누락됐습니다.");
            return BitConverter.Int64BitsToDouble(bits[index++]);
        }
        private static void PreserveNumbers(IntegratedSave save,bool restore)
        {
            if(save.world==null||save.clock==null||save.world.nations==null||save.world.companies==null)throw new InvalidDataException("저장 세계가 누락됐습니다.");
            var output=new List<long>();int index=0;long[] bits=save.preciseNumbers;
            save.clock.accumulator=Number(save.clock.accumulator,restore,bits,output,ref index);
            foreach(var n in save.world.nations)
            {
                if(n==null||n.city==null||n.city.buildings==null||n.city.units==null)throw new InvalidDataException("저장 도시가 누락됐습니다.");
                n.consumption=Number(n.consumption,restore,bits,output,ref index);
                foreach(var b in n.city.buildings)
                {
                    if(b==null)throw new InvalidDataException("저장 시설이 누락됐습니다.");
                    b.build=Number(b.build,restore,bits,output,ref index);
                    b.train=Number(b.train,restore,bits,output,ref index);
                    b.production=Number(b.production,restore,bits,output,ref index);
                }
                foreach(var u in n.city.units)
                {
                    if(u==null)throw new InvalidDataException("저장 유닛이 누락됐습니다.");
                    u.x=Number(u.x,restore,bits,output,ref index);u.y=Number(u.y,restore,bits,output,ref index);
                    u.previousX=Number(u.previousX,restore,bits,output,ref index);u.previousY=Number(u.previousY,restore,bits,output,ref index);
                    u.gather=Number(u.gather,restore,bits,output,ref index);
                }
            }
            foreach(var c in save.world.companies)
            {
                if(c==null)throw new InvalidDataException("저장 기업이 누락됐습니다.");
                c.fundamental=Number(c.fundamental,restore,bits,output,ref index);c.risk=Number(c.risk,restore,bits,output,ref index);
            }
            if(save.world.hasDirector)
            {
                var d=save.world.director;
                if(d==null||d.Chemistry==null||d.Chemistry.ActiveCells==null||d.Tactical==null||d.Tactical.Units==null||d.Tactical.Zones==null||d.Hero==null||d.Hero.SkillCooldowns==null||d.Hero.Landmarks==null||d.Civic==null)
                    throw new InvalidDataException("저장 디렉터 상태가 누락됐습니다.");
                d.Chemistry.WeatherRemainingSeconds=Number(d.Chemistry.WeatherRemainingSeconds,restore,bits,output,ref index);
                d.Chemistry.AmbientPulseAccumulator=Number(d.Chemistry.AmbientPulseAccumulator,restore,bits,output,ref index);
                foreach(var ac in d.Chemistry.ActiveCells)
                {
                    if(ac==null)throw new InvalidDataException("저장 원소 칸이 누락됐습니다.");
                    ac.WetSeconds=Number(ac.WetSeconds,restore,bits,output,ref index);
                    ac.BurnSeconds=Number(ac.BurnSeconds,restore,bits,output,ref index);
                    ac.SteamSeconds=Number(ac.SteamSeconds,restore,bits,output,ref index);
                    ac.ShockSeconds=Number(ac.ShockSeconds,restore,bits,output,ref index);
                    ac.ManaSeconds=Number(ac.ManaSeconds,restore,bits,output,ref index);
                    ac.LightSeconds=Number(ac.LightSeconds,restore,bits,output,ref index);
                }
                d.Tactical.UpkeepTimer=Number(d.Tactical.UpkeepTimer,restore,bits,output,ref index);
                foreach(var cu in d.Tactical.Units)
                {
                    if(cu==null)throw new InvalidDataException("저장 전투 유닛이 누락됐습니다.");
                    cu.X=Number(cu.X,restore,bits,output,ref index);
                    cu.Y=Number(cu.Y,restore,bits,output,ref index);
                    cu.PreviousX=Number(cu.PreviousX,restore,bits,output,ref index);
                    cu.PreviousY=Number(cu.PreviousY,restore,bits,output,ref index);
                    cu.Ration=Number(cu.Ration,restore,bits,output,ref index);
                    cu.Cooldown=Number(cu.Cooldown,restore,bits,output,ref index);
                    cu.BurnAccumulator=Number(cu.BurnAccumulator,restore,bits,output,ref index);
                }
                foreach(var cz in d.Tactical.Zones)
                {
                    if(cz==null)throw new InvalidDataException("저장 거점이 누락됐습니다.");
                    cz.ControlProgress=Number(cz.ControlProgress,restore,bits,output,ref index);
                }
                d.Hero.Stamina=Number(d.Hero.Stamina,restore,bits,output,ref index);
                d.Hero.MaxStamina=Number(d.Hero.MaxStamina,restore,bits,output,ref index);
                d.Hero.Mana=Number(d.Hero.Mana,restore,bits,output,ref index);
                d.Hero.MaxMana=Number(d.Hero.MaxMana,restore,bits,output,ref index);
                d.Hero.X=Number(d.Hero.X,restore,bits,output,ref index);
                d.Hero.Y=Number(d.Hero.Y,restore,bits,output,ref index);
                d.Hero.RecoverySeconds=Number(d.Hero.RecoverySeconds,restore,bits,output,ref index);
                d.Hero.CombatPulseTimer=Number(d.Hero.CombatPulseTimer,restore,bits,output,ref index);
                for(int k=0;k<d.Hero.SkillCooldowns.Length;k++)
                    d.Hero.SkillCooldowns[k]=Number(d.Hero.SkillCooldowns[k],restore,bits,output,ref index);
                foreach(var lm in d.Hero.Landmarks)
                {
                    if(lm==null)throw new InvalidDataException("저장 랜드마크가 누락됐습니다.");
                    lm.WeaknessSeconds=Number(lm.WeaknessSeconds,restore,bits,output,ref index);
                }
                d.Civic.Happiness=Number(d.Civic.Happiness,restore,bits,output,ref index);
                d.Civic.ShortfallSeconds=Number(d.Civic.ShortfallSeconds,restore,bits,output,ref index);
                d.Civic.UpkeepAccumulator=Number(d.Civic.UpkeepAccumulator,restore,bits,output,ref index);
                d.Civic.MinisterAccumulator=Number(d.Civic.MinisterAccumulator,restore,bits,output,ref index);
            }
            if(!restore)save.preciseNumbers=output.ToArray();
            else if(index!=bits.Length)throw new InvalidDataException("저장 수치 개수가 맞지 않습니다.");
        }
        public static void Save(IntegratedWorld world,SimClock clock)
        {
            string json=Encode(world,clock);
            // Verify a detached state before committing; the running world is never changed here.
            SimClock check;Decode(json,GameDataLoader.LoadFromResources(),world.Definition,out check);
            WriteAtomically(SavePath,json);
        }
        public static void WriteAtomically(string path,string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string staging=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                byte[] bytes=new UTF8Encoding(false).GetBytes(json);
                using(var stream=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                if(File.Exists(path))File.Replace(staging,path,path+".bak");else File.Move(staging,path);
            }
            finally{if(File.Exists(staging))File.Delete(staging);}
        }
        public static IntegratedWorld Load(GameSetup setup,WorldDefinition definition,out SimClock clock)
        {
            string path = SavePath;
            if (!Application.isEditor && !File.Exists(path))
            {
                // Older development players used the workspace save shared with the editor.
                var buildDir = Directory.GetParent(Application.dataPath);
                if (buildDir != null && buildDir.Name == "windows" && buildDir.Parent != null &&
                    buildDir.Parent.Name == "builds" && buildDir.Parent.Parent != null)
                {
                    string project = buildDir.Parent.Parent.FullName;
                    if (File.Exists(Path.Combine(project, "game", "ProjectSettings", "ProjectVersion.txt")))
                        path = Path.Combine(project, "saves", "integrated-v1.json");
                }
            }
            var info=new FileInfo(path);if(!info.Exists||info.Length>16000000)throw new InvalidDataException("저장 파일이 없거나 너무 큽니다.");
            return Decode(File.ReadAllText(path,Encoding.UTF8),setup,definition,out clock);
        }
    }
}
