using AetheriaPark.Business.Common;

namespace AetheriaPark.UnitTests.Common;

public sealed class PagedResultTests
{
    [Fact]
    public void TotalPages_RoundsUpPartialPage()
    {
        // Arrange
        PagedResult<int> result = new([], 1, 10, 21);

        // Act
        int totalPages = result.TotalPages;

        // Assert
        Assert.Equal(3, totalPages);
    }

    [Fact]
    public void TotalPages_ReturnsZero_WhenThereAreNoItems()
    {
        // Arrange
        PagedResult<int> result = new([], 1, 10, 0);

        // Act
        int totalPages = result.TotalPages;

        // Assert
        Assert.Equal(0, totalPages);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void TotalPages_ReturnsZero_WhenPageSizeIsNotPositive(int pageSize)
    {
        // Arrange
        PagedResult<int> result = new([], 1, pageSize, 21);

        // Act
        int totalPages = result.TotalPages;

        // Assert
        Assert.Equal(0, totalPages);
    }
}
