using System.Text;
using System.Text.Json;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Users.Authentication;

namespace Plus.HabboHotel.Users.Grants;

/// <summary>
/// Furni bought on the website. An online player gets it in their open inventory at once, the way a catalog purchase
/// arrives; an offline player gets it through the keyed bundle grant, so a retry never delivers twice.
/// </summary>
public interface IWebFurniService
{
    Task<GrantOutcome> Deliver(int userId, string? key, int baseId, int amount);
}

public sealed class WebFurniService(IUserGrantService grants, IAccountSessionGate sessionGate, IGameClientManager clients, IItemDataManager itemData,
    IItemFactory factory, IDatabase database) : IWebFurniService
{
    public const int MaxAmount = 25;

    public async Task<GrantOutcome> Deliver(int userId, string? key, int baseId, int amount)
    {
        if (userId <= 0 || baseId <= 0 || amount is < 1 or > MaxAmount) {
            return GrantOutcome.Fail(GrantOutcome.InvalidPayload);
        }

        if (!itemData.Items.TryGetValue((uint)baseId, out var definition)) {
            return GrantOutcome.Fail(GrantOutcome.UnknownFurniture, baseId.ToString());
        }

        if (!definition.AllowGift || definition.ProductType is not ("s" or "i") || ItemGrants.NeedsLinkedData(definition)) {
            return GrantOutcome.Fail(GrantOutcome.FurnitureNotGrantable, baseId.ToString());
        }

        var outcome = await DeliverOnline(userId, definition, amount);

        if (outcome != null) {
            return outcome;
        }

        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { furniture = new[] { new { baseId, amount } } })));
        var offline = await grants.GrantBundle(userId, key, payload);

        // The player logged in between the two checks; their open inventory takes it instead.
        return offline.Code == GrantOutcome.UserOnline ? await DeliverOnline(userId, definition, amount) ?? GrantOutcome.Fail(GrantOutcome.Busy) : offline;
    }

    private async Task<GrantOutcome?> DeliverOnline(int userId, ItemDefinition definition, int amount)
    {
        using var held = await sessionGate.EnterAsync(userId);

        if (UserGrantService.Online(clients, userId) is not { Inventory: { } inventory } habbo) {
            return null;
        }

        List<Item> created;

        using (var connection = database.Connection()) {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            created = FurniDelivery.Create(factory, connection, transaction, habbo, definition, "", amount, 0, 0);

            if (created.Count == 0) {
                return GrantOutcome.Fail(GrantOutcome.InternalError);
            }

            transaction.Commit();
        }

        foreach (var item in created) {
            if (inventory.Furniture.AddItem(item.ToInventoryItem())) {
                habbo.Client?.Send(new FurniListNotificationComposer(item.Id, 1));
            }
        }

        habbo.Client?.Send(new FurniListUpdateComposer());

        return GrantOutcome.Success(new { userId, baseId = definition.Id, amount = created.Count, online = true });
    }
}
