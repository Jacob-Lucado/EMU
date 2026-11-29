using Plus.HabboHotel.Friends;
using Plus.HabboHotel.Users.Grants;

namespace Plus.Communication.RCON.Commands.User;

internal class WebFriendCommand(IWebFriendService friends) : IAcknowledgedRconCommand
{
    public string Description => "This command is used to send, accept, decline or remove a friend for a user from the website.";

    public string Key => "web_friend";
    public string Parameters => "%action% %userId% %otherUserId%";

    public Task<GrantOutcome> Execute(string[] parameters)
    {
        if (parameters is not { Length: 3 } || !int.TryParse(parameters[1], out var userId) || !int.TryParse(parameters[2], out var otherId)) {
            return Task.FromResult(GrantOutcome.Fail(GrantOutcome.InvalidPayload));
        }

        return parameters[0] switch
        {
            "request" => friends.Request(userId, otherId),
            "accept" => friends.Accept(userId, otherId),
            "decline" => friends.Decline(userId, otherId),
            "remove" => friends.Remove(userId, otherId),
            _ => Task.FromResult(GrantOutcome.Fail(GrantOutcome.InvalidPayload)),
        };
    }
}
