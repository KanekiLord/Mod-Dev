using KGC.Domain.Actions;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
public sealed class PowerThrottlingStateTests
{
    [Theory]
    [InlineData(0u, 0u, 1u, 1u)]
    [InlineData(0x4u, 0x4u, 0x5u, 0x5u)]
    [InlineData(0xFFFF_FFF0u, 0x0000_00F0u, 0xFFFF_FFF1u, 0x0000_00F1u)]
    public void LigarEcoQoS_PreservaBitsDesconhecidos(uint control, uint state, uint expectedControl, uint expectedState)
    {
        var result = new PowerThrottlingState(control, state).WithEcoQoSOn();

        Assert.Equal(expectedControl, result.ControlMask);
        Assert.Equal(expectedState, result.StateMask);
        Assert.True(result.IsEcoQoSExplicitlyOn);
    }

    [Fact]
    public void BitApenasNoControlMask_NaoEhEcoQoSLigado() =>
        Assert.False(new PowerThrottlingState(1, 0).IsEcoQoSExplicitlyOn);
}
