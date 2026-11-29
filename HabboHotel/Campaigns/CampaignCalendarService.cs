using System.Globalization;
using Microsoft.Extensions.Logging;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Campaign;
using Plus.Communication.Packets.Outgoing.Inventory.Badges;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.HabboHotel.Badges;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Users.Authentication;
using Plus.HabboHotel.Users.Badges;
using Plus.HabboHotel.Users.Inventory.Furniture;

namespace Plus.HabboHotel.Campaigns
{
    public sealed class CampaignCalendarService(ICampaignCalendarStore store, IItemDataManager items, IBadgeManager badges,
        IAccessControl permissions, IAccountSessionGate sessions, TimeProvider clock, ILogger<CampaignCalendarService> logger, IGroupManager? groups = null,
        IGameClientManager? clients = null) : ICampaignCalendarService
    {
        public void Present(GameClient session)
        {
            var habbo = session.GetHabbo();

            if (habbo == null || habbo.AccessClosed || !Supported(session)) {
                return;
            }

            try {
                var now = clock.GetUtcNow();
                var offer = store.Find(null, now);

                if (offer == null) {
                    return;
                }

                var data = offer.Campaign.Capture(now, store.Opened(habbo.Id, offer.Campaign.Id));

                if (ReferenceEquals(session.GetHabbo(), habbo) && ReferenceEquals(habbo.Client, session) && !habbo.AccessClosed) {
                    session.Send(new CampaignCalendarDataComposer(data));
                }
            }
            catch (Exception exception) {
                logger.LogError(exception, "Loading the campaign calendar for user {UserId} failed", habbo.Id);
            }
        }

        public void Open(GameClient session, string campaignName, int day, bool staff = false)
        {
            var habbo = session.GetHabbo();

            // Calendar rewards land in the loaded inventory, so nothing is claimed without one.
            if (habbo?.Inventory is not { } inventory || campaignName.Length is 0 or > 64 || !Supported(session)) {
                return;
            }

            using var gate = sessions.Enter(habbo.Id);
            CalendarReward? reward = null;
            CalendarGrant? grant = null;
            ItemDefinition? definition = null;
            InventoryItem? item = null;
            var ducketsReward = 0;

            try {
                lock (habbo.WalletSync) {
                    if (habbo.AccessClosed || !ReferenceEquals(session.GetHabbo(), habbo) || !ReferenceEquals(habbo.Client, session) ||
                        staff && !habbo.Access.Can(PermissionKeys.CampaignCalendarForce)) {
                        return;
                    }

                    var now = clock.GetUtcNow();
                    var offer = store.Find(campaignName, now);

                    if (offer == null || !offer.Campaign.CanOpen(now, day, staff) || offer.Rewards.IsEmpty) {
                        session.Send(new CampaignCalendarDoorOpenedComposer(false));

                        return;
                    }

                    reward = offer.Rewards[Random.Shared.Next(offer.Rewards.Length)];

                    if (reward.Credits < 0 || reward.Duckets < 0 || reward.Diamonds < 0 || reward.ClubDays is < 0 or > 36500 ||
                        string.IsNullOrEmpty(reward.ProductName) || !double.IsFinite(offer.Campaign.ClubDucketsMultiplier) || offer.Campaign.ClubDucketsMultiplier < 0) {
                        session.Send(new CampaignCalendarDoorOpenedComposer(false));

                        return;
                    }

                    var badge = "";

                    if (reward.Badge.Length > 0) {
                        if (!badges.Badges.TryGetValue(reward.Badge.ToUpperInvariant(), out var badgeDefinition) ||
                            badgeDefinition.RequiredRight.Length > 0 && !habbo.Access.Can(badgeDefinition.RequiredRight)) {
                            session.Send(new CampaignCalendarDoorOpenedComposer(false));

                            return;
                        }

                        badge = badgeDefinition.Code;
                    }

                    // Calendar rewards are inventory furniture, not pets, bundles or boxes needing another product contract.
                    if (reward.ItemId != 0 && (!items.Items.TryGetValue(reward.ItemId, out definition) ||
                        definition.ProductType is not ("s" or "i") || definition.InteractionType is InteractionType.Teleport or InteractionType.WiredRoomLinker or InteractionType.Gift or InteractionType.Moodlight or InteractionType.Toner ||
                        definition.Category is FurniCategory.GuildFurni or FurniCategory.EcotronBox)) {
                        session.Send(new CampaignCalendarDoorOpenedComposer(false));

                        return;
                    }

                    if (definition != null) {
                        item = new InventoryItem
                        {
                            OwnerId = (uint)habbo.Id,
                            Definition = definition,
                            ExtraData = FurniExtraData.Load(definition, "", keepLegacy: false)
                        };
                    }

                    var pixels = reward.Duckets * (habbo.Access.Membership.Active(now) ? offer.Campaign.ClubDucketsMultiplier : 1);

                    if (pixels > int.MaxValue || (long)habbo.Credits + reward.Credits > int.MaxValue ||
                        (long)habbo.Duckets + (long)pixels > int.MaxValue || (long)habbo.Diamonds + reward.Diamonds > int.MaxValue) {
                        session.Send(new CampaignCalendarDoorOpenedComposer(false));

                        return;
                    }

                    ducketsReward = (int)pixels;
                    grant = store.Claim(habbo.Id, offer.Campaign, reward, day, staff, now,
                        habbo.Credits + reward.Credits, habbo.Duckets + ducketsReward, habbo.Diamonds + reward.Diamonds, badge);

                    if (grant == null) {
                        session.Send(new CampaignCalendarDoorOpenedComposer(false));

                        return;
                    }

                    // Publish the complete reward before any transport callback can synchronously save the wallet.
                    habbo.Credits = grant.Credits;
                    habbo.Duckets = grant.Duckets;
                    habbo.Diamonds = grant.Diamonds;

                    if (grant.Badge.Length > 0) {
                        inventory.Badges.AddBadge(new Badge(grant.Badge, 0));
                    }

                    if (grant.ItemId != 0 && item != null) {
                        item.Id = grant.ItemId;
                        inventory.Furniture.AddItem(item);
                    }
                }
            }
            catch (Exception exception) {
                logger.LogError(exception, "Opening campaign {Campaign} day {Day} for user {UserId} failed", campaignName, day, habbo.Id);

                if (!habbo.AccessClosed && ReferenceEquals(session.GetHabbo(), habbo)) {
                    session.Send(new CampaignCalendarDoorOpenedComposer(false));
                }

                return;
            }

            if (grant == null || reward == null) {
                return;
            }

            if (grant.ClubDays > 0) {
                permissions.Refresh(habbo.Id);
            }

            if (habbo.AccessClosed || !ReferenceEquals(session.GetHabbo(), habbo)) {
                return;
            }

            if (reward.Credits > 0) {
                session.Send(new CreditBalanceComposer(habbo.Credits));
            }

            if (ducketsReward > 0) {
                session.Send(new HabboActivityPointNotificationComposer(habbo.Duckets, ducketsReward));
            }

            if (reward.Diamonds > 0) {
                session.Send(new HabboActivityPointNotificationComposer(habbo.Diamonds, reward.Diamonds, 5));
            }

            if (grant.Badge.Length > 0) {
                session.SendBadgeInventory(habbo.Id, inventory.Badges.Badges.Values);
                session.Send(new FurniListNotificationComposer(1, 4));
            }

            if (grant.ItemId != 0) {
                inventory.Furniture.SendInventory(session, groups);
            }

            var product = reward.ProductName.Replace("%credits%", reward.Credits.ToString(CultureInfo.InvariantCulture))
                .Replace("%pixels%", ducketsReward.ToString(CultureInfo.InvariantCulture)).Replace("%points%", reward.Diamonds.ToString(CultureInfo.InvariantCulture))
                .Replace("%points_type%", "5").Replace("%badge%", grant.Badge).Replace("%subscription_type%", "HABBO_CLUB")
                .Replace("%subscription_days%", grant.ClubDays.ToString(CultureInfo.InvariantCulture)).Replace("%item%", definition?.ItemName ?? "");
            session.Send(new CampaignCalendarDoorOpenedComposer(true, product, reward.CustomImage, definition?.ItemName ?? ""));
        }

        // The same door as in game, opened from the website. An online player's wallet and inventory update at once.
        public async Task<CalendarWebOpening> OpenFromWebAsync(int userId, int day)
        {
            using var gate = await sessions.EnterAsync(userId);
            var habbo = clients?.GetClientByUserId(userId)?.GetHabbo();

            try {
                var now = clock.GetUtcNow();
                var offer = store.Find(null, now);

                if (offer == null || offer.Rewards.IsEmpty) {
                    return new("no_calendar");
                }

                if (!offer.Campaign.CanOpen(now, day, false) || store.Opened(userId, offer.Campaign.Id).Contains(day)) {
                    return new("door_closed");
                }

                var access = habbo?.Access ?? permissions.Resolve(userId);
                var reward = offer.Rewards[Random.Shared.Next(offer.Rewards.Length)];

                if (reward.Credits < 0 || reward.Duckets < 0 || reward.Diamonds < 0 || reward.ClubDays is < 0 or > 36500 || string.IsNullOrEmpty(reward.ProductName) ||
                    !double.IsFinite(offer.Campaign.ClubDucketsMultiplier) || offer.Campaign.ClubDucketsMultiplier < 0) {
                    return new("bad_reward");
                }

                var badge = "";

                if (reward.Badge.Length > 0) {
                    if (!badges.Badges.TryGetValue(reward.Badge.ToUpperInvariant(), out var badgeDefinition) ||
                        badgeDefinition.RequiredRight.Length > 0 && !access.Can(badgeDefinition.RequiredRight)) {
                        return new("bad_reward");
                    }

                    badge = badgeDefinition.Code;
                }

                ItemDefinition? definition = null;

                if (reward.ItemId != 0 && (!items.Items.TryGetValue(reward.ItemId, out definition) ||
                    definition.ProductType is not ("s" or "i") || definition.InteractionType is InteractionType.Teleport or InteractionType.WiredRoomLinker or InteractionType.Gift or InteractionType.Moodlight or InteractionType.Toner ||
                    definition.Category is FurniCategory.GuildFurni or FurniCategory.EcotronBox)) {
                    return new("bad_reward");
                }

                var pixels = reward.Duckets * (access.Membership.Active(now) ? offer.Campaign.ClubDucketsMultiplier : 1);

                if (pixels > int.MaxValue) {
                    return new("bad_reward");
                }

                var ducketsReward = (int)pixels;
                CalendarGrant? grant;

                if (habbo != null) {
                    lock (habbo.WalletSync) {
                        if (habbo.WalletClosed || (long)habbo.Credits + reward.Credits > int.MaxValue || (long)habbo.Duckets + ducketsReward > int.MaxValue ||
                            (long)habbo.Diamonds + reward.Diamonds > int.MaxValue) {
                            return new("bad_reward");
                        }

                        grant = store.Claim(userId, offer.Campaign, reward, day, false, now,
                            habbo.Credits + reward.Credits, habbo.Duckets + ducketsReward, habbo.Diamonds + reward.Diamonds, badge);

                        if (grant != null) {
                            habbo.Credits = grant.Credits;
                            habbo.Duckets = grant.Duckets;
                            habbo.Diamonds = grant.Diamonds;
                        }
                    }
                }
                else {
                    var balances = store.Balances(userId);

                    if (balances is not { } wallet || (long)wallet.Credits + reward.Credits > int.MaxValue || (long)wallet.Duckets + ducketsReward > int.MaxValue ||
                        (long)wallet.Diamonds + reward.Diamonds > int.MaxValue) {
                        return new("bad_reward");
                    }

                    grant = store.Claim(userId, offer.Campaign, reward, day, false, now,
                        wallet.Credits + reward.Credits, wallet.Duckets + ducketsReward, wallet.Diamonds + reward.Diamonds, badge);
                }

                if (grant == null) {
                    return new("door_closed");
                }

                if (grant.ClubDays > 0) {
                    permissions.Refresh(userId);
                }

                if (habbo?.Client is { } session && !habbo.AccessClosed) {
                    if (reward.Credits > 0) {
                        session.Send(new CreditBalanceComposer(habbo.Credits));
                    }

                    if (ducketsReward > 0) {
                        session.Send(new HabboActivityPointNotificationComposer(habbo.Duckets, ducketsReward));
                    }

                    if (reward.Diamonds > 0) {
                        session.Send(new HabboActivityPointNotificationComposer(habbo.Diamonds, reward.Diamonds, 5));
                    }

                    if (habbo.Inventory is { } inventory) {
                        if (grant.Badge.Length > 0) {
                            inventory.Badges.AddBadge(new Badge(grant.Badge, 0));
                            session.SendBadgeInventory(habbo.Id, inventory.Badges.Badges.Values);
                            session.Send(new FurniListNotificationComposer(1, 4));
                        }

                        if (grant.ItemId != 0 && definition != null) {
                            inventory.Furniture.AddItem(new InventoryItem
                            {
                                Id = grant.ItemId,
                                OwnerId = (uint)habbo.Id,
                                Definition = definition,
                                ExtraData = FurniExtraData.Load(definition, "", keepLegacy: false)
                            });
                            inventory.Furniture.SendInventory(session, groups);
                        }
                    }
                }

                var product = reward.ProductName.Replace("%credits%", reward.Credits.ToString(CultureInfo.InvariantCulture))
                    .Replace("%pixels%", ducketsReward.ToString(CultureInfo.InvariantCulture)).Replace("%points%", reward.Diamonds.ToString(CultureInfo.InvariantCulture))
                    .Replace("%points_type%", "5").Replace("%badge%", grant.Badge).Replace("%subscription_type%", "HABBO_CLUB")
                    .Replace("%subscription_days%", grant.ClubDays.ToString(CultureInfo.InvariantCulture)).Replace("%item%", definition?.ItemName ?? "");

                return new(null, product, reward.Credits, ducketsReward, reward.Diamonds, grant.Badge, definition?.ItemName ?? "", grant.ClubDays);
            }
            catch (Exception exception) {
                logger.LogError(exception, "Opening calendar day {Day} from the website for user {UserId} failed", day, userId);

                return new("internal_error");
            }
        }

        private static bool Supported(GameClient session) => session.Revision?.InternalIdToOutgoingIdMapping?.ContainsKey(ServerPacketHeader.CampaignCalendarDataComposer) == true &&
            session.Revision.InternalIdToOutgoingIdMapping.ContainsKey(ServerPacketHeader.CampaignCalendarDoorOpenedComposer);
    }
}
