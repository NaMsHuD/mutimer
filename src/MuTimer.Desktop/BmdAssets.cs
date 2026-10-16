using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MuTimer;

public sealed record BmdVertex(int node,float[] p);
public sealed record BmdNormal(int node,float[] n);
public sealed record BmdFace(int[] v,int[] n,int[] uv);
public sealed record BmdMesh(BmdVertex[] vertices,BmdNormal[] normals,float[][] uv,BmdFace[] faces,string texture);
public sealed record BmdBone(string name,int parent,float[][] positions,float[][] rotations,bool dummy);
public sealed record BmdModel(BmdMesh[] meshes,BmdBone[] bones,int keys,int action,int version);
public static class BmdAssets
{
    // Standard BMD 10/12 file-format reader, based on the public MuMain loader.
    // Operates on data files only; no process code or game render hooks.
    public static BmdModel Parse(byte[] file,int action=0)
    {
        if(file.Length is <42 or >16*1024*1024||file[0]!='B'||(file[1]!='M'&&file[1]!='m')||(file[2]!='D'&&file[2]!='d'))throw new InvalidDataException("Invalid or oversized BMD model.");
        int version=file[3];byte[] data;
        if(version==10)data=file[4..];
        else if(version==12){int count=BitConverter.ToInt32(file,4);if(count<38||count>file.Length-8)throw new InvalidDataException("BMD payload length is invalid.");data=new byte[count];byte[] xor={0xd1,0x73,0x52,0xf6,0xd2,0x9a,0xcb,0x27,0x3e,0xaf,0x59,0x31,0x37,0xb3,0xe7,0xa2};int previous=0x5e;for(int i=0;i<count;i++){byte value=file[i+8];data[i]=unchecked((byte)((value^xor[i%16])-previous));previous=(value+0x3d)&255;}}
        else throw new InvalidDataException($"BMD version {version} is unsupported; no format is guessed.");
        using var stream=new MemoryStream(data);using var r=new BinaryReader(stream);
        void Skip(long n){if(n<0||stream.Position+n>stream.Length)throw new InvalidDataException("Truncated BMD data.");stream.Position+=n;}
        int Count(int maximum){int n=r.ReadInt16();if(n<0||n>maximum)throw new InvalidDataException("BMD count exceeds supported limits.");return n;}
        string Text(){byte[] b=r.ReadBytes(32);if(b.Length!=32)throw new InvalidDataException("Truncated BMD text.");int end=Array.IndexOf(b,(byte)0);return Encoding.ASCII.GetString(b,0,end<0?32:end);}
        float[] Vector(){var values=new[]{r.ReadSingle(),r.ReadSingle(),r.ReadSingle()};if(values.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1000000))throw new InvalidDataException("Invalid BMD coordinates.");return values;}
        _=Text();int meshCount=Count(50),boneCount=Count(200),actionCount=Count(400);if(boneCount<1||actionCount<1)throw new InvalidDataException("BMD skeleton/pose unavailable.");
        var meshes=new List<BmdMesh>();int triangles=0;
        for(int m=0;m<meshCount;m++){
            int vc=Count(15000),nc=Count(15000),uc=Count(30000),fc=Count(30000);_=r.ReadInt16();triangles+=fc;if(triangles>200000)throw new InvalidDataException("BMD exceeds 200,000 faces.");
            var vertices=new BmdVertex[vc];for(int i=0;i<vc;i++){int node=r.ReadInt16();Skip(2);var p=Vector();if(node<0||node>=boneCount)throw new InvalidDataException("BMD vertex bone is invalid.");vertices[i]=new(node,p);}
            var normals=new BmdNormal[nc];for(int i=0;i<nc;i++){int node=r.ReadInt16();Skip(2);var n=Vector();Skip(4);if(node<0||node>=boneCount)throw new InvalidDataException("BMD normal bone is invalid.");normals[i]=new(node,n);}
            var uv=new float[uc][];for(int i=0;i<uc;i++){float u=r.ReadSingle(),v=r.ReadSingle();if(!float.IsFinite(u)||!float.IsFinite(v)||Math.Abs(u)>1000||Math.Abs(v)>1000)throw new InvalidDataException("Invalid BMD texture coordinates.");uv[i]=new[]{u,v};}
            var faces=new BmdFace[fc];for(int i=0;i<fc;i++){long start=stream.Position;int polygon=r.ReadByte();Skip(1);if(polygon is not (3 or 4))throw new InvalidDataException("Unsupported BMD polygon.");int[] ReadIndices(int max){var all=Enumerable.Range(0,4).Select(_=>(int)r.ReadInt16()).ToArray();if(all.Take(polygon).Any(n=>n<0||n>=max))throw new InvalidDataException("Invalid BMD face index.");return all.Take(polygon).ToArray();}faces[i]=new(ReadIndices(vc),ReadIndices(nc),ReadIndices(uc));Skip(64-(stream.Position-start));}
            string texture=Text();if(texture.Contains('/')||texture.Contains('\\')||texture.Contains(".."))throw new InvalidDataException("Invalid BMD texture path.");meshes.Add(new(vertices,normals,uv,faces,texture));
        }
        int[] keys=new int[actionCount];for(int i=0;i<actionCount;i++){keys[i]=Count(500);byte locked=r.ReadByte();if(locked>1)throw new InvalidDataException("Invalid BMD action flags.");if(locked==1)Skip(keys[i]*12L);}
        if(action<0||action>=actionCount||keys[action]<1)action=0;if(keys[action]<1)throw new InvalidDataException("BMD idle pose has no keys.");
        var bones=new BmdBone[boneCount];for(int i=0;i<boneCount;i++){
            byte dummy=r.ReadByte();if(dummy>1)throw new InvalidDataException("Invalid BMD bone flags.");if(dummy==1){bones[i]=new("dummy_"+i,-1,new[]{new float[3]},new[]{new float[3]},true);continue;}
            string name=Text();int parent=r.ReadInt16();if(parent>=i||parent< -1)throw new InvalidDataException("BMD bone hierarchy is invalid.");float[][] positions=Array.Empty<float[]>(),rotations=Array.Empty<float[]>();
            for(int a=0;a<actionCount;a++){if(a==action){positions=Enumerable.Range(0,keys[a]).Select(_=>Vector()).ToArray();rotations=Enumerable.Range(0,keys[a]).Select(_=>Vector()).ToArray();}else Skip(keys[a]*24L);}
            bones[i]=new(name,parent,positions,rotations,false);
        }
        if(stream.Position!=stream.Length)throw new InvalidDataException("BMD contains an unsupported trailing layout.");return new(meshes.ToArray(),bones,keys[action],action,version);
    }
}

