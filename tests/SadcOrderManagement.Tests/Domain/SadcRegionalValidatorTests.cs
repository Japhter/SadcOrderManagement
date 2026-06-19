using FluentAssertions;
using SadcOrderManagement.Domain.Common;
using Xunit;

namespace SadcOrderManagement.Tests.Domain;

public class SadcRegionalValidatorTests
{
    [Theory]
    [InlineData("ZA", true)]
    [InlineData("BW", true)]
    [InlineData("ZW", true)]
    [InlineData("NA", true)]
    [InlineData("US", false)]
    [InlineData("GB", false)]
    [InlineData("XX", false)]
    public void IsValidCountryCode_ReturnsExpected(string code, bool expected)
    {
        SadcRegionalValidator.IsValidCountryCode(code).Should().Be(expected);
    }

    [Theory]
    [InlineData("ZA", "ZAR", true)]
    [InlineData("ZA", "USD", false)]
    [InlineData("BW", "BWP", true)]
    [InlineData("BW", "ZAR", false)]
    [InlineData("ZW", "ZWL", true)]
    [InlineData("ZW", "USD", true)]   // Zimbabwe accepts USD
    [InlineData("ZW", "ZAR", false)]
    [InlineData("NA", "NAD", true)]
    [InlineData("NA", "ZAR", true)]   // CMA — Namibia also accepts ZAR
    [InlineData("LS", "LSL", true)]
    [InlineData("LS", "ZAR", true)]   // CMA
    [InlineData("SZ", "SZL", true)]
    [InlineData("SZ", "ZAR", true)]   // CMA
    public void IsValidCurrencyForCountry_ReturnsExpected(string country, string currency, bool expected)
    {
        SadcRegionalValidator.IsValidCurrencyForCountry(country, currency).Should().Be(expected);
    }

    [Fact]
    public void IsValidCurrencyForCountry_IsCaseInsensitive()
    {
        SadcRegionalValidator.IsValidCurrencyForCountry("za", "zar").Should().BeTrue();
        SadcRegionalValidator.IsValidCurrencyForCountry("ZA", "ZAR").Should().BeTrue();
    }

    [Fact]
    public void GetAcceptedCurrencies_ForUnknownCountry_ReturnsEmpty()
    {
        SadcRegionalValidator.GetAcceptedCurrencies("XX").Should().BeEmpty();
    }

    [Fact]
    public void GetAcceptedCurrencies_ForZA_ReturnsZAR()
    {
        SadcRegionalValidator.GetAcceptedCurrencies("ZA").Should().Contain("ZAR");
    }
}
