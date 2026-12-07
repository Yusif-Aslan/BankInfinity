// tests/BankInfinity.Domain.UnitTests/Common/BankIdentityTests.cs
using BankInfinity.Domain.Common;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Common;

public class BankIdentityTests
{
    [Fact]
    public void SortCode_IsBankAndBranchWithComputedCheckDigit() =>
        BankIdentity.SortCode.Should().Be("47100011");

    [Theory]
    [InlineData("1090101", '4')]
    [InlineData("4710001", '1')]
    public void ComputeSortCodeCheckDigit_UsesWeights3971397(string firstSevenDigits, char expected) =>
        BankIdentity.ComputeSortCodeCheckDigit(firstSevenDigits).Should().Be(expected);
}
