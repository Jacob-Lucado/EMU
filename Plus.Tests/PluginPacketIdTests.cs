using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Attributes;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Revisions;
using Plus.HabboHotel.GameClients;
using Xunit;

namespace Plus.Tests;

public class PluginPacketIdTests
{
    [Fact]
    public void APacketOutsideTheHeaderTableRegistersUnderItsDeclaredPluginId()
    {
        using var manager = new PacketManager([new PluginPacket()], NullLogger<PacketManager>.Instance);

        Assert.True(manager.IsRegistered(12345));
    }

    [Fact]
    public void ADeclaredIdOutsideThePluginRangeIsRefused()
    {
        using var manager = new PacketManager([new StrayPacket()], NullLogger<PacketManager>.Instance);

        Assert.False(manager.IsRegistered(ClientPacketHeader.SSOTicketEvent));
    }

    [Fact]
    public void ASecondPacketOnTheSameIdKeepsTheFirst()
    {
        var first = new PluginPacket();

        using var manager = new PacketManager([first, new SamePluginPacket()], NullLogger<PacketManager>.Instance);

        Assert.True(manager.IsRegistered(12345));
    }

    [Fact]
    public void ADeclaredIdWinsOverAHeaderOfTheSameName()
    {
        using var manager = new PacketManager([new SSOTicketEvent()], NullLogger<PacketManager>.Instance);

        Assert.True(manager.IsRegistered(12346));
        Assert.False(manager.IsRegistered(ClientPacketHeader.SSOTicketEvent));
    }

    [PacketId(12346)]
    private sealed class SSOTicketEvent : IPacketEvent
    {
        public Task Parse(GameClient session, IIncomingPacket packet) => Task.CompletedTask;
    }

    [PacketId(12345)]
    private sealed class PluginPacket : IPacketEvent
    {
        public Task Parse(GameClient session, IIncomingPacket packet) => Task.CompletedTask;
    }

    [PacketId(12345)]
    private sealed class SamePluginPacket : IPacketEvent
    {
        public Task Parse(GameClient session, IIncomingPacket packet) => Task.CompletedTask;
    }

    [PacketId(ClientPacketHeader.SSOTicketEvent)]
    private sealed class StrayPacket : IPacketEvent
    {
        public Task Parse(GameClient session, IIncomingPacket packet) => Task.CompletedTask;
    }

    [Fact]
    public void PluginIdsKeepTheirIdOnTheWireInBothDirections()
    {
        var revision = new RevisionsCache().InternalRevision;

        Assert.Equal(12000u, revision.IncomingIdToInternalIdMapping[12000]);
        Assert.Equal(12999u, revision.InternalIdToOutgoingIdMapping[12999]);
    }
}
