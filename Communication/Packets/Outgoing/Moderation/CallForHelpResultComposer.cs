using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Moderation;

/// <summary>Tells the player how their call for help went: 0 sent, 1 too many open calls, 2 abusive calls.</summary>
public sealed class CallForHelpResultComposer(int result, string message = "") : IServerPacket
{
    public const int Sent = 0;

    public uint MessageId => ServerPacketHeader.CallForHelpResultComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(result);
        packet.WriteString(message);
    }
}
