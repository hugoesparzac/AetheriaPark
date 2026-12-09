using AetheriaPark.Business.Features.Sales;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class TicketCodeGeneratorTests
{
    private readonly TicketCodeGenerator _generator = new();

    [Fact]
    public void TicketCodeGenerator_GeneratesUniqueParkDateCodes()
    {
        // Arrange
        DateOnly parkDate = new(2026, 1, 5);
        List<string> codes = [];

        // Act
        for (int index = 0; index < 1000; index++)
        {
            codes.Add(_generator.Generate(parkDate));
        }

        // Assert
        Assert.All(
            codes,
            code => Assert.Matches("^AP-20260105-[A-Z0-9]{8}$", code));
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
