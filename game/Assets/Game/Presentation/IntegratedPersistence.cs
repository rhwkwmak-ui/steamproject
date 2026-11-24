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
    [Serializable] public sealed class IntegratedSave
    { public int schema=2;public long[] preciseNumbers;public string contentHash;public ClockSnapshot clock;public WorldSnapshot world; }
    public static class IntegratedPersistence
    {
        public static WorldDefinition LoadDefinition()
        {
            var asset=Resources.Load<TextAsset>("IntegratedWorld");if(asset==null)throw new InvalidOperationException("IntegratedWorld.json missing.");
            return JsonUtility.FromJson<WorldDefinition>(asset.text);
        }
        public static string ContentHash()
        {
            var a=Resources.Load<TextAsset>("PrototypeConfig");var b=Resources.Load<TextAsset>("IntegratedWorld");
            using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(a.text+"\n"+b.text))).Replace("-","");
        }
        public static string SavePath
        {
            get
            {
                // Prototype workspace requirement. Steam builds will use a dedicated user-data adapter.
                string root=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../..":"../../.."));
                return Path.Combine(root,"saves/integrated-v1.json");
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
            if(save==null||save.schema!=2||save.contentHash!=ContentHash()||save.clock==null)throw new InvalidDataException("지원하지 않는 저장 버전 또는 콘텐츠입니다. 현재 진행은 유지됩니다.");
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
            var info=new FileInfo(SavePath);if(!info.Exists||info.Length>16000000)throw new InvalidDataException("저장 파일이 없거나 너무 큽니다.");
            return Decode(File.ReadAllText(SavePath,Encoding.UTF8),setup,definition,out clock);
        }
    }
}
