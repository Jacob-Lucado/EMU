using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.Communication.Packets;

/// <summary>
/// Asked before a signed-in player's packet runs. When any filter returns false the packet is dropped and its handler
/// never runs. Plugins use it to hold a kind of player back from an action, for example a guest from making a room.
/// </summary>
[Singleton]
public interface IIncomingPacketFilter
{
    bool Allows(GameClient session, IPacketEvent packetEvent);
}