public sealed record GameBmdPart(string file,int slot,int? attachment,BmdModel model,Dictionary<string,object> textures);
public sealed record GameBmdAppearance(BmdModel? skeleton,GameBmdPart[] parts,string[] missing,string source);
public static class GameCharacterAssets
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Dictionary<string,string[]>> catalogs=new(StringComparer.OrdinalIgnoreCase);
    private static string Identity(string name,int meshes,int bones,int actions)=>$"{name}|{meshes}|{bones}|{actions}";
    private static Dictionary<string,string[]> Catalog(string folder)=>catalogs.GetOrAdd(folder,root=>{
        var found=new Dictionary<string,List<string>>();int count=0;
        foreach(string dir in new[]{"Data/Player","Data/Item","Data/Custom"}){
            string path=Path.Combine(root,dir);if(!Directory.Exists(path))continue;
            foreach(string file in Directory.EnumerateFiles(path,"*",SearchOption.AllDirectories).Where(p=>Path.GetExtension(p).Equals(".bmd",StringComparison.OrdinalIgnoreCase))){
                if(++count>3000)throw new InvalidDataException("Game model catalogue exceeds supported size.");
                try{using var stream=File.OpenRead(file);if(stream.Length is <46 or >16*1024*1024)continue;byte[] prefix=new byte[46];stream.ReadExactly(prefix);if(prefix[0]!='B'||(prefix[1]!='M'&&prefix[1]!='m')||(prefix[2]!='D'&&prefix[2]!='d'))continue;byte[] header;
                    if(prefix[3]==10)header=prefix[4..42];else if(prefix[3]==12){if(BitConverter.ToInt32(prefix,4)<38||BitConverter.ToInt32(prefix,4)>stream.Length-8)continue;header=new byte[38];byte[] xor={0xd1,0x73,0x52,0xf6,0xd2,0x9a,0xcb,0x27,0x3e,0xaf,0x59,0x31,0x37,0xb3,0xe7,0xa2};int previous=0x5e;for(int i=0;i<header.Length;i++){byte value=prefix[i+8];header[i]=unchecked((byte)((value^xor[i%16])-previous));previous=(value+0x3d)&255;}}else continue;
                    string? name=BlessMemoryParser.AsciiName(header.AsSpan(0,32));if(name is null)continue;string id=Identity(name,BitConverter.ToInt16(header,32),BitConverter.ToInt16(header,34),BitConverter.ToInt16(header,36));if(!found.TryGetValue(id,out var files))found[id]=files=new();files.Add(Path.GetRelativePath(root,file).Replace('\\','/'));
                }catch(IOException){}
            }
        }
        return found.ToDictionary(p=>p.Key,p=>p.Value.ToArray());
    });
    public static GameBmdAppearance Read(string folder,JsonElement player,string mappingsFile)
    {
        var missing=new List<string>();var parts=new List<GameBmdPart>();BmdModel? skeleton=null;
        string PathFor(string relative){relative=relative.Replace('\\','/');if(!relative.StartsWith("Data/",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(p=>p is ".." or "."||p.Contains(':'))||Path.IsPathRooted(relative))throw new InvalidDataException("Invalid game asset path.");string path=Path.Combine(folder,relative.Replace('/',Path.DirectorySeparatorChar));if(File.Exists(path))return path;string dir=Path.GetDirectoryName(path)!;return Directory.Exists(dir)?Directory.EnumerateFiles(dir).FirstOrDefault(p=>Path.GetFileName(p).Equals(Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))??path:path;}
        byte[] Bytes(string relative,int max=16*1024*1024){string path=PathFor(relative);var info=new FileInfo(path);if(!info.Exists||info.Length>max)throw new InvalidDataException("Asset missing or oversized: "+relative);return File.ReadAllBytes(path);}
        try{skeleton=BmdAssets.Parse(Bytes("Data/Player/player.bmd"),player.GetProperty("class_id").GetInt32()==2?1:0);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){missing.Add(e.Message);return new(null,Array.Empty<GameBmdPart>(),missing.ToArray(),"Installed client data");}
        using var map=JsonDocument.Parse(File.ReadAllBytes(mappingsFile));var mappings=map.RootElement.GetProperty("items").EnumerateArray().ToArray();
        JsonElement[] Matches(JsonElement item){int type=item.GetProperty("type").GetInt32();string? name=item.GetProperty("name").GetString();var exact=mappings.Where(m=>m.GetProperty("type").GetInt32()==type&&string.Equals(m.GetProperty("name").GetString(),name,StringComparison.OrdinalIgnoreCase)).ToArray();return exact.Length==1?exact:mappings.Where(m=>m.GetProperty("type").GetInt32()==type).ToArray();}
        void Add(string file,int slot,int? attachment,string[] textureFolders){
            try{
                var model=BmdAssets.Parse(Bytes(file));var textures=new Dictionary<string,object>();
                foreach(string name in model.meshes.Select(m=>m.texture).Distinct()){
                    if(name.StartsWith("hid",StringComparison.OrdinalIgnoreCase))continue;
                    string extension=Path.GetExtension(name),stored=Path.ChangeExtension(name,extension.Equals(".jpg",StringComparison.OrdinalIgnoreCase)?".OZJ":extension.Equals(".tga",StringComparison.OrdinalIgnoreCase)?".OZT":extension);
                    byte[]? bytes=null;foreach(string dir in textureFolders){try{bytes=Bytes("Data/"+dir+"/"+stored,8*1024*1024);break;}catch(IOException){}}
                    if(bytes is null){missing.Add(file+" · texture "+stored+" unavailable");continue;}
                    if(extension.Equals(".jpg",StringComparison.OrdinalIgnoreCase)){if(bytes.Length<27||bytes[24]!=0xff||bytes[25]!=0xd8)throw new InvalidDataException("Unsupported OZJ texture: "+stored);textures[name]=new{format="jpeg",content=Convert.ToBase64String(bytes[24..])};}
                    else if(extension.Equals(".tga",StringComparison.OrdinalIgnoreCase)){if(bytes.Length<22)throw new InvalidDataException("Invalid OZT texture.");textures[name]=new{format="tga",content=Convert.ToBase64String(bytes[4..])};}
                    else missing.Add(file+" · unsupported texture "+name);
                }
                parts.Add(new(file,slot,attachment,model,textures));
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){missing.Add(e.Message);}
        }
        if(player.TryGetProperty("render_model",out var rendered)&&rendered.ValueKind==JsonValueKind.Object&&rendered.TryGetProperty("parts",out var actualParts)){
            var catalog=Catalog(folder);
            foreach(var part in actualParts.EnumerateArray()){
                int slot=part.GetProperty("slot").GetInt32();string id=Identity(part.GetProperty("model_name").GetString()!,part.GetProperty("meshes").GetInt32(),part.GetProperty("bones").GetInt32(),part.GetProperty("actions").GetInt32());
                if(!catalog.TryGetValue(id,out var files)){missing.Add("Rendered slot "+slot+" · local asset identity missing");continue;}
                // Custom sets often reuse an exporter header across several different
                // pieces. The native slot and the observed item narrow that header down.
                string[] slotFiles=files.Where(f=>slot switch{
                    2=>Path.GetFileName(f).Contains("helm",StringComparison.OrdinalIgnoreCase),
                    3=>Path.GetFileName(f).Contains("armor",StringComparison.OrdinalIgnoreCase),
                    4=>Path.GetFileName(f).Contains("pant",StringComparison.OrdinalIgnoreCase),
                    5=>Path.GetFileName(f).Contains("glove",StringComparison.OrdinalIgnoreCase),
                    6=>Path.GetFileName(f).Contains("boot",StringComparison.OrdinalIgnoreCase),
                    _=>true}).ToArray();
                string? file=slotFiles.Length==1?slotFiles[0]:null;int modelId=part.GetProperty("model_id").GetInt32();
                var observedItem=player.GetProperty("equipment").GetProperty("items").EnumerateArray().FirstOrDefault(i=>i.GetProperty("slot").GetInt32()==slot);
                if(file is null&&observedItem.ValueKind!=JsonValueKind.Object&&slot is >=2 and <=6){int baseStage=Math.Clamp(rendered.GetProperty("raw_class").GetInt32()>>3,0,2);string variant=baseStage==0?"Class":baseStage==1?"Class2":"Class3";string prefix=new[]{"Helm","Armor","Pant","Glove","Boot"}[slot-2],candidate="Data/Player/"+prefix+variant+(player.GetProperty("class_id").GetInt32()+1).ToString("00")+".bmd";file=slotFiles.SingleOrDefault(f=>f.Equals(candidate,StringComparison.OrdinalIgnoreCase));}
                if(file is null&&slot is >=2 and <=6){int skin=modelId-(0x2649+(slot-2)*20);if(skin is >=0 and <=17){string prefix=new[]{"Helm","Armor","Pant","Glove","Boot"}[slot-2],variant=skin<6?"Class":skin<12?"Class2":"Class3",candidate="Data/Player/"+prefix+variant+(skin%6+1).ToString("00")+".bmd";file=files.SingleOrDefault(f=>f.Equals(candidate,StringComparison.OrdinalIgnoreCase));}}
                if(file is null&&observedItem.ValueKind==JsonValueKind.Object){var maps=Matches(observedItem);if(maps.Length==1)file=slotFiles.SingleOrDefault(f=>f.Equals(maps[0].GetProperty("file").GetString(),StringComparison.OrdinalIgnoreCase));}
                if(file is null){missing.Add("Rendered slot "+slot+" · local asset identity ambiguous");continue;}
                string relativeDir=Path.GetDirectoryName(file)!.Replace('\\','/')[5..];Add(file,slot,slot==0?33:slot==1?42:slot==7?47:null,new[]{relativeDir,"Player","Item","Custom/Player","Custom/Item"});
                if(part.GetProperty("level").GetInt32()>0||part.GetProperty("excellent_flags").GetInt32()!=0)missing.Add("Rendered slot "+slot+" · native enhancement shaders unavailable");
            }
            // This client can omit unchanged equipment from its small native render-part
            // table. Fill every still-missing visible slot from the separately verified
            // equipment table before considering a class-body fallback.
            foreach(var item in player.GetProperty("equipment").GetProperty("items").EnumerateArray()){
                int slot=item.GetProperty("slot").GetInt32();if(slot is <0 or >7||parts.Any(p=>p.slot==slot))continue;var maps=Matches(item);string? name=item.GetProperty("name").GetString();
                if(maps.Length!=1){missing.Add((string.IsNullOrWhiteSpace(name)?"Item #"+item.GetProperty("type").GetInt32():name)+" · equipped model mapping unavailable");continue;}
                var mapping=maps[0];Add(mapping.GetProperty("file").GetString()!,slot,slot==0?33:slot==1?42:slot==7?47:null,mapping.GetProperty("textures").EnumerateArray().Select(v=>v.GetString()!).ToArray());
                if(item.GetProperty("level").GetInt32()>0||item.GetProperty("excellent_flags").GetInt32()!=0||item.GetProperty("ancient_version").GetInt32()!=0)missing.Add((string.IsNullOrWhiteSpace(name)?"Item #"+item.GetProperty("type").GetInt32():name)+" · native enhancement/variant shader effects unavailable");
            }
            // Keep the character assembled if an unequipped or unavailable body slot remains.
            int fallbackClass=player.GetProperty("class_id").GetInt32();int stage=Math.Clamp(rendered.GetProperty("raw_class").GetInt32()>>3,0,2);
            string fallbackVariant=stage==0?"Class":stage==1?"Class2":"Class3";
            string[] fallbackBody={"Helm","Armor","Pant","Glove","Boot"};
            for(int slot=2;slot<=6;slot++)if(!parts.Any(p=>p.slot==slot)){string prefix="Data/Player/"+fallbackBody[slot-2],suffix=(fallbackClass+1).ToString("00")+".bmd",file=prefix+fallbackVariant+suffix;if(!File.Exists(PathFor(file)))file=prefix+"Class"+suffix;Add(file,slot,null,new[]{"Player"});}
            missing.Add("Native glow, cloth and particle shaders remain unavailable.");return new(skeleton,parts.ToArray(),missing.Distinct().ToArray(),"Installed client assets · observed gear with base-body fallback");
        }
        int classId=player.GetProperty("class_id").GetInt32();var items=player.GetProperty("equipment").GetProperty("items").EnumerateArray().ToArray();
        foreach(var item in items){int type=item.GetProperty("type").GetInt32(),slot=item.GetProperty("slot").GetInt32();string? name=item.GetProperty("name").GetString();
            if(slot>7){missing.Add((name??"Item #"+type)+" · accessory/pet visual attachment unavailable");continue;}
            var matches=Matches(item);
            if(matches.Length!=1){missing.Add((name??"Item #"+type)+" · custom model mapping unavailable");continue;}
            var mapping=matches[0];Add(mapping.GetProperty("file").GetString()!,slot,slot==0?33:slot==1?42:slot==7?47:null,mapping.GetProperty("textures").EnumerateArray().Select(v=>v.GetString()!).ToArray());
            if(item.GetProperty("level").GetInt32()>0||item.GetProperty("excellent_flags").GetInt32()!=0||item.GetProperty("ancient_version").GetInt32()!=0)missing.Add((name??"Item")+" · native enhancement/variant shader effects unavailable");
        }
        string[] body={"Helm","Armor","Pant","Glove","Boot"};for(int slot=2;slot<=6;slot++)if(!items.Any(i=>i.GetProperty("slot").GetInt32()==slot))Add("Data/Player/"+body[slot-2]+"Class"+(classId+1).ToString("00")+".bmd",slot,null,new[]{"Player"});
        missing.Add("Native glow, cloth, aura and particle rules are unavailable; classic bone attachments and asset idle pose require live appearance validation.");
        return new(skeleton,parts.ToArray(),missing.Distinct().ToArray(),"Installed client Data folder · BMD 10/12");
    }
}
