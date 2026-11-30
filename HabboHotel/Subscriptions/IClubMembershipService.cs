using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.Users;

namespace Plus.HabboHotel.Subscriptions;

public interface IClubMembershipService
{
    DateTimeOffset? GetExpiry(int userId);

    /// <summary>Charges the offer and extends the membership; returns the new expiry in UTC, or null when refused.</summary>
    DateTimeOffset? Purchase(Habbo habbo, ClubOffer offer, int? recipientId = null);

    /// <summary>Adds days to a membership without a charge, or ends it with 0 days; returns the new expiry in UTC, or null when refused.</summary>
    DateTimeOffset? Grant(int actorId, int userId, int days);

}
