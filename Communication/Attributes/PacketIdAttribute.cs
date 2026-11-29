namespace Plus.Communication.Attributes;

/// <summary>
/// The header id of an incoming packet that is not in <see cref="Packets.Incoming.ClientPacketHeader"/>, such as a
/// plugin's own packet. The id must lie in <see cref="Packets.CustomPacketRanges.PluginStart"/> to
/// <see cref="Packets.CustomPacketRanges.PluginEnd"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PacketIdAttribute(uint id) : Attribute
{
    public uint Id { get; } = id;
}
