using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Rooms.Chat;

/// <summary>
/// Runs after a room chat or shout has passed every check and was said in the room. The message is the filtered text
/// the room saw. Plugins use it to react to chat.
/// </summary>
[Singleton]
public interface IRoomChatListener
{
    void Said(GameClient session, Room room, string message, bool shout);
}
