using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Attributes;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public class IncomingPacketFilterTests
{
    [Fact]
    public async Task APacketEveryFilterAllowsRuns()
    {
        var packet = new CountingPacket();
        using var manager = new PacketManager([packet], NullLogger<PacketManager>.Instance, [new Filter(true), new Filter(true)]);

        await manager.TryExecutePacket(SignedIn(), 12400, HabbiconTestSupport.Incoming());

        Assert.Equal(1, packet.Runs);
    }

    [Fact]
    public async Task OneRefusingFilterDropsThePacket()
    {
        var packet = new CountingPacket();
        using var manager = new PacketManager([packet], NullLogger<PacketManager>.Instance, [new Filter(true), new Filter(false)]);

        await manager.TryExecutePacket(SignedIn(), 12400, HabbiconTestSupport.Incoming());

        Assert.Equal(0, packet.Runs);
    }

    [Fact]
    public async Task TheFilterSeesTheHandlerThatWouldRun()
    {
        var packet = new CountingPacket();
        var filter = new Filter(true);
        using var manager = new PacketManager([packet], NullLogger<PacketManager>.Instance, [filter]);

        await manager.TryExecutePacket(SignedIn(), 12400, HabbiconTestSupport.Incoming());

        Assert.Same(packet, filter.Seen);
    }

    private static GameClient SignedIn() => HabbiconTestSupport.Client(new Habbo { Id = 1, Username = "Player" }).Client;

    [PacketId(12400)]
    private sealed class CountingPacket : IPacketEvent
    {
        public int Runs { get; private set; }

        public Task Parse(GameClient session, IIncomingPacket packet)
        {
            Runs++;

            return Task.CompletedTask;
        }
    }

    private sealed class Filter(bool allows) : IIncomingPacketFilter
    {
        public IPacketEvent? Seen { get; private set; }

        public bool Allows(GameClient session, IPacketEvent packetEvent)
        {
            Seen = packetEvent;

            return allows;
        }
    }
}
