namespace Gp200.Replica;

internal static class ChainFx
{
    internal const uint Series=0x58470000, Parallel=0x58460000;
    // HELLO has no CHAIN+FX bit. Never replace an unrecognized routing word.
    internal static bool Available(uint word,bool observed)=>Mode(word)!=0||(word==0&&observed);
    internal static int Length(Mx42ChainConfig c,int g)=>g switch{0=>c.Start,1=>c.Split-c.Start,2=>c.End-c.Split,3=>11-c.End,_=>-1};
    internal static bool ValidPair(int s,int r){
        int a=s>>4,b=r>>4;
        return a<4&&b<4&&(s&15)<=11&&(r&15)<=11&&(a==b?s<=r:a!=3&&b!=0);
    }
    internal static uint Mode(uint word){
        uint tag=word&0xffff0000;
        return (tag==Series||tag==Parallel)&&ValidPair((byte)word,(byte)(word>>8))?tag:0;
    }
    internal static uint Merge(uint original,uint desired,uint current,Mx42ChainConfig cuts){
        if(original==desired)return current;
        uint merged=current;
        foreach(uint mask in new uint[]{0xffff0000,0xff00,0xff}){
            if(((original^desired)&mask)==0&&Mode(original)!=0&&desired!=0)continue;
            if(((current^original)&mask)!=0&&((current^desired)&mask)!=0)throw new IOException("Loop routing changed on GP-200. Reopen the panel.");
            merged=(merged&~mask)|(desired&mask);
        }
        if(merged==0)return 0;
        if(Mode(merged)==0)throw new IOException("Invalid SEND/RETURN order.");
        foreach(int shift in new[]{0,8}){
            byte point=(byte)(merged>>shift);
            if((point&15)>Length(cuts,point>>4))throw new IOException("CHAIN cuts changed. Reopen the panel.");
        }
        return merged;
    }
}
