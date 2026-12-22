using TrustCabinet.Domain.Access;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Application.Tests.Access;

/// <summary>The one reading of a capability name that both the role form and the permission matrix use.</summary>
public sealed class CapabilityNamesTests
{
    [Theory]
    [InlineData("AdminUsers", Capability.AdminUsers)]
    [InlineData("adminusers", Capability.AdminUsers)]
    [InlineData("MEETINGCREATOR", Capability.MeetingCreator)]
    public void A_member_name_matches_whatever_its_case(string name, Capability expected)
    {
        Assert.True(CapabilityNames.TryParse(name, out var capability));
        Assert.Equal(expected, capability);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("-1")]
    [InlineData("99")]
    [InlineData("AdminUsers, MeetingCreator")]
    [InlineData(" AdminUsers")]
    [InlineData("")]
    [InlineData(null)]
    public void A_number_a_list_a_padded_name_or_null_matches_nothing(string? name)
        => Assert.False(CapabilityNames.TryParse(name, out _));

    [Fact]
    public void Unknown_names_come_back_in_order_with_null_spelled_out()
        => Assert.Equal(["1", "null", "Nope"], CapabilityNames.Unknown(["AdminUsers", "1", null, "Nope"]));
}
