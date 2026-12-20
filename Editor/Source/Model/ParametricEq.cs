namespace Gp200.Replica;

public sealed partial class Catalog
{
    // USB 1.2.5. Keep the six-model baseline catalog intact.
    internal const uint PeqNative=0x0100F082;
    static ParameterInfo Param(int word,string name,string unit,string min,string max,string step,string initial)
        =>new(word,name,"Slider",unit,min+" ... "+max,initial){
            Attributes=new Dictionary<string,string>{{"Min",min},{"Max",max},{"step",step}},IsPeq=true};
    static readonly ParameterInfo[] peqWords=[
        Param(0, "Low Cut", "Hz", "19", "20000", "1", "19"),
        Param(1, "Freq 1", "Hz", "20", "20000", "1", "100"),
        Param(2, "Q 1", "", "0.1", "10", "0.1", "0.71"),
        Param(3, "Gain 1", "dB", "-20", "20", "1", "0"),
        Param(4, "Freq 2", "Hz", "20", "20000", "1", "500"),
        Param(5, "Q 2", "", "0.1", "10", "0.1", "0.71"),
        Param(6, "Gain 2", "dB", "-20", "20", "1", "0"),
        Param(7, "Freq 3", "Hz", "20", "20000", "1", "1000"),
        Param(8, "Q 3", "", "0.1", "10", "0.1", "0.71"),
        Param(9, "Gain 3", "dB", "-20", "20", "1", "0"),
        Param(10, "Freq 4", "Hz", "20", "20000", "1", "5000"),
        Param(11, "Q 4", "", "0.1", "10", "0.1", "0.71"),
        Param(12, "Gain 4", "dB", "-20", "20", "1", "0"),
        Param(13, "High Cut", "Hz", "20", "20001", "1", "20001"),
        Param(14, "Volume", "", "0", "100", "1", "50")
    ];
    static readonly int[] peqOrder=[0,13,14,1,2,3,4,5,6,7,8,9,10,11,12];
    static readonly int[] peqVolOrder=[1,2,3,4,5,6,7,8,9,10,11,12,0];
    static readonly AlgorithmInfo peq=new("EQ",PeqNative,"Parametric EQ",peqOrder.Select(i=>peqWords[i]).ToArray(),null);
    static readonly AlgorithmInfo peqVol=peq with{Parameters=peqVolOrder.Select(i=>peqWords[i]).ToArray()};
    internal static bool IsPeqCode(uint code)=>code==PeqNative||UniversalEq(code,7);
    internal static bool UniversalEq(uint code,int wire)=>(code>>24) is >=0xe5 and <=0xe9&&(code&0xffffff)==(0x60000u|(uint)wire);
    internal static double PeqStep(int word,double value,int delta)
    {
        var p=peqWords[word];
        double change;
        if(p.Unit=="Hz"){
            int factor=(delta>0)^(word==13)?200:40;
            change=Math.Abs(delta)<=2?delta:Math.Truncate(value/20000*factor*delta*delta*delta);
        }
        else change=delta*(Math.Abs(delta)>3?5:1)*(p.Number("step",1)<1?0.1:1);
        return Math.Clamp(value+change,p.Number("Min",0),p.Number("Max",100));
    }
    int configuredEq;
    internal int EqModels {get;private set;}
    internal void ConfigureEq(int models)
    {
        configuredEq=models is 6 or 7?models:0;
        SetEq(configuredEq);
    }
    void SetEq(int models)
    {
        EqModels=models;
        mxCounts[6]=models==7?7:6;
        if(models==7)mxAlgorithms[(6,6)]=peq;
        else mxAlgorithms.Remove((6,6));
    }
    int EqOrdinal(int family,int index)=>family==6&&EqModels==7&&index is 6 or 7?13-index:index;
    // Only the combination of PRST ID, MBS1 key, ordinal and ownership is conclusive.
    int DetectEq(PresetDocument preset,Mx42SceneSnapshot snapshot,bool file)
    {
        int result=file?0:EqModels;
        if(!preset.Chain.SequenceEqual(snapshot.ToBytes().AsSpan(SceneLayout.Order,11).ToArray()))
            throw new InvalidDataException("Preset order changed during Scene discovery.");
        for(int m=0;m<11;m++){
            uint code=preset.GetEffect(m).Code;
            bool none=UniversalEq(code,6);
            if(!none&&!IsPeqCode(code))continue;
            int ordinal=snapshot.Ordinal(m);
            if((code==PeqNative&&m!=6)||snapshot.Key(m)!=(0x06000000u|(uint)ordinal)||
                (none?ordinal is not (6 or 7):ordinal!=6)||
                snapshot.Mask(m)!=(none?(m==10?SceneLayout.ChainMask:0):0x7fff))
                throw new InvalidDataException("EQ preset and Scene identity disagree.");
            int models=none?ordinal:7;
            if(result!=0&&result!=models)throw new InvalidDataException("EQ profile conflict. Check Settings > Device profile.");
            result=models;
        }
        return result==0&&file?configuredEq:result;
    }
}
