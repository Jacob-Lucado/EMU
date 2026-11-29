using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Quests;

/// <summary>
/// Hears every progress action a player makes, the same actions reward tracks and daily tasks count, plus achievement
/// unlocks. Plugins use it to count their own tasks.
/// </summary>
[Singleton]
public interface IProgressListener
{
    void Progressed(GameClient session, string actionType, int amount, string? parameter);
}
