using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace MuTimer;
public sealed record ServerObservation(int Group,int Index,string Realm)
{
    public string? Key=>Realm.Equals("Asgard",StringComparison.OrdinalIgnoreCase)&&Index is >=1 and <=3?new[]{"main","sub1","sub2"}[Index-1]:null;
    public string Label=>Key switch{"main"=>"Main","sub1"=>"Sub1","sub2"=>"Sub2",_=>"Server "+Index};
    public object Wire()=>new{key=Key,label=Label,realm=Realm,index=Index,group=Group};
}
public static class ServerParser
{
    // Exact selection handler 005af8b0: realm record stride 0x21e; selected slot = connectCode % 20 + 1.
    public static uint SelectedGroup=>BlessClientProfile.Current.ServerGroup;
    public static uint SelectedIndex=>BlessClientProfile.Current.ServerIndex;
    public static uint Names=>BlessClientProfile.Current.ServerNames;
    public static ServerObservation? Read(Func<uint,int,byte[]> read)
    {
        int group=BlessMemoryParser.Int32(read(SelectedGroup,4),0),index=BlessMemoryParser.Int32(read(SelectedIndex,4),0);
        if(group is <0 or >30||index is <1 or >20)return null;
        var a=read(Names+(uint)(group*0x21e),32);var b=read(Names+(uint)(group*0x21e),32);
        string? name=BlessMemoryParser.AsciiName(b);
        if(!a.AsSpan().SequenceEqual(b)||name is null||name.Length>31||group!=BlessMemoryParser.Int32(read(SelectedGroup,4),0)||index!=BlessMemoryParser.Int32(read(SelectedIndex,4),0))return null;
        return new(group,index,name);
    }
}
