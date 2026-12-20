using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Gp200.Replica;

public enum EditorProfile { Stock, MX42 }
public sealed record EffectIdentity(int PhysicalSlot,int EffectiveFamily,int Ordinal,uint WireCode,bool IsNone,bool Known);

public sealed partial class Catalog
{
    public EditorProfile Profile {get;private set;}=EditorProfile.Stock;
    public bool IsMx42=>Profile==EditorProfile.MX42;
    readonly Dictionary<(int family,int ordinal),AlgorithmInfo> mxAlgorithms=[];
    int[] mxCounts=[];
    readonly Dictionary<uint,AlgorithmInfo> mxCabTemplates=[];
    uint[] mxCabBaseline=[];
    readonly Dictionary<uint,uint> mxObservedCabSceneKeys=[];
    internal bool HasMx42DeviceCabMap {get;private set;}
    public string[] Mx42NamLabels {get;private set;}=Enumerable.Range(1,32).Select(i=>$"NAM {i:00} Â· installed name unknown").ToArray();
    internal const string MxBaseHash="533e11db06afd16950a57df710e85537626551fca84040c7db09d3c58e8514e8";
    public static readonly string[] FamilyNames=[..PresetDocument.Modules,"NAM"];
    internal void ApplyMx42()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","mx42-catalog.json")));
        var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="gp200-mx42-catalog/v1"||root.GetProperty("sourceBinSha256").GetString()!=MxBaseHash)throw new InvalidDataException("Unknown MX42 catalog provenance.");
        mxCounts=root.GetProperty("counts").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if(mxCounts.Length!=12||mxCounts.Any(c=>c<1||c>256)||mxCounts[11]!=32)throw new InvalidDataException("Invalid universal catalog counts.");
        foreach(var a in root.GetProperty("algorithms").EnumerateArray())
        {
            int f=a.GetProperty("family").GetInt32(),i=a.GetProperty("ordinal").GetInt32();
            if(f is <0 or >11||i<0||i>=mxCounts[f])throw new InvalidDataException("Invalid universal algorithm identity.");
            var parameters=a.GetProperty("parameters").EnumerateArray().Select(p=>new ParameterInfo(p.GetProperty("index").GetInt32(),p.GetProperty("name").GetString()!,p.GetProperty("kind").GetString()!,p.GetProperty("unit").GetString()!,p.GetProperty("min").ToString()+" â€¦ "+p.GetProperty("max"),p.GetProperty("default").GetSingle().ToString("R",CultureInfo.InvariantCulture)){
                Attributes=p.GetProperty("attributes").EnumerateObject().ToDictionary(x=>x.Name,x=>x.Value.GetString()!),
                Menus=p.GetProperty("menus").EnumerateArray().Select(m=>new ParameterMenu(m.GetProperty("Name").GetString()!,m.GetProperty("Value").GetSingle())).ToArray()
            }).ToArray();
            if(parameters.Any(p=>p.Slot is <0 or >12)||parameters.Select(p=>p.Slot).Distinct().Count()!=parameters.Length)throw new InvalidDataException("MX42 DSP/control word ownership collision.");
            mxAlgorithms.Add((f,i),new(FamilyNames[f],a.GetProperty("nativeCode").GetUInt32(),a.GetProperty("name").GetString()!,parameters,null){ResourceName=a.GetProperty("resourceName").GetString()!});
        }
        if(mxAlgorithms.Count!=mxCounts.Sum())throw new InvalidDataException("Incomplete universal catalog.");
        mxCabBaseline=Enumerable.Range(0,mxCounts[5]).Select(i=>mxAlgorithms[(5,i)].Code).ToArray();
        foreach(uint id in mxCabBaseline)mxCabTemplates.Add(id,mxAlgorithms[(5,Array.IndexOf(mxCabBaseline,id))]);
        Profile=EditorProfile.MX42;
        FirmwareHash="MX42-catalog-"+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Data","mx42-catalog.json"))));
        ProfileStatus="MX42 Â· selected locally, not discovered by USB Â· native live editing Â· protocol limits apply Â· NAM installed names unknown";
    }
    public EffectIdentity Identity(int slot,uint code)
    {
        if(slot is <0 or >10)throw new ArgumentOutOfRangeException(nameof(slot));
        if(!IsMx42)return new(slot,slot,-1,code,false,Find(slot,code)!=null);
        int prefix=(int)(code>>24);
        if(prefix==0xea){int i=(int)(code&65535);bool ok=(code&0xffff0000)==0xea0b0000&&i<=32;return new(slot,11,i,code,ok&&i==32,ok);}
        if(prefix is >=0xe5 and <=0xe9)
        {
            int f=(int)((code>>16)&15),i=(int)(code&65535);bool ok=(code&0x00f00000)==0&&f<12&&i<=mxCounts[f];
            i=EqOrdinal(f,i);
            return new(slot,f,i,code,ok&&i==mxCounts[f],ok);
        }
        foreach(var pair in mxAlgorithms.Where(x=>x.Key.family==slot))if(pair.Value.Code==code)return new(slot,slot,pair.Key.ordinal,code,false,true);
        return new(slot,-1,-1,code,false,false);
    }
    // R214, GB and CM share the USB flags. Learn each MOD ordinal separately.
    // MOD order: A, G, C, B, M. The ACS4 marker follows the selector.
    internal const uint StereoStamp=0x41435334;
    static readonly int[] stereoSlots=[4,4,1,4,7];
    readonly bool?[] stereoIn=new bool?[stereoSlots.Length];
    bool? namEq;
    internal void ResetParameterLayouts(){if(IsMx42)SetEq(0);namEq=null;Array.Clear(stereoIn);}
    static readonly ParameterInfo stereoSwitch=new(4,"Stereo In","Switch","","0 … 1","0")
    {
        Attributes=new Dictionary<string,string>{{"Min","0"},{"Max","1"},{"step","1"}},
        Menus=[new("OFF",0),new("ON",1)]
    };
    static bool Chorus(EffectIdentity id)=>id is {Known:true,IsNone:false,EffectiveFamily:7,Ordinal:>=0}&&id.Ordinal<stereoSlots.Length;
    internal bool NeedsChorusDiscovery(int slot,uint code)
    {
        var id=Identity(slot,code);
        return Chorus(id)&&!stereoIn[id.Ordinal].HasValue;
    }
    // A standalone PRST has no Scene masks. Keep file markers local to that document.
    internal static Catalog? LocalChorusCatalog(PresetDocument preset)
    {
        var current=CatalogRuntime.Current;
        if(!current.IsMx42)return null;
        Catalog? local=null;
        for(int slot=0;slot<11;slot++)
        {
            var effect=preset.GetEffect(slot);
            var id=current.Identity(slot,effect.Code);
            if(!Chorus(id))continue;
            int index=stereoSlots[id.Ordinal];
            if(BitConverter.SingleToUInt32Bits(effect.Parameters[index+1])!=StereoStamp)continue;
            local??=Configured(AppPreferences.Load());
            local.stereoIn[id.Ordinal]=true;
        }
        return local;
    }
    internal async Task DiscoverParameterLayouts(PresetDocument active)
    {
        if(!IsMx42||!Mx42Integration.Supports(Mx42Capability.SceneSnapshot))return;
        for(int slot=0;slot<11;slot++)
        {
            uint code=active.GetEffect(slot).Code;
            if((EqModels==0&&UniversalEq(code,6))||(EqModels!=7&&IsPeqCode(code))){
                ObserveLayouts(active,await Mx42SceneUsb.Read());
                return;
            }
            var id=Identity(slot,code);
            if(!id.Known||id.IsNone)continue;
            bool unknownNam=id.EffectiveFamily==11&&!namEq.HasValue;
            if(unknownNam||(Chorus(id)&&!stereoIn[id.Ordinal].HasValue))
            {
                ObserveLayouts(active,await Mx42SceneUsb.Read());
                return;
            }
        }
    }
    void ObserveLayouts(PresetDocument active,Mx42SceneSnapshot snapshot,bool file=false)
    {
        if(snapshot.Slot!=active.Index)throw new IOException("Active preset changed during effect discovery.");
        int models=DetectEq(active,snapshot,file);
        var stereo=(bool?[])stereoIn.Clone();
        var eq=namEq;
        for(int slot=0;slot<11;slot++)
        {
            var effect=active.GetEffect(slot);
            var id=Identity(slot,effect.Code);
            if(!id.Known||id.IsNone)continue;
            bool nam=id.EffectiveFamily==11;
            if(!nam&&!Chorus(id))continue;
            if(snapshot.Key(slot)!=((uint)id.EffectiveFamily<<24|(uint)id.Ordinal))
                throw new IOException("Scene identity changed during effect discovery. Read the GP-200 again.");
            int count=nam?2:stereoSlots[id.Ordinal];
            int chain=slot==10?SceneLayout.ChainMask:0;
            int mask=snapshot.Mask(slot);
            bool extended=mask==(chain|((1<<(nam?5:count+1))-1));
            bool? known=nam?eq:stereo[id.Ordinal];
            if((!extended&&mask!=(chain|((1<<count)-1)))||
               (nam&&extended&&BitConverter.SingleToUInt32Bits(effect.Parameters[5])!=0x45514e31u)||
               (known.HasValue&&known!=extended))
                throw new InvalidDataException($"Unsupported Scene mask 0x{mask:X4} in slot {slot+1}.");
            if(nam)eq=extended;else stereo[id.Ordinal]=extended;
        }
        SetEq(models);namEq=eq;stereo.CopyTo(stereoIn,0);
    }

    // Only called on a private file catalog. R214 S2 NOR table at 0x5C81A8,
    // stride 72. Native CAB codes are stable, relocated CABs use table indices.
    internal void ConfigureSceneFile(PresetDocument live,Mx42SceneSnapshot snapshot)
    {
        if(!IsMx42)throw new NotSupportedException("Open Scene files using the Custom profile.");
        int[] cabOrder=[0,1,2,20,11,3,4,18,27,22,30,17,14,19,31,32,33,34,48,43,
            8,15,5,6,7,16,10,13,36,9,25,12,21,23,24,26,28,29,35,37,38,39,40,41,
            42,44,45,46,47,49,50,55,51,57,53,54,52,56,59,58];
        uint cab=live.GetEffect(5).Code;
        // Preserve the template order for legacy files that explicitly identify it.
        int legacy=Array.IndexOf(mxCabBaseline,cab);
        if(legacy<0||legacy>=cabOrder.Length||cabOrder[legacy]==legacy||snapshot.Key(5)!=(0x05000000u|(uint)legacy))
            ApplyMx42CabMap(cabOrder.Select(i=>mxCabBaseline[i]).Concat(mxCabBaseline.Skip(cabOrder.Length)).ToArray());
        ObserveLayouts(live,snapshot,true);
    }
    internal int SceneMask(int slot,uint code)
    {
        var algorithm=Find(slot,code)??throw new InvalidDataException("Unknown Scene algorithm.");
        int mask=slot==10?SceneLayout.ChainMask:0;
        foreach(var p in algorithm.Parameters)mask|=1<<p.Slot;
        return mask;
    }
    internal AlgorithmInfo? MxFind(int slot,uint code)
    {
        var id=Identity(slot,code);if(!id.Known)return null;
        var algorithm=id.IsNone?new AlgorithmInfo(FamilyNames[id.EffectiveFamily],code,"NONE",[],null){ResourceName="NONE"}:mxAlgorithms[(id.EffectiveFamily,id.Ordinal)];
        if(id is {EffectiveFamily:6,Ordinal:6,IsNone:false}&&slot==10)algorithm=peqVol;
        if(id.EffectiveFamily==11&&!id.IsNone)
        {
            algorithm=algorithm with{Name=Mx42NamLabels[id.Ordinal]};
            if(namEq==true)
            {
                var input=algorithm.Parameters[0];
                algorithm=algorithm with{Parameters=[input,input with{Slot=2,Name="Bass"},input with{Slot=3,Name="Middle"},input with{Slot=4,Name="Treble"},algorithm.Parameters[1]]};
            }
        }
        if(Chorus(id)&&stereoIn[id.Ordinal]==true)
        {
            int index=stereoSlots[id.Ordinal];
            algorithm=algorithm with{Parameters=[..algorithm.Parameters,stereoSwitch with{Slot=index}],StereoSlot=index};
        }
        return algorithm with{Code=code,PhysicalSlot=slot,FamilyId=id.EffectiveFamily,Ordinal=id.Ordinal,IsNone=id.IsNone};
    }
    public AlgorithmInfo[] ForFamily(int slot,int family)
    {
        if(!IsMx42)return ForModule(slot);
        if(slot is <0 or >10||family is <0 or >11)throw new ArgumentOutOfRangeException();
        return Enumerable.Range(0,mxCounts[family]+1).Select(i=>MxFind(slot,WireCode(slot,family,i))!).ToArray();
    }
    public uint WireCode(int slot,int family,int ordinal)
    {
        if(!IsMx42||slot is <0 or >10||family is <0 or >11||ordinal<0||ordinal>mxCounts[family])throw new ArgumentOutOfRangeException();
        if(family==11)return 0xea0b0000u|(uint)ordinal;
        return family==slot&&ordinal<mxCounts[family]?mxAlgorithms[(family,ordinal)].Code:0xe9000000u|((uint)family<<16)|(uint)EqOrdinal(family,ordinal);
    }
    public AlgorithmInfo[] ForEffect(int slot,uint code)=>IsMx42&&Identity(slot,code) is {Known:true} id?ForFamily(slot,id.EffectiveFamily):ForModule(slot);
    public string FamilyLabel(int slot,uint code)=>IsMx42?(Identity(slot,code) is {Known:true} id?FamilyNames[id.EffectiveFamily]:"UNKNOWN"):PresetDocument.Modules[slot];
    public static bool ControlWord(Catalog catalog,int module,int slot)=>catalog.IsMx42&&module==10&&(catalog.IsMx42?slot is 13 or 14:slot is >=12 and <=14);
    internal void InvalidateMx42DeviceNames()
    {
        if(!IsMx42)return;
        Mx42NamLabels=Enumerable.Range(1,32).Select(i=>$"NAM {i:00} Â· installed name unknown").ToArray();
    }
    internal void AcceptMx42DeviceNames(string[] labels)
    {
        if(!IsMx42||labels.Length!=32)throw new InvalidDataException("Invalid NAM device labels");
        Mx42NamLabels=labels;
    }
    internal void UpdateMxName(int family,uint nativeCode,string name)
    {
        foreach(var key in mxAlgorithms.Where(p=>p.Key.family==family&&p.Value.Code==nativeCode).Select(p=>p.Key).ToArray())mxAlgorithms[key]=mxAlgorithms[key] with{Name=name};
        if(family==5&&mxCabTemplates.TryGetValue(nativeCode,out var template))mxCabTemplates[nativeCode]=template with{Name=name};
    }
    // CAB code low bits are stable native IDs, not ordinals. Only a complete
    // device table can reorder templates and the universal CAB/NONE namespace.
    internal void ApplyMx42CabMap(IReadOnlyList<uint> ids)
    {
        if(!IsMx42||ids.Count is <1 or >256||ids.Distinct().Count()!=ids.Count||ids.Any(id=>!mxCabTemplates.ContainsKey(id)))throw new InvalidDataException("Invalid or unsupported complete MX42 CAB identity map.");
        var rows=ids.Select(id=>mxCabTemplates[id]).ToArray();
        foreach(var key in mxAlgorithms.Keys.Where(k=>k.family==5).ToArray())mxAlgorithms.Remove(key);
        for(int i=0;i<rows.Length;i++)mxAlgorithms.Add((5,i),rows[i]);
        mxCounts[5]=rows.Length;mxObservedCabSceneKeys.Clear();HasMx42DeviceCabMap=true;
    }
    internal void ClearDeviceCabMap()
    {
        if(!IsMx42)return;
        foreach(var key in mxAlgorithms.Keys.Where(k=>k.family==5).ToArray())mxAlgorithms.Remove(key);
        for(int i=0;i<mxCabBaseline.Length;i++)mxAlgorithms.Add((5,i),mxCabTemplates[mxCabBaseline[i]]);
        mxCounts[5]=mxCabBaseline.Length;mxObservedCabSceneKeys.Clear();HasMx42DeviceCabMap=false;
    }
    internal uint SceneKeyForIdentity(int slot,uint code)
    {
        var id=Identity(slot,code);if(!id.Known)throw new InvalidDataException("Unknown MX42 identity in Scene context.");
        if(EqModels==0&&UniversalEq(code,6))throw new InvalidDataException("EQ catalog not identified. Read an EQ NONE preset on the pedal before restoring Scenes.");
        if(!HasMx42DeviceCabMap&&slot==5&&id.EffectiveFamily==5&&!id.IsNone&&(code>>24)==0x0a)
        {
            if(mxObservedCabSceneKeys.TryGetValue(code,out uint observed))return observed;
            if(Mx42Integration.Supports(Mx42Capability.SceneSnapshot))throw new NotSupportedException("This firmware does not publish the complete CAB map. Read a stable live Scene context to verify this CAB identity before exporting or copying; no write was sent.");
        }
        return (uint)id.EffectiveFamily<<24|(uint)id.Ordinal;
    }
    // Called only by the stable USB capture path, never by bundle/file import.
    // One observed legacy native CAB pair does not reorder the catalog or grant
    // any unobserved code an ordinal. New connections discard all such pairs.
    internal void ObserveCabSceneKeys(PresetDocument before,Mx42SceneSnapshot snapshot,PresetDocument after)
    {
        if(!IsMx42||HasMx42DeviceCabMap)return;
        var data=snapshot.ToBytes();
        if(before.Index!=snapshot.Slot||before.Index!=after.Index||!PresetComparison.EquivalentFunctional(before,after,this)||!Mx42PresetBundle.SameWords(before,after)||!before.Chain.SequenceEqual(data.AsSpan(77,11).ToArray())||data[88]!=before.RoutingRaw[0]||data[89]!=before.RoutingRaw[1]||data[92]!=before.FxLoopMode||!Mx42PresetBundle.SameWords(before,snapshot.ApplySceneWords(before,3480)))throw new InvalidDataException("CAB identity observation requires an unchanged live preset and Scene context.");
        var candidate=new Dictionary<uint,uint>(mxObservedCabSceneKeys);
        for(int slot=0;slot<11;slot++)
        {
            uint code=before.GetEffect(slot).Code;if(after.GetEffect(slot).Code!=code)throw new InvalidDataException("CAB observation changed algorithm identity.");
            var id=Identity(slot,code);uint key=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(94+4*slot));
            if(!id.Known||data[66+slot]!=(key&65535))throw new InvalidDataException("Invalid Scene selection identity for CAB observation.");
            int expectedMask=SceneMask(slot,code);
            if(BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(138+2*slot))!=expectedMask)throw new InvalidDataException("CAB observation ownership mask differs.");
            if(slot==5&&id.EffectiveFamily==5&&!id.IsNone&&(code>>24)==0x0a)
            {
                if((key>>24)!=5||(key&0x00ffffff)>=mxCounts[5]||candidate.TryGetValue(code,out uint old)&&old!=key||candidate.Any(pair=>pair.Key!=code&&pair.Value==key))throw new InvalidDataException("Conflicting or invalid native CAB Scene identity.");
                candidate[code]=key;
            }
            else if(key!=((uint)id.EffectiveFamily<<24|(uint)id.Ordinal))throw new InvalidDataException("Non-CAB Scene identity differs during CAB observation.");
        }
        mxObservedCabSceneKeys.Clear();foreach(var pair in candidate)mxObservedCabSceneKeys.Add(pair.Key,pair.Value);
    }
}

