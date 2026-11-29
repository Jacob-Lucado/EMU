using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Rooms;

/// <summary>
/// Runs after a user has entered a room and the room has sent its entry data, so the client already shows the room.
/// Plugins use it to send their own room state.
/// </summary>
[Singleton]
public interface IRoomEntryListener
{
    void Entered(GameClient session, Room room);
}
