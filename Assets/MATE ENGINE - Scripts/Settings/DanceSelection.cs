// Keep the original PET_DANCING slot numbers so saved filters remain valid.
// The v1 format reserved bits 17 and above for the removed dance group.
internal static class DanceSelection
{
    internal const int Slots=17;
    internal static int Selected(int saved,int available)=>
        (saved<0?available:saved&available)&((1<<Slots)-1);
    internal static int Size(int mask){
        int n=0;
        for(int m=mask;m>0;m&=m-1)n++;
        return n;
    }
    internal static int Pick(int mask,int ordinal){
        if(ordinal<0)return -1;
        for(int i=0;i<Slots;i++)
            if((mask&(1<<i))!=0 && ordinal--==0)return i;
        return -1;
    }
    internal static int Next(int mask,int start){
        for(int i=0;i<Slots;i++){
            int index=(start+i)%Slots;
            if((mask&(1<<index))!=0)return index;
        }
        return -1;
    }
    internal static string Clip(int index)=>index==0?"PET_DANCING":"PET_DANCING_"+(index+1);
}
