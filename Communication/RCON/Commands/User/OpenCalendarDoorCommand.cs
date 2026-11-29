using Plus.HabboHotel.Campaigns;
using Plus.HabboHotel.Users.Grants;

namespace Plus.Communication.RCON.Commands.User;

internal class OpenCalendarDoorCommand(ICampaignCalendarService calendar) : IAcknowledgedRconCommand
{
    public string Description => "This command is used to open a door of the current campaign calendar for a user from the website.";

    public string Key => "calendar_open";
    public string Parameters => "%userId% %day%";

    public async Task<GrantOutcome> Execute(string[] parameters)
    {
        if (parameters is not { Length: 2 } || !int.TryParse(parameters[0], out var userId) || userId <= 0 || !int.TryParse(parameters[1], out var day)) {
            return GrantOutcome.Fail(GrantOutcome.InvalidPayload);
        }

        var opening = await calendar.OpenFromWebAsync(userId, day);

        return opening.Error is { } error ? GrantOutcome.Fail(error) : GrantOutcome.Success(new
        {
            product = opening.Product,
            credits = opening.Credits,
            duckets = opening.Duckets,
            diamonds = opening.Diamonds,
            badge = opening.Badge,
            item = opening.ItemName,
            clubDays = opening.ClubDays,
        });
    }
}
