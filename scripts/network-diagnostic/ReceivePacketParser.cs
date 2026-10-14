using System;
using System.Buffers.Binary;
using System.Net;

namespace MuTimer.NetworkDiagnostic;

public sealed record ReceivedSegment(IPAddress Source,int SourcePort,IPAddress Destination,int DestinationPort,int PayloadBytes);

public static class ReceivePacketParser
{
    public static bool IsInbound(ReceivedSegment packet,IPEndPoint local,IPEndPoint remote)
        => packet.Destination.Equals(local.Address)&&packet.DestinationPort==local.Port&&
           packet.Source.Equals(remote.Address)&&packet.SourcePort==remote.Port;

    public static ReceivedSegment? Parse(ReadOnlySpan<byte> packet)
    {
        if(packet.Length<40 || packet[0]>>4!=4 || packet[9]!=6)return null;
        int ipHeader=(packet[0]&15)*4;
        if(ipHeader<20||packet.Length<ipHeader+20)return null;
        int total=BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(2,2));
        if(total<ipHeader+20||total>packet.Length)return null;
        // Fragment reassembly is outside this diagnostic. Never count a partial TCP header.
        if((BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(6,2))&0x3fff)!=0)return null;
        int tcpHeader=(packet[ipHeader+12]>>4)*4;
        if(tcpHeader<20||total<ipHeader+tcpHeader)return null;
        return new(new IPAddress(packet.Slice(12,4)),BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(ipHeader,2)),
            new IPAddress(packet.Slice(16,4)),BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(ipHeader+2,2)),total-ipHeader-tcpHeader);
    }
}