public sealed record Mx42ChainConfig(int Start,int Split,int End,int Align,bool Inverted,float Blend)
{
    public static Mx42ChainConfig Decode(uint word,float blend)
    {
        var c=new Mx42ChainConfig((int)(word>>8)&15,(int)(word>>12)&15,(int)(word>>16)&15,(int)(word&127)-32,(word&128)!=0,blend);
        if((word&0xfff00000)!=0x43400000||!c.Valid)throw new InvalidDataException("Invalid MX42 CHAIN packed word/BLEND.");return c;
    }
    public bool Valid=>Start>=0&&Start<=Split&&Split<=End&&End<=11&&Align is >=-32 and <=32&&float.IsFinite(Blend)&&Blend is >=0 and <=100;
    public uint Pack()=>Valid?0x43400000u|((uint)End<<16)|((uint)Split<<12)|((uint)Start<<8)|(Inverted?128u:0)|(uint)(Align+32):throw new InvalidDataException("Invalid MX42 CHAIN config.");
    public static Mx42ChainConfig Read(PresetDocument p)
    {var e=p.GetEffect(10);return Decode(BitConverter.SingleToUInt32Bits(e.Parameters[13]),e.Parameters[14]);}
    public void Write(PresetDocument p)
    {
        var e=p.GetEffect(10);var v=e.Parameters.ToArray();v[13]=BitConverter.UInt32BitsToSingle(Pack());v[14]=Blend;p.SetEffect(10,e.Enabled,v);
    }
    public static Mx42ChainConfig GetOrDefault(PresetDocument p)
    {try{return Read(p);}catch(InvalidDataException){int s=p.RoutingRaw[0],r=p.RoutingRaw[1],split=ChainRouting.Extended(p.FxLoopMode)?p.FxLoopMode&15:s;return new(s,split,r,0,false,50);}}
}



