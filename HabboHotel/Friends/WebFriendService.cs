using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users.Authentication;
using Plus.HabboHotel.Users.Grants;
using Plus.HabboHotel.Users.Messenger;

namespace Plus.HabboHotel.Friends;

/// <summary>
/// Friend changes made from the website. A player who is online goes through the same workflow as the client, so their
/// friend list updates at once; an offline player's change is stored, and an online other side sees it live.
/// </summary>
public interface IWebFriendService
{
    Task<GrantOutcome> Request(int fromId, int toId);
    Task<GrantOutcome> Accept(int acceptorId, int fromId);
    Task<GrantOutcome> Decline(int acceptorId, int fromId);
    Task<GrantOutcome> Remove(int userId, int friendId);
}

public sealed class WebFriendService(IMessengerFriendMutationService friends, IMessengerDataLoader messengerData, IAccountSessionGate sessionGate,
    IGameClientManager clients) : IWebFriendService
{
    public async Task<GrantOutcome> Request(int fromId, int toId)
    {
        if (fromId <= 0 || toId <= 0 || fromId == toId) {
            return GrantOutcome.Fail(GrantOutcome.InvalidPayload);
        }

        if (Messenger(fromId) is { } sender) {
            var outcome = await friends.SendRequestAsync(sender.Habbo, toId);

            return outcome.Error is { } error ? Failed(error) : GrantOutcome.Success(new { accepted = outcome.Accepted });
        }

        // An offline sender who already has a request from the other player becomes friends with them instead.
        if (await Accept(fromId, toId) is { Succeeded: true }) {
            return GrantOutcome.Success(new { accepted = true });
        }

        using var accounts = await sessionGate.EnterManyAsync([fromId, toId]);

        if (!await messengerData.RegisterFriendRequest(fromId, toId)) {
            return GrantOutcome.Fail("already_requested");
        }

        if (Messenger(toId) is { } target && await messengerData.CreateBuddy(fromId) is { } buddy) {
            target.Messenger.AddFriendRequest(new MessengerRequest { FromId = fromId, ToId = toId, Username = buddy.Username, Figure = buddy.Look });
        }

        return GrantOutcome.Success(new { accepted = false });
    }

    public async Task<GrantOutcome> Accept(int acceptorId, int fromId)
    {
        if (acceptorId <= 0 || fromId <= 0 || acceptorId == fromId) {
            return GrantOutcome.Fail(GrantOutcome.InvalidPayload);
        }

        if (Messenger(acceptorId) is { } acceptor) {
            return await friends.AcceptRequestAsync(acceptor.Habbo, fromId) is { } error ? Failed(error) : GrantOutcome.Success(new { });
        }

        using var accounts = await sessionGate.EnterManyAsync([acceptorId, fromId]);
        var result = await messengerData.AcceptFriendRequest(acceptorId, fromId);

        if (result.Error is { } failure) {
            return Failed(failure);
        }

        if (Messenger(fromId) is { } requester) {
            requester.Messenger.AddFriend(result.To!);
        }

        return GrantOutcome.Success(new { });
    }

    public async Task<GrantOutcome> Decline(int acceptorId, int fromId)
    {
        if (Messenger(acceptorId) is { } acceptor) {
            return await friends.DeclineRequestAsync(acceptor.Habbo, fromId) is { } error ? Failed(error) : GrantOutcome.Success(new { });
        }

        using var accounts = await sessionGate.EnterManyAsync([acceptorId, fromId]);

        return await messengerData.DeleteFriendRequest(fromId, acceptorId) > 0 ? GrantOutcome.Success(new { }) : Failed(FriendRequestError.NoFriendRequest);
    }

    public async Task<GrantOutcome> Remove(int userId, int friendId)
    {
        if (Messenger(userId) is { } user) {
            await friends.RemoveFriendsAsync(user.Habbo, [friendId]);

            return GrantOutcome.Success(new { });
        }

        using var accounts = await sessionGate.EnterManyAsync([userId, friendId]);

        if (await messengerData.DeleteFriendship(userId, friendId) == 0) {
            return GrantOutcome.Fail("not_friends");
        }

        if (Messenger(friendId) is { } other && other.Messenger.GetFriend(userId) is { } buddy) {
            other.Messenger.RemoveFriend(buddy);
        }

        return GrantOutcome.Success(new { });
    }

    private (Users.Habbo Habbo, HabboMessenger Messenger)? Messenger(int userId) =>
        clients.GetClientByUserId(userId)?.GetHabbo() is { Messenger: { } messenger } habbo ? (habbo, messenger) : null;

    private static GrantOutcome Failed(FriendRequestError error) => GrantOutcome.Fail(error switch
    {
        FriendRequestError.FriendLimitReached => "friend_limit",
        FriendRequestError.NoFriendRequest => "no_request",
        FriendRequestError.AlreadyOutstandingFriendRequest => "already_requested",
        _ => error.ToString().ToLowerInvariant(),
    });
}
