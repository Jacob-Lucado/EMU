using Plus.HabboHotel.Users.Grants;

namespace Plus.Communication.RCON.Commands.User;

internal class DeliverUserFurniCommand(IWebFurniService furni) : IAcknowledgedRconCommand
{
    public string Description => "This command is used to deliver furni bought on the website to a user, online or offline, once per key.";

    public string Key => "deliver_user_furni";
    public string Parameters => "%userId% %idempotencyKey% %baseId% %amount%";

    public Task<GrantOutcome> Execute(string[] parameters)
    {
        if (parameters is not { Length: 4 } || !int.TryParse(parameters[0], out var userId) || !int.TryParse(parameters[2], out var baseId) ||
            !int.TryParse(parameters[3], out var amount)) {
            return Task.FromResult(GrantOutcome.Fail(GrantOutcome.InvalidPayload));
        }

        return furni.Deliver(userId, parameters[1], baseId, amount);
    }
}
