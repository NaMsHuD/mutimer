using System;
using System.IO;
using System.Text;
namespace MuTimer;
public static class AlertTones
{
    // Small deterministic PCM tones; custom alerts keep their existing validated audio path.
    public static byte[] Create(string choice)
    {
        int rate=22050,count=(int)(rate*(choice=="pulse"?.32:.24));double frequency=choice switch{"bell"=>880,"beep"=>1200,"pulse"=>440,_=>660};
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.ASCII,true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
        for(int i=0;i<count;i++){double t=(double)i/rate,fade=Math.Min(1,t/.008)*Math.Exp(-t*12),pulse=choice=="pulse"&&t>.1&&t<.18?0:1;writer.Write((short)(Math.Sin(2*Math.PI*frequency*t)*5000*fade*pulse));}
        return stream.ToArray();
    }
}
