using System.Net;
using AetheriaPark.API.Common;
using Microsoft.AspNetCore.Http;

namespace AetheriaPark.IntegrationTests.Features.Common;

public sealed class LoginRateLimitPartitionTests
{
    [Fact]
    public void GetKey_UsesRemoteIpAddress_WhenPresent()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.5");
        context.Connection.Id = "connection-1";

        // Act
        string key = LoginRateLimitPartition.GetKey(context);

        // Assert
        Assert.Equal("10.0.0.5", key);
    }

    [Fact]
    public void GetKey_UsesConnectionId_WhenRemoteIpAddressIsMissing()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = null;
        context.Connection.Id = "connection-1";

        // Act
        string key = LoginRateLimitPartition.GetKey(context);

        // Assert
        Assert.Equal("connection-1", key);
    }

    [Fact]
    public void GetKey_FallsBackToUnknown_WhenConnectionIdIsEmpty()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = null;
        context.Connection.Id = string.Empty;

        // Act
        string key = LoginRateLimitPartition.GetKey(context);

        // Assert
        Assert.Equal("unknown", key);
    }
}
